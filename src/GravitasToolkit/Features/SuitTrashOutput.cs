using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Gives suit docks (Atmo Suit, Jet Suit, Lead Suit and Oxygen Mask docks) a conveyor output and a gas
    /// output, and the Jet Suit Dock also a liquid output, for the waste the suit system leaves on the floor:
    /// worn-out suits, and what a worn-out suit still held (its remaining oxygen as a canister, a jet suit's
    /// remaining fuel as a bottle).
    ///
    /// Where the waste comes from in the game: when a suit that has run out of durability is taken
    /// off, Durability.ConvertToWornObject replaces it with a "worn" item at the Duplicant's feet and
    /// drops the suit's contents there (Storage.DropAll). The feature notes what that call produced
    /// and hands it to the nearest dock that has the outputs. The dock then sends it on:
    /// - the worn suit goes on the rail, one item per conveyor tick, when the rail has room;
    /// - a gas canister goes into the gas pipe, and a fuel bottle into the liquid pipe, when one is built on
    ///   the matching output: as much per tick as the pipe cell takes (1 kg gas, 10 kg liquid), the item
    ///   getting lighter until it is empty. Without that pipe but with a rail, it goes on the rail as in the
    ///   rail-only version, so docks built for that version keep working.
    /// With neither, everything simply stays on the floor as in the base game. The route is decided on
    /// every tick, so building or removing a pipe changes it at once.
    ///
    /// Nothing is stored in the dock: an item waits where the game dropped it until a rail or pipe takes
    /// it. So an item can still be swept by a Duplicant first, a colony saved in between simply has
    /// the item lying on the floor as in the base game, and no save data is added.
    ///
    /// What is not collected: the carbon dioxide and fluids a Duplicant produced inside the suit.
    /// The game vents or spills those into the world as it does for any suit; they never exist as items.
    ///
    /// The ports are added to the dock prefabs, the way the game's own buildings with a second output
    /// do it (RailGunPayloadOpener): the finished building has a component implementing
    /// ISecondaryOutput, and the preview and construction site carry a ConduitSecondaryOutput per port so
    /// the ports show while placing. A second port is not connected to its network automatically; the
    /// component registers it. The game's dispensers are not used because they mark the building as not
    /// functional while nothing is attached, which would stop the dock from charging suits.
    /// The toggle takes effect after a restart.
    /// </summary>
    [FeatureInfo(FeatureCategory.Reworks, "building:SuitLocker", Building = "SuitLocker", Title = "Suit docks", Stage = FeatureStage.Beta)]
    internal sealed class SuitTrashOutput : Feature
    {
        /// <summary>How far from a dock (in cells, summed over both axes) waste is still sent to it.</summary>
        private const int MaxDistance = 10;

        /// <summary>The rail takes at most this much of one item per tick, as the game's own dispensers do.</summary>
        private const float MaxMassPerTick = 20f;

        /// <summary>Where a dock's outputs sit, relative to its origin (bottom-left) cell.</summary>
        private struct DockPorts
        {
            public CellOffset Rail;
            public CellOffset Gas;
            public bool HasLiquid;
            public CellOffset Liquid;

            public DockPorts(CellOffset rail, CellOffset gas)
            {
                Rail = rail;
                Gas = gas;
                HasLiquid = false;
                Liquid = CellOffset.none;
            }

            public DockPorts(CellOffset rail, CellOffset gas, CellOffset liquid)
                : this(rail, gas)
            {
                HasLiquid = true;
                Liquid = liquid;
            }
        }

        /// <summary>
        /// Dock prefab id to its port positions. The rail ports are unchanged from the rail-only version, so
        /// rails built to it stay connected. Fluid outputs avoid every input cell of their type and the row or
        /// column a straight supply pipe to that input would take; outputs sit on the right of the two-wide
        /// docks, inputs on the left. The one-wide Oxygen Mask Dock has no free cell left: its gas output
        /// shares the rail port's cell, which the game allows (each conduit type has its own port layer, and
        /// each overlay only draws its own type of port). Only the Jet Suit Dock gets a liquid output: only
        /// the jet suit holds a liquid (its fuel).
        /// </summary>
        private static readonly Dictionary<string, DockPorts> Ports = new Dictionary<string, DockPorts>
        {
            // 1x3: gas input and power (0,0), rail (0,1).
            { SuitLockerConfig.ID, new DockPorts(new CellOffset(0, 1), new CellOffset(0, 2)) },
            // 2x4: gas input and power (0,0), fuel input (0,1), rail (1,0). Liquid output top right: off row 1
            // and column 0, where fuel pipes to the input run.
            { JetSuitLockerConfig.ID, new DockPorts(new CellOffset(1, 0), new CellOffset(1, 2), new CellOffset(1, 3)) },
            // 2x4: power (0,0), gas input (0,2), rail (1,0).
            { LeadSuitLockerConfig.ID, new DockPorts(new CellOffset(1, 0), new CellOffset(1, 3)) },
            // 1x2: gas input (0,0), rail (0,1).
            { OxygenMaskLockerConfig.ID, new DockPorts(new CellOffset(0, 1), new CellOffset(0, 1)) },
        };

        private static SuitTrashOutput instance;

        // What the conversion in progress produced.
        private bool converting;
        private int convertingCell = Grid.InvalidCell;
        private readonly List<GameObject> dropped = new List<GameObject>();
        private GameObject wornCreated;

        public SuitTrashOutput()
        {
            instance = this;
        }

        public override string Id => "SuitTrashOutput";

        public override bool IsWanted(Options options) => options.SuitTrashOutput;

        protected override void InstallPatches()
        {
            // Spawned objects are destroyed without OnCleanUp when the colony is left.
            ForgetOnSceneLoad(Output.All.Clear);
            Postfix(AccessTools.Method(typeof(BuildingConfigManager), nameof(BuildingConfigManager.RegisterBuilding)),
                nameof(RegisterBuilding_Postfix), "BuildingConfigManager.RegisterBuilding");
            var convert = AccessTools.Method(typeof(Durability), nameof(Durability.ConvertToWornObject));
            Prefix(convert, nameof(ConvertToWornObject_Prefix), "Durability.ConvertToWornObject");
            Finalizer(convert, nameof(ConvertToWornObject_Finalizer), "Durability.ConvertToWornObject");
            Prefix(AccessTools.Method(typeof(Storage), nameof(Storage.DropAll), new[]
                {
                    typeof(Vector3), typeof(bool), typeof(bool), typeof(Vector3), typeof(bool), typeof(List<GameObject>),
                }),
                nameof(Storage_DropAll_Prefix), "Storage.DropAll(Vector3, ...)");
            Postfix(AccessTools.Method(typeof(RepairableEquipment), nameof(RepairableEquipment.OnPrefabInit)),
                nameof(RepairableEquipment_OnPrefabInit_Postfix), "RepairableEquipment.OnPrefabInit");
        }

        // ---- The ports, on the dock prefabs -----------------------------------------------------

        private static void RegisterBuilding_Postfix(BuildingConfigManager __instance, IBuildingConfig config)
        {
            try
            {
                if (!instance.Active || config == null || !__instance.configTable.TryGetValue(config, out BuildingDef def)
                    || def == null || !Ports.TryGetValue(def.PrefabID, out DockPorts ports) || def.BuildingComplete == null)
                {
                    return;
                }
                Output output = def.BuildingComplete.AddOrGet<Output>();
                output.portInfo = new ConduitPortInfo(ConduitType.Solid, ports.Rail);
                output.gasPortInfo = new ConduitPortInfo(ConduitType.Gas, ports.Gas);
                output.liquidPortInfo = ports.HasLiquid ? new ConduitPortInfo(ConduitType.Liquid, ports.Liquid) : null;
                // Shows the ports while the dock is being placed and built, one marker per port as the game does.
                AddPortMarkers(def.BuildingPreview, ports);
                AddPortMarkers(def.BuildingUnderConstruction, ports);
            }
            catch (Exception e)
            {
                Log.WarnOnce("SuitTrashOutput.RegisterBuilding", e);
            }
        }

        private static void AddPortMarkers(GameObject go, DockPorts ports)
        {
            if (go == null)
            {
                return;
            }
            go.AddComponent<ConduitSecondaryOutput>().portInfo = new ConduitPortInfo(ConduitType.Solid, ports.Rail);
            go.AddComponent<ConduitSecondaryOutput>().portInfo = new ConduitPortInfo(ConduitType.Gas, ports.Gas);
            if (ports.HasLiquid)
            {
                go.AddComponent<ConduitSecondaryOutput>().portInfo = new ConduitPortInfo(ConduitType.Liquid, ports.Liquid);
            }
        }

        /// <summary>
        /// The pipe type a dropped item leaves by: Gas for a gas canister, Liquid for a liquid bottle (a mass of the
        /// element, MassPerUnit 1), None for anything else (the worn suit).
        /// </summary>
        private static ConduitType FluidType(Pickupable item)
        {
            PrimaryElement element = item.PrimaryElement;
            if (element == null || element.Element == null || element.MassPerUnit != 1f)
            {
                return ConduitType.None;
            }
            return element.Element.IsGas ? ConduitType.Gas : element.Element.IsLiquid ? ConduitType.Liquid : ConduitType.None;
        }

        /// <summary>The outputs of one dock. Holds nothing that needs saving.</summary>
        [SkipSaveFileSerialization]
        public sealed class Output : KMonoBehaviour, ISecondaryOutput
        {
            public static readonly List<Output> All = new List<Output>();

            /// <summary>The rail port. Set on the prefab; Unity copies it to every dock built from it.</summary>
            [SerializeField]
            public ConduitPortInfo portInfo;

            /// <summary>The gas port. Set on the prefab like <see cref="portInfo"/>.</summary>
            [SerializeField]
            public ConduitPortInfo gasPortInfo;

            /// <summary>The liquid port, Jet Suit Dock only (null on the others). Set on the prefab.</summary>
            [SerializeField]
            public ConduitPortInfo liquidPortInfo;

            /// <summary>Waste lying in the world, waiting for room on the rail or in a pipe.</summary>
            private readonly List<Pickupable> pending = new List<Pickupable>();

            private int railCell = Grid.InvalidCell;
            private FlowUtilityNetwork.NetworkItem railItem;
            private Action<float> railUpdate;

            private FluidPort gas;
            private FluidPort liquid;

            /// <summary>One gas or liquid output: its cell, network registration and conduit updater.</summary>
            private sealed class FluidPort
            {
                public ConduitType Type;
                public int Cell;
                public FlowUtilityNetwork.NetworkItem Item;
                public Action<float> Update;

                public ConduitFlow Flow => Conduit.GetFlowManager(Type);

                public bool Piped => Flow.HasConduit(Cell);
            }

            public int Cell => Grid.PosToCell(this);

            /// <summary>A rail or a pipe is built on one of its outputs.</summary>
            public bool Connected => (railCell != Grid.InvalidCell && Game.Instance.solidConduitFlow.HasConduit(railCell))
                || (gas != null && gas.Piped) || (liquid != null && liquid.Piped);

            // Matched by type, not by null: the serializer never leaves a serialized class field null on instantiation,
            // so the Atmo and Lead docks get a default liquid port (type Invalid, offset 0,0) that would claim the
            // liquid connection under their origin cell.
            private ConduitPortInfo Info(ConduitType type)
            {
                ConduitPortInfo info;
                switch (type)
                {
                    case ConduitType.Solid:
                        info = portInfo;
                        break;
                    case ConduitType.Gas:
                        info = gasPortInfo;
                        break;
                    case ConduitType.Liquid:
                        info = liquidPortInfo;
                        break;
                    default:
                        return null;
                }
                return info != null && info.conduitType == type ? info : null;
            }

            public bool HasSecondaryConduitType(ConduitType type) => Info(type) != null;

            public CellOffset GetSecondaryConduitOffset(ConduitType type)
            {
                ConduitPortInfo info = Info(type);
                return info != null ? info.offset : CellOffset.none;
            }

            protected override void OnSpawn()
            {
                base.OnSpawn();
                int origin = Grid.PosToCell(this);
                // Secondary ports are not registered with their network by the building; without this the
                // conduit at the port has no source and nothing flows.
                railCell = PortCell(origin, ConduitType.Solid);
                if (railCell != Grid.InvalidCell)
                {
                    railItem = new FlowUtilityNetwork.NetworkItem(ConduitType.Solid, Endpoint.Source, railCell, gameObject);
                    Game.Instance.solidConduitSystem.AddToNetworks(railCell, railItem, is_endpoint: true);
                    railUpdate = RailUpdate;
                    Game.Instance.solidConduitFlow.AddConduitUpdater(railUpdate, ConduitFlowPriority.Dispense);
                }
                gas = RegisterFluid(origin, ConduitType.Gas);
                liquid = RegisterFluid(origin, ConduitType.Liquid);
                All.Add(this);
            }

            private int PortCell(int origin, ConduitType type)
            {
                if (!HasSecondaryConduitType(type))
                {
                    return Grid.InvalidCell;
                }
                int cell = Grid.OffsetCell(origin, GetSecondaryConduitOffset(type));
                return Grid.IsValidCell(cell) ? cell : Grid.InvalidCell;
            }

            private FluidPort RegisterFluid(int origin, ConduitType type)
            {
                int cell = PortCell(origin, type);
                if (cell == Grid.InvalidCell)
                {
                    return null;
                }
                var port = new FluidPort
                {
                    Type = type,
                    Cell = cell,
                    Item = new FlowUtilityNetwork.NetworkItem(type, Endpoint.Source, cell, gameObject),
                };
                port.Update = dt => FluidUpdate(port);
                Conduit.GetNetworkManager(type).AddToNetworks(cell, port.Item, is_endpoint: true);
                port.Flow.AddConduitUpdater(port.Update, ConduitFlowPriority.Dispense);
                return port;
            }

            private static void UnregisterFluid(FluidPort port)
            {
                if (port != null)
                {
                    port.Flow.RemoveConduitUpdater(port.Update);
                    Conduit.GetNetworkManager(port.Type).RemoveFromNetworks(port.Cell, port.Item, is_endpoint: true);
                }
            }

            protected override void OnCleanUp()
            {
                All.Remove(this);
                if (Game.Instance != null)
                {
                    if (railCell != Grid.InvalidCell)
                    {
                        Game.Instance.solidConduitFlow.RemoveConduitUpdater(railUpdate);
                        Game.Instance.solidConduitSystem.RemoveFromNetworks(railCell, railItem, is_endpoint: true);
                    }
                    UnregisterFluid(gas);
                    UnregisterFluid(liquid);
                }
                base.OnCleanUp();
            }

            public void Enqueue(GameObject item)
            {
                Pickupable pickupable = item != null ? item.GetComponent<Pickupable>() : null;
                if (pickupable != null && !pending.Contains(pickupable))
                {
                    pending.Add(pickupable);
                }
            }

            /// <summary>Gone, or picked up by a Duplicant or a sweeper in the meantime: no longer ours.</summary>
            private static bool IsGone(Pickupable item) => item == null || item.storage != null;

            /// <summary>True when the item has a pipe of its own to leave by right now, so the rail leaves it alone.</summary>
            private bool HasPipeFor(Pickupable item)
            {
                switch (FluidType(item))
                {
                    case ConduitType.Gas:
                        return gas != null && gas.Piped;
                    case ConduitType.Liquid:
                        return liquid != null && liquid.Piped;
                    default:
                        return false;
                }
            }

            // Called by the conveyor system once per conveyor tick.
            private void RailUpdate(float dt)
            {
                if (pending.Count == 0)
                {
                    return;
                }
                try
                {
                    if (!instance.Active)
                    {
                        pending.Clear();
                        return;
                    }
                    SolidConduitFlow flow = Game.Instance.solidConduitFlow;
                    if (!flow.HasConduit(railCell) || !flow.IsConduitEmpty(railCell))
                    {
                        return;
                    }
                    for (int i = 0; i < pending.Count; i++)
                    {
                        Pickupable item = pending[i];
                        if (IsGone(item))
                        {
                            pending.RemoveAt(i--);
                            continue;
                        }
                        if (HasPipeFor(item))
                        {
                            continue;
                        }
                        Pickupable piece = item.Take(MaxMassPerTick);
                        if (piece == null)
                        {
                            pending.RemoveAt(i--);
                            continue;
                        }
                        if (piece == item)
                        {
                            pending.RemoveAt(i);
                        }
                        flow.AddPickupable(railCell, piece);
                        return;
                    }
                }
                catch (Exception e)
                {
                    pending.Clear();
                    Log.WarnOnce("SuitTrashOutput.RailUpdate", e);
                }
            }

            // Called by the gas or liquid conduit system once per tick. One element per packet, as pipes require;
            // the pipe cell takes what it has room for (1 kg gas, 10 kg liquid), so an item drains over several ticks.
            private void FluidUpdate(FluidPort port)
            {
                if (pending.Count == 0)
                {
                    return;
                }
                try
                {
                    if (!instance.Active)
                    {
                        pending.Clear();
                        return;
                    }
                    ConduitFlow flow = port.Flow;
                    if (!flow.HasConduit(port.Cell))
                    {
                        return;
                    }
                    for (int i = 0; i < pending.Count; i++)
                    {
                        Pickupable item = pending[i];
                        if (IsGone(item))
                        {
                            pending.RemoveAt(i--);
                            continue;
                        }
                        if (FluidType(item) != port.Type)
                        {
                            continue;
                        }
                        PrimaryElement element = item.PrimaryElement;
                        float mass = element.Mass;
                        if (mass <= 0f)
                        {
                            continue;
                        }
                        float added = flow.AddElement(port.Cell, element.ElementID, mass, element.Temperature,
                            element.DiseaseIdx, element.DiseaseCount);
                        if (added <= 0f)
                        {
                            // The pipe holds another element or is full; another item may still fit.
                            continue;
                        }
                        if (added >= mass)
                        {
                            pending.RemoveAt(i);
                            Util.KDestroyGameObject(item.gameObject);
                        }
                        else
                        {
                            // Germs leave in proportion to the mass, as the game's own pipe outputs do.
                            int germs = (int)(added / mass * element.DiseaseCount);
                            element.ModifyDiseaseCount(-germs, "SuitTrashOutput.FluidUpdate");
                            element.Mass = mass - added;
                        }
                        return;
                    }
                }
                catch (Exception e)
                {
                    pending.Clear();
                    Log.WarnOnce("SuitTrashOutput.FluidUpdate", e);
                }
            }
        }

        // ---- Catching what a worn-out suit turns into -------------------------------------------

        private static void ConvertToWornObject_Prefix(Durability __instance)
        {
            if (instance.Active && Output.All.Count > 0)
            {
                instance.converting = true;
                instance.convertingCell = Grid.PosToCell(__instance);
                instance.dropped.Clear();
                instance.wornCreated = null;
            }
        }

        // The conversion drops the suit's contents through this call without asking for the list of
        // dropped items; ask for it.
        private static void Storage_DropAll_Prefix(ref List<GameObject> collect_dropped_items)
        {
            if (instance.converting && collect_dropped_items == null)
            {
                collect_dropped_items = instance.dropped;
            }
        }

        // A finalizer, so the "converting" state is cleared even if the conversion throws.
        private static void ConvertToWornObject_Finalizer()
        {
            if (!instance.converting)
            {
                return;
            }
            instance.converting = false;
            try
            {
                instance.SendToNearestDock();
            }
            catch (Exception e)
            {
                Log.WarnOnce("SuitTrashOutput.Convert", e);
            }
            instance.dropped.Clear();
            instance.wornCreated = null;
        }

        // The worn suit is created inside the conversion. It only reaches the pickupable partitioner when it
        // spawns, a frame later, so it is caught here, as the game wakes it (Awake runs on SetActive).
        private static void RepairableEquipment_OnPrefabInit_Postfix(RepairableEquipment __instance)
        {
            try
            {
                if (instance.converting)
                {
                    instance.wornCreated = __instance.gameObject;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SuitTrashOutput.WornCreated", e);
            }
        }

        private void SendToNearestDock()
        {
            int cell = convertingCell;
            if (!Grid.IsValidCell(cell))
            {
                return;
            }
            Output dock = NearestDock(cell);
            if (dock == null)
            {
                return;
            }
            // The worn suit goes first: the rail takes one item per tick, and a Duplicant fetching worn suits
            // for repair would otherwise often pick it up while its leftovers are still being sent.
            if (wornCreated != null)
            {
                dock.Enqueue(wornCreated);
            }
            foreach (GameObject item in dropped)
            {
                dock.Enqueue(item);
            }
        }

        /// <summary>The nearest dock on the same world within MaxDistance, one with a rail or pipe before one without.</summary>
        private static Output NearestDock(int cell)
        {
            Grid.CellToXY(cell, out int x, out int y);
            byte world = Grid.WorldIdx[cell];
            Output best = null;
            int bestDistance = MaxDistance + 1;
            bool bestConnected = false;
            foreach (Output dock in Output.All)
            {
                if (dock == null)
                {
                    continue;
                }
                int dockCell = dock.Cell;
                if (!Grid.IsValidCell(dockCell) || Grid.WorldIdx[dockCell] != world)
                {
                    continue;
                }
                Grid.CellToXY(dockCell, out int dockX, out int dockY);
                int distance = Mathf.Abs(dockX - x) + Mathf.Abs(dockY - y);
                if (distance > MaxDistance)
                {
                    continue;
                }
                // A dock with a rail or pipe wins over a nearer one without: there the waste would stay on the floor.
                bool connected = dock.Connected;
                if (connected && !bestConnected || connected == bestConnected && distance < bestDistance)
                {
                    bestDistance = distance;
                    bestConnected = connected;
                    best = dock;
                }
            }
            return best;
        }
    }
}
