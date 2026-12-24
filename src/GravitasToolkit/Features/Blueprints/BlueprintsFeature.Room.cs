using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using GravitasToolkit.Features.Blueprints.Ui;
using HarmonyLib;
using UnityEngine;

namespace GravitasToolkit.Features.Blueprints
{
    /// <summary>
    /// The edit room's patches: one check each while no room is open. Keys that run a colony do nothing in the room, Escape
    /// leaves it instead of opening the pause menu, the details panel's Deconstruct and Change Material act at once, and
    /// nothing done there earns an achievement or discovers a material.
    /// </summary>
    internal sealed partial class BlueprintsFeature
    {
        partial void InstallRoomPatches()
        {
            Prefix(AccessTools.Method(typeof(KInputHandler), nameof(KInputHandler.HandleEvent)), nameof(KInputHandlerHandleEventPrefix), "KInputHandler.HandleEvent");
            Prefix(AccessTools.Method(typeof(RootMenu), nameof(RootMenu.TogglePauseScreen)), nameof(RootMenuTogglePauseScreenPrefix), "RootMenu.TogglePauseScreen");
            Prefix(AccessTools.Method(typeof(ColonyAchievementTracker), nameof(ColonyAchievementTracker.RenderEveryTick)), nameof(ColonyOnlyPrefix), "ColonyAchievementTracker.RenderEveryTick");
            Prefix(AccessTools.Method(typeof(ColonyAchievementTracker), nameof(ColonyAchievementTracker.CheckAchievements)), nameof(ColonyOnlyPrefix), "ColonyAchievementTracker.CheckAchievements");
            Prefix(AccessTools.Method(typeof(DiscoveredResources), nameof(DiscoveredResources.Discover), new[] { typeof(Tag), typeof(Tag) }), nameof(ColonyOnlyPrefix), "DiscoveredResources.Discover");
            Prefix(AccessTools.Method(typeof(AutoPlumberSideScreen), nameof(AutoPlumberSideScreen.IsValidForTarget)), nameof(NotInRoomPrefix), "AutoPlumberSideScreen.IsValidForTarget");
            Prefix(AccessTools.Method(typeof(BuildingChoresPanel), nameof(BuildingChoresPanel.IsValidForTarget)), nameof(NotInRoomPrefix), "BuildingChoresPanel.IsValidForTarget");
            Postfix(AccessTools.Method(typeof(MaterialSelectionPanel), nameof(MaterialSelectionPanel.RefreshSelectors)), nameof(MaterialSelectionPanelRefreshSelectorsPostfix), "MaterialSelectionPanel.RefreshSelectors");
            Prefix(AccessTools.Method(typeof(Reconstructable), nameof(Reconstructable.RequestReconstruct)), nameof(ReconstructableRequestReconstructPrefix), "Reconstructable.RequestReconstruct");
            Prefix(AccessTools.Method(typeof(Deconstructable), nameof(Deconstructable.QueueDeconstruction), new[] { typeof(bool) }), nameof(DeconstructableQueueDeconstructionPrefix), "Deconstructable.QueueDeconstruction");
        }

        private static bool KInputHandlerHandleEventPrefix(KInputEvent e)
        {
            if (!BpEditRoom.IsOpen)
            {
                return true;
            }
            try
            {
                return BpRoomKeys.Pass(e as KButtonEvent);
            }
            catch (Exception ex)
            {
                Log.WarnOnce("Blueprints.Room.Keys", ex);
                return true;
            }
        }

        private static bool RootMenuTogglePauseScreenPrefix()
        {
            if (!BpEditRoom.IsOpen)
            {
                return true;
            }
            BpHost.Guard("RoomEscape", BpRoomBar.Escape);
            return false;
        }

        private static bool ColonyOnlyPrefix() => !BpEditRoom.IsOpen;

        /// <summary>Nobody builds in the room, so there is no priority to pick.</summary>
        private static void MaterialSelectionPanelRefreshSelectorsPostfix(MaterialSelectionPanel __instance)
        {
            if (BpEditRoom.IsOpen && __instance.priorityScreen != null)
            {
                __instance.priorityScreen.gameObject.SetActive(false);
            }
        }

        /// <summary>Panels the room does without: errands, and the debug one instant build brings (it can print Duplicants).</summary>
        private static bool NotInRoomPrefix(ref bool __result)
        {
            if (!BpEditRoom.IsOpen)
            {
                return true;
            }
            __result = false;
            return false;
        }

        private static bool ReconstructableRequestReconstructPrefix(Reconstructable __instance, Tag newElement)
        {
            return !BpEditRoom.IsOpen || InRoom(room => room.ChangeMaterial(__instance.gameObject, newElement));
        }

        private static bool DeconstructableQueueDeconstructionPrefix(Deconstructable __instance)
        {
            return !BpEditRoom.IsOpen || InRoom(room => room.Remove(__instance.gameObject));
        }

        private static bool InRoom(Action<BpEditRoom> action)
        {
            try
            {
                if (BpEditRoom.Ready)
                {
                    action(BpEditRoom.Current);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.Room.Edit", e);
            }
            return false;
        }
    }

    /// <summary>The keys that work in the edit room: camera, overlays, building, and ours.</summary>
    internal static class BpRoomKeys
    {
        private static readonly HashSet<Action> single = new HashSet<Action>
        {
            Action.Escape, Action.MouseLeft, Action.ShiftMouseLeft, Action.MouseRight, Action.MouseMiddle, Action.ZoomIn, Action.ZoomOut,
            Action.AlternateView, Action.DragStraight, Action.PanUp, Action.PanDown, Action.PanLeft, Action.PanRight, Action.BuildingUtility1,
            Action.BuildingUtility2, Action.BuildingUtility3, Action.BuildingDeconstruct, Action.ToggleOpen, Action.ToggleScreenshotMode,
            Action.RotateBuilding, Action.DialogSubmit, Action.BuildMenuUp, Action.BuildMenuDown, Action.BuildMenuLeft, Action.BuildMenuRight,
            Action.AnalogCamera, Action.AnalogCursor, Action.Disconnect, Action.Find, Action.Plan16,
        };

        private static bool Works(Action action)
        {
            return single.Contains(action) || (action >= Action.BUILD_MENU_START_INTERCEPT && action <= Action.BuildMenuKeyZ)
                || (action >= Action.Overlay1 && action <= Action.Overlay15);
        }

        /// <summary>Takes the colony's actions off the event (one key can stand for several); false when none is left.</summary>
        public static bool Pass(KButtonEvent e)
        {
            if (e == null)
            {
                return true;
            }
            BpEditRoom room = BpEditRoom.Ready ? BpEditRoom.Current : null;
            if (e.Type == InputEventType.KeyUp)
            {
                room?.InputEnded();
            }
            if (e.mIsAction == null)
            {
                if (!Works(e.mAction))
                {
                    return false;
                }
            }
            else
            {
                bool[] actions = (bool[])e.mIsAction.Clone();
                bool any = false;
                for (int i = 0; i < actions.Length; i++)
                {
                    actions[i] = actions[i] && Works((Action)i);
                    any |= actions[i];
                }
                if (!any)
                {
                    return false;
                }
                e.mIsAction = actions;
            }
            if (e.IsAction(Action.BuildingDeconstruct))
            {
                // The game's Deconstruct key picks our Remove: same meaning, at once and by layer.
                if (e.Type == InputEventType.KeyDown && room != null && !room.Working && !BpHost.DialogOpen)
                {
                    BpRoomTool.Activate(BpRoomToolMode.Remove);
                }
                return false;
            }
            return true;
        }
    }
}
