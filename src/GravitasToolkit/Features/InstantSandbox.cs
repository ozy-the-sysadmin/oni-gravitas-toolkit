using System;
using HarmonyLib;
using Klei.Actions;
using Klei.Input;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// In sandbox mode with the sandbox "Instant Build" setting on, the ordinary tools act at once
    /// instead of queueing errands: dig, deconstruct, mop (the liquid is bottled on the spot), empty
    /// pipe and harvest. In the base game that setting only affects building.
    ///
    /// The game has a debug-only "instant build mode" (DebugHandler.InstantBuildMode) that several
    /// tools already check, but it is a global switch that also unlocks research, skips rocket checks
    /// and more, so it is never turned on wholesale here. Each tool gets the narrowest hook:
    ///  - Dig: the game has two dig behaviours behind DigTool, "mark for digging" and "immediate"; the
    ///    feature calls the immediate one.
    ///  - Deconstruct: Deconstructable.QueueDeconstruction(userTriggered) finishes at once, which also
    ///    covers the Deconstruct button of a selected building and still respects buildings that
    ///    cannot be deconstructed.
    ///  - Mop: the liquid is consumed through the same call the Mop errand uses, with a callback that
    ///    drops it as a bottle.
    ///  - Empty pipe: its only instant path is behind the debug flag, so the flag is raised for the
    ///    duration of that one call and lowered again in a finalizer.
    ///  - Harvest: plants that are ready are harvested when marked.
    /// </summary>
    [FeatureInfo(FeatureCategory.Sandbox, "sprite:action_speed_up|sprite:icon_action_dig", IdeaBy = "evan", IdeaMod = "Instant Sandbox")]
    internal sealed class InstantSandbox : Feature
    {
        private static InstantSandbox instance;

        /// <summary>True while this feature has raised the game's debug instant-build flag for one call.</summary>
        private static bool raisedDebugFlag;

        private static readonly Action<Sim.MassConsumedCallback, object> OnLiquidMopped = BottleMoppedLiquid;

        public InstantSandbox()
        {
            instance = this;
        }

        public override string Id => "InstantSandbox";

        public override string[] ConflictingMods => new[] { "2263043737.Steam", "3464929672.Steam" };

        public override bool IsWanted(Options options) => options.InstantSandbox;

        protected override void InstallPatches()
        {
            Prefix(AccessTools.Method(typeof(DigTool), nameof(DigTool.OnDragTool)),
                nameof(DigTool_OnDragTool_Prefix), "DigTool.OnDragTool");
            Prefix(AccessTools.Method(typeof(Deconstructable), nameof(Deconstructable.QueueDeconstruction), new[] { typeof(bool) }),
                nameof(QueueDeconstruction_Prefix), "Deconstructable.QueueDeconstruction(bool)");
            Prefix(AccessTools.Method(typeof(MopTool), nameof(MopTool.OnDragTool)),
                nameof(MopTool_OnDragTool_Prefix), "MopTool.OnDragTool");
            var emptyPipe = AccessTools.Method(typeof(EmptyPipeTool), nameof(EmptyPipeTool.OnDragTool));
            Prefix(emptyPipe, nameof(EmptyPipeTool_OnDragTool_Prefix), "EmptyPipeTool.OnDragTool");
            Finalizer(emptyPipe, nameof(EmptyPipeTool_OnDragTool_Finalizer), "EmptyPipeTool.OnDragTool");
            Postfix(AccessTools.Method(typeof(HarvestTool), nameof(HarvestTool.OnDragTool)),
                nameof(HarvestTool_OnDragTool_Postfix), "HarvestTool.OnDragTool");
        }

        /// <summary>Sandbox mode is on and its Instant Build setting is ticked.</summary>
        private bool Instant()
        {
            return Active
                && Game.Instance != null && Game.Instance.SandboxModeActive
                && SandboxToolParameterMenu.instance != null && SandboxToolParameterMenu.instance.settings.InstantBuild;
        }

        private static bool DigTool_OnDragTool_Prefix(DigTool __instance, int cell, int distFromOrigin)
        {
            try
            {
                if (!instance.Instant() || !Grid.IsValidCell(cell))
                {
                    return true;
                }
                DigAction immediate = DigToolActionFactory.GetOrCreateAction(DigToolActionFactory.Actions.Immediate);
                if (__instance.IsActiveLayer(ToolParameterMenu.FILTERLAYERS.UPROOTPLANTS))
                {
                    immediate.Uproot(cell);
                }
                // The immediate action does not check for Neutronium and the like; the normal one does.
                if (!Diggable.Undiggable(Grid.Element[cell]))
                {
                    immediate.Dig(cell, distFromOrigin);
                }
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("InstantSandbox.Dig", e);
                return true;
            }
        }

        private static bool QueueDeconstruction_Prefix(Deconstructable __instance, bool userTriggered)
        {
            try
            {
                if (!userTriggered || !instance.Instant())
                {
                    return true;
                }
                // What the game's own debug mode does at this point: complete the work with no worker.
                __instance.OnCompleteWork(null);
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("InstantSandbox.Deconstruct", e);
                return true;
            }
        }

        private static bool MopTool_OnDragTool_Prefix(int cell)
        {
            try
            {
                if (!instance.Instant() || !Grid.IsValidCell(cell))
                {
                    return true;
                }
                // Only what the Mop tool itself would mark: a puddle on a floor, at most MopTool.maxMopAmt (150 kg).
                // Without this, a drag across a lake bottled whole cells of it.
                int below = Grid.CellBelow(cell);
                if (Grid.Element[cell].IsLiquid && !Grid.Solid[cell] && Grid.IsValidCell(below) && Grid.Solid[below]
                    && Grid.Mass[cell] <= MopTool.maxMopAmt)
                {
                    // Same request Moppable.MopCell sends; the cell rides along so the bottle can be dropped there.
                    int callback = Game.Instance.massConsumedCallbackManager.Add(OnLiquidMopped, cell, "GravitasToolkit.InstantMop").index;
                    SimMessages.ConsumeMass(cell, Grid.Element[cell].id, 1000000f, 1, callback);
                }
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("InstantSandbox.Mop", e);
                return true;
            }
        }

        private static void BottleMoppedLiquid(Sim.MassConsumedCallback consumed, object data)
        {
            try
            {
                if (consumed.mass > 0f && data is int cell && Grid.IsValidCell(cell) && LiquidSourceManager.Instance != null)
                {
                    LiquidSourceManager.Instance.CreateChunk(ElementLoader.elements[consumed.elemIdx], consumed.mass,
                        consumed.temperature, consumed.diseaseIdx, consumed.diseaseCount, Grid.CellToPosCCC(cell, Grid.SceneLayer.Ore));
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("InstantSandbox.Bottle", e);
            }
        }

        private static void EmptyPipeTool_OnDragTool_Prefix()
        {
            if (!DebugHandler.InstantBuildMode && instance.Instant())
            {
                DebugHandler.InstantBuildMode = true;
                raisedDebugFlag = true;
            }
        }

        private static void EmptyPipeTool_OnDragTool_Finalizer()
        {
            if (raisedDebugFlag)
            {
                raisedDebugFlag = false;
                DebugHandler.InstantBuildMode = false;
            }
        }

        // The original has just marked the plants in this cell for harvest; harvest the ones that are ready.
        private static void HarvestTool_OnDragTool_Postfix(HarvestTool __instance, int cell)
        {
            try
            {
                if (!instance.Instant() || !Grid.IsValidCell(cell) || !__instance.IsOptionOn("HARVEST_WHEN_READY"))
                {
                    return;
                }
                // Harvesting can remove a plant from the list, so walk it backwards.
                var plants = Components.HarvestDesignatables.Items;
                for (int i = plants.Count - 1; i >= 0; i--)
                {
                    HarvestDesignatable plant = plants[i];
                    if (plant == null)
                    {
                        continue;
                    }
                    OccupyArea area = plant.area;
                    if (Grid.PosToCell(plant) != cell && (area == null || !area.CheckIsOccupying(cell)))
                    {
                        continue;
                    }
                    Harvestable harvestable = plant.GetComponent<Harvestable>();
                    if (harvestable != null && harvestable.CanBeHarvested)
                    {
                        harvestable.Harvest();
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("InstantSandbox.Harvest", e);
            }
        }
    }
}
