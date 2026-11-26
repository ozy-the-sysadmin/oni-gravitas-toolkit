using System;
using System.Collections.Generic;
using HarmonyLib;
using PeterHan.PLib.Core;
using PeterHan.PLib.UI;
using GravitasToolkit.Core;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features
{
    /// <summary>Player-visible text of the achievement tracker (STRINGS.GRAVITASTOOLKIT.ACHIEVEMENT_TRACKER).</summary>
    internal static class AchievementTrackerText
    {
        public static LocString ButtonTooltip = "<b>Achievements</b>\nThis colony's achievements: what is earned, how far along the rest are, and which can no longer be earned here. Pin the ones you are going for to keep them on screen.";
        public static LocString WindowTitle = "Achievements";
        public static LocString FilterHideEarned = "Hide earned";
        public static LocString FilterHideEarnedTooltip = "Leave out the achievements this colony has already earned.";
        public static LocString FilterPinnedOnly = "Pinned only";
        public static LocString FilterPinnedOnlyTooltip = "Show only the pinned achievements.";
        public static LocString FilterShowUnavailable = "Show unavailable";
        public static LocString FilterShowUnavailableTooltip = "Also list achievements this colony cannot have: those of a DLC it does not use, or of a story its cluster does not have.";
        public static LocString SummaryFormat = "Earned {0} of {1}  ·  in progress {2}  ·  no longer possible {3}";
        public static LocString PlatformBlockedFormat = "Platform achievements cannot be unlocked in this colony because {0}. Progress is still tracked and shown here.";
        public static LocString ReasonSandbox = "sandbox mode is enabled";
        public static LocString ReasonDebug = "debug tools were used";
        public static LocString ReasonInstantBuild = "instant build mode is on";
        public static LocString Pin = "Pin";
        public static LocString PinTooltip = "Show this achievement's progress at the top of the screen. Saved with the colony.";
        public static LocString Imperative = "Imperative";
        public static LocString StateInProgressFormat = "In progress · {0}%";
        public static LocString StateEarned = "Earned in this colony";
        public static LocString StateEarnedHud = "Earned!";
        public static LocString StateFailed = "No longer possible in this colony";
        public static LocString StateUnavailable = "Not available";
        /// <summary>{0}: why (UnavailableDisabled, UnavailableDlcFormat...).</summary>
        public static LocString StateUnavailableReasonFormat = "Not available: {0}";
        /// <summary>{0}: <see cref="Imperative"/>, before the state.</summary>
        public static LocString ImperativePrefixFormat = "{0} · ";
        public static LocString FailedNoReason = "A requirement can no longer be met.";
        public static LocString UnavailableDisabled = "disabled";
        public static LocString UnavailableDlcFormat = "needs {0} in this colony";
        public static LocString UnavailableContent = "not part of this colony's game content";
        public static LocString UnavailableCluster = "not in this colony's cluster";
        public static LocString UnavailableUntracked = "not tracked in this colony";
        public static LocString CrittersTamedFormat = "Critter species tamed: {0} / {1}";
        public static LocString MoraleCountFormat = "{0}: {1} of {2} Duplicants";
        public static LocString RocketNoneFormat = "No crewed rocket has ended a cycle in space with at least {0} morale yet: 0 / {1} cycles";
        public static LocString ColdestNone = "Coldest building: none measured yet";
        public static LocString HudHeader = "Achievements";
        public static LocString HudHeaderBlocked = "Achievements (no platform unlocks in this colony)";
        public static LocString HudMoreFormat = "+{0} more pinned";
        public static LocString HudDeadlineFormat = "  ·  {0} cycles left";
    }

    /// <summary>
    /// Shows how far along each of the colony's achievements is, and whether it can still be earned here, in a
    /// window opened from a button beside the colony name; pinned achievements stay in a small list at the top
    /// centre of the screen.
    ///
    /// Read-only: earned and failed come from the game's own record (ColonyAchievementStatus, kept current by
    /// ColonyAchievementTracker one achievement per frame); nothing here updates, grants or blocks an
    /// achievement, touches platform achievements or the debug/sandbox flags. See AchievementProgress for what is
    /// evaluated and why it is safe.
    ///
    /// No per-frame work unless the window is open or something is pinned: the feature subscribes to the frame
    /// tick only then, and even then refreshes once a second (not while paused, when nothing changes). Pins are
    /// colony data (AchievementTrackerData on the SaveGame object, added only while the option is on).
    /// </summary>
    [FeatureInfo(FeatureCategory.Information, "sprite:ic_checklist", Tags = FeatureTags.SavedWithColony, Summary = "Adds a button under the colony name that shows this colony's achievements, how far along each one is, and lets you pin the ones you are going for.")]
    internal sealed class AchievementTracker : Feature
    {
        /// <summary>Seconds between refreshes: the game's own tracker visits each achievement about this often.</summary>
        private const float RefreshInterval = 1f;

        /// <summary>Unpaused seconds an earned pin stays on screen with its "Earned!" mark before it drops off.</summary>
        private const float EarnedLingerSeconds = 8f;

        private static readonly Vector2 ButtonIconSize = new Vector2(20f, 20f);
        private const float FallbackButtonSize = 32f;
        private const string ButtonName = "GravitasToolkitAchievementTrackerButton";

        private static AchievementTracker instance;

        private readonly AchievementTrackerHud hud = new AchievementTrackerHud();
        private readonly List<AchievementInfo> hudItems = new List<AchievementInfo>();
        private readonly List<string> pinScratch = new List<string>();
        /// <summary>When (on <see cref="lingerClock"/>) each pinned achievement was first seen earned.</summary>
        private readonly Dictionary<string, float> earnedAt = new Dictionary<string, float>();
        private AchievementTrackerWindow window;
        private GameObject button;
        private bool ticking;
        private bool dirty = true;
        private float timer;
        private float lingerClock;

        public AchievementTracker()
        {
            instance = this;
        }

        public override string Id => "AchievementTracker";

        public override bool IsWanted(Options options) => options.AchievementTracker;

        protected override void InstallPatches()
        {
            PrefabComponents.KeepOnSaveGame<AchievementTrackerData>();
            Postfix(AccessTools.Method(typeof(SaveGame), nameof(SaveGame.OnPrefabInit)),
                nameof(SaveGame_OnPrefabInit_Postfix), "SaveGame.OnPrefabInit");
            Postfix(AccessTools.Method(typeof(TopLeftControlScreen), nameof(TopLeftControlScreen.OnActivate)),
                nameof(TopLeftControlScreen_OnActivate_Postfix), "TopLeftControlScreen.OnActivate");
            // AchievementTrackerData.OnCleanUp does not run when the colony is left (objects are destroyed without it).
            ForgetOnSceneLoad(OnColonyCleanedUp);
        }

        protected override void OnActiveChanged()
        {
            if (Active)
            {
                if (SaveGame.Instance != null)
                {
                    SaveGame.Instance.gameObject.AddOrGet<AchievementTrackerData>();
                }
                if (TopLeftControlScreen.Instance != null)
                {
                    EnsureButton(TopLeftControlScreen.Instance);
                }
                dirty = true;
            }
            else
            {
                CloseWindow();
                hud.Hide();
                if (button != null)
                {
                    button.SetActive(false);
                }
            }
            UpdateTicking();
        }

        // ---- Colony lifecycle (from AchievementTrackerData) --------------------------------------------

        internal static void OnColonySpawned()
        {
            AchievementTracker self = instance;
            if (self == null)
            {
                return;
            }
            try
            {
                AchievementProgress.Reset();
                self.earnedAt.Clear();
                self.dirty = true;
                self.timer = 0f;
                self.UpdateTicking();
            }
            catch (Exception e)
            {
                Log.WarnOnce("AchievementTracker.ColonySpawned", e);
            }
        }

        internal static void OnColonyCleanedUp()
        {
            AchievementTracker self = instance;
            if (self == null)
            {
                return;
            }
            try
            {
                // The window and the list were children of the colony's canvas and go with it; deactivating a
                // screen while the scene is torn down is not safe, so only the references are dropped.
                self.window = null;
                self.hud.Destroy();
                self.earnedAt.Clear();
                AchievementProgress.Reset();
                self.UpdateTicking();
            }
            catch (Exception e)
            {
                Log.WarnOnce("AchievementTracker.ColonyCleanedUp", e);
            }
        }

        // ---- Window ------------------------------------------------------------------------------------

        private void ToggleWindow()
        {
            if (window != null && window.IsOpen)
            {
                CloseWindow();
                return;
            }
            if (!Active || AchievementProgress.Tracker == null || AchievementTrackerData.Instance == null)
            {
                return;
            }
            window = AchievementTrackerWindow.Open(OnWindowClosed, OnWindowPinsChanged);
            UpdateTicking();
        }

        private void CloseWindow()
        {
            AchievementTrackerWindow open = window;
            window = null;
            open?.Close();
        }

        private void OnWindowClosed()
        {
            window = null;
            UpdateTicking();
        }

        private void OnWindowPinsChanged()
        {
            dirty = true;
            UpdateTicking();
        }

        // ---- Refresh -----------------------------------------------------------------------------------

        /// <summary>Subscribes to the frame tick only while there is something to show.</summary>
        private void UpdateTicking()
        {
            AchievementTrackerData data = AchievementTrackerData.Instance;
            bool want = Active && data != null && ((window != null && window.IsOpen) || data.PinnedIds.Count > 0 || hud.Visible);
            if (want == ticking)
            {
                return;
            }
            ticking = want;
            if (want)
            {
                dirty = true;
                Ticker.Update += OnFrame;
            }
            else
            {
                Ticker.Update -= OnFrame;
            }
        }

        private void OnFrame()
        {
            try
            {
                if (!Active || AchievementTrackerData.Instance == null || Game.Instance == null)
                {
                    UpdateTicking();
                    return;
                }
                float dt = Time.unscaledDeltaTime;
                bool paused = SpeedControlScreen.Instance != null && SpeedControlScreen.Instance.IsPaused;
                if (!paused)
                {
                    lingerClock += dt;
                }
                timer += dt;
                // While paused nothing the tracker reads changes; only a pin or a new window needs a refresh.
                if (!dirty && (timer < RefreshInterval || paused))
                {
                    return;
                }
                timer = 0f;
                dirty = false;
                Refresh();
            }
            catch (Exception e)
            {
                Log.WarnOnce("AchievementTracker.Refresh", e);
            }
        }

        private void Refresh()
        {
            if (AchievementProgress.Tracker == null)
            {
                hud.Hide();
                return;
            }
            AchievementProgress.BeginPass();
            if (window != null)
            {
                window.Refresh();
            }
            RefreshHud();
            UpdateTicking();
        }

        private void RefreshHud()
        {
            AchievementTrackerData data = AchievementTrackerData.Instance;
            hudItems.Clear();
            pinScratch.Clear();
            bool unpinned = false;
            foreach (string id in data.PinnedIds)
            {
                AchievementInfo info = AchievementProgress.Get(id);
                if (info == null)
                {
                    continue;
                }
                AchievementProgress.Update(info);
                if (info.State == AchievementState.Unavailable)
                {
                    continue;
                }
                if (info.State == AchievementState.Earned)
                {
                    if (!earnedAt.TryGetValue(id, out float since))
                    {
                        earnedAt[id] = lingerClock;
                    }
                    else if (lingerClock - since > EarnedLingerSeconds)
                    {
                        pinScratch.Add(id);
                        continue;
                    }
                }
                hudItems.Add(info);
            }
            foreach (string id in pinScratch)
            {
                data.SetPinned(id, false);
                earnedAt.Remove(id);
                unpinned = true;
            }
            pinScratch.Clear();
            if (unpinned && window != null)
            {
                window.OnPinsChanged();
                window.Refresh();
            }
            hud.Show(hudItems, hudItems.Count > 0 ? AchievementProgress.PlatformBlockReason() : null);
            hudItems.Clear();
        }

        // ---- Button ------------------------------------------------------------------------------------

        /// <summary>
        /// A small button in the row under the colony name (top left), beside the game's own colony-wide toggles
        /// (sandbox, item drops): one click from anywhere, and it moves no HUD panel.
        /// </summary>
        private void EnsureButton(TopLeftControlScreen screen)
        {
            if (button != null)
            {
                button.SetActive(true);
                return;
            }
            RectTransform row = screen.secondaryRow;
            if (row == null)
            {
                return;
            }
            Sprite sprite = Assets.GetSprite("ic_checklist");
            GameObject go = new PButton(ButtonName)
            {
                Sprite = sprite != null ? sprite : PUITuning.Images.Checked,
                SpriteSize = ButtonIconSize,
                Margin = new RectOffset(4, 4, 4, 4),
                ToolTip = AchievementTrackerText.ButtonTooltip,
                OnClick = _ =>
                {
                    try
                    {
                        ToggleWindow();
                    }
                    catch (Exception e)
                    {
                        Log.WarnOnce("AchievementTracker.Toggle", e);
                    }
                },
            }.SetKleiBlueStyle().Build();
            go.SetParent(row.gameObject);
            MultiToggle neighbour = screen.kleiItemDropButton;
            if (neighbour != null && neighbour.transform.parent == row)
            {
                go.transform.SetSiblingIndex(neighbour.transform.GetSiblingIndex() + 1);
            }
            // As big as the item-drop button beside it; it wins over the button's own measured size.
            float size = FallbackButtonSize;
            if (neighbour != null)
            {
                Rect rect = neighbour.rectTransform().rect;
                if (rect.height > 4f)
                {
                    size = rect.height;
                }
            }
            LayoutElement element = go.AddOrGet<LayoutElement>();
            element.layoutPriority = 2;
            element.minWidth = size;
            element.preferredWidth = size;
            element.minHeight = size;
            element.preferredHeight = size;
            LayoutRebuilder.MarkLayoutForRebuild(row);
            button = go;
        }

        // ---- Patches -----------------------------------------------------------------------------------

        private static void SaveGame_OnPrefabInit_Postfix(SaveGame __instance)
        {
            try
            {
                // Only while the option is on; off, a colony keeps it only if its save has it (KeepOnSaveGame).
                if (instance != null && instance.Active)
                {
                    __instance.gameObject.AddOrGet<AchievementTrackerData>();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("AchievementTracker.SaveGame.OnPrefabInit", e);
            }
        }

        private static void TopLeftControlScreen_OnActivate_Postfix(TopLeftControlScreen __instance)
        {
            try
            {
                if (instance.Active)
                {
                    // A new colony has a new screen: the old button went with the old one.
                    if (instance.button == null || instance.button.transform.parent != __instance.secondaryRow)
                    {
                        instance.button = null;
                    }
                    instance.EnsureButton(__instance);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("AchievementTracker.TopLeftControlScreen.OnActivate", e);
            }
        }
    }
}
