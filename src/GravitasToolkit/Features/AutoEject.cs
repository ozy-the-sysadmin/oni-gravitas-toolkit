using System;
using HarmonyLib;
using GravitasToolkit.Core;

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
    /// load, so the action is added in a postfix on InitializeStates and checks the toggle when it runs.
    /// </summary>
    [FeatureInfo(FeatureCategory.Buildings, "building:WarpPortal|building:GeneShuffler", IdeaBy = "Peter Han", IdeaMod = "Auto-Eject")]
    internal sealed class AutoEject : Feature
    {
        private static AutoEject instance;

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
        }

        private static void GeneShuffler_InitializeStates_Postfix(GeneShuffler.GeneShufflerSM __instance)
        {
            __instance.working.complete.Enter(smi =>
            {
                // An exception in a state action stops every state machine in the game.
                try
                {
                    if (instance.Active)
                    {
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
                    if (instance.Active)
                    {
                        smi.master.StartWarpSequence();
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("AutoEject.WarpPortal", e);
                }
            });
        }
    }
}
