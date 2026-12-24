using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.Blueprints
{
    /// <summary>What one part would do (or did) at the current origin.</summary>
    internal enum PartOutcome : byte
    {
        /// <summary>Cannot be built in this colony (research, DLC, mod, material, rocket rule).</summary>
        Unavailable,
        /// <summary>A new build order through BuildingDef.TryPlace.</summary>
        Place,
        /// <summary>A replacement order over an existing tile piece (BuildingDef.TryReplaceTile).</summary>
        Replace,
        /// <summary>The same building (def, origin, orientation) is already there, finished or planned: skipped.</summary>
        Already,
        /// <summary>The same utility is already in the cell: skipped, but its saved joins are added to it.</summary>
        Join,
        /// <summary>Something is in the way or the cell cannot be built on: left out.</summary>
        Blocked,
    }

    /// <summary>A port cell that must be free (the checks BuildingDef skips when it gets no source object).</summary>
    internal struct PortCheck
    {
        public CellOffset Offset;
        public int Layer;
        public string Reason;
    }

    /// <summary>One part prepared for placement: resolved def, materials, settings and the cells it checks.</summary>
    internal sealed class PlanPart
    {
        public ResolvedPart Resolved;
        public BuildingDef Def;
        public BlueprintLayer Layer;
        public int X;
        public int Y;
        public Orientation Orientation;
        public Vector2I[] Cells;
        public Tag[] Materials;
        public string FacadeId;
        /// <summary>Settings filtered for the save (null when none or when settings are not applied).</summary>
        public Dictionary<string, string> Settings;
        public bool IsUtility;
        /// <summary>(int)Def.TileLayer for utilities: the layer the game looks up to find "a pipe already here".</summary>
        public int UtilityKey;
        public int Mask;
        public PortCheck[] Ports;
        /// <summary>Footprint and port offsets (rotated) where an identical building would be found on Def.ObjectLayer.</summary>
        public CellOffset[] SameOffsets;
        public bool Available;
        public PlacementReason Reason;
        public bool UniquePerWorld;
        public bool ShowIcon;

        // Ghost geometry.
        public int VertexStart;
        public int VertexCount;

        // Last evaluation.
        public PartOutcome Outcome;
        public string FailReason;
        public GameObject Existing;
        public int WorldCell;
    }

    /// <summary>
    /// A blueprint prepared for placement: the chosen layers (and mirror), each part resolved once, and the
    /// per-origin evaluation used by the ghost, the hover card and the placement itself. Evaluation allocates
    /// nothing after the first run; it is called only when the cursor changes cell, the mirror toggles or the
    /// world changed under the ghost (after a placement or an undo). Main thread only.
    /// </summary>
    internal sealed class PlacementPlan
    {
        public readonly Blueprint Work;
        public readonly bool Mirrored;
        public readonly bool OutlineOnly;
        public readonly bool DigOpenSpace;
        public readonly List<PlanPart> Parts = new List<PlanPart>();
        /// <summary>Availability lines for the parts left out whatever the origin (research, DLC, mod, material).</summary>
        public readonly List<PlacementReasonLine> FixedReasons = new List<PlacementReasonLine>();

        private readonly Dictionary<int, int> utilityAt = new Dictionary<int, int>();
        private readonly List<Vector2I> openSpace = new List<Vector2I>();
        private readonly HashSet<int> covered = new HashSet<int>();

        // Evaluation results.
        public int OriginX;
        public int OriginY;
        public int CountPlace;
        public int CountAlready;
        public int CountBlocked;
        public int CountUnavailable;
        public readonly HashSet<int> DigCells = new HashSet<int>();
        public readonly List<int> OpenDigCells = new List<int>();

        public int Width => Work.Width;

        public int Height => Work.Height;

        private readonly BpEditRoom room;
        private readonly Vector2I grab;

        private PlacementPlan(Blueprint work, bool mirrored, bool outlineOnly, bool digOpenSpace, BpEditRoom room, Vector2I grab)
        {
            this.room = room;
            this.grab = room == null ? new Vector2I(work.Width / 2, work.Height / 2) : mirrored ? new Vector2I(work.Width - 1 - grab.x, grab.y) : grab;
            Work = work;
            Mirrored = mirrored;
            OutlineOnly = outlineOnly;
            DigOpenSpace = digOpenSpace && !outlineOnly;
        }

        // ---- Preparation ---------------------------------------------------------------------------------

        /// <summary>Prepares <paramref name="source"/> (never changed) for the request's layers, materials and settings.</summary>
        public static PlacementPlan Prepare(Blueprint source, PlacementRequest request, bool mirrored)
        {
            byte layers = request.Layers == 0 ? BlueprintLayers.All : request.Layers;
            Blueprint work = BlueprintTransforms.KeepLayers(source, layers);
            if (mirrored)
            {
                work = BlueprintTransforms.Mirror(work);
            }
            PlacementPlan plan = new PlacementPlan(work, mirrored, request.OutlineOnly, request.DigOpenSpace, request.Room, request.Grab);
            plan.Build(request);
            if (plan.DigOpenSpace)
            {
                plan.FindOpenSpace(source, mirrored);
            }
            return plan;
        }

        private void Build(PlacementRequest request)
        {
            BlueprintAnalysis analysis = BlueprintAnalysis.For(Work);
            IReadOnlyList<ResolvedPart> resolved = analysis.Parts;
            bool inRocket = ActiveWorldIsRocketInterior();
            int noMaterial = 0;
            int rocket = 0;
            int notPlaceable = 0;
            for (int i = 0; i < resolved.Count; i++)
            {
                ResolvedPart r = resolved[i];
                PlanPart p = new PlanPart
                {
                    Resolved = r,
                    Def = r.Def,
                    Layer = r.Layer,
                    X = r.Part.X,
                    Y = r.Part.Y,
                    Orientation = r.Part.Orientation,
                    Cells = r.Cells,
                    Mask = r.Part.Connections & 15,
                    Available = room != null ? r.Def != null : r.CanPlace,
                    ShowIcon = r.MayShow && r.Def != null && !r.Def.isUtility && r.Layer == BlueprintLayer.Buildings,
                };
                if (!p.Available)
                {
                    p.Reason = ReasonOf(r.Availability);
                }
                else if (room == null)
                {
                    p.Materials = BlueprintTransforms.MaterialsForPlacement(r, request.Materials, out bool _);
                    if (!MaterialsUsable(p.Materials))
                    {
                        p.Available = false;
                        p.Reason = PlacementReason.NoMaterial;
                        noMaterial++;
                    }
                    else if (!RocketRuleOk(p.Def, inRocket))
                    {
                        p.Available = false;
                        p.Reason = PlacementReason.RocketInterior;
                        rocket++;
                    }
                    else if (p.Def.ObjectLayer == ObjectLayer.Gantry || p.Def.BuildLocationRule == BuildLocationRule.BelowRocketCeiling)
                    {
                        // Their placement checks dereference the preview object, which placement does not have.
                        p.Available = false;
                        p.Reason = PlacementReason.NotBuildable;
                        notPlaceable++;
                    }
                }
                if (p.Available)
                {
                    Database.BuildingFacadeResource facade = BlueprintGame.OwnedFacade(r.Part.Facade, p.Def);
                    p.FacadeId = facade != null ? facade.Id : null;
                    p.IsUtility = p.Def.isUtility && p.Def.TileLayer != ObjectLayer.NumLayers;
                    p.UtilityKey = p.IsUtility ? (int)p.Def.TileLayer : -1;
                    KPrefabID id = p.Def.BuildingComplete != null ? p.Def.BuildingComplete.GetComponent<KPrefabID>() : null;
                    p.UniquePerWorld = id != null && id.HasTag(GameTags.UniquePerWorld);
                    if (request.ApplySettings && !request.OutlineOnly)
                    {
                        p.Settings = PendingSettings.ForSite(r.Part.Settings, p.Def);
                    }
                    PreparePorts(p);
                }
                Parts.Add(p);
            }
            // Build order: tiles first so the buildings standing on them see planned foundations, then bottom to top.
            Parts.Sort((a, b) =>
            {
                int c = ((int)a.Layer).CompareTo((int)b.Layer);
                if (c != 0)
                {
                    return c;
                }
                c = a.Y.CompareTo(b.Y);
                return c != 0 ? c : a.X.CompareTo(b.X);
            });
            for (int i = 0; i < Parts.Count; i++)
            {
                PlanPart p = Parts[i];
                if (p.Available && p.IsUtility)
                {
                    utilityAt[UtilityKey(p.UtilityKey, p.X, p.Y)] = i;
                }
            }
            foreach (AvailabilityLine line in analysis.Availability)
            {
                FixedReasons.Add(new PlacementReasonLine { Reason = ReasonOf(line.Kind), Text = line.Text, Parts = line.Parts.Count });
            }
            if (noMaterial > 0)
            {
                FixedReasons.Add(new PlacementReasonLine { Reason = PlacementReason.NoMaterial, Text = PlacementText.ReasonNoMaterial, Parts = noMaterial });
            }
            if (rocket > 0)
            {
                FixedReasons.Add(new PlacementReasonLine { Reason = PlacementReason.RocketInterior, Text = PlacementText.ReasonRocketInterior, Parts = rocket });
            }
            if (notPlaceable > 0)
            {
                FixedReasons.Add(new PlacementReasonLine { Reason = PlacementReason.NotBuildable, Text = PlacementText.ReasonNotPlaceable, Parts = notPlaceable });
            }
        }

        private static bool ActiveWorldIsRocketInterior()
        {
            return ClusterManager.Instance != null && ClusterManager.Instance.activeWorld != null
                && ClusterManager.Instance.activeWorld.IsModuleInterior;
        }

        /// <summary>PlanScreen.GetBuildableStateForDef's rocket rules (tags on the complete prefab).</summary>
        private static bool RocketRuleOk(BuildingDef def, bool inRocket)
        {
            KPrefabID id = def.BuildingComplete != null ? def.BuildingComplete.GetComponent<KPrefabID>() : null;
            if (id == null)
            {
                return true;
            }
            if (id.HasTag(GameTags.RocketInteriorBuilding) && !inRocket)
            {
                return false;
            }
            return !(id.HasTag(GameTags.NotRocketInteriorBuilding) && inRocket);
        }

        /// <summary>BuildingDef.Instantiate asserts the first ingredient is an element; the others must exist here.</summary>
        private static bool MaterialsUsable(Tag[] materials)
        {
            if (materials == null || materials.Length == 0 || ElementLoader.GetElement(materials[0]) == null)
            {
                return false;
            }
            for (int i = 1; i < materials.Length; i++)
            {
                if (!materials[i].IsValid || (ElementLoader.GetElement(materials[i]) == null && Assets.TryGetPrefab(materials[i]) == null))
                {
                    return false;
                }
            }
            return true;
        }

        private static PlacementReason ReasonOf(PartAvailability kind)
        {
            switch (kind)
            {
                case PartAvailability.Unresearched:
                    return PlacementReason.NotResearched;
                case PartAvailability.DlcNotOwned:
                case PartAvailability.DlcNotActive:
                    return PlacementReason.NeedsDlc;
                case PartAvailability.ModMissing:
                    return PlacementReason.MissingMod;
                default:
                    return PlacementReason.NotBuildable;
            }
        }

        /// <summary>
        /// The port cells BuildingDef.IsValidPlaceLocation checks only when it is given a source object (power ports
        /// on WireConnectors, conduit ports on the conduit's connection layer, wire bridge ends). Placement passes no
        /// source object, as the game's own utility tool and Reconstructable do, so these are checked here with the
        /// same rule ("any object there" = overlap).
        /// </summary>
        private static void PreparePorts(PlanPart p)
        {
            List<PortCheck> ports = new List<PortCheck>();
            List<CellOffset> same = new List<CellOffset>();
            CellOffset[] placement = p.Def.PlacementOffsets;
            if (placement != null)
            {
                foreach (CellOffset o in placement)
                {
                    same.Add(Rotatable.GetRotatedCellOffset(o, p.Orientation));
                }
            }
            if (!p.IsUtility)
            {
                foreach (DefPort port in BlueprintGame.PortsOf(p.Def))
                {
                    CellOffset offset = Rotatable.GetRotatedCellOffset(port.Offset, p.Orientation);
                    switch (port.Kind)
                    {
                        case PortKind.PowerIn:
                        case PortKind.PowerOut:
                            ports.Add(new PortCheck { Offset = offset, Layer = (int)ObjectLayer.WireConnectors, Reason = STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_WIRECONNECTORS_OVERLAP });
                            break;
                        case PortKind.ConduitIn:
                        case PortKind.ConduitOut:
                            if (port.Conduit != ConduitType.None)
                            {
                                ports.Add(new PortCheck { Offset = offset, Layer = (int)Grid.GetObjectLayerForConduitType(port.Conduit), Reason = ConduitOverlap(port.Conduit) });
                                same.Add(offset);
                            }
                            break;
                        case PortKind.LogicIn:
                        case PortKind.LogicOut:
                            same.Add(offset);
                            break;
                    }
                }
                BuildLocationRule rule = p.Def.BuildLocationRule;
                if ((rule == BuildLocationRule.WireBridge || rule == BuildLocationRule.HighWattBridgeTile || rule == BuildLocationRule.LogicBridge)
                    && p.Def.BuildingComplete != null)
                {
                    UtilityNetworkLink link = p.Def.BuildingComplete.GetComponent<UtilityNetworkLink>();
                    if (link != null)
                    {
                        CellOffset a = Rotatable.GetRotatedCellOffset(link.link1, p.Orientation);
                        CellOffset b = Rotatable.GetRotatedCellOffset(link.link2, p.Orientation);
                        same.Add(a);
                        same.Add(b);
                        if (rule != BuildLocationRule.LogicBridge)
                        {
                            ports.Add(new PortCheck { Offset = a, Layer = (int)ObjectLayer.WireConnectors, Reason = STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_WIRECONNECTORS_OVERLAP });
                            ports.Add(new PortCheck { Offset = b, Layer = (int)ObjectLayer.WireConnectors, Reason = STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_WIRECONNECTORS_OVERLAP });
                        }
                    }
                }
            }
            p.Ports = ports.ToArray();
            p.SameOffsets = same.ToArray();
        }

        private static string ConduitOverlap(ConduitType type)
        {
            switch (type)
            {
                case ConduitType.Gas:
                    return STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_GASPORTS_OVERLAP;
                case ConduitType.Liquid:
                    return STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_LIQUIDPORTS_OVERLAP;
                default:
                    return STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_SOLIDPORTS_OVERLAP;
            }
        }

        /// <summary>Cells of the box that were open in the original (no tile part of any layer, no saved natural
        /// solid): "dig out its open space" digs only these, so rock the layout was built against stays.</summary>
        private void FindOpenSpace(Blueprint source, bool mirrored)
        {
            int w = source.Width;
            int h = source.Height;
            bool[] closed = new bool[w * h];
            foreach (ResolvedPart r in BlueprintAnalysis.For(source).Parts)
            {
                if (r.Layer != BlueprintLayer.Tiles || r.Cells == null)
                {
                    continue;
                }
                foreach (Vector2I c in r.Cells)
                {
                    if (c.x >= 0 && c.y >= 0 && c.x < w && c.y < h)
                    {
                        closed[c.y * w + c.x] = true;
                    }
                }
            }
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (closed[y * w + x])
                    {
                        continue;
                    }
                    string context = source.ContextAt(x, y);
                    if (context != null)
                    {
                        Element element = ElementLoader.GetElement(new Tag(context));
                        if (element != null && element.IsSolid)
                        {
                            continue;
                        }
                    }
                    openSpace.Add(new Vector2I(mirrored ? w - 1 - x : x, y));
                }
            }
        }

        private static int UtilityKey(int layer, int x, int y)
        {
            return (layer << 16) | ((y & 0xFF) << 8) | (x & 0xFF);
        }

        // ---- Evaluation ----------------------------------------------------------------------------------

        /// <summary>The origin (blueprint cell 0,0) for a cursor cell: the cursor sits on the blueprint's centre cell, or where it took hold of it.</summary>
        public void OriginFor(int cursorCell, out int ox, out int oy)
        {
            Grid.CellToXY(cursorCell, out int cx, out int cy);
            ox = cx - grab.x;
            oy = cy - grab.y;
        }

        /// <summary>Works out every part's outcome at origin (ox, oy) against the current world.</summary>
        public void Evaluate(int ox, int oy)
        {
            OriginX = ox;
            OriginY = oy;
            CountPlace = 0;
            CountAlready = 0;
            CountBlocked = 0;
            CountUnavailable = 0;
            DigCells.Clear();
            OpenDigCells.Clear();
            covered.Clear();
            int activeWorld = ClusterManager.Instance != null ? ClusterManager.Instance.activeWorldId : -1;
            for (int i = 0; i < Parts.Count; i++)
            {
                PlanPart p = Parts[i];
                p.Existing = null;
                p.FailReason = null;
                p.WorldCell = Grid.InvalidCell;
                if (!p.Available)
                {
                    p.Outcome = PartOutcome.Unavailable;
                    CountUnavailable++;
                    continue;
                }
                int x = ox + p.X;
                int y = oy + p.Y;
                if (x < 0 || y < 0 || x >= Grid.WidthInCells || y >= Grid.HeightInCells)
                {
                    Block(p, STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_INVALID_CELL);
                    continue;
                }
                int cell = Grid.XYToCell(x, y);
                p.WorldCell = cell;
                if (OutlineOnly)
                {
                    // Outline only: nothing is ordered, so only the world boundary matters.
                    if (Grid.WorldIdx[cell] != activeWorld)
                    {
                        Block(p, STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_INVALID_CELL);
                    }
                    else
                    {
                        p.Outcome = PartOutcome.Place;
                        CountPlace++;
                    }
                    continue;
                }
                try
                {
                    EvaluatePart(p, cell, activeWorld);
                }
                catch (Exception e)
                {
                    WarnOnce("EvaluatePart." + p.Def.PrefabID, e);
                    p.Outcome = PartOutcome.Blocked;
                    p.FailReason = STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_INVALID_CELL;
                }
                switch (p.Outcome)
                {
                    case PartOutcome.Place:
                        CountPlace++;
                        AddSiteDigs(p, ox, oy);
                        break;
                    case PartOutcome.Replace:
                        CountPlace++;
                        break;
                    case PartOutcome.Already:
                    case PartOutcome.Join:
                        CountAlready++;
                        break;
                    default:
                        CountBlocked++;
                        break;
                }
            }
            if (DigOpenSpace)
            {
                foreach (Vector2I v in openSpace)
                {
                    int x = ox + v.x;
                    int y = oy + v.y;
                    if (x < 0 || y < 0 || x >= Grid.WidthInCells || y >= Grid.HeightInCells)
                    {
                        continue;
                    }
                    int cell = Grid.XYToCell(x, y);
                    if (Grid.WorldIdx[cell] != activeWorld || covered.Contains(cell) || !Grid.IsVisible(cell)
                        || Grid.Objects[cell, (int)ObjectLayer.DigPlacer] != null || !NaturalSolid(cell))
                    {
                        continue;
                    }
                    OpenDigCells.Add(cell);
                    DigCells.Add(cell);
                }
            }
        }

        private void Block(PlanPart p, string reason)
        {
            p.Outcome = PartOutcome.Blocked;
            p.FailReason = reason;
            CountBlocked++;
        }

        private void EvaluatePart(PlanPart p, int cell, int activeWorld)
        {
            BuildingDef def = p.Def;
            string reason;
            if (room != null)
            {
                p.FailReason = InTheWay(p, cell);
                p.Outcome = p.FailReason == null ? PartOutcome.Place : PartOutcome.Blocked;
                return;
            }
            if (p.IsUtility)
            {
                // BaseUtilityBuildTool.BuildPath: a utility already in the cell (finished or planned) is kept.
                GameObject existing = Grid.Objects[cell, p.UtilityKey];
                if (existing != null)
                {
                    Building b = existing.GetComponent<Building>();
                    if (b != null && b.Def == def && existing.GetComponent<KAnimGraphTileVisualizer>() != null)
                    {
                        p.Outcome = PartOutcome.Join;
                        p.Existing = existing;
                    }
                    else
                    {
                        p.Outcome = PartOutcome.Blocked;
                        p.FailReason = STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_OCCUPIED;
                    }
                    return;
                }
                if (def.IsValidPlaceLocation(null, cell, Orientation.Neutral, false, out reason, true))
                {
                    p.Outcome = PartOutcome.Place;
                }
                else
                {
                    p.Outcome = PartOutcome.Blocked;
                    p.FailReason = reason;
                }
                return;
            }
            if (FindSame(p, cell, out GameObject same))
            {
                p.Outcome = PartOutcome.Already;
                p.Existing = same;
                return;
            }
            if (def.IsValidPlaceLocation(null, cell, p.Orientation, false, out reason, true))
            {
                if (PortsClear(p, cell, out string portReason))
                {
                    p.Outcome = PartOutcome.Place;
                    return;
                }
                reason = portReason;
            }
            if (CanReplace(p, cell, activeWorld))
            {
                p.Outcome = PartOutcome.Replace;
                return;
            }
            p.Outcome = PartOutcome.Blocked;
            p.FailReason = reason ?? STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_OCCUPIED;
        }

        /// <summary>In the edit room: why the part cannot go there, or null.</summary>
        private string InTheWay(PlanPart p, int cell)
        {
            foreach (CellOffset placed in p.Def.PlacementOffsets)
            {
                int c = Grid.OffsetCell(cell, Rotatable.GetRotatedCellOffset(placed, p.Orientation));
                if (!room.Holds(c))
                {
                    return STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_INVALID_CELL;
                }
                if (Grid.Objects[c, (int)p.Def.ObjectLayer] != null
                    || (p.Def.TileLayer != ObjectLayer.NumLayers && Grid.Objects[c, (int)p.Def.TileLayer] != null))
                {
                    return STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_OCCUPIED;
                }
            }
            return PortsClear(p, cell, out string reason) ? null : reason;
        }

        /// <summary>The same def, origin and orientation already there (finished, site or replacement site).</summary>
        private static bool FindSame(PlanPart p, int cell, out GameObject found)
        {
            found = null;
            BuildingDef def = p.Def;
            int layer = (int)def.ObjectLayer;
            for (int i = 0; i < p.SameOffsets.Length; i++)
            {
                int c = Grid.OffsetCell(cell, p.SameOffsets[i]);
                if (Grid.IsValidCell(c) && IsSame(Grid.Objects[c, layer], def, cell, p.Orientation))
                {
                    found = Grid.Objects[c, layer];
                    return true;
                }
            }
            if (def.ReplacementLayer != ObjectLayer.NumLayers && IsSame(Grid.Objects[cell, (int)def.ReplacementLayer], def, cell, p.Orientation))
            {
                found = Grid.Objects[cell, (int)def.ReplacementLayer];
                return true;
            }
            return false;
        }

        private static bool IsSame(GameObject go, BuildingDef def, int cell, Orientation orientation)
        {
            if (go == null)
            {
                return false;
            }
            Building b = go.GetComponent<Building>();
            return b != null && b.Def == def && b.GetCell() == cell && b.Orientation == orientation;
        }

        private static bool PortsClear(PlanPart p, int cell, out string reason)
        {
            reason = null;
            for (int i = 0; i < p.Ports.Length; i++)
            {
                int c = Grid.OffsetCell(cell, p.Ports[i].Offset);
                if (!Grid.IsValidCell(c))
                {
                    reason = STRINGS.UI.TOOLTIPS.HELP_BUILDLOCATION_INVALID_CELL;
                    return false;
                }
                if (Grid.Objects[c, p.Ports[i].Layer] != null)
                {
                    reason = p.Ports[i].Reason;
                    return false;
                }
            }
            return true;
        }

        /// <summary>BuildTool.TryBuild's replacement test (a tile piece over a different replaceable building), with
        /// one difference: the same building in another material is "already there", never replaced.</summary>
        private static bool CanReplace(PlanPart p, int cell, int activeWorld)
        {
            BuildingDef def = p.Def;
            if (def.ReplacementLayer == ObjectLayer.NumLayers)
            {
                return false;
            }
            GameObject candidate = def.GetReplacementCandidate(cell);
            if (candidate == null)
            {
                return false;
            }
            for (int i = 0; i < p.SameOffsets.Length && i < def.PlacementOffsets.Length; i++)
            {
                int c = Grid.OffsetCell(cell, p.SameOffsets[i]);
                if (!Grid.IsValidCell(c) || Grid.WorldIdx[c] != activeWorld || def.IsReplacementLayerOccupied(c))
                {
                    return false;
                }
            }
            BuildingComplete complete = candidate.GetComponent<BuildingComplete>();
            if (complete == null || complete.Def == def || !complete.Def.Replaceable || !def.CanReplace(candidate))
            {
                return false;
            }
            return def.IsValidPlaceLocation(null, cell, p.Orientation, true, out string _);
        }

        private void AddSiteDigs(PlanPart p, int ox, int oy)
        {
            bool backwall = p.Def.ObjectLayer == ObjectLayer.Backwall;
            for (int i = 0; i < p.Cells.Length; i++)
            {
                int x = ox + p.Cells[i].x;
                int y = oy + p.Cells[i].y;
                if (x < 0 || y < 0 || x >= Grid.WidthInCells || y >= Grid.HeightInCells)
                {
                    continue;
                }
                int c = Grid.XYToCell(x, y);
                covered.Add(c);
                // Constructable.IsCellDigRequired: solid natural cells, and natural backwall under a backwall part.
                if (NaturalSolid(c) || (backwall && BackwallManager.HasBackwall(c)))
                {
                    DigCells.Add(c);
                }
            }
        }

        /// <summary>A natural solid cell a dig order can clear (Diggable.IsDiggable without falling ground, never neutronium).</summary>
        public static bool NaturalSolid(int cell)
        {
            return Grid.Solid[cell] && !Grid.Foundation[cell] && Grid.Element[cell].id != SimHashes.Unobtanium;
        }

        /// <summary>The saved joins of a utility part kept only toward neighbours that are placed or kept, so a
        /// pipe never points at a cell where its blueprint neighbour was left out.</summary>
        public int FinalMask(PlanPart p)
        {
            int m = 0;
            if ((p.Mask & (int)UtilityConnections.Left) != 0 && Connected(p.UtilityKey, p.X - 1, p.Y))
            {
                m |= (int)UtilityConnections.Left;
            }
            if ((p.Mask & (int)UtilityConnections.Right) != 0 && Connected(p.UtilityKey, p.X + 1, p.Y))
            {
                m |= (int)UtilityConnections.Right;
            }
            if ((p.Mask & (int)UtilityConnections.Up) != 0 && Connected(p.UtilityKey, p.X, p.Y + 1))
            {
                m |= (int)UtilityConnections.Up;
            }
            if ((p.Mask & (int)UtilityConnections.Down) != 0 && Connected(p.UtilityKey, p.X, p.Y - 1))
            {
                m |= (int)UtilityConnections.Down;
            }
            return m;
        }

        private bool Connected(int layer, int x, int y)
        {
            if (x < 0 || y < 0 || x > 255 || y > 255 || !utilityAt.TryGetValue(UtilityKey(layer, x, y), out int index))
            {
                return false;
            }
            PartOutcome o = Parts[index].Outcome;
            return o == PartOutcome.Place || o == PartOutcome.Join;
        }

        /// <summary>The part covering a world cell after the last evaluation, preferring a blocked one (for the
        /// hover card's reason line); null when none.</summary>
        public PlanPart PartAtWorldCell(int cell)
        {
            Grid.CellToXY(cell, out int wx, out int wy);
            int lx = wx - OriginX;
            int ly = wy - OriginY;
            if (lx < 0 || ly < 0 || lx >= Width || ly >= Height)
            {
                return null;
            }
            PlanPart best = null;
            for (int i = 0; i < Parts.Count; i++)
            {
                PlanPart p = Parts[i];
                Vector2I[] cells = p.Cells;
                for (int j = 0; j < cells.Length; j++)
                {
                    if (cells[j].x == lx && cells[j].y == ly)
                    {
                        if (p.Outcome == PartOutcome.Blocked)
                        {
                            return p;
                        }
                        best = best ?? p;
                    }
                }
            }
            return best;
        }

        /// <summary>Layers that hold at least one placeable part (for the result's LayersPlaced).</summary>
        public byte LayersWith(PartOutcome a, PartOutcome b)
        {
            byte mask = 0;
            foreach (PlanPart p in Parts)
            {
                if (p.Outcome == a || p.Outcome == b)
                {
                    mask |= BlueprintLayers.Bit(p.Layer);
                }
            }
            return mask;
        }

        internal static void WarnOnce(string key, Exception e)
        {
            Log.WarnOnce("Blueprints.Placement." + key, e);
        }
    }
}
