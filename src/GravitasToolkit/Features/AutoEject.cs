using System;
using System.Collections.Generic;
using HarmonyLib;
using Klei.AI;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Finishes two errands that otherwise wait for the player to press a button in the side screen:
    ///  - Neural Vacillator (GeneShuffler): after the Duplicant has been treated, the building sits in
    ///    its "complete" state until the player presses the button, which calls SetWorkTime(0).
    ///  - Teleporter (WarpPortal, Spaced Out): once the Duplicant is on the pad, the building waits
    ///    until the player presses the button, which calls StartWarpSequence().
    /// Both waits are states of the building's state machine. The feature adds an Enter action to
    /// each state that makes the same call the button makes. State machines are rebuilt on every game
    /// load, so the action is added in a postfix on InitializeStates and checks the toggles when it runs: each
    /// building has its own, under the feature's.
    ///
    /// The game follows the button press with the view: the Vacillator's OnCompleteWork moves the camera to
    /// it (CameraController.CameraGoTo) and ApplyRandomTrait opens a dialog naming the new trait; the
    /// Teleporter's DelayedWarp switches to the destination world (GameUtil.FocusCameraOnWorld). For a finish
    /// this feature started, none of that happens: the camera stays, and the trait is told by a notification
    /// on the Duplicant instead of the dialog. A finish the player starts with the button stays the game's.
    /// </summary>
    [FeatureInfo(FeatureCategory.Buildings, "building:WarpPortal|building:GeneShuffler", IdeaBy = "Peter Han", IdeaMod = "Auto-Eject")]
    internal sealed class AutoEject : Feature
    {
        private static AutoEject instance;

        /// <summary>Vacillators this feature finished, until their OnCompleteWork runs.</summary>
        private static readonly HashSet<GeneShuffler> autoFinished = new HashSet<GeneShuffler>();

        /// <summary>Teleporters this feature started, until their warp moves the camera or they are idle again.</summary>
        private static readonly HashSet<WarpPortal> autoSent = new HashSet<WarpPortal>();

        /// <summary>Set while an automatically finished Vacillator completes its work.</summary>
        private static bool silentShuffle;

        public AutoEject()
        {
            instance = this;
        }

        public override string Id => "AutoEject";

        public override string[] ConflictingMods => new[] { "PeterHan.AutoEject" };

        public override bool IsWanted(Options options) => options.AutoEject;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(GeneShuffler.GeneShufflerSM), nameof(GeneShuffler.GeneShufflerSM.InitializeStates)),
                nameof(GeneShuffler_InitializeStates_Postfix), "GeneShuffler.GeneShufflerSM.InitializeStates");
            Postfix(AccessTools.Method(typeof(WarpPortal.WarpPortalSM), nameof(WarpPortal.WarpPortalSM.InitializeStates)),
                nameof(WarpPortal_InitializeStates_Postfix), "WarpPortal.WarpPortalSM.InitializeStates");
            var complete = AccessTools.Method(typeof(GeneShuffler), nameof(GeneShuffler.OnCompleteWork));
            Prefix(complete, nameof(OnCompleteWork_Prefix), "GeneShuffler.OnCompleteWork");
            Finalizer(complete, nameof(OnCompleteWork_Finalizer), "GeneShuffler.OnCompleteWork");
            Prefix(AccessTools.Method(typeof(GeneShuffler), nameof(GeneShuffler.ApplyRandomTrait)),
                nameof(ApplyRandomTrait_Prefix), "GeneShuffler.ApplyRandomTrait");
            Prefix(AccessTools.Method(typeof(CameraController), nameof(CameraController.CameraGoTo)),
                nameof(CameraGoTo_Prefix), "CameraController.CameraGoTo");
            Prefix(AccessTools.Method(typeof(GameUtil), nameof(GameUtil.FocusCameraOnWorld)),
                nameof(FocusCameraOnWorld_Prefix), "GameUtil.FocusCameraOnWorld");
            ForgetOnSceneLoad(() =>
            {
                autoFinished.Clear();
                autoSent.Clear();
                silentShuffle = false;
            });
        }

        private static void GeneShuffler_InitializeStates_Postfix(GeneShuffler.GeneShufflerSM __instance)
        {
            __instance.working.complete.Enter(smi =>
            {
                // An exception in a state action stops every state machine in the game.
                try
                {
                    if (instance.Active && Options.Instance.AutoEjectVacillator)
                    {
                        autoFinished.Add(smi.master);
                        smi.master.SetWorkTime(0f);
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("AutoEject.GeneShuffler", e);
                }
            });
        }

        private static void WarpPortal_InitializeStates_Postfix(WarpPortal.WarpPortalSM __instance)
        {
            __instance.occupied.waiting.Enter(smi =>
            {
                try
                {
                    if (instance.Active && Options.Instance.AutoEjectTeleporter)
                    {
                        autoSent.Add(smi.master);
                        smi.master.StartWarpSequence();
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("AutoEject.WarpPortal", e);
                }
            });
            // Back to idle (recharged, or the Duplicant was lost on the pad): a warp this feature started is over.
            __instance.idle.Enter(smi =>
            {
                try
                {
                    if (autoSent.Count > 0)
                    {
                        autoSent.Remove(smi.master);
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("AutoEject.WarpPortalIdle", e);
                }
            });
        }

        private static void OnCompleteWork_Prefix(GeneShuffler __instance)
        {
            try
            {
                silentShuffle = autoFinished.Remove(__instance) && instance.Active;
            }
            catch (Exception e)
            {
                Log.WarnOnce("AutoEject.CompleteWork", e);
            }
        }

        private static void OnCompleteWork_Finalizer()
        {
            silentShuffle = false;
        }

        /// <summary>The Vacillator's camera move, skipped for a finish this feature started.</summary>
        private static bool CameraGoTo_Prefix()
        {
            return !silentShuffle;
        }

        /// <summary>
        /// For a finish this feature started: the game's trait roll (same list, same draw, same consumption) with a
        /// notification on the Duplicant in place of the dialog.
        /// </summary>
        private static bool ApplyRandomTrait_Prefix(GeneShuffler __instance, WorkerBase worker)
        {
            if (!silentShuffle)
            {
                return true;
            }
            bool rolled = false;
            try
            {
                Traits traits = worker.GetComponent<Traits>();
                var candidates = new List<string>();
                foreach (TUNING.DUPLICANTSTATS.TraitVal traitVal in TUNING.DUPLICANTSTATS.GENESHUFFLERTRAITS)
                {
                    if (!traits.HasTrait(traitVal.id))
                    {
                        candidates.Add(traitVal.id);
                    }
                }
                string text;
                if (candidates.Count > 0)
                {
                    Trait trait = Db.Get().traits.TryGet(candidates[UnityEngine.Random.Range(0, candidates.Count)]);
                    traits.Add(trait);
                    rolled = true;
                    text = string.Format(STRINGS.UI.GENESHUFFLERMESSAGE.BODY_SUCCESS, worker.GetProperName(), trait.GetName(), trait.GetTooltip());
                    __instance.SetConsumed(true);
                }
                else
                {
                    text = string.Format(STRINGS.UI.GENESHUFFLERMESSAGE.BODY_FAILURE, worker.GetProperName());
                }
                Notifier notifier = worker.GetComponent<Notifier>();
                if (notifier != null)
                {
                    notifier.Add(new Notification(STRINGS.UI.GENESHUFFLERMESSAGE.HEADER, NotificationType.Good,
                        (list, data) => text, expires: false, click_focus: worker.transform, clear_on_click: true,
                        show_dismiss_button: true));
                }
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("AutoEject.ApplyRandomTrait", e);
                // Before the trait was added, the game's own roll runs instead; after, never a second one.
                return !rolled;
            }
        }

        /// <summary>The Teleporter's switch to the destination world, skipped for a warp this feature started.</summary>
        private static bool FocusCameraOnWorld_Prefix()
        {
            if (autoSent.Count == 0)
            {
                return true;
            }
            try
            {
                if (!instance.Active)
                {
                    return true;
                }
                // Only a Teleporter whose warp is under way (WarpPortal.DelayedWarp) calls this while its routine is set.
                WarpPortal warping = null;
                foreach (WarpPortal portal in autoSent)
                {
                    if (portal != null && portal.delayWarpRoutine != null)
                    {
                        warping = portal;
                        break;
                    }
                }
                if (warping != null)
                {
                    autoSent.Remove(warping);
                    return false;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("AutoEject.FocusCamera", e);
            }
            return true;
        }
    }
}
