using System;
using System.Collections.Generic;
using System.Reflection;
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
        public static LocString ButtonTooltip = "Achievements";
        public static LocString WindowTitle = "Achievements";
        /// <summary>{0}: the tab's name, {1}: how many achievements it lists.</summary>
        public static LocString TabFormat = "{0}  {1}";
        public static LocString TabInProgress = "In progress";
        public static LocString TabEarned = "Earned";
        public static LocString TabLost = "Lost";
        public static LocString TabAll = "All";
        public static LocString TabUnavailable = "Not available";
        public static LocString Empty = "None";
        public static LocString PlatformBlockedFormat = "Platform achievements cannot be unlocked in this colony because {0}. Progress is still tracked and shown here.";
        public static LocString ReasonSandbox = "sandbox mode is enabled";
        public static LocString ReasonDebug = "debug tools were used";
        public static LocString ReasonInstantBuild = "instant build mode is on";
        public static LocString PinTooltip = "Pin to screen";
        public static LocString UnpinTooltip = "Unpin";
        public static LocString ShowRequirements = "Show requirements";
        public static LocString HideRequirements = "Hide requirements";
        public static LocString Imperative = "Imperative";
        public static LocString PercentFormat = "{0}%";
        public static LocString StateEarned = "Earned";
        public static LocString StateLost = "Lost";
        public static LocString StateEarnedHud = "Earned!";
        public static LocString StateFailed = "No longer possible in this colony";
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
        public static LocString ToastEarned = "Achievement earned";
        public static LocString ToastLost = "Achievement lost";
        /// <summary>{0}: how many more announcements wait.</summary>
        public static LocString ToastMoreFormat = "+{0}";
        public static LocString ToastClose = "Close";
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
    /// A small panel announces each achievement earned or lost (<see cref="AchievementToast"/>, its own option): earned
    /// from the game's single path for a new one, lost from the status's failed flag turning on (the game has no event).
    /// </summary>
    [FeatureInfo(FeatureCategory.Information, "sprite:ic_checklist", Tags = FeatureTags.SavedWithColony, Summary = "Adds a button under the colony name that shows this colony's achievements and how far along each one is.", IdeaBy = "SamLogan", IdeaMod = "Achievements Tracker")]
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
        private readonly AchievementToast toast;
        private readonly List<AchievementInfo> hudItems = new List<AchievementInfo>();
        private readonly List<string> pinScratch = new List<string>();
        /// <summary>When (on <see cref="lingerClock"/>) each pinned achievement was first seen earned.</summary>
        private readonly Dictionary<string, float> earnedAt = new Dictionary<string, float>();
        private AchievementTrackerWindow window;

        /// <summary>This is the window's button in the game's top left row, and the window is open.</summary>
        internal static bool IsOpenButton(GameObject go) => instance != null && instance.window != null && instance.window.IsOpen && ReferenceEquals(instance.button, go);
        private GameObject button;
        private bool ticking;
        private bool dirty = true;
        private float timer;
        private float lingerClock;

        public AchievementTracker()
        {
            instance = this;
            toast = new AchievementToast(ToastHeld, OpenOn, hud.SetCover);
        }

        public override string Id => "AchievementTracker";

        public override string[] ConflictingMods => new[] { "3656635556", "3656635556.Steam" };

        public override bool IsWanted(Options options) => options.AchievementTracker;

        protected override void InstallPatches()
        {
            PrefabComponents.KeepOnSaveGame<AchievementTrackerData>();
            Postfix(AccessTools.Method(typeof(SaveGame), nameof(SaveGame.OnPrefabInit)),
                nameof(SaveGame_OnPrefabInit_Postfix), "SaveGame.OnPrefabInit");
            Postfix(AccessTools.Method(typeof(TopLeftControlScreen), nameof(TopLeftControlScreen.OnActivate)),
                nameof(TopLeftControlScreen_OnActivate_Postfix), "TopLeftControlScreen.OnActivate");
            Postfix(AccessTools.Method(typeof(ColonyAchievementTracker), "TriggerNewAchievementCompleted"),
                nameof(Tracker_TriggerNewAchievementCompleted_Postfix), "ColonyAchievementTracker.TriggerNewAchievementCompleted");
            MethodBase update = AccessTools.Method(typeof(ColonyAchievementStatus), nameof(ColonyAchievementStatus.UpdateAchievement));
            Prefix(update, nameof(Status_UpdateAchievement_Prefix), "ColonyAchievementStatus.UpdateAchievement");
            Postfix(update, nameof(Status_UpdateAchievement_Postfix), "ColonyAchievementStatus.UpdateAchievement");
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
                toast.Clear();
                CloseWindow();
                hud.Hide();
                if (button != null)
                {
                    button.SetActive(false);
                }
            }
            UpdateTicking();
        }

        public override void OnOptionsChanged()
        {
            if (!Options.Instance.AchievementTrackerToast)
            {
                toast.Clear();
                return;
            }
            foreach (bool lost in new[] { false, true })
            {
                if (!Announced(lost))
                {
                    toast.DropQueued(lost);
                }
            }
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
                self.toast.Clear();
                AchievementTrackerWindow.ForgetColony();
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

        // ---- Toast ---------------------------------------------------------------------------------------

        private bool Announces => Active && Options.Instance.AchievementTrackerToast && AchievementTrackerData.Instance != null
            && Game.Instance != null && Game.Instance.GameStarted();

        /// <summary>Announcements wait while the colony view is covered: a full-screen screen, the pause menu, the window.</summary>
        private bool ToastHeld()
        {
            if (window != null && window.IsOpen)
            {
                return true;
            }
            if (ManagementMenu.Instance != null && ManagementMenu.Instance.IsFullscreenUIActive())
            {
                return true;
            }
            return PauseScreen.Instance != null && PauseScreen.Instance.gameObject.activeInHierarchy;
        }

        /// <summary>A click on the toast: the window opens on that achievement.</summary>
        private void OpenOn(string id, bool lost)
        {
            if (!Active)
            {
                return;
            }
            CloseWindow();
            AchievementTrackerWindow.FocusNext(id, lost);
            ToggleWindow();
        }

        private static bool Announced(bool lost)
        {
            return Options.Instance.AchievementTrackerToastKinds != (lost ? AchievementNews.EarnedOnly : AchievementNews.LostOnly);
        }

        private static void Announce(string id, bool lost)
        {
            AchievementTracker self = instance;
            if (self == null || !self.Announces || !Announced(lost))
            {
                return;
            }
            Database.ColonyAchievement achievement = Db.Get().ColonyAchievements.TryGet(id);
            // Victory achievements: the game hides the interface and plays its own victory screen.
            if (achievement == null || achievement.isVictoryCondition)
            {
                return;
            }
            self.toast.Add(id, lost);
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
            GameObject go = new PButton(ButtonName)
            {
                Sprite = AchievementTrackerWindow.TrophyGlyph,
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

        private static void Tracker_TriggerNewAchievementCompleted_Postfix(string achievement)
        {
            try
            {
                Announce(achievement, false);
            }
            catch (Exception e)
            {
                Log.WarnOnce("AchievementTracker.Earned", e);
            }
        }

        private static void Status_UpdateAchievement_Prefix(ColonyAchievementStatus __instance, out bool __state)
        {
            __state = __instance.failed;
        }

        private static void Status_UpdateAchievement_Postfix(ColonyAchievementStatus __instance, bool __state)
        {
            try
            {
                if (!__state && __instance.failed && instance != null && instance.Active && __instance.m_achievement != null)
                {
                    Announce(__instance.m_achievement.Id, true);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("AchievementTracker.Lost", e);
            }
        }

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
