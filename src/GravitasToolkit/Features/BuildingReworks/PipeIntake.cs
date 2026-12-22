using System;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.BuildingReworks
{
    /// <summary>
    /// An extra pipe input that takes one element into the building's first storage. It is a second port as the game's
    /// own two-port buildings declare it (<see cref="ISecondaryInput"/>), so nothing requires a pipe on it, and the
    /// intake is our own because the game's ConduitConsumer spills any other element into the room and damages the
    /// building: here it waits in the pipe, with a status. Only a pipe that ends at the port counts as attached.
    /// Subclasses need their own [SkipSaveFileSerialization]: the game does not read it from a base class.
    /// </summary>
    public abstract class PipeIntake : KMonoBehaviour, ISecondaryInput, ISim1000ms
    {
        /// <summary>Set on the prefab; Unity copies it to every building made from it.</summary>
        [SerializeField]
        public ConduitPortInfo portInfo;

        protected Storage storage;
        private Operational operational;
        private KSelectable selectable;
        private ConduitFlow flow;
        private Action<float> onConduitUpdate;
        private FlowUtilityNetwork.NetworkItem networkItem;
        private int portCell = Grid.InvalidCell;
        private bool wrongElement;
        private bool portEmpty = true;
        private Guid emptyStatus = Guid.Empty;
        private Guid wrongStatus = Guid.Empty;

        /// <summary>True while a finished pipe ends at the port.</summary>
        protected bool Attached { get; private set; }

        protected abstract SimHashes Wanted { get; }

        /// <summary>False once the rework is turned off in the running game: the intake then stands down until the restart.</summary>
        protected abstract bool IsOn { get; }

        /// <summary>The most the building may take now, in kg.</summary>
        protected abstract float Room { get; }

        /// <summary>True when an empty pipe is worth a status.</summary>
        protected abstract bool ShowEmptyPipe { get; }

        protected abstract StatusItem WrongElementStatus { get; }

        /// <summary>Picks the recipe from what the building holds and is connected to; on spawn, then after every pipe tick and every second.</summary>
        protected abstract void Refresh();

        private bool IsGas => portInfo.conduitType == ConduitType.Gas;

        /// <summary>Puts the port on the building and shows it while the building is placed and built.</summary>
        internal static T AddTo<T>(BuildingDef def, ConduitPortInfo port) where T : PipeIntake
        {
            T intake = def.BuildingComplete.AddOrGet<T>();
            intake.portInfo = port;
            // Draws the port icons; a building without ports or power has none.
            def.BuildingComplete.AddOrGet<BuildingCellVisualizer>();
            ShowPort(def.BuildingPreview, port);
            ShowPort(def.BuildingUnderConstruction, port);
            return intake;
        }

        private static void ShowPort(GameObject prefab, ConduitPortInfo port)
        {
            if (prefab != null)
            {
                prefab.AddOrGet<ConduitSecondaryInput>().portInfo = port;
                prefab.AddOrGet<BuildingCellVisualizer>();
            }
        }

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
                storage = GetComponent<Storage>();
                operational = GetComponent<Operational>();
                selectable = GetComponent<KSelectable>();
                portCell = Grid.OffsetCell(Grid.PosToCell(this), GetComponent<Building>().GetRotatedOffset(portInfo.offset));
                // Without an endpoint the network has no sink here and nothing flows to the port.
                networkItem = new FlowUtilityNetwork.NetworkItem(portInfo.conduitType, Endpoint.Sink, portCell, gameObject);
                Network.AddToNetworks(portCell, networkItem, is_endpoint: true);
                flow = IsGas ? Game.Instance.gasConduitFlow : Game.Instance.liquidConduitFlow;
                onConduitUpdate = OnConduitUpdate;
                flow.AddConduitUpdater(onConduitUpdate);
                LookAtPort();
                Refresh();
            }
            catch (Exception e)
            {
                Log.WarnOnce(GetType().Name + ".OnSpawn", e);
            }
        }

        protected override void OnCleanUp()
        {
            if (onConduitUpdate != null)
            {
                flow.RemoveConduitUpdater(onConduitUpdate);
            }
            if (networkItem != null && Game.Instance != null)
            {
                Network.RemoveFromNetworks(portCell, networkItem, is_endpoint: true);
            }
            base.OnCleanUp();
        }

        private UtilityNetworkManager<FlowUtilityNetwork, Vent> Network =>
            IsGas ? Game.Instance.gasConduitSystem : Game.Instance.liquidConduitSystem;

        // Once per pipe tick (each game second), on the main thread.
        private void OnConduitUpdate(float dt)
        {
            try
            {
                LookAtPort();
                if (Attached && !wrongElement && !portEmpty && (operational == null || operational.IsOperational))
                {
                    float room = Room;
                    if (room > 0f)
                    {
                        Take(room);
                    }
                }
                Refresh();
            }
            catch (Exception e)
            {
                Log.WarnOnce(GetType().Name + ".Intake", e);
            }
        }

        private void Take(float kg)
        {
            ConduitFlow.ConduitContents taken = flow.RemoveElement(portCell, kg);
            if (taken.mass <= 0f)
            {
                return;
            }
            if (IsGas)
            {
                storage.AddGasChunk(taken.element, taken.mass, taken.temperature, taken.diseaseIdx, taken.diseaseCount,
                    keep_zero_mass: false, do_disease_transfer: false);
            }
            else
            {
                storage.AddLiquid(taken.element, taken.mass, taken.temperature, taken.diseaseIdx, taken.diseaseCount,
                    keep_zero_mass: false, do_disease_transfer: false);
            }
        }

        public void Sim1000ms(float dt)
        {
            try
            {
                Refresh();
                StatusItem empty = IsGas ? Db.Get().BuildingStatusItems.GasPipeEmpty : Db.Get().BuildingStatusItems.LiquidPipeEmpty;
                emptyStatus = selectable.ToggleStatusItem(empty, emptyStatus, Attached && portEmpty && ShowEmptyPipe);
                if (wrongElement || wrongStatus != Guid.Empty)
                {
                    wrongStatus = selectable.ToggleStatusItem(WrongElementStatus, wrongStatus, wrongElement);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce(GetType().Name + ".Sim1000ms", e);
            }
        }

        private void LookAtPort()
        {
            Attached = IsOn && PipeEndsAtPort();
            wrongElement = false;
            portEmpty = true;
            if (!Attached)
            {
                return;
            }
            ConduitFlow.ConduitContents contents = flow.GetContents(portCell);
            if (contents.mass > 0f)
            {
                portEmpty = false;
                wrongElement = contents.element != Wanted;
            }
        }

        /// <summary>
        /// True when a completed pipe occupies the port cell and does not continue past it. A planned pipe also fills the
        /// layer, hence the BuildingComplete check; connections include the drawn ones, so a pipe still being built past
        /// the port counts as passing through.
        /// </summary>
        private bool PipeEndsAtPort()
        {
            GameObject pipe = Grid.Objects[portCell, (int)(IsGas ? ObjectLayer.GasConduit : ObjectLayer.LiquidConduit)];
            if (pipe == null || pipe.GetComponent<BuildingComplete>() == null)
            {
                return false;
            }
            int connections = (int)Network.GetConnections(portCell, is_physical_building: false);
            return (connections & (connections - 1)) == 0;
        }
    }
}
