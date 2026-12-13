using System;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Shift + left click on a Switch, Signal Switch or Power Shutoff (anything with the game's
    /// IPlayerControlledToggle, the interface behind the instant toggle side screen) flips it without
    /// selecting it. It behaves like the side screen's button: at once while the game runs, and as a
    /// pending toggle (applied on unpause) while paused.
    /// On a Steam Deck, which has no Shift, a long press does the same: A held on the switch, or a finger held on it
    /// (<c>SteamDeck.DeckLongPress</c> calls <see cref="ToggleUnderCursor"/>).
    /// </summary>
    [FeatureInfo(FeatureCategory.Automation, "building:LogicSwitch", IdeaBy = "StuffyDoll", IdeaMod = "Instant Switch Toggle")]
    internal sealed class InstantSwitchToggle : Feature
    {
        private const string ClickSound = "HUD_Click";

        private static InstantSwitchToggle instance;

        // Cached so the click path does not allocate a closure.
        private static readonly Func<KSelectable, bool> IsToggleTarget = CanShiftToggle;

        // The side screen's own pending marker uses this id; the strings come from the same entry.
        private static StatusItem pendingStatusItem;

        public InstantSwitchToggle()
        {
            instance = this;
        }

        public override string Id => "InstantSwitchToggle";

        public override string[] ConflictingMods => new[] { "InstantSwitchToggle" };

        public override bool IsWanted(Options options) => options.InstantSwitchToggle;

        protected override void InstallPatches()
        {
            Prefix(AccessTools.Method(typeof(SelectTool), nameof(SelectTool.OnLeftClickDown)),
                nameof(SelectTool_OnLeftClickDown_Prefix), "SelectTool.OnLeftClickDown");
        }

        private static bool SelectTool_OnLeftClickDown_Prefix(SelectTool __instance)
        {
            try
            {
                return !instance.Active || !KeyInput.ShiftHeld() || !Toggle(__instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("InstantSwitchToggle.SelectTool", e);
                return true;
            }
        }

        /// <summary>The feature is on: a Deck's long press may flip a switch.</summary>
        internal static bool On => instance != null && instance.Active;

        /// <summary>Flips the switch under the cursor (the finger, on a touch screen); false when there is none.</summary>
        internal static bool ToggleUnderCursor()
        {
            try
            {
                return On && SelectTool.Instance != null && Toggle(SelectTool.Instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("InstantSwitchToggle.LongPress", e);
                return false;
            }
        }

        private static bool Toggle(SelectTool tool)
        {
            KSelectable hit = tool.GetObjectUnderCursor(false, IsToggleTarget);
            // The status-item icons under the cursor are added without the condition; re-check.
            if (hit == null || !CanShiftToggle(hit))
            {
                return false;
            }
            ShiftToggle(hit.GetComponent<IPlayerControlledToggle>());
            KMonoBehaviour.PlaySound(GlobalAssets.GetSound(ClickSound));
            if (hit.IsSelected && DetailsScreen.Instance != null)
            {
                // Resyncs the toggle side screen's own lever with the new state.
                DetailsScreen.Instance.Refresh(hit.gameObject);
            }
            return true;
        }

        private static bool CanShiftToggle(KSelectable selectable)
        {
            if (selectable == null || !selectable.IsSelectable || selectable.GetComponent<IPlayerControlledToggle>() == null)
            {
                return false;
            }
            // The game hides the toggle side screen of a Power Shutoff driven by automation; respect that.
            OperationalControlledSwitch shutoff = selectable.GetComponent<OperationalControlledSwitch>();
            return shutoff == null || !shutoff.IsLogicWired();
        }

        /// <summary>Mirrors PlayerControlledToggleSideScreen.ClickToggle.</summary>
        private static void ShiftToggle(IPlayerControlledToggle target)
        {
            KSelectable selectable = target.GetSelectable();
            if (SpeedControlScreen.Instance != null && SpeedControlScreen.Instance.IsPaused)
            {
                // Paused: queue it for the building's next Sim33ms, which clears the marker itself.
                target.ToggleRequested = !target.ToggleRequested;
                if (target.ToggleRequested)
                {
                    if (pendingStatusItem == null)
                    {
                        pendingStatusItem = new StatusItem("PlayerControlledToggleSideScreen", "BUILDING", "",
                            StatusItem.IconType.Info, NotificationType.Neutral, allow_multiples: false, OverlayModes.None.ID);
                    }
                    selectable.SetStatusItem(Db.Get().StatusItemCategories.Main, pendingStatusItem, selectable);
                }
                else
                {
                    selectable.SetStatusItem(Db.Get().StatusItemCategories.Main, null);
                }
                return;
            }
            target.ToggledByPlayer();
            if (target.ToggleRequested)
            {
                // A request left by the side screen while paused would otherwise flip it back on the next tick.
                target.ToggleRequested = false;
                selectable.SetStatusItem(Db.Get().StatusItemCategories.Main, null);
            }
        }
    }
}
