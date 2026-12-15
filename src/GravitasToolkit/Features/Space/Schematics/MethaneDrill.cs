using System;
using System.Collections.Generic;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// The Gravitas Drillcone drills on Liquid Methane instead of diamond, fed through a liquid input in its bottom-left
    /// cell. Added at spawn by <see cref="GravitasRocketPart"/>, so it works on the module whether it is ours or loaded as
    /// the game's Drillcone (the type a save holds it as): the port is ours, not the def's. It pulls from the pipe in that
    /// cell, wherever the module stands now (the stack can move it); the pipe stays behind when the rocket leaves, as any.
    /// Without the mod the module is a plain Drillcone; the methane left in its storage is inert.
    /// </summary>
    internal sealed class MethaneDrill : KMonoBehaviour
    {
        public static readonly CellOffset Port = new CellOffset(-2, 0);
        public const float Tank = 400f;
        /// <summary>Methane per kg drilled (the game's Drillcone uses 0.05 kg of diamond).</summary>
        public const float UsePerKg = 0.02f;
        private const float GameDiamondPerKg = 0.05f;
        private const float FillRate = 10f;

        public static readonly Tag Methane = SimHashes.LiquidMethane.CreateTag();

#pragma warning disable CS0649 // Filled in by the game when the component spawns.
        [MyCmpGet] private Storage storage;
#pragma warning restore CS0649

        protected override void OnSpawn()
        {
            base.OnSpawn();
            if (storage == null)
            {
                return;
            }
            storage.capacityKg = Tank;
            GetComponent<ManualDeliveryKG>()?.Pause(true, "Gravitas Drillcone");
            ReplaceLaunchCondition();
            // The game gives a port visualizer only to defs with ports.
            BuildingCellVisualizer visualizer = gameObject.AddOrGet<BuildingCellVisualizer>();
            visualizer.AddPort(EntityCellVisualizer.Ports.LiquidIn, Port,
                visualizer.Resources.liquidIOColours.input.connected, visualizer.Resources.liquidIOColours.input.disconnected);
            Game.Instance.liquidConduitFlow.AddConduitUpdater(Pull);
            Trigger((int)GameHashes.OnStorageChange);
        }

        protected override void OnCleanUp()
        {
            if (Game.Instance != null)
            {
                Game.Instance.liquidConduitFlow.RemoveConduitUpdater(Pull);
            }
            base.OnCleanUp();
        }

        /// <summary>The game's launch check asks for 1000 kg of diamond: ours asks for a full methane tank.</summary>
        private void ReplaceLaunchCondition()
        {
            RocketModule module = GetComponent<RocketModule>();
            if (module == null || !module.moduleConditions.TryGetValue(ProcessCondition.ProcessConditionType.RocketStorage, out List<ProcessCondition> list))
            {
                return;
            }
            list.RemoveAll(c => c is ConditionHasResource);
            list.Add(new ConditionHasResource(storage, SimHashes.LiquidMethane, Tank));
        }

        private void Pull(float dt)
        {
            try
            {
                int cell = Grid.OffsetCell(Grid.PosToCell(this), Port);
                ConduitFlow flow = Game.Instance.liquidConduitFlow;
                if (!Grid.IsValidCell(cell) || !flow.HasConduit(cell))
                {
                    return;
                }
                ConduitFlow.ConduitContents contents = flow.GetContents(cell);
                float room = Tank - storage.GetMassAvailable(Methane);
                if (contents.mass <= 0f || contents.element != SimHashes.LiquidMethane || room <= 0f)
                {
                    return;
                }
                ConduitFlow.ConduitContents taken = flow.RemoveElement(cell, Mathf.Min(contents.mass, room, FillRate * dt));
                if (taken.mass > 0f)
                {
                    storage.AddLiquid(taken.element, taken.mass, taken.temperature, taken.diseaseIdx, taken.diseaseCount);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("MethaneDrill.Pull", e);
            }
        }

        // The drilling's diamond calls, answered with methane for a Gravitas Drillcone (patched in SpaceSchematics).

        public static bool Is(ResourceHarvestModule.StatesInstance drill) =>
            RocketParts.FastDrills.Count > 0 && drill != null && RocketParts.FastDrills.Contains(drill.gameObject);

        /// <summary>The game passes diamond kg (0.05 per kg drilled): burn the same drilling's methane.</summary>
        public static void Consume(ResourceHarvestModule.StatesInstance drill, float diamondKg)
        {
            drill.GetComponent<Storage>().ConsumeIgnoringDisease(Methane, diamondKg / GameDiamondPerKg * UsePerKg);
        }

        public static float Available(ResourceHarvestModule.StatesInstance drill) =>
            drill.GetComponent<Storage>().GetAmountAvailable(Methane);
    }
}
