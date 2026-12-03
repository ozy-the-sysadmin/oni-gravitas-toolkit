using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Power bridges and joint plates can be replaced by building over them, through the game's own replacement path
    /// (BuildTool.TryBuild -> BuildingDef.TryReplaceTile -> Constructable with IsReplacementTile), as tiles and wires are:
    ///  - a Wire Bridge, Conductive Wire Bridge or Insulated Conductive Wire Bridge over any of them;
    ///  - a Heavi-Watt Joint Plate or Heavi-Watt Conductive Joint Plate over either;
    ///  - any building that replaces floor tiles (Tile, Metal Tile, Insulated Tile...) over a joint plate. A joint plate
    ///    over a tile is the base game's.
    /// A bridge or plate replaces one only when their two connectors are in the same cells (same orientation, or turned
    /// half a turn); the order sits in the centre cell only and leaves the old connectors where they are until it is built.
    ///
    /// Defs, at load (so the option needs a restart): joint plates are already foundation tiles (ReplacementLayer
    /// ReplacementTile); the two plate ids are added to the ReplacementTags of every def that replaces floor tiles. Wire
    /// bridges had no replacement: they get ReplacementLayer Canvases, a layer the game never uses (ReplacementWire would
    /// clash with a wire being replaced in the bridge's middle cell), and their three ids as ReplacementTags. A finished
    /// wire bridge is in Grid.Objects only at its two connector cells (BuildingDef.MarkArea skips its area), so the
    /// candidate in the middle cell is found through the neighbours' WireConnectors layer.
    ///
    /// Hooks: GetReplacementCandidate (wire bridge lookup); CanReplace (no new order while the option is off); IsAreaClear
    /// (orientation check, and the connector-overlap checks ignore the one being replaced: transpiler on
    /// IsValidWireBridgeLocation / IsValidHighWattBridgeLocation); IsValidReplaceLocation (the preview's colour);
    /// MarkArea (an order does not take the old one's connector cells); Constructable.OnCompleteWork / FinishConstruction
    /// and BuildTool.InstantBuildReplace (a 3-cell bridge order replaces only what is centred on it, not something centred
    /// on its end cells); WireUtilityNetworkLink.OnDisconnect (the old link, cleaned up after the new one connected, must
    /// not remove the new one's link: UtilityNetworkManager keys links by cell).
    ///
    /// Saves: an unfinished order of a bridge or plate over another is left out of the save, and what was delivered to it
    /// is saved as loose items in its cell (the game pushes items out of solid cells). Those orders need these hooks to
    /// finish: the base game cannot load a wire bridge order at all. Other orders (a tile over a plate) are the game's
    /// own and are saved as usual.
    ///
    /// Tools: with the Wires filter on (as the Power overlay sets it) and Buildings off, Deconstruct and Cancel take joint
    /// plates; and they act on a joint plate only in its own cell, not in its connector cells.
    /// </summary>
    [FeatureInfo(FeatureCategory.Buildings, "building:WireBridgeHighWattage|building:WireBridge",
        IdeaBy = "yalpgg", IdeaMod = "ReplaceWireBridges",
        Summary = "Build a power bridge or joint plate over another to replace it.")]
    internal sealed class ReplacePowerBridges : Feature
    {
        private static LocString OrientationText = "Can only replace a bridge facing the same way";

        private static readonly string[] WireBridgeIds = { WireBridgeConfig.ID, WireRefinedBridgeConfig.ID, WireRubberBridgeConfig.ID };
        private static readonly string[] JointPlateIds = { WireBridgeHighWattageConfig.ID, WireRefinedBridgeHighWattageConfig.ID };

        /// <summary>The layer a wire bridge's replacement order occupies in its middle cell.</summary>
        private const ObjectLayer WireBridgeOrderLayer = ObjectLayer.Canvases;

        /// <summary>A filter layer no tool filter matches: the object is skipped.</summary>
        private const string NoLayer = "GravitasToolkit.JointPlateConnector";

        private static ReplacePowerBridges instance;

        /// <summary>Defs of the five power bridges, filled at load.</summary>
        private static readonly HashSet<BuildingDef> bridgeDefs = new HashSet<BuildingDef>();

        /// <summary>The bridge being replaced, ignored by the connector-overlap checks of the current IsAreaClear.</summary>
        private static GameObject ignoredConnectors;

        /// <summary>The current IsAreaClear checks an order that would replace a bridge facing another way.</summary>
        private static bool facingOtherWay;

        /// <summary>While a replacement order finishes: its middle cell, the only cell a wire bridge is looked up for.</summary>
        private static int finishingCell = Grid.InvalidCell;

        /// <summary>While Deconstruct or Cancel acts on a cell: that cell.</summary>
        private static int toolCell = Grid.InvalidCell;

        /// <summary>Orders left out of the save, and the stored items saved as loose ones instead, until the save is written.</summary>
        private static readonly List<SaveLoadRoot> hiddenOrders = new List<SaveLoadRoot>();
        private static readonly List<SaveLoadRoot> loosenedItems = new List<SaveLoadRoot>();

        public ReplacePowerBridges()
        {
            instance = this;
        }

        public override string Id => "ReplacePowerBridges";

        public override string[] ConflictingMods => new[] { "ReplaceWireBridges" };

        public override bool IsWanted(Options options) => options.ReplacePowerBridges;

        protected override void InstallPatches()
        {
            Type def = typeof(BuildingDef);
            Postfix(AccessTools.Method(typeof(GeneratedBuildings), nameof(GeneratedBuildings.LoadGeneratedBuildings)),
                nameof(LoadGeneratedBuildings_Postfix), "GeneratedBuildings.LoadGeneratedBuildings");
            Postfix(AccessTools.Method(def, nameof(BuildingDef.GetReplacementCandidate)),
                nameof(GetReplacementCandidate_Postfix), "BuildingDef.GetReplacementCandidate");
            Postfix(AccessTools.Method(def, nameof(BuildingDef.CanReplace)),
                nameof(CanReplace_Postfix), "BuildingDef.CanReplace");
            MethodBase areaClear = AccessTools.Method(def, nameof(BuildingDef.IsAreaClear), new[]
            {
                typeof(GameObject), typeof(int), typeof(Orientation), typeof(ObjectLayer), typeof(ObjectLayer), typeof(bool),
                typeof(bool), typeof(string).MakeByRefType(), typeof(bool),
            });
            Prefix(areaClear, nameof(IsAreaClear_Prefix), "BuildingDef.IsAreaClear");
            Postfix(areaClear, nameof(IsAreaClear_Postfix), "BuildingDef.IsAreaClear");
            Finalizer(areaClear, nameof(IsAreaClear_Finalizer), "BuildingDef.IsAreaClear");
            Transpiler(AccessTools.Method(def, nameof(BuildingDef.IsValidWireBridgeLocation)),
                nameof(ConnectorChecks_Transpiler), "BuildingDef.IsValidWireBridgeLocation");
            Transpiler(AccessTools.Method(def, nameof(BuildingDef.IsValidHighWattBridgeLocation)),
                nameof(ConnectorChecks_Transpiler), "BuildingDef.IsValidHighWattBridgeLocation");
            Postfix(AccessTools.Method(def, nameof(BuildingDef.IsValidReplaceLocation)),
                nameof(IsValidReplaceLocation_Postfix), "BuildingDef.IsValidReplaceLocation");
            Prefix(AccessTools.Method(def, nameof(BuildingDef.MarkArea)),
                nameof(MarkArea_Prefix), "BuildingDef.MarkArea");

            MethodBase complete = AccessTools.Method(typeof(Constructable), nameof(Constructable.OnCompleteWork));
            Prefix(complete, nameof(Constructable_Prefix), "Constructable.OnCompleteWork");
            Finalizer(complete, nameof(Finishing_Finalizer), "Constructable.OnCompleteWork");
            MethodBase finish = AccessTools.Method(typeof(Constructable), nameof(Constructable.FinishConstruction));
            Prefix(finish, nameof(Constructable_Prefix), "Constructable.FinishConstruction");
            Finalizer(finish, nameof(Finishing_Finalizer), "Constructable.FinishConstruction");
            MethodBase instant = AccessTools.Method(typeof(BuildTool), nameof(BuildTool.InstantBuildReplace));
            Prefix(instant, nameof(InstantBuildReplace_Prefix), "BuildTool.InstantBuildReplace");
            Finalizer(instant, nameof(Finishing_Finalizer), "BuildTool.InstantBuildReplace");
            Prefix(AccessTools.Method(typeof(WireUtilityNetworkLink), nameof(WireUtilityNetworkLink.OnDisconnect)),
                nameof(OnDisconnect_Prefix), "WireUtilityNetworkLink.OnDisconnect");

            Postfix(AccessTools.Method(typeof(FilteredDragTool), nameof(FilteredDragTool.GetFilterLayerFromGameObject)),
                nameof(GetFilterLayerFromGameObject_Postfix), "FilteredDragTool.GetFilterLayerFromGameObject");
            Postfix(AccessTools.Method(typeof(FilteredDragTool), nameof(FilteredDragTool.IsActiveLayer), new[] { typeof(string) }),
                nameof(IsActiveLayer_Postfix), "FilteredDragTool.IsActiveLayer");
            MethodBase deconstruct = AccessTools.Method(typeof(DeconstructTool), nameof(DeconstructTool.DeconstructCell));
            Prefix(deconstruct, nameof(ToolCell_Prefix), "DeconstructTool.DeconstructCell");
            Finalizer(deconstruct, nameof(ToolCell_Finalizer), "DeconstructTool.DeconstructCell");
            MethodBase cancel = AccessTools.Method(typeof(CancelTool), nameof(CancelTool.OnDragTool));
            Prefix(cancel, nameof(ToolCell_Prefix), "CancelTool.OnDragTool");
            Finalizer(cancel, nameof(ToolCell_Finalizer), "CancelTool.OnDragTool");

            BracketSave(LeaveOrdersOutOfSave, PutOrdersBack);
        }

        // ---------------------------------------------------------------- defs

        private static void LoadGeneratedBuildings_Postfix()
        {
            try
            {
                if (!instance.Active)
                {
                    return;
                }
                var wireBridgeTags = new List<Tag>();
                foreach (string id in WireBridgeIds)
                {
                    wireBridgeTags.Add(new Tag(id));
                }
                foreach (string id in WireBridgeIds)
                {
                    BuildingDef def = Assets.GetBuildingDef(id);
                    if (def == null)
                    {
                        continue;
                    }
                    def.ReplacementLayer = WireBridgeOrderLayer;
                    def.ReplacementCandidateLayers = new List<ObjectLayer>();
                    def.ReplacementTags = new List<Tag>(wireBridgeTags);
                    bridgeDefs.Add(def);
                }
                foreach (string id in JointPlateIds)
                {
                    BuildingDef def = Assets.GetBuildingDef(id);
                    if (def != null)
                    {
                        bridgeDefs.Add(def);
                    }
                }
                foreach (BuildingDef def in Assets.BuildingDefs)
                {
                    if (def.ReplacementLayer != ObjectLayer.ReplacementTile || def.ReplacementTags == null
                        || !def.ReplacementTags.Contains(GameTags.FloorTiles))
                    {
                        continue;
                    }
                    var tags = new List<Tag>(def.ReplacementTags);
                    foreach (string id in JointPlateIds)
                    {
                        if (!tags.Contains(id))
                        {
                            tags.Add(id);
                        }
                    }
                    def.ReplacementTags = tags;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ReplacePowerBridges.Defs", e);
            }
        }

        private static bool IsBridge(GameObject go) =>
            go != null && go.TryGetComponent(out Building building) && bridgeDefs.Contains(building.Def);

        /// <summary>A finished wire bridge whose middle is <paramref name="cell"/> (it is in Grid.Objects only at its ends).</summary>
        private static GameObject WireBridgeCentredAt(int cell)
        {
            if (!Grid.IsValidCell(cell))
            {
                return null;
            }
            int[] around = { Grid.CellLeft(cell), Grid.CellRight(cell), Grid.CellAbove(cell), Grid.CellBelow(cell) };
            foreach (int end in around)
            {
                if (!Grid.IsValidCell(end))
                {
                    continue;
                }
                GameObject go = Grid.Objects[end, (int)ObjectLayer.WireConnectors];
                if (go != null && go.TryGetComponent(out BuildingComplete complete) && complete.Def.BuildLocationRule == BuildLocationRule.WireBridge
                    && bridgeDefs.Contains(complete.Def) && Grid.PosToCell(go) == cell)
                {
                    return go;
                }
            }
            return null;
        }

        /// <summary>The bridge a bridge order at <paramref name="cell"/> replaces, or null.</summary>
        private static GameObject ReplacedBridge(BuildingDef def, int cell)
        {
            GameObject candidate = def.BuildLocationRule == BuildLocationRule.WireBridge ? WireBridgeCentredAt(cell) : def.GetReplacementCandidate(cell);
            return IsBridge(candidate) ? candidate : null;
        }

        /// <summary>Whether a <paramref name="def"/> at cell and orientation has its connectors in the same cells as <paramref name="old"/>.</summary>
        private static bool SameConnectors(BuildingDef def, int cell, Orientation orientation, GameObject old)
        {
            UtilityNetworkLink placed = def.BuildingComplete.GetComponent<UtilityNetworkLink>();
            UtilityNetworkLink existing = old.GetComponent<UtilityNetworkLink>();
            if (placed == null || existing == null || Grid.PosToCell(old) != cell)
            {
                return false;
            }
            placed.GetCells(cell, orientation, out int a, out int b);
            existing.GetCells(out int c, out int d);
            return (a == c && b == d) || (a == d && b == c);
        }

        // ---------------------------------------------------------------- placing an order

        private static void GetReplacementCandidate_Postfix(BuildingDef __instance, int cell, ref GameObject __result)
        {
            try
            {
                if (__result != null || __instance.BuildLocationRule != BuildLocationRule.WireBridge || !bridgeDefs.Contains(__instance))
                {
                    return;
                }
                // Finishing an order, the game asks for the end cells too and deletes what it gets.
                if (finishingCell != Grid.InvalidCell ? cell == finishingCell : instance.Active)
                {
                    __result = WireBridgeCentredAt(cell);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ReplacePowerBridges.Candidate", e);
            }
        }

        private static void CanReplace_Postfix(GameObject go, ref bool __result)
        {
            try
            {
                if (__result && !instance.Active && IsBridge(go))
                {
                    __result = false;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ReplacePowerBridges.CanReplace", e);
            }
        }

        private static void IsAreaClear_Prefix(BuildingDef __instance, int cell, Orientation orientation, bool replace_tile)
        {
            ignoredConnectors = null;
            facingOtherWay = false;
            try
            {
                if (!replace_tile || !instance.Active || !bridgeDefs.Contains(__instance))
                {
                    return;
                }
                GameObject old = ReplacedBridge(__instance, cell);
                if (old == null)
                {
                    return;
                }
                if (SameConnectors(__instance, cell, orientation, old))
                {
                    ignoredConnectors = old;
                }
                else
                {
                    facingOtherWay = true;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ReplacePowerBridges.AreaPrefix", e);
            }
        }

        private static void IsAreaClear_Postfix(ref bool __result, ref string fail_reason)
        {
            if (facingOtherWay && __result)
            {
                __result = false;
                fail_reason = OrientationText;
            }
        }

        private static Exception IsAreaClear_Finalizer(Exception __exception)
        {
            ignoredConnectors = null;
            facingOtherWay = false;
            return __exception;
        }

        /// <summary>Reads of Grid.Objects in the connector-overlap checks go through <see cref="ConnectorAt"/>.</summary>
        private static IEnumerable<CodeInstruction> ConnectorChecks_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo read = AccessTools.PropertyGetter(typeof(Grid.ObjectLayerIndexer), "Item");
            MethodInfo replacement = AccessTools.Method(typeof(ReplacePowerBridges), nameof(ConnectorAt));
            var result = new List<CodeInstruction>(instructions);
            int replaced = 0;
            foreach (CodeInstruction instruction in result)
            {
                if (instruction.Calls(read))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = replacement;
                    replaced++;
                }
            }
            if (replaced == 0)
            {
                throw new InvalidOperationException("no Grid.Objects read found");
            }
            return result;
        }

        /// <summary>Grid.Objects[cell, layer], except the connectors of the bridge being replaced.</summary>
        private static GameObject ConnectorAt(ref Grid.ObjectLayerIndexer objects, int cell, int layer)
        {
            GameObject go = objects[cell, layer];
            return layer == (int)ObjectLayer.WireConnectors && go != null && go == ignoredConnectors ? null : go;
        }

        /// <summary>The build tool's preview colour: the game's test does not see a wire bridge or the orientation.</summary>
        private static void IsValidReplaceLocation_Postfix(BuildingDef __instance, Vector3 pos, Orientation orientation, ref bool __result)
        {
            try
            {
                if (!instance.Active || !bridgeDefs.Contains(__instance))
                {
                    return;
                }
                int cell = Grid.PosToCell(pos);
                GameObject old = ReplacedBridge(__instance, cell);
                if (old != null)
                {
                    __result = Grid.Objects[cell, (int)__instance.ReplacementLayer] == null && __instance.CanReplace(old)
                        && SameConnectors(__instance, cell, orientation, old);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ReplacePowerBridges.Preview", e);
            }
        }

        /// <summary>
        /// An order replacing a bridge marks only its own cell: marking its connector cells would take them from the old
        /// bridge (and flag its ports invalid) while it still works.
        /// </summary>
        private static bool MarkArea_Prefix(BuildingDef __instance, int cell, Orientation orientation, ObjectLayer layer, GameObject go)
        {
            try
            {
                if (!bridgeDefs.Contains(__instance) || go == null || !go.TryGetComponent(out Constructable order) || !order.IsReplacementTile
                    || ReplacedBridge(__instance, cell) == null)
                {
                    return true;
                }
                if (__instance.BuildLocationRule != BuildLocationRule.WireBridge)
                {
                    foreach (CellOffset offset in __instance.PlacementOffsets)
                    {
                        Grid.Objects[Grid.OffsetCell(cell, Rotatable.GetRotatedCellOffset(offset, orientation)), (int)layer] = go;
                    }
                }
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("ReplacePowerBridges.MarkArea", e);
                return true;
            }
        }

        // ---------------------------------------------------------------- finishing an order

        private static void Constructable_Prefix(Constructable __instance)
        {
            try
            {
                if (__instance.IsReplacementTile)
                {
                    finishingCell = Grid.PosToCell(__instance.transform.GetLocalPosition());
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ReplacePowerBridges.Finish", e);
            }
        }

        private static void InstantBuildReplace_Prefix(int cell)
        {
            finishingCell = cell;
        }

        private static Exception Finishing_Finalizer(Exception __exception)
        {
            finishingCell = Grid.InvalidCell;
            return __exception;
        }

        /// <summary>
        /// When a replaced bridge's link is cleaned up after its replacement connected (same cells), removing it would
        /// remove the new one's: only the circuit is left.
        /// </summary>
        private static bool OnDisconnect_Prefix(WireUtilityNetworkLink __instance, int cell1, int cell2)
        {
            try
            {
                GameObject other = Grid.Objects[cell1, (int)ObjectLayer.WireConnectors];
                if (other == null || other == __instance.gameObject || !other.TryGetComponent(out WireUtilityNetworkLink link) || link.visualizeOnly)
                {
                    return true;
                }
                link.GetCells(out int a, out int b);
                if ((a == cell1 && b == cell2) || (a == cell2 && b == cell1))
                {
                    Game.Instance.circuitManager.Disconnect(__instance);
                    return false;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ReplacePowerBridges.Disconnect", e);
            }
            return true;
        }

        // ---------------------------------------------------------------- saves

        /// <summary>Orders of a bridge over a bridge: in the wire bridges' order layer, or plate orders replacing a plate.</summary>
        private static void FindBridgeOrders(List<Constructable> found)
        {
            foreach (ObjectLayer layer in new[] { WireBridgeOrderLayer, ObjectLayer.ReplacementTile })
            {
                foreach (KeyValuePair<int, GameObject> entry in Grid.ObjectLayers[(int)layer])
                {
                    GameObject go = entry.Value;
                    if (go != null && go.TryGetComponent(out Constructable order) && order.IsReplacementTile && go.TryGetComponent(out Building building)
                        && bridgeDefs.Contains(building.Def) && ReplacedBridge(building.Def, entry.Key) != null)
                    {
                        found.Add(order);
                    }
                }
            }
        }

        private static void LeaveOrdersOutOfSave()
        {
            if (bridgeDefs.Count == 0 || SaveLoader.Instance == null)
            {
                return;
            }
            var orders = new List<Constructable>();
            FindBridgeOrders(orders);
            SaveManager saves = SaveLoader.Instance.saveManager;
            foreach (Constructable order in orders)
            {
                if (!order.TryGetComponent(out SaveLoadRoot root))
                {
                    continue;
                }
                saves.Unregister(root);
                hiddenOrders.Add(root);
                if (order.TryGetComponent(out Storage storage))
                {
                    foreach (GameObject item in storage.items)
                    {
                        if (item != null && item.TryGetComponent(out SaveLoadRoot itemRoot))
                        {
                            itemRoot.SetRegistered(true);
                            loosenedItems.Add(itemRoot);
                        }
                    }
                }
            }
        }

        private static void PutOrdersBack()
        {
            if (hiddenOrders.Count == 0 && loosenedItems.Count == 0)
            {
                return;
            }
            SaveManager saves = SaveLoader.Instance.saveManager;
            foreach (SaveLoadRoot root in hiddenOrders)
            {
                if (root != null)
                {
                    saves.Register(root);
                }
            }
            foreach (SaveLoadRoot root in loosenedItems)
            {
                if (root != null)
                {
                    root.SetRegistered(false);
                }
            }
            hiddenOrders.Clear();
            loosenedItems.Clear();
        }

        // ---------------------------------------------------------------- Deconstruct and Cancel

        private static void ToolCell_Prefix(int cell)
        {
            toolCell = cell;
        }

        private static Exception ToolCell_Finalizer(Exception __exception)
        {
            toolCell = Grid.InvalidCell;
            return __exception;
        }

        private static void GetFilterLayerFromGameObject_Postfix(FilteredDragTool __instance, GameObject input, ref string __result)
        {
            try
            {
                if (toolCell == Grid.InvalidCell || !instance.Active || input == null || !input.TryGetComponent(out Building building)
                    || building.Def.BuildLocationRule != BuildLocationRule.HighWattBridgeTile)
                {
                    return;
                }
                if (Grid.PosToCell(input) != toolCell)
                {
                    __result = NoLayer;
                }
                else if (__instance.IsActiveLayer(ToolParameterMenu.FILTERLAYERS.WIRES) && !__instance.IsActiveLayer(ToolParameterMenu.FILTERLAYERS.BUILDINGS))
                {
                    __result = ToolParameterMenu.FILTERLAYERS.WIRES;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ReplacePowerBridges.ToolFilter", e);
            }
        }

        private static void IsActiveLayer_Postfix(string layer, ref bool __result)
        {
            if (layer == NoLayer)
            {
                __result = false;
            }
        }
    }
}
