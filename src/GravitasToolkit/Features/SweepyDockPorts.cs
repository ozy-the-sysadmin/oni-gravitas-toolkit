using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Gives Sweepy's Dock two output ports: a conveyor output for the debris Sweepy sweeps and a liquid
    /// output for the liquid it mops.
    ///
    /// In the base game the dock keeps what Sweepy unloads in its second storage (1000 kg, both swept items
    /// and mopped liquid, which is stored as liquid chunks) and marks every item there for sweeping on each
    /// storage change, so Duplicants carry it away; when that storage is full Sweepy cannot unload and waits.
    /// With a rail or pipe built on a port, the items that port takes (liquid chunks for the pipe, everything
    /// else for the rail) leave the dock one packet per conduit tick, and the dock stops marking them for
    /// sweeping, so no Duplicant errand is created for them. Without a rail or pipe on a port, the dock behaves
    /// exactly as in the base game for what that port would carry.
    ///
    /// Balance: an Auto-Sweeper beside the dock with a Conveyor Loader can already empty its solids in the
    /// base game; the ports save those two buildings. Liquids are new (arms never carry them), but Sweepy
    /// only mops the floor it patrols, a few hundred kg per trip, so it does not replace a pump. The ports
    /// work only while the dock is powered and enabled (every condition of the dock except Sweepy being
    /// home), and a blocked rail or pipe backs up into the dock as for any building; nothing new is drawn.
    ///
    /// No save data: the port component is [SkipSaveFileSerialization], the dock's own data is untouched,
    /// and the only colony state it changes is the game's own "marked for sweeping" flag on items in the
    /// dock, which the dock rewrites itself on its next storage change. The component is added to the dock
    /// prefabs at load, so turning the option on or off takes a restart; turned off without one, the
    /// ports stop at once and the dock's items are marked for sweeping again.
    /// </summary>
    [FeatureInfo(FeatureCategory.Reworks, "building:SweepBotStation|building:SweepBot|sprite:overlay_conveyor", Building = "SweepBotStation", Tags = FeatureTags.ChangesBalance,
        Summary = "Adds a conveyor output and a liquid output to Sweepy's Dock, so what Sweepy sweeps and mops leaves by rail and pipe.", IdeaBy = "Yeetmaster", IdeaMod = "Sweepy Dock Output Ports")]
    internal sealed class SweepyDockPorts : Feature
    {
        /// <summary>Port positions relative to the dock's origin, its bottom-left cell (the dock is 2x2 and its
        /// power input is at (0,0)). Both on the top row so pipes and rails run over the dock, clear of the
        /// cell where Sweepy docks and the one where it is built.</summary>
        private static readonly CellOffset LiquidPortOffset = new CellOffset(0, 1);
        private static readonly CellOffset SolidPortOffset = new CellOffset(1, 1);

        /// <summary>The most one rail packet carries, as the game's own conveyor dispensers do.</summary>
        private const float MaxRailPacket = 20f;

        private static SweepyDockPorts instance;

        public SweepyDockPorts()
        {
            instance = this;
        }

        public override string Id => "SweepyDockPorts";

        public override string[] ConflictingMods => new[] { "ModsNotIncluded.SweepyDockPorts" };

        public override bool IsWanted(Options options) => options.SweepyDockPorts;

        private static bool IsActive => instance != null && instance.Active;

        protected override void InstallPatches()
        {
            ForgetOnSceneLoad(Ports.ByStorage.Clear);
            Postfix(AccessTools.Method(typeof(BuildingConfigManager), nameof(BuildingConfigManager.RegisterBuilding)),
                nameof(RegisterBuilding_Postfix), "BuildingConfigManager.RegisterBuilding");
            Prefix(AccessTools.Method(typeof(Clearable), nameof(Clearable.MarkForClear)),
                nameof(MarkForClear_Prefix), "Clearable.MarkForClear");
        }

        // ---- The ports, on the dock prefabs ----------------------------------------------------

        private static void RegisterBuilding_Postfix(BuildingConfigManager __instance, IBuildingConfig config)
        {
            try
            {
                if (!IsActive || !(config is SweepBotStationConfig) || !__instance.configTable.TryGetValue(config, out BuildingDef def)
                    || def == null || def.BuildingComplete == null)
                {
                    return;
                }
                def.BuildingComplete.AddOrGet<Ports>();
                // Shown while the dock is placed and built, as the game's own multi-port buildings do.
                AddPortMarkers(def.BuildingPreview);
                AddPortMarkers(def.BuildingUnderConstruction);
            }
            catch (Exception e)
            {
                Log.WarnOnce("SweepyDockPorts.RegisterBuilding", e);
            }
        }

        private static void AddPortMarkers(GameObject go)
        {
            if (go != null && go.GetComponent<PortMarker>() == null)
            {
                go.AddComponent<PortMarker>();
            }
        }

        /// <summary>Both port icons on the preview and construction site. Data only.</summary>
        [SkipSaveFileSerialization]
        public sealed class PortMarker : KMonoBehaviour, ISecondaryOutput
        {
            public bool HasSecondaryConduitType(ConduitType type) => IsPortType(type);

            public CellOffset GetSecondaryConduitOffset(ConduitType type) => PortOffset(type);
        }

        private static bool IsPortType(ConduitType type) => type == ConduitType.Solid || type == ConduitType.Liquid;

        private static CellOffset PortOffset(ConduitType type)
        {
            switch (type)
            {
                case ConduitType.Solid:
                    return SolidPortOffset;
                case ConduitType.Liquid:
                    return LiquidPortOffset;
                default:
                    return CellOffset.none;
            }
        }

        /// <summary>A stored item that leaves by the liquid port: a mass of liquid (a mopped chunk), not a
        /// countable item that happens to be made of a liquid element.</summary>
        private static bool IsLiquidItem(GameObject item)
        {
            PrimaryElement element = item != null ? item.GetComponent<PrimaryElement>() : null;
            return element != null && element.Element != null && element.Element.IsLiquid && element.MassPerUnit == 1f;
        }

        // ---- Not marking for sweeping what a port carries away -----------------------------------

        // The dock marks every stored item for sweeping on each storage change (SweepBotStation.OnStorageChanged,
        // the only caller passing allowWhenStored without restoringFromSave). Skipped for items a connected port takes.
        private static bool MarkForClear_Prefix(Clearable __instance, bool restoringFromSave, bool allowWhenStored)
        {
            if (!allowWhenStored || restoringFromSave || Ports.ByStorage.Count == 0)
            {
                return true;
            }
            try
            {
                Storage storage = __instance.pickupable != null ? __instance.pickupable.storage : null;
                return storage == null || !Ports.ByStorage.TryGetValue(storage, out Ports ports) || ports == null
                    || !ports.Carries(__instance.gameObject);
            }
            catch (Exception e)
            {
                Log.WarnOnce("SweepyDockPorts.MarkForClear", e);
                return true;
            }
        }

        /// <summary>
        /// The two outputs of one finished dock. Holds nothing that needs saving: what it moves is in the dock's
        /// own storage, and its state is rebuilt from the pipes and rails present.
        /// </summary>
        [SkipSaveFileSerialization]
        public sealed class Ports : KMonoBehaviour, ISecondaryOutput
        {
            /// <summary>The dock's sweep storage to its ports, for the MarkForClear check.</summary>
            public static readonly Dictionary<Storage, Ports> ByStorage = new Dictionary<Storage, Ports>();

#pragma warning disable CS0649 // Set by the game's component injection.
            [MyCmpGet]
            private SweepBotStation station;

            [MyCmpGet]
            private Operational operational;
#pragma warning restore CS0649

            private Storage sweepStorage;
            private PortState solid;
            private PortState liquid;
            private Action<float> solidUpdate;
            private Action<float> liquidUpdate;
            private int nextLiquidItem;

            /// <summary>One port: its cell, its network registration, and whether a conduit is on it.</summary>
            private sealed class PortState
            {
                public int Cell = Grid.InvalidCell;
                public FlowUtilityNetwork.NetworkItem Item;
                public bool Routed;
            }

            public bool HasSecondaryConduitType(ConduitType type) => IsPortType(type);

            public CellOffset GetSecondaryConduitOffset(ConduitType type) => PortOffset(type);

            /// <summary>True when the item leaves through a port that has a conduit on it.</summary>
            public bool Carries(GameObject item)
            {
                PortState port = IsLiquidItem(item) ? liquid : solid;
                return port != null && port.Routed;
            }

            protected override void OnSpawn()
            {
                base.OnSpawn();
                sweepStorage = station != null ? station.sweepStorage : null;
                if (sweepStorage == null)
                {
                    return;
                }
                int origin = Grid.PosToCell(this);
                solid = Register(origin, ConduitType.Solid, Game.Instance.solidConduitSystem);
                liquid = Register(origin, ConduitType.Liquid, Game.Instance.liquidConduitSystem);
                if (solid != null)
                {
                    solidUpdate = SolidUpdate;
                    Game.Instance.solidConduitFlow.AddConduitUpdater(solidUpdate, ConduitFlowPriority.Dispense);
                }
                if (liquid != null)
                {
                    liquidUpdate = LiquidUpdate;
                    Game.Instance.liquidConduitFlow.AddConduitUpdater(liquidUpdate, ConduitFlowPriority.Dispense);
                }
                ByStorage[sweepStorage] = this;
            }

            private PortState Register(int origin, ConduitType type, IUtilityNetworkMgr network)
            {
                int cell = Grid.OffsetCell(origin, PortOffset(type));
                if (!Grid.IsValidCell(cell))
                {
                    return null;
                }
                // Secondary ports are not registered with the network by the building; without this the
                // conduit at the port has no source and nothing flows.
                var port = new PortState
                {
                    Cell = cell,
                    Item = new FlowUtilityNetwork.NetworkItem(type, Endpoint.Source, cell, gameObject),
                };
                network.AddToNetworks(cell, port.Item, is_endpoint: true);
                return port;
            }

            protected override void OnCleanUp()
            {
                if (sweepStorage != null)
                {
                    ByStorage.Remove(sweepStorage);
                }
                if (Game.Instance != null)
                {
                    if (solid != null)
                    {
                        Game.Instance.solidConduitFlow.RemoveConduitUpdater(solidUpdate);
                        Game.Instance.solidConduitSystem.RemoveFromNetworks(solid.Cell, solid.Item, is_endpoint: true);
                    }
                    if (liquid != null)
                    {
                        Game.Instance.liquidConduitFlow.RemoveConduitUpdater(liquidUpdate);
                        Game.Instance.liquidConduitSystem.RemoveFromNetworks(liquid.Cell, liquid.Item, is_endpoint: true);
                    }
                }
                base.OnCleanUp();
            }

            /// <summary>Every condition the dock has except Sweepy being docked: power, the Disable button, damage.</summary>
            private bool CanDispense()
            {
                if (operational == null)
                {
                    return false;
                }
                foreach (KeyValuePair<Operational.Flag, bool> flag in operational.Flags)
                {
                    if (!flag.Value && flag.Key != SweepBotStation.dockedRobot)
                    {
                        return false;
                    }
                }
                return true;
            }

            /// <summary>
            /// Follows a conduit being built on or removed from a port (or the option being turned off): items the
            /// port now takes lose their sweep errand, items it no longer takes get it back, as the dock would give it.
            /// </summary>
            private void SetRouted(PortState port, bool routed, bool liquidPort)
            {
                if (port.Routed == routed)
                {
                    return;
                }
                port.Routed = routed;
                List<GameObject> items = sweepStorage.items;
                for (int i = 0; i < items.Count; i++)
                {
                    GameObject item = items[i];
                    if (item == null || IsLiquidItem(item) != liquidPort)
                    {
                        continue;
                    }
                    Clearable clearable = item.GetComponent<Clearable>();
                    if (clearable == null)
                    {
                        continue;
                    }
                    if (routed)
                    {
                        clearable.CancelClearing();
                    }
                    else
                    {
                        clearable.MarkForClear(restoringFromSave: false, allowWhenStored: true);
                    }
                }
            }

            // Called by the conveyor system once per conveyor tick.
            private void SolidUpdate(float dt)
            {
                try
                {
                    SolidConduitFlow flow = Game.Instance.solidConduitFlow;
                    bool connected = IsActive && flow.HasConduit(solid.Cell);
                    SetRouted(solid, connected, liquidPort: false);
                    if (!connected || !flow.IsConduitEmpty(solid.Cell) || !CanDispense())
                    {
                        return;
                    }
                    List<GameObject> items = sweepStorage.items;
                    for (int i = 0; i < items.Count; i++)
                    {
                        GameObject item = items[i];
                        if (item == null || IsLiquidItem(item))
                        {
                            continue;
                        }
                        Pickupable pickupable = item.GetComponent<Pickupable>();
                        PrimaryElement element = item.GetComponent<PrimaryElement>();
                        if (pickupable == null || element == null)
                        {
                            continue;
                        }
                        if (element.Mass > MaxRailPacket)
                        {
                            Pickupable piece = pickupable.Take(Mathf.Max(MaxRailPacket, element.MassPerUnit));
                            if (piece == null)
                            {
                                continue;
                            }
                            flow.AddPickupable(solid.Cell, piece);
                            // The stack only got lighter: tell the dock, so its fill meter follows.
                            if (piece != pickupable)
                            {
                                sweepStorage.Trigger((int)GameHashes.OnStorageChange, item);
                            }
                            return;
                        }
                        // Takes the whole item out of the dock's storage, which fires the storage change itself.
                        flow.AddPickupable(solid.Cell, pickupable);
                        return;
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("SweepyDockPorts.SolidUpdate", e);
                }
            }

            // Called by the liquid conduit system once per conduit tick. One element per packet, as pipes require;
            // the liquids take turns, so a mix of liquids all drain.
            private void LiquidUpdate(float dt)
            {
                try
                {
                    ConduitFlow flow = Game.Instance.liquidConduitFlow;
                    bool connected = IsActive && flow.HasConduit(liquid.Cell);
                    SetRouted(liquid, connected, liquidPort: true);
                    if (!connected || !CanDispense())
                    {
                        return;
                    }
                    List<GameObject> items = sweepStorage.items;
                    int count = items.Count;
                    for (int n = 0; n < count; n++)
                    {
                        int index = (nextLiquidItem + n) % count;
                        GameObject item = items[index];
                        if (!IsLiquidItem(item))
                        {
                            continue;
                        }
                        PrimaryElement element = item.GetComponent<PrimaryElement>();
                        if (element.Mass <= 0f)
                        {
                            continue;
                        }
                        nextLiquidItem = (index + 1) % count;
                        float added = flow.AddElement(liquid.Cell, element.ElementID, element.Mass, element.Temperature,
                            element.DiseaseIdx, element.DiseaseCount);
                        if (added <= 0f)
                        {
                            // The pipe holds another liquid or is full: wait for it to move on.
                            return;
                        }
                        if (added >= element.Mass)
                        {
                            // Removes the chunk from the dock's storage and fires its storage change.
                            sweepStorage.ConsumeIgnoringDisease(item);
                        }
                        else
                        {
                            // Germs leave in proportion to the mass, as the game's own pipe outputs do.
                            int germs = (int)(added / element.Mass * element.DiseaseCount);
                            element.ModifyDiseaseCount(-germs, "SweepyDockPorts.LiquidUpdate");
                            element.Mass -= added;
                            sweepStorage.Trigger((int)GameHashes.OnStorageChange, item);
                        }
                        return;
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("SweepyDockPorts.LiquidUpdate", e);
                }
            }
        }
    }
}
