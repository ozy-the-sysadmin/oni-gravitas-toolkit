using System;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Keeps an autosave from wrecking a drag in progress (a dig area, a run of pipe or wire...).
    ///
    /// What the game does: at the start of an autosave, Game.DelayedSave waits while
    /// PlayerController.IsDragging() is true, then cancels dragging and blocks it until the save is
    /// done. But IsDragging only becomes true once the mouse has moved 6 pixels or been held 0.3 s, and
    /// it knows nothing about the tool's own state. A press that has not passed that threshold yet is
    /// therefore cancelled mid-gesture: an area drag is silently lost, and a pipe or wire run keeps its
    /// half-drawn path, which is then built truncated when the button is released.
    ///
    /// What the feature does:
    ///  1. Postpones the autosave until the mouse button is released, so the gesture finishes through
    ///     the normal path. Game.StartDelayedSave (only called for autosaves) is held back while a
    ///     button is down, and IsDragging also reports a held button for presses that start while the
    ///     save is already getting ready. The wait is capped, so a stuck button cannot block saving.
    ///  2. Makes a cancelled pipe/wire drag drop its half-drawn path. DragTool.CancelDragging, which is
    ///     also called on camera jumps and loss of focus, leaves that path behind in the base game.
    /// </summary>
    [FeatureInfo(FeatureCategory.Interface, "sprite:iconSave|sprite:icon_mouse_left", IdeaBy = "Zonkeeh", IdeaMod = "Autosave Drag Fix")]
    internal sealed class AutosaveDragFix : Feature
    {
        /// <summary>Longest the autosave is held back for one gesture, in real seconds.</summary>
        private const float MaxWaitSeconds = 45f;

        private static AutosaveDragFix instance;

        // A postponed autosave: the arguments of the StartDelayedSave call that was held back.
        private Game pendingGame;
        private string pendingFilename;
        private bool pendingIsAutoSave;
        private bool pendingUpdateSavePointer;
        private float pendingSince;
        private bool replaying;

        /// <summary>Real time at which IsDragging started being extended for the current gesture, or -1.</summary>
        private float extendingSince = -1f;

        public AutosaveDragFix()
        {
            instance = this;
        }

        public override string Id => "AutosaveDragFix";

        public override string[] ConflictingMods => new[] { "Zonkeeh.AutosaveDragFix", "1861473661.Steam" };

        public override bool IsWanted(Options options) => options.AutosaveDragFix;

        protected override void InstallPatches()
        {
            Prefix(AccessTools.Method(typeof(Game), nameof(Game.StartDelayedSave)),
                nameof(StartDelayedSave_Prefix), "Game.StartDelayedSave");
            Postfix(AccessTools.Method(typeof(PlayerController), nameof(PlayerController.IsDragging)),
                nameof(IsDragging_Postfix), "PlayerController.IsDragging");
            Postfix(AccessTools.Method(typeof(DragTool), nameof(DragTool.CancelDragging)),
                nameof(CancelDragging_Postfix), "DragTool.CancelDragging");
            Ticker.Update += OnFrame;
        }

        /// <summary>A mouse button is down, or the active tool is in the middle of a drag.</summary>
        private static bool GestureInProgress(PlayerController controller)
        {
            return controller != null
                && (controller.CanDrag() || (controller.ActiveTool is DragTool tool && tool.Dragging));
        }

        private static bool StartDelayedSave_Prefix(string filename, bool isAutoSave, bool updateSavePointer)
        {
            try
            {
                if (!instance.Active || instance.replaying || instance.pendingGame != null
                    || !GestureInProgress(PlayerController.Instance))
                {
                    return true;
                }
                instance.pendingGame = Game.Instance;
                instance.pendingFilename = filename;
                instance.pendingIsAutoSave = isAutoSave;
                instance.pendingUpdateSavePointer = updateSavePointer;
                instance.pendingSince = Time.unscaledTime;
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("AutosaveDragFix.StartDelayedSave", e);
                return true;
            }
        }

        // Starts the postponed autosave once the gesture is over.
        private void OnFrame()
        {
            if (pendingGame == null)
            {
                return;
            }
            if (pendingGame != Game.Instance)
            {
                // The colony was closed or another one loaded; the save no longer applies.
                pendingGame = null;
                return;
            }
            if (GestureInProgress(PlayerController.Instance) && Time.unscaledTime - pendingSince < MaxWaitSeconds)
            {
                return;
            }
            Game game = pendingGame;
            pendingGame = null;
            replaying = true;
            try
            {
                game.StartDelayedSave(pendingFilename, pendingIsAutoSave, pendingUpdateSavePointer);
            }
            finally
            {
                replaying = false;
            }
        }

        // Its only caller is the wait loop at the top of Game.DelayedSave.
        private static void IsDragging_Postfix(PlayerController __instance, ref bool __result)
        {
            try
            {
                if (__result || !instance.Active || !GestureInProgress(__instance))
                {
                    instance.extendingSince = -1f;
                    return;
                }
                float now = Time.unscaledTime;
                if (instance.extendingSince < 0f)
                {
                    instance.extendingSince = now;
                }
                if (now - instance.extendingSince < MaxWaitSeconds)
                {
                    __result = true;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("AutosaveDragFix.IsDragging", e);
            }
        }

        private static void CancelDragging_Postfix(DragTool __instance)
        {
            try
            {
                if (instance.Active && __instance is BaseUtilityBuildTool utility && utility.path != null && utility.path.Count > 0)
                {
                    // What a normal release does after building: remove the preview and forget the path.
                    utility.StopVisUpdater();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("AutosaveDragFix.CancelDragging", e);
            }
        }
    }
}
