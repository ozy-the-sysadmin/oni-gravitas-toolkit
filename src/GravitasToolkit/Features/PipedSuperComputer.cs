using System;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Gives the Super Computer a liquid pipe input for its water.
    ///
    /// The port is declared the way the game's own piped buildings do it: the building definition gets
    /// InputConduitType and UtilityInputOffset before its prefabs are made, so the game itself adds
    /// the ConduitConsumer, the pipe endpoint and the port icons on the placement preview, the
    /// construction site and the plumbing overlay. Super Computers already in a save get the port
    /// when the colony loads, because they are built from the same prefab.
    ///
    /// Hand delivery stays as a fallback: while no pipe ends at the port, Duplicants carry water as in
    /// the base game, so colonies keep working without changes. Once a built pipe ends at the port,
    /// the hand delivery stands down and the building takes its water from the pipe only. A pipe that
    /// merely passes through the port cell (as in a save from before the feature) is left alone.
    /// The game's "pipe required" check is turned off so the building still runs without a pipe.
    ///
    /// Nothing is saved: the port components are not written to the save, the water sits in the
    /// building's own storage, and the stand-down state is recomputed on load. A save made with the
    /// feature loads cleanly without the mod. The toggle takes effect after a restart.
    /// </summary>
    [FeatureInfo(FeatureCategory.Reworks, "building:AdvancedResearchCenter", Building = "AdvancedResearchCenter", Tags = FeatureTags.ChangesBalance, IdeaBy = "Matze149", IdeaMod = "Piped Super Computer")]
    internal sealed class PipedSuperComputer : Feature
    {
        /// <summary>Port position relative to the building's origin (bottom middle cell). The power input is at (0, 0).</summary>
        private static readonly CellOffset PortOffset = new CellOffset(-1, 0);

        /// <summary>Water the pipe keeps in the building. About a minute of research at full speed; the pipe keeps topping it up.</summary>
        private const float PipeBufferKg = 200f;

        /// <summary>One full liquid pipe packet per tick.</summary>
        private const float PipeIntakeKgPerSecond = 10f;

        private static PipedSuperComputer instance;

        public PipedSuperComputer()
        {
            instance = this;
        }

        public override string Id => "PipedSuperComputer";

        public override string[] ConflictingMods => new[] { "PipedSuperComputer" };

        public override bool IsWanted(Options options) => options.PipedSuperComputer;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(AdvancedResearchCenterConfig), nameof(AdvancedResearchCenterConfig.CreateBuildingDef)),
                nameof(CreateBuildingDef_Postfix), "AdvancedResearchCenterConfig.CreateBuildingDef");
            Postfix(AccessTools.Method(typeof(AdvancedResearchCenterConfig), nameof(AdvancedResearchCenterConfig.DoPostConfigureComplete)),
                nameof(DoPostConfigureComplete_Postfix), "AdvancedResearchCenterConfig.DoPostConfigureComplete");
        }

        // Runs before the prefabs are made, so the game adds the port components itself.
        private static void CreateBuildingDef_Postfix(BuildingDef __result)
        {
            try
            {
                if (instance.Active && __result != null)
                {
                    __result.InputConduitType = ConduitType.Liquid;
                    __result.UtilityInputOffset = PortOffset;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PipedSuperComputer.CreateBuildingDef", e);
            }
        }

        private static void DoPostConfigureComplete_Postfix(GameObject go)
        {
            try
            {
                Building building = go != null ? go.GetComponent<Building>() : null;
                if (building == null || building.Def == null || building.Def.InputConduitType != ConduitType.Liquid)
                {
                    return;
                }
                ConduitConsumer consumer = go.GetComponent<ConduitConsumer>();
                if (consumer == null)
                {
                    return;
                }
                consumer.conduitType = ConduitType.Liquid;
                consumer.consumptionRate = PipeIntakeKgPerSecond;
                consumer.capacityTag = AdvancedResearchCenterConfig.INPUT_MATERIAL;
                consumer.capacityKG = PipeBufferKg;
                // Off until PipeOrHand sees a built pipe ending at the port carrying Water; it never lets the
                // consumer meet another liquid, so the wrong-element handling below is only a fallback.
                consumer.isOn = false;
                consumer.wrongElementResult = ConduitConsumer.WrongElementResult.Dump;
                // The building must keep running on hand-delivered water when no pipe is attached.
                RequireInputs requireInputs = go.GetComponent<RequireInputs>();
                if (requireInputs != null)
                {
                    requireInputs.SetRequirements(power: true, conduit: false);
                }
                go.AddOrGet<PipeOrHand>();
            }
            catch (Exception e)
            {
                Log.WarnOnce("PipedSuperComputer.DoPostConfigureComplete", e);
            }
        }

        /// <summary>
        /// Decides, before each pipe update, whether the pipe consumer may take anything, stands hand
        /// delivery down while a pipe is attached, and reports an empty pipe or a wrong liquid.
        ///
        /// The game's ConduitConsumer takes from whatever pipe occupies the port cell, even one that only
        /// passes through it, and spills and takes damage from any liquid that is not Water. So the
        /// consumer is kept off (isOn) unless a built pipe ends at the port and the liquid at the port is
        /// Water. A wrong liquid then stays in the pipe and blocks it, as at a filtered vanilla input,
        /// instead of flooding the room and wearing the building down; a status says why.
        /// </summary>
        [SkipSaveFileSerialization]
        public sealed class PipeOrHand : KMonoBehaviour, ISim1000ms
        {
            private const string PauseReason = "Water comes from the pipe";
            private static LocString WrongLiquidName = "Wrong Liquid in Pipe";
            private static LocString WrongLiquidTooltip =
                "This Super Computer only takes Water from its pipe.\n\nThe liquid at its input port is something else, so the intake has stopped and the pipe stays blocked until that liquid is removed.";

            private static StatusItem wrongLiquidStatus;

            private ManualDeliveryKG delivery;
            private ConduitConsumer consumer;
            private KSelectable selectable;
            private ConduitFlow flow;
            private Action<float> onConduitUpdate;

            private int portCell = Grid.InvalidCell;
            private bool attached;
            private bool wrongLiquid;
            private Guid pipeEmptyStatus = Guid.Empty;
            private Guid wrongLiquidStatusGuid = Guid.Empty;

            protected override void OnSpawn()
            {
                base.OnSpawn();
                Building building = GetComponent<Building>();
                delivery = GetComponent<ManualDeliveryKG>();
                consumer = GetComponent<ConduitConsumer>();
                selectable = GetComponent<KSelectable>();
                if (building == null || consumer == null || Game.Instance == null)
                {
                    return;
                }
                portCell = building.GetUtilityInputCell();
                flow = Game.Instance.liquidConduitFlow;
                // First priority: runs before the consumer's own update (Default) in the same pipe tick.
                onConduitUpdate = OnConduitUpdate;
                flow.AddConduitUpdater(onConduitUpdate, ConduitFlowPriority.First);
                Evaluate(force: true);
            }

            protected override void OnCleanUp()
            {
                if (flow != null && onConduitUpdate != null)
                {
                    flow.RemoveConduitUpdater(onConduitUpdate);
                }
                base.OnCleanUp();
            }

            private void OnConduitUpdate(float dt)
            {
                Evaluate(force: false);
            }

            public void Sim1000ms(float dt)
            {
                try
                {
                    if (selectable == null || consumer == null)
                    {
                        return;
                    }
                    bool showEmpty = attached && !wrongLiquid && !consumer.IsSatisfied;
                    pipeEmptyStatus = selectable.ToggleStatusItem(Db.Get().BuildingStatusItems.LiquidPipeEmpty, pipeEmptyStatus, showEmpty);
                    if (wrongLiquid || wrongLiquidStatusGuid != Guid.Empty)
                    {
                        wrongLiquidStatusGuid = selectable.ToggleStatusItem(WrongLiquidStatus, wrongLiquidStatusGuid, wrongLiquid);
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("PipedSuperComputer.Sim1000ms", e);
                }
            }

            private static StatusItem WrongLiquidStatus
            {
                get
                {
                    if (wrongLiquidStatus == null)
                    {
                        wrongLiquidStatus = new StatusItem("GravitasToolkit_SuperComputerWrongLiquid", WrongLiquidName, WrongLiquidTooltip, "",
                            StatusItem.IconType.Exclamation, NotificationType.BadMinor, false, OverlayModes.LiquidConduits.ID);
                    }
                    return wrongLiquidStatus;
                }
            }

            private void Evaluate(bool force)
            {
                try
                {
                    bool nowAttached = PipeEndsAtPort();
                    wrongLiquid = false;
                    if (nowAttached)
                    {
                        ConduitFlow.ConduitContents contents = flow.GetContents(portCell);
                        if (contents.mass > 0f)
                        {
                            Element element = ElementLoader.FindElementByHash(contents.element);
                            wrongLiquid = element == null || !element.HasTag(consumer.capacityTag);
                        }
                    }
                    consumer.SetOnState(nowAttached && !wrongLiquid);
                    if (force || nowAttached != attached)
                    {
                        attached = nowAttached;
                        UpdateDelivery();
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("PipedSuperComputer.Evaluate", e);
                }
            }

            /// <summary>
            /// True when a completed pipe occupies the port cell and does not continue past it. A pipe that
            /// is only planned also occupies the layer, so the BuildingComplete check matters. Connections
            /// include the drawn (visual) ones, so a pipe still being built past the port counts as passing.
            /// </summary>
            private bool PipeEndsAtPort()
            {
                if (!Grid.IsValidCell(portCell))
                {
                    return false;
                }
                GameObject pipe = Grid.Objects[portCell, (int)ObjectLayer.LiquidConduit];
                if (pipe == null || pipe.GetComponent<BuildingComplete>() == null)
                {
                    return false;
                }
                int connections = (int)Game.Instance.liquidConduitSystem.GetConnections(portCell, is_physical_building: false);
                int directions = 0;
                for (; connections != 0; connections &= connections - 1)
                {
                    directions++;
                }
                return directions <= 1;
            }

            private void UpdateDelivery()
            {
                if (delivery == null)
                {
                    return;
                }
                if (attached)
                {
                    delivery.Pause(true, PauseReason);
                }
                else if (!delivery.userPaused)
                {
                    // A pause the player chose from a menu (where the building allows it) is left alone.
                    delivery.Pause(false, PauseReason);
                }
            }
        }
    }
}
