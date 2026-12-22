using System;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Gives the Soda Fountain a gas pipe input for its Carbon Dioxide. In the base game its Water comes by pipe
    /// (input top right) but the Carbon Dioxide (1 kg per drink, up to 4 kg kept) is carried in by Duplicants.
    ///
    /// The fountain already has a liquid input, so the gas port is a second port, declared the way the game's own
    /// two-port buildings do it (JetSuitLocker): the finished building carries a component implementing
    /// ISecondaryInput, which the game reads from the def's BuildingComplete prefab to draw the port icon, to claim the
    /// gas port cell on placement and to refuse overlapping gas ports; the preview and construction site carry a
    /// ConduitSecondaryInput so the port shows while placing. A second port is not a pipe endpoint by itself, so the
    /// component registers one. Fountains already in a save get the port when the colony loads.
    ///
    /// The intake is our own code rather than a second ConduitConsumer: game and mod code that asks a building for
    /// "its" ConduitConsumer would otherwise get one of two, and the game's consumer takes from a pipe that only passes
    /// through the port and spills any wrong gas into the room while damaging the building.
    ///
    /// Pipe and hand delivery, as for the piped Super Computer: while no built pipe ends at the port, Duplicants carry
    /// Carbon Dioxide as in the base game. Once one does, hand delivery stands down (a pending errand is cancelled) and
    /// the fountain tops itself up to the same 4 kg from the pipe, only while it is operational, as the water input.
    /// Any other gas is not taken: it waits in the pipe and blocks it, with a status saying why.
    ///
    /// Nothing is saved: the components are not written to the save, the gas sits in the fountain's own storage as
    /// hand-delivered gas would, and the stand-down is recomputed on load. The toggle takes effect after a restart.
    /// </summary>
    [FeatureInfo(FeatureCategory.Reworks, "building:SodaFountain|building:GasConduit", Building = "SodaFountain", Tags = FeatureTags.ChangesBalance, IdeaBy = "cybran704", IdeaMod = "Piped Soda Fountain")]
    internal sealed class PipedSodaFountain : Feature
    {
        /// <summary>
        /// Port position relative to the fountain's origin (bottom left of its 2x2 footprint): top left, beside the
        /// water input at (1, 1); the power input is at (1, 0). Keeps both pipe inputs on the top row.
        /// </summary>
        private static readonly CellOffset PortOffset = new CellOffset(0, 1);

        /// <summary>Fallback for the amount kept from the pipe; normally read from the hand delivery's capacity (4 kg).</summary>
        private const float DefaultBufferKg = 4f;

        private static PipedSodaFountain instance;

        public PipedSodaFountain()
        {
            instance = this;
        }

        public override string Id => "PipedSodaFountain";

        public override string[] ConflictingMods => new[] { "PipedSodaFountain" };

        public override bool IsWanted(Options options) => options.PipedSodaFountain;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(BuildingConfigManager), nameof(BuildingConfigManager.RegisterBuilding)),
                nameof(RegisterBuilding_Postfix), "BuildingConfigManager.RegisterBuilding");
        }

        // Runs once per building config at start-up, after all three prefabs exist.
        private static void RegisterBuilding_Postfix(BuildingConfigManager __instance, IBuildingConfig config)
        {
            try
            {
                if (!instance.Active || !(config is SodaFountainConfig) || !__instance.configTable.TryGetValue(config, out BuildingDef def)
                    || def == null || def.BuildingComplete == null)
                {
                    return;
                }
                def.BuildingComplete.AddOrGet<GasIntake>().portInfo = new ConduitPortInfo(ConduitType.Gas, PortOffset);
                if (def.BuildingPreview != null)
                {
                    def.BuildingPreview.AddOrGet<ConduitSecondaryInput>().portInfo = new ConduitPortInfo(ConduitType.Gas, PortOffset);
                }
                if (def.BuildingUnderConstruction != null)
                {
                    def.BuildingUnderConstruction.AddOrGet<ConduitSecondaryInput>().portInfo = new ConduitPortInfo(ConduitType.Gas, PortOffset);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PipedSodaFountain.RegisterBuilding", e);
            }
        }

        /// <summary>The gas input of one fountain: port, pipe endpoint, intake and the hand-delivery stand-down.</summary>
        [SkipSaveFileSerialization]
        public sealed class GasIntake : KMonoBehaviour, ISecondaryInput, ISim1000ms
        {
            private const string PauseReason = "Carbon Dioxide comes from the pipe";
            private static LocString WrongGasName = "Wrong Gas in Pipe";
            private static LocString WrongGasTooltip =
                "This Soda Fountain only takes Carbon Dioxide from its gas pipe.\n\nThe gas at its input port is something else, so the intake has stopped and the pipe stays blocked until that gas is removed.";

            private static StatusItem wrongGasStatus;

            /// <summary>Set on the prefab; Unity copies it to every fountain built from it.</summary>
            [SerializeField]
            public ConduitPortInfo portInfo;

            private Storage storage;
            private Operational operational;
            private ManualDeliveryKG delivery;
            private SodaFountain fountain;
            private KSelectable selectable;
            private ConduitFlow flow;
            private Action<float> onConduitUpdate;
            private FlowUtilityNetwork.NetworkItem networkItem;
            private int portCell = Grid.InvalidCell;
            private Tag gasTag;
            private float bufferKg = DefaultBufferKg;
            private bool attached;
            private bool wrongGas;
            private bool portEmpty = true;
            private Guid pipeEmptyStatus = Guid.Empty;
            private Guid wrongGasStatusGuid = Guid.Empty;

            public bool HasSecondaryConduitType(ConduitType type)
            {
                return portInfo != null && type == portInfo.conduitType;
            }

            public CellOffset GetSecondaryConduitOffset(ConduitType type)
            {
                return HasSecondaryConduitType(type) ? portInfo.offset : CellOffset.none;
            }

            protected override void OnSpawn()
            {
                base.OnSpawn();
                try
                {
                    Building building = GetComponent<Building>();
                    storage = GetComponent<Storage>();
                    operational = GetComponent<Operational>();
                    delivery = GetComponent<ManualDeliveryKG>();
                    fountain = GetComponent<SodaFountain>();
                    selectable = GetComponent<KSelectable>();
                    if (portInfo == null || building == null || storage == null || Game.Instance == null)
                    {
                        return;
                    }
                    portCell = Grid.OffsetCell(Grid.PosToCell(this), building.GetRotatedOffset(portInfo.offset));
                    if (!Grid.IsValidCell(portCell))
                    {
                        portCell = Grid.InvalidCell;
                        return;
                    }
                    gasTag = fountain != null && fountain.ingredientTag.IsValid ? fountain.ingredientTag : SimHashes.CarbonDioxide.CreateTag();
                    if (delivery != null && delivery.capacity > 0f)
                    {
                        bufferKg = delivery.capacity;
                    }
                    // Without an endpoint the network has no sink here and the gas never reaches the port.
                    networkItem = new FlowUtilityNetwork.NetworkItem(ConduitType.Gas, Endpoint.Sink, portCell, gameObject);
                    Game.Instance.gasConduitSystem.AddToNetworks(portCell, networkItem, is_endpoint: true);
                    flow = Game.Instance.gasConduitFlow;
                    onConduitUpdate = OnConduitUpdate;
                    flow.AddConduitUpdater(onConduitUpdate);
                    Evaluate(force: true);
                }
                catch (Exception e)
                {
                    Log.WarnOnce("PipedSodaFountain.OnSpawn", e);
                }
            }

            protected override void OnCleanUp()
            {
                if (flow != null && onConduitUpdate != null)
                {
                    flow.RemoveConduitUpdater(onConduitUpdate);
                }
                if (networkItem != null && Game.Instance != null)
                {
                    Game.Instance.gasConduitSystem.RemoveFromNetworks(portCell, networkItem, is_endpoint: true);
                }
                base.OnCleanUp();
            }

            // Called by the gas pipe system once per pipe tick (each game second), on the main thread.
            private void OnConduitUpdate(float dt)
            {
                Evaluate(force: false);
                if (!attached || wrongGas || portEmpty)
                {
                    return;
                }
                try
                {
                    TakeFromPipe();
                }
                catch (Exception e)
                {
                    Log.WarnOnce("PipedSodaFountain.Intake", e);
                }
            }

            private void TakeFromPipe()
            {
                // As the water input: nothing is drawn while the fountain is off, unpowered or broken.
                if (operational != null && !operational.IsOperational)
                {
                    return;
                }
                float room = Mathf.Min(bufferKg - storage.GetMassAvailable(gasTag), storage.RemainingCapacity());
                if (room <= 0f)
                {
                    return;
                }
                ConduitFlow.ConduitContents taken = flow.RemoveElement(portCell, room);
                if (taken.mass <= 0f)
                {
                    return;
                }
                // Germs travel with the gas, as with hand-delivered gas; the fountain passes them on as the game does.
                storage.AddGasChunk(taken.element, taken.mass, taken.temperature, taken.diseaseIdx, taken.diseaseCount,
                    keep_zero_mass: false, do_disease_transfer: false);
            }

            public void Sim1000ms(float dt)
            {
                try
                {
                    if (selectable == null || portCell == Grid.InvalidCell)
                    {
                        return;
                    }
                    // "Empty Pipe" only when it holds the fountain up: a gas line often delivers in bursts.
                    bool showEmpty = attached && portEmpty && fountain != null && storage.GetMassAvailable(gasTag) < fountain.ingredientMassPerUse;
                    pipeEmptyStatus = selectable.ToggleStatusItem(Db.Get().BuildingStatusItems.GasPipeEmpty, pipeEmptyStatus, showEmpty);
                    if (wrongGas || wrongGasStatusGuid != Guid.Empty)
                    {
                        wrongGasStatusGuid = selectable.ToggleStatusItem(WrongGasStatus, wrongGasStatusGuid, wrongGas);
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("PipedSodaFountain.Sim1000ms", e);
                }
            }

            private static StatusItem WrongGasStatus
            {
                get
                {
                    if (wrongGasStatus == null)
                    {
                        wrongGasStatus = new StatusItem("GravitasToolkit_SodaFountainWrongGas", WrongGasName, WrongGasTooltip, "",
                            StatusItem.IconType.Exclamation, NotificationType.BadMinor, false, OverlayModes.GasConduits.ID);
                    }
                    return wrongGasStatus;
                }
            }

            private void Evaluate(bool force)
            {
                try
                {
                    if (portCell == Grid.InvalidCell)
                    {
                        return;
                    }
                    bool nowAttached = PipeEndsAtPort();
                    wrongGas = false;
                    portEmpty = true;
                    if (nowAttached)
                    {
                        ConduitFlow.ConduitContents contents = flow.GetContents(portCell);
                        if (contents.mass > 0f)
                        {
                            portEmpty = false;
                            Element element = ElementLoader.FindElementByHash(contents.element);
                            wrongGas = element == null || !element.HasTag(gasTag);
                        }
                    }
                    if (force || nowAttached != attached)
                    {
                        attached = nowAttached;
                        UpdateDelivery();
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("PipedSodaFountain.Evaluate", e);
                }
            }

            /// <summary>
            /// True when a completed gas pipe occupies the port cell and does not continue past it. A planned pipe
            /// also fills the layer, hence the BuildingComplete check; connections include the drawn ones, so a pipe
            /// still being built past the port counts as passing through.
            /// </summary>
            private bool PipeEndsAtPort()
            {
                GameObject pipe = Grid.Objects[portCell, (int)ObjectLayer.GasConduit];
                if (pipe == null || pipe.GetComponent<BuildingComplete>() == null)
                {
                    return false;
                }
                int connections = (int)Game.Instance.gasConduitSystem.GetConnections(portCell, is_physical_building: false);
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
                    // Pause also cancels an errand already handed out.
                    delivery.Pause(true, PauseReason);
                }
                else if (!delivery.userPaused)
                {
                    delivery.Pause(false, PauseReason);
                }
            }
        }
    }
}
