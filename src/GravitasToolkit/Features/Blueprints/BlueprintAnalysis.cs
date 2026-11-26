using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.Blueprints
{
    /// <summary>Whether a part can be built in the current colony, and if not, why.</summary>
    public enum PartAvailability : byte
    {
        Ok,
        /// <summary>Its research is not done (never in sandbox or debug instant build, as in the build menu).</summary>
        Unresearched,
        /// <summary>Content from a DLC this player does not have. Shown as "Unavailable building", never named or drawn.</summary>
        DlcNotOwned,
        /// <summary>Content from a DLC not active in this colony. Shown as "Unavailable building", never named or drawn.</summary>
        DlcNotActive,
        /// <summary>No such building here and no DLC claims it: a mod that is not installed. Shown with its stored name.</summary>
        ModMissing,
        /// <summary>The building exists but is deprecated or debug-only.</summary>
        NotBuildable,
    }

    /// <summary>A part resolved against the running game.</summary>
    public sealed class ResolvedPart
    {
        public int Index;

        public BlueprintPart Part;

        /// <summary>Null when this game has no such building.</summary>
        public BuildingDef Def;

        public BlueprintLayer Layer;

        public PartAvailability Availability;

        /// <summary>Tech name when <see cref="Availability"/> is Unresearched.</summary>
        public string TechName;

        /// <summary>Name to show: the building's name, the stored name of a missing mod part, or "Unavailable building".</summary>
        public string DisplayName;

        /// <summary>Blueprint-local cells of the footprint.</summary>
        public Vector2I[] Cells;

        public bool CanPlace => Availability == PartAvailability.Ok;

        /// <summary>True when the part may be named and drawn with its own art (not DLC content missing here).</summary>
        public bool MayShow => Availability != PartAvailability.DlcNotOwned && Availability != PartAvailability.DlcNotActive;
    }

    /// <summary>A pipe, rail, wire or automation network, worked out from the saved connection masks; bridges join
    /// the networks at their two ends.</summary>
    public sealed class UtilityNetwork
    {
        public int Id;

        public BlueprintLayer Layer;

        public readonly List<int> Parts = new List<int>();

        public readonly List<Vector2I> Cells = new List<Vector2I>();

        /// <summary>What it carried when saved: an element or item tag name, "" when empty, null when not recorded.</summary>
        public string Carried;

        public readonly List<EdgePort> EdgePorts = new List<EdgePort>();
    }

    /// <summary>A power circuit (one wire network) with its members' nominal figures.</summary>
    public sealed class Circuit
    {
        public UtilityNetwork Network;

        /// <summary>Consumers at full speed (EnergyConsumptionWhenActive), without intermittent ones.</summary>
        public float ConsumersW;

        /// <summary>Consumers that draw only while moving (doors); not in <see cref="ConsumersW"/>.</summary>
        public float IntermittentW;

        public float GeneratorsW;

        public float BatteriesJ;

        /// <summary>What transformers fed from this circuit draw (capped at their rating and at what their output side needs).</summary>
        public float TransformerInW;

        /// <summary>What transformers can supply into this circuit (their rating).</summary>
        public float TransformerOutW;

        /// <summary>Lowest wire or wire-bridge rating on the circuit; +infinity when it has no wire.</summary>
        public float WireLimitW = float.PositiveInfinity;

        /// <summary>A wire of this circuit crosses the blueprint's edge (power from outside is possible).</summary>
        public bool FromOutside;

        public readonly List<int> Members = new List<int>();

        public float LoadW => ConsumersW + TransformerInW;

        public bool Overloaded => LoadW > WireLimitW;

        /// <summary>Power the circuit needs from outside the blueprint (0 when it makes enough).</summary>
        public float NeedW => Mathf.Max(0f, LoadW - GeneratorsW - TransformerOutW);
    }

    /// <summary>A continuous element flow at full speed: negative is used, positive is made.</summary>
    public sealed class FlowRow
    {
        public string Element;

        public float KgPerSecond;
    }

    /// <summary>A per-use flow (a toilet). When something in the blueprint turns its output back into its input,
    /// it is one row for the loop.</summary>
    public sealed class PerUseRow
    {
        public string PrefabId;

        public string Name;

        public int Count;

        public string InElement;

        public float InKg;

        public string OutElement;

        public float OutKg;

        public bool FormsLoop;
    }

    /// <summary>Nominal needs and makes of the whole blueprint. Not a simulation: every building at full speed.</summary>
    public sealed class FlowSummary
    {
        public float PowerUsedW;

        public float PowerIntermittentW;

        public float PowerMadeW;

        public float BatteryJ;

        /// <summary>Exhaust plus self heat at full speed, in kDTU/s.</summary>
        public float HeatKDTUPerSecond;

        /// <summary>Continuous flows, uses first (most used first), then makes; per-use elements left out.</summary>
        public readonly List<FlowRow> Elements = new List<FlowRow>();

        public readonly List<PerUseRow> PerUse = new List<PerUseRow>();

        public readonly List<Circuit> Circuits = new List<Circuit>();

        /// <summary>Consumers and generators whose power port has no wire in the blueprint.</summary>
        public readonly List<int> Unwired = new List<int>();

        /// <summary>Parts left out because this game does not have them (missing mod or DLC).</summary>
        public int SkippedParts;

        public float NetPowerW => PowerMadeW - PowerUsedW;
    }

    /// <summary>One line of "Can't build here yet".</summary>
    public sealed class AvailabilityLine
    {
        public PartAvailability Kind;

        public string Text;

        public readonly List<int> Parts = new List<int>();
    }

    /// <summary>One saved material of the parts in a layer selection.</summary>
    public sealed class MaterialRow
    {
        /// <summary>The material name as saved.</summary>
        public string Saved;

        /// <summary>Resolved tag; invalid when this game has no such material.</summary>
        public Tag Tag;

        public bool Known;

        public bool Discovered;

        /// <summary>Name to show; null when unknown or undiscovered (never named, the UI says "Unknown material").</summary>
        public string DisplayName;

        public float Kg;

        public float Stock;

        public readonly List<int> Parts = new List<int>();

        /// <summary>The recipe categories its uses ask for; more than one means only their common materials can replace it.</summary>
        public readonly List<string> Categories = new List<string>();

        public bool MixedCategories => Categories.Count > 1;

        /// <summary>The best-stocked valid replacement when the colony has none of the saved material, or it is unknown
        /// or undiscovered; invalid when no replacement is needed or none exists.</summary>
        public Tag AutoSubstitute = Tag.Invalid;
    }

    /// <summary>A valid replacement material with the colony's stock.</summary>
    public struct SubstituteOption
    {
        public Tag Tag;

        public string DisplayName;

        public float Stock;
    }

    /// <summary>Can the selected layers be mirrored left-right, and which buildings prevent it.</summary>
    public sealed class MirrorReport
    {
        public bool Feasible;

        /// <summary>Distinct names of the buildings that block it.</summary>
        public readonly List<string> BlockingNames = new List<string>();

        public readonly List<int> BlockingParts = new List<int>();
    }

    /// <summary>
    /// Derived data of a blueprint against the running game: resolved parts, networks, circuits, flows,
    /// availability, materials and mirroring. Never stored in the file. Built once per blueprint revision
    /// (<see cref="For"/>), each section lazily; availability and stock depend on the colony, so call
    /// <see cref="Recheck"/> when research or DLC state may have changed (opening the viewer). Main thread only.
    /// </summary>
    public sealed class BlueprintAnalysis
    {
        private readonly Blueprint blueprint;
        private readonly int revision;
        private ResolvedPart[] parts;
        private List<UtilityNetwork> networks;
        private int[][] networkGrid;
        private FlowSummary flows;
        private List<AvailabilityLine> availability;
        private Dictionary<int, List<int>> partsByCell;
        private static readonly List<int> NoParts = new List<int>();

        private BlueprintAnalysis(Blueprint bp)
        {
            blueprint = bp;
            revision = bp.Revision;
        }

        /// <summary>The analysis of <paramref name="bp"/>, cached on it until it changes (<see cref="Blueprint.Touch"/>).</summary>
        public static BlueprintAnalysis For(Blueprint bp)
        {
            if (bp.AnalysisCache is BlueprintAnalysis cached && cached.revision == bp.Revision)
            {
                return cached;
            }
            BlueprintAnalysis analysis = new BlueprintAnalysis(bp);
            bp.AnalysisCache = analysis;
            return analysis;
        }

        public Blueprint Blueprint => blueprint;

        /// <summary>Re-reads research and DLC state (and so availability, flows and materials) on next use.</summary>
        public void Recheck()
        {
            parts = null;
            flows = null;
            availability = null;
        }

        // ---- Parts -----------------------------------------------------------------------------------

        public IReadOnlyList<ResolvedPart> Parts
        {
            get
            {
                if (parts == null)
                {
                    ResolveParts();
                }
                return parts;
            }
        }

        private void ResolveParts()
        {
            bool researchIgnored = BlueprintGame.ResearchIgnored;
            Dictionary<string, string> techByDef = new Dictionary<string, string>();
            ResolvedPart[] result = new ResolvedPart[blueprint.Parts.Count];
            List<Vector2I> cells = new List<Vector2I>(8);
            for (int i = 0; i < result.Length; i++)
            {
                BlueprintPart part = blueprint.Parts[i];
                ResolvedPart r = new ResolvedPart { Index = i, Part = part, Def = BlueprintGame.Def(part.PrefabId) };
                if (r.Def == null)
                {
                    r.Availability = part.Dlc != null && part.Dlc.Length > 0 && !DlcManager.IsAllContentSubscribed(part.Dlc)
                        ? PartAvailability.DlcNotOwned : PartAvailability.ModMissing;
                    r.Layer = part.StoredLayer ?? BlueprintLayer.Buildings;
                }
                else
                {
                    r.Layer = BlueprintLayers.Of(r.Def) ?? part.StoredLayer ?? BlueprintLayer.Buildings;
                    if (Game.Instance != null && !Game.IsCorrectDlcActiveForCurrentSave(r.Def))
                    {
                        r.Availability = PartAvailability.DlcNotActive;
                    }
                    else if (r.Def.Deprecated || (r.Def.DebugOnly && (Game.Instance == null || !Game.Instance.DebugOnlyBuildingsAllowed)))
                    {
                        r.Availability = PartAvailability.NotBuildable;
                    }
                    else if (!researchIgnored)
                    {
                        // IsTechItemComplete scans every tech item: once per building type, not per part.
                        if (!techByDef.TryGetValue(r.Def.PrefabID, out string techName))
                        {
                            techName = null;
                            if (!Db.Get().TechItems.IsTechItemComplete(r.Def.PrefabID))
                            {
                                Tech tech = Db.Get().TechItems.GetTechFromItemID(r.Def.PrefabID);
                                techName = tech != null ? STRINGS.UI.StripLinkFormatting(tech.Name) : string.Empty;
                            }
                            techByDef[r.Def.PrefabID] = techName;
                        }
                        if (techName != null)
                        {
                            r.Availability = PartAvailability.Unresearched;
                            r.TechName = techName;
                        }
                    }
                }
                switch (r.Availability)
                {
                    case PartAvailability.DlcNotOwned:
                    case PartAvailability.DlcNotActive:
                        r.DisplayName = BlueprintsText.UnavailableBuilding;
                        break;
                    case PartAvailability.ModMissing:
                        r.DisplayName = string.IsNullOrEmpty(part.Name) ? BlueprintsText.UnknownBuilding : STRINGS.UI.StripLinkFormatting(part.Name);
                        break;
                    default:
                        r.DisplayName = STRINGS.UI.StripLinkFormatting(r.Def.Name);
                        break;
                }
                cells.Clear();
                BlueprintGame.Footprint(part, r.Def, cells);
                r.Cells = cells.ToArray();
                result[i] = r;
            }
            parts = result;
        }

        /// <summary>Indices of the parts covering a cell, in file order (empty list when none). Built once.</summary>
        public IReadOnlyList<int> PartsAt(int x, int y)
        {
            if (partsByCell == null)
            {
                partsByCell = new Dictionary<int, List<int>>();
                foreach (ResolvedPart r in Parts)
                {
                    foreach (Vector2I c in r.Cells)
                    {
                        int key = c.y * blueprint.Width + c.x;
                        if (c.x < 0 || c.y < 0 || c.x >= blueprint.Width || c.y >= blueprint.Height)
                        {
                            continue;
                        }
                        if (!partsByCell.TryGetValue(key, out List<int> list))
                        {
                            list = new List<int>(2);
                            partsByCell[key] = list;
                        }
                        list.Add(r.Index);
                    }
                }
            }
            return partsByCell.TryGetValue(y * blueprint.Width + x, out List<int> found) && x >= 0 && x < blueprint.Width ? found : NoParts;
        }

        /// <summary>Part counts per layer (index = (int)BlueprintLayer).</summary>
        public int[] CountByLayer()
        {
            int[] counts = new int[BlueprintLayers.Count];
            foreach (ResolvedPart r in Parts)
            {
                counts[(int)r.Layer]++;
            }
            return counts;
        }

        /// <summary>Mask of the layers that hold at least one part.</summary>
        public byte PresentLayers()
        {
            byte mask = 0;
            foreach (ResolvedPart r in Parts)
            {
                mask |= BlueprintLayers.Bit(r.Layer);
            }
            return mask;
        }

        // ---- Networks --------------------------------------------------------------------------------

        public IReadOnlyList<UtilityNetwork> Networks
        {
            get
            {
                if (networks == null)
                {
                    BuildNetworks();
                }
                return networks;
            }
        }

        /// <summary>The network of a layer at a cell, or null.</summary>
        public UtilityNetwork NetworkAt(BlueprintLayer layer, int x, int y)
        {
            if (networks == null)
            {
                BuildNetworks();
            }
            int[] grid = networkGrid[(int)layer];
            if (grid == null || x < 0 || y < 0 || x >= blueprint.Width || y >= blueprint.Height)
            {
                return null;
            }
            int id = grid[y * blueprint.Width + x];
            return id >= 0 ? networks[id] : null;
        }

        private void BuildNetworks()
        {
            int w = blueprint.Width;
            int h = blueprint.Height;
            networkGrid = new int[BlueprintLayers.Count][];
            List<UtilityNetwork> result = new List<UtilityNetwork>();
            IReadOnlyList<ResolvedPart> all = Parts;
            int[][] segment = new int[BlueprintLayers.Count][];
            foreach (ResolvedPart r in all)
            {
                if (!BlueprintLayers.IsNetworked(r.Layer) || !IsSegment(r))
                {
                    continue;
                }
                int[] grid = segment[(int)r.Layer];
                if (grid == null)
                {
                    grid = NewGrid(w * h);
                    segment[(int)r.Layer] = grid;
                }
                if (r.Part.X >= 0 && r.Part.Y >= 0 && r.Part.X < w && r.Part.Y < h)
                {
                    grid[r.Part.Y * w + r.Part.X] = r.Index;
                }
            }
            for (int layer = 0; layer < BlueprintLayers.Count; layer++)
            {
                int[] grid = segment[layer];
                if (grid == null)
                {
                    continue;
                }
                int[] parent = NewGrid(w * h);
                for (int cell = 0; cell < grid.Length; cell++)
                {
                    if (grid[cell] < 0)
                    {
                        continue;
                    }
                    parent[cell] = cell;
                }
                for (int cell = 0; cell < grid.Length; cell++)
                {
                    if (grid[cell] < 0)
                    {
                        continue;
                    }
                    int mask = blueprint.Parts[grid[cell]].Connections;
                    int x = cell % w;
                    if ((mask & (int)UtilityConnections.Right) != 0 && x + 1 < w && grid[cell + 1] >= 0
                        && (blueprint.Parts[grid[cell + 1]].Connections & (int)UtilityConnections.Left) != 0)
                    {
                        Union(parent, cell, cell + 1);
                    }
                    if ((mask & (int)UtilityConnections.Up) != 0 && cell + w < grid.Length && grid[cell + w] >= 0
                        && (blueprint.Parts[grid[cell + w]].Connections & (int)UtilityConnections.Down) != 0)
                    {
                        Union(parent, cell, cell + w);
                    }
                }
                // Bridges join the networks at their two ends.
                foreach (ResolvedPart r in all)
                {
                    if ((int)r.Layer != layer || IsSegment(r) || r.Def == null)
                    {
                        continue;
                    }
                    DefFacts facts = DefFacts.Of(r.Def);
                    if (!facts.IsBridge)
                    {
                        continue;
                    }
                    int a = LocalCell(r.Part, facts.BridgeEndA, w, h);
                    int b = LocalCell(r.Part, facts.BridgeEndB, w, h);
                    if (a >= 0 && b >= 0 && grid[a] >= 0 && grid[b] >= 0)
                    {
                        Union(parent, a, b);
                    }
                }
                int[] ids = NewGrid(w * h);
                Dictionary<int, UtilityNetwork> byRoot = new Dictionary<int, UtilityNetwork>();
                for (int cell = 0; cell < grid.Length; cell++)
                {
                    if (grid[cell] < 0)
                    {
                        continue;
                    }
                    int rootCell = Find(parent, cell);
                    if (!byRoot.TryGetValue(rootCell, out UtilityNetwork net))
                    {
                        net = new UtilityNetwork { Id = result.Count, Layer = (BlueprintLayer)layer };
                        byRoot[rootCell] = net;
                        result.Add(net);
                    }
                    ids[cell] = net.Id;
                    net.Parts.Add(grid[cell]);
                    net.Cells.Add(new Vector2I(cell % w, cell / w));
                }
                foreach (ResolvedPart r in all)
                {
                    if ((int)r.Layer == layer && !IsSegment(r) && r.Def != null && DefFacts.Of(r.Def).IsBridge)
                    {
                        int a = LocalCell(r.Part, DefFacts.Of(r.Def).BridgeEndA, w, h);
                        if (a >= 0 && ids[a] >= 0)
                        {
                            result[ids[a]].Parts.Add(r.Index);
                        }
                    }
                }
                networkGrid[layer] = ids;
            }
            foreach (CarriedEntry entry in blueprint.Carried)
            {
                int[] ids = networkGrid[(int)entry.Layer];
                if (ids != null && entry.X < w && entry.Y < h && ids[entry.Y * w + entry.X] >= 0)
                {
                    result[ids[entry.Y * w + entry.X]].Carried = entry.Element ?? string.Empty;
                }
            }
            foreach (EdgePort port in blueprint.Ports)
            {
                int[] ids = networkGrid[(int)port.Layer];
                if (ids != null && port.X < w && port.Y < h && ids[port.Y * w + port.X] >= 0)
                {
                    result[ids[port.Y * w + port.X]].EdgePorts.Add(port);
                }
            }
            networks = result;
        }

        /// <summary>A one-cell utility segment (pipe, rail, wire, automation wire) rather than a bridge or gate.</summary>
        private static bool IsSegment(ResolvedPart r)
        {
            if (r.Def != null)
            {
                return r.Def.isUtility && r.Def.WidthInCells == 1 && r.Def.HeightInCells == 1;
            }
            return r.Part.Connections != 0 && r.Part.Width <= 1 && r.Part.Height <= 1;
        }

        private static int LocalCell(BlueprintPart part, CellOffset offset, int w, int h)
        {
            CellOffset r = Rotatable.GetRotatedCellOffset(offset, part.Orientation);
            int x = part.X + r.x;
            int y = part.Y + r.y;
            return x >= 0 && y >= 0 && x < w && y < h ? y * w + x : -1;
        }

        private static int[] NewGrid(int size)
        {
            int[] grid = new int[size];
            for (int i = 0; i < size; i++)
            {
                grid[i] = -1;
            }
            return grid;
        }

        private static int Find(int[] parent, int i)
        {
            while (parent[i] != i)
            {
                parent[i] = parent[parent[i]];
                i = parent[i];
            }
            return i;
        }

        private static void Union(int[] parent, int a, int b)
        {
            int ra = Find(parent, a);
            int rb = Find(parent, b);
            if (ra != rb)
            {
                parent[rb] = ra;
            }
        }

        // ---- Flows and power -------------------------------------------------------------------------

        /// <summary>Nominal needs and makes, power per circuit and heat. Labelled "nominal" in the UI: not a simulation.</summary>
        public FlowSummary Flows
        {
            get
            {
                if (flows == null)
                {
                    flows = BuildFlows();
                }
                return flows;
            }
        }

        private FlowSummary BuildFlows()
        {
            FlowSummary s = new FlowSummary();
            Dictionary<string, float> net = new Dictionary<string, float>();
            Dictionary<string, PerUseRow> perUse = new Dictionary<string, PerUseRow>();
            foreach (ResolvedPart r in Parts)
            {
                if (r.Def == null || !r.MayShow)
                {
                    s.SkippedParts++;
                    continue;
                }
                DefFacts f = DefFacts.Of(r.Def);
                if (!f.IsTransformer)
                {
                    if (f.Intermittent)
                    {
                        s.PowerIntermittentW += f.ConsumerW;
                    }
                    else
                    {
                        s.PowerUsedW += f.ConsumerW;
                    }
                    s.PowerMadeW += f.GeneratorW;
                    s.BatteryJ += f.BatteryJ;
                }
                s.HeatKDTUPerSecond += f.HeatKDTU;
                foreach (KeyValuePair<string, float> flow in f.Flows)
                {
                    net.TryGetValue(flow.Key, out float v);
                    net[flow.Key] = v + flow.Value;
                }
                if (f.PerUseIn != null)
                {
                    if (!perUse.TryGetValue(r.Def.PrefabID, out PerUseRow row))
                    {
                        row = new PerUseRow
                        {
                            PrefabId = r.Def.PrefabID,
                            Name = STRINGS.UI.StripLinkFormatting(r.Def.Name),
                            InElement = f.PerUseIn,
                            InKg = f.PerUseInKg,
                            OutElement = f.PerUseOut,
                            OutKg = f.PerUseOutKg,
                        };
                        perUse[r.Def.PrefabID] = row;
                    }
                    row.Count++;
                }
            }
            HashSet<string> perUseElements = new HashSet<string>();
            foreach (PerUseRow row in perUse.Values)
            {
                perUseElements.Add(row.InElement);
                perUseElements.Add(row.OutElement);
                // A loop: something here turns the toilet's output back into its input (a Water Sieve).
                foreach (ResolvedPart r in Parts)
                {
                    if (r.Def != null && r.MayShow)
                    {
                        Dictionary<string, float> flowsOf = DefFacts.Of(r.Def).Flows;
                        if (flowsOf.TryGetValue(row.OutElement, out float used) && used < 0f
                            && flowsOf.TryGetValue(row.InElement, out float made) && made > 0f)
                        {
                            row.FormsLoop = true;
                            break;
                        }
                    }
                }
                s.PerUse.Add(row);
            }
            foreach (KeyValuePair<string, float> pair in net)
            {
                if (Mathf.Abs(pair.Value) > 1e-6f && !perUseElements.Contains(pair.Key))
                {
                    s.Elements.Add(new FlowRow { Element = pair.Key, KgPerSecond = pair.Value });
                }
            }
            s.Elements.Sort((a, b) => a.KgPerSecond.CompareTo(b.KgPerSecond));
            BuildCircuits(s);
            return s;
        }

        private void BuildCircuits(FlowSummary s)
        {
            Dictionary<UtilityNetwork, Circuit> byNet = new Dictionary<UtilityNetwork, Circuit>();
            foreach (UtilityNetwork network in Networks)
            {
                if (network.Layer != BlueprintLayer.PowerWires)
                {
                    continue;
                }
                Circuit c = new Circuit { Network = network, FromOutside = network.EdgePorts.Count > 0 };
                foreach (int index in network.Parts)
                {
                    ResolvedPart wire = Parts[index];
                    if (wire.Def != null)
                    {
                        float limit = DefFacts.Of(wire.Def).WireLimitW;
                        if (limit > 0f)
                        {
                            c.WireLimitW = Mathf.Min(c.WireLimitW, limit);
                        }
                    }
                }
                byNet[network] = c;
            }
            List<ResolvedPart> transformers = new List<ResolvedPart>();
            foreach (ResolvedPart r in Parts)
            {
                if (r.Def == null || !r.MayShow)
                {
                    continue;
                }
                DefFacts f = DefFacts.Of(r.Def);
                if (f.IsTransformer)
                {
                    transformers.Add(r);
                    continue;
                }
                bool powered = f.ConsumerW > 0f || f.BatteryJ > 0f || f.GeneratorW > 0f;
                if (!powered)
                {
                    continue;
                }
                Circuit inC = f.HasPowerIn ? CircuitAt(byNet, r.Part, r.Def.PowerInputOffset) : null;
                Circuit outC = f.HasPowerOut ? CircuitAt(byNet, r.Part, r.Def.PowerOutputOffset) : null;
                if (inC == null && outC == null)
                {
                    if (f.ConsumerW > 0f || f.GeneratorW > 0f)
                    {
                        s.Unwired.Add(r.Index);
                    }
                    continue;
                }
                if (inC != null)
                {
                    if (f.Intermittent)
                    {
                        inC.IntermittentW += f.ConsumerW;
                    }
                    else
                    {
                        inC.ConsumersW += f.ConsumerW;
                    }
                    inC.BatteriesJ += f.BatteryJ;
                    inC.Members.Add(r.Index);
                }
                Circuit genC = outC ?? inC;
                if (f.GeneratorW > 0f)
                {
                    genC.GeneratorsW += f.GeneratorW;
                    if (genC != inC)
                    {
                        genC.Members.Add(r.Index);
                    }
                }
            }
            // Transformers: a consumer on the input side (what the output side needs, up to the rating) and a
            // source capped at the rating on the output side. One pass: chains of transformers are approximate.
            foreach (ResolvedPart r in transformers)
            {
                DefFacts f = DefFacts.Of(r.Def);
                Circuit inC = CircuitAt(byNet, r.Part, r.Def.PowerInputOffset);
                Circuit outC = CircuitAt(byNet, r.Part, r.Def.PowerOutputOffset);
                if (outC != null)
                {
                    outC.TransformerOutW += f.GeneratorW;
                    outC.Members.Add(r.Index);
                }
                if (inC != null)
                {
                    float demand = outC != null ? Mathf.Max(0f, outC.LoadW - outC.GeneratorsW) : 0f;
                    inC.TransformerInW += Mathf.Min(f.GeneratorW, demand);
                    if (inC != outC)
                    {
                        inC.Members.Add(r.Index);
                    }
                }
                if (inC == null && outC == null)
                {
                    s.Unwired.Add(r.Index);
                }
            }
            foreach (Circuit c in byNet.Values)
            {
                if (c.Members.Count > 0 || c.FromOutside)
                {
                    s.Circuits.Add(c);
                }
            }
        }

        private Circuit CircuitAt(Dictionary<UtilityNetwork, Circuit> byNet, BlueprintPart part, CellOffset offset)
        {
            CellOffset r = Rotatable.GetRotatedCellOffset(offset, part.Orientation);
            UtilityNetwork network = NetworkAt(BlueprintLayer.PowerWires, part.X + r.x, part.Y + r.y);
            return network != null && byNet.TryGetValue(network, out Circuit c) ? c : null;
        }

        // ---- Availability ----------------------------------------------------------------------------

        /// <summary>"Can't build here yet": one line per research, DLC or missing mod, with the parts concerned.
        /// Empty when everything can be built. DLC lines name the DLC, never the building.</summary>
        public IReadOnlyList<AvailabilityLine> Availability
        {
            get
            {
                if (availability == null)
                {
                    availability = BuildAvailability();
                }
                return availability;
            }
        }

        /// <summary>Parts in <paramref name="layerMask"/> that cannot be built here.</summary>
        public int UnavailableCount(byte layerMask = BlueprintLayers.All)
        {
            int count = 0;
            foreach (ResolvedPart r in Parts)
            {
                if (!r.CanPlace && BlueprintLayers.Contains(layerMask, r.Layer))
                {
                    count++;
                }
            }
            return count;
        }

        private List<AvailabilityLine> BuildAvailability()
        {
            Dictionary<string, AvailabilityLine> lines = new Dictionary<string, AvailabilityLine>();
            List<AvailabilityLine> ordered = new List<AvailabilityLine>();
            foreach (ResolvedPart r in Parts)
            {
                if (r.CanPlace)
                {
                    continue;
                }
                string key;
                string text;
                switch (r.Availability)
                {
                    case PartAvailability.Unresearched:
                        key = "tech:" + r.TechName;
                        text = string.Format(BlueprintsText.NeedsResearchFormat, r.TechName);
                        break;
                    case PartAvailability.DlcNotOwned:
                        string dlc = MissingDlc(r.Part.Dlc);
                        key = "dlc:" + dlc;
                        text = string.Format(BlueprintsText.NeedsDlcFormat, DlcTitle(dlc));
                        break;
                    case PartAvailability.DlcNotActive:
                        key = "dlc-inactive";
                        text = BlueprintsText.DlcNotActive;
                        break;
                    case PartAvailability.ModMissing:
                        key = "mod:" + r.DisplayName;
                        text = string.Format(BlueprintsText.NeedsModFormat, r.DisplayName);
                        break;
                    default:
                        key = "old:" + r.DisplayName;
                        text = string.Format(BlueprintsText.NotBuildableFormat, r.DisplayName);
                        break;
                }
                if (!lines.TryGetValue(key, out AvailabilityLine line))
                {
                    line = new AvailabilityLine { Kind = r.Availability, Text = text };
                    lines[key] = line;
                    ordered.Add(line);
                }
                line.Parts.Add(r.Index);
            }
            ordered.Sort((a, b) => a.Kind.CompareTo(b.Kind));
            return ordered;
        }

        private static string MissingDlc(string[] ids)
        {
            foreach (string id in ids)
            {
                if (!DlcManager.IsContentSubscribed(id))
                {
                    return id;
                }
            }
            return ids[0];
        }

        private static string DlcTitle(string id)
        {
            try
            {
                string title = DlcManager.IsDlcId(id) ? DlcManager.GetDlcTitleNoFormatting(id) : null;
                return string.IsNullOrEmpty(title) ? id : title;
            }
            catch (Exception)
            {
                return id;
            }
        }

        // ---- Materials -------------------------------------------------------------------------------

        /// <summary>One row per saved material used by the parts in <paramref name="layerMask"/>, most mass first, with
        /// the colony's stock (active world) and the automatic substitute when the saved one cannot be used.
        /// Parts that cannot be built here are left out.</summary>
        public List<MaterialRow> MaterialTotals(byte layerMask = BlueprintLayers.All)
        {
            Dictionary<string, MaterialRow> rows = new Dictionary<string, MaterialRow>();
            List<MaterialRow> list = new List<MaterialRow>();
            foreach (ResolvedPart r in Parts)
            {
                if (!r.CanPlace || !BlueprintLayers.Contains(layerMask, r.Layer) || r.Def.Mass == null)
                {
                    continue;
                }
                int count = Math.Min(r.Def.Mass.Length, r.Def.MaterialCategory.Length);
                for (int i = 0; i < count; i++)
                {
                    string saved = i < r.Part.Materials.Length ? r.Part.Materials[i] : string.Empty;
                    if (!rows.TryGetValue(saved, out MaterialRow row))
                    {
                        row = new MaterialRow { Saved = saved };
                        row.Known = BlueprintGame.TryMaterial(saved, out row.Tag, out Element _);
                        row.Discovered = row.Known && BlueprintGame.IsDiscovered(row.Tag);
                        row.DisplayName = row.Discovered ? BlueprintGame.MaterialDisplayName(saved) : null;
                        row.Stock = row.Discovered ? BlueprintGame.Stock(row.Tag) : 0f;
                        rows[saved] = row;
                        list.Add(row);
                    }
                    row.Kg += r.Def.Mass[i];
                    if (row.Parts.Count == 0 || row.Parts[row.Parts.Count - 1] != r.Index)
                    {
                        row.Parts.Add(r.Index);
                    }
                    if (!row.Categories.Contains(r.Def.MaterialCategory[i]))
                    {
                        row.Categories.Add(r.Def.MaterialCategory[i]);
                    }
                }
            }
            foreach (MaterialRow row in list)
            {
                if (!row.Discovered || row.Stock <= 0f)
                {
                    List<SubstituteOption> options = Substitutes(row);
                    if (options.Count > 0 && options[0].Stock > 0f)
                    {
                        row.AutoSubstitute = options[0].Tag;
                    }
                }
            }
            list.Sort((a, b) => b.Kg.CompareTo(a.Kg));
            return list;
        }

        /// <summary>Valid replacements for a row: discovered materials that satisfy every recipe category the saved
        /// material is used for (tag-based, as the build menu's material selector), most stock first, without the
        /// saved material itself.</summary>
        public List<SubstituteOption> Substitutes(MaterialRow row)
        {
            List<SubstituteOption> options = new List<SubstituteOption>();
            if (row.Categories.Count == 0)
            {
                return options;
            }
            List<Tag> first = BlueprintGame.MaterialsFor(row.Categories[0]);
            foreach (Tag candidate in first)
            {
                if (row.Known && candidate == row.Tag)
                {
                    continue;
                }
                bool all = true;
                for (int i = 1; i < row.Categories.Count && all; i++)
                {
                    all = BlueprintGame.MaterialsFor(row.Categories[i]).Contains(candidate);
                }
                if (!all || !BlueprintGame.IsDiscovered(candidate))
                {
                    continue;
                }
                options.Add(new SubstituteOption
                {
                    Tag = candidate,
                    DisplayName = BlueprintGame.MaterialDisplayName(candidate.Name) ?? candidate.Name,
                    Stock = BlueprintGame.Stock(candidate),
                });
            }
            options.Sort((a, b) => b.Stock.CompareTo(a.Stock));
            return options;
        }

        // ---- Mirroring -------------------------------------------------------------------------------

        /// <summary>Whether the placeable parts of <paramref name="layerMask"/> can be mirrored left-right without
        /// moving a port or breaking a building (see <see cref="BlueprintTransforms.TryMirrorPart"/>).</summary>
        public MirrorReport MirrorCheck(byte layerMask = BlueprintLayers.All)
        {
            MirrorReport report = new MirrorReport { Feasible = true };
            foreach (ResolvedPart r in Parts)
            {
                if (!r.CanPlace || !BlueprintLayers.Contains(layerMask, r.Layer))
                {
                    continue;
                }
                if (!BlueprintTransforms.TryMirrorPart(r.Part, r.Def, blueprint.Width, out BlueprintPart _))
                {
                    report.Feasible = false;
                    report.BlockingParts.Add(r.Index);
                    if (!report.BlockingNames.Contains(r.DisplayName))
                    {
                        report.BlockingNames.Add(r.DisplayName);
                    }
                }
            }
            return report;
        }
    }

    /// <summary>
    /// Per-def figures used by the analysis, read once from the def and its BuildingComplete prefab:
    /// EnergyConsumptionWhenActive, GeneratorWattageRating, Battery.capacity, PowerTransformer, Door (power only
    /// while moving), Wire/WireUtilityNetworkLink ratings, bridge ends (UtilityNetworkLink.link1/link2, or the
    /// conduit bridge's input/output offsets), the first ElementConverter, EnergyGenerator.formula and FlushToilet's
    /// per-use masses, plus exhaust and self heat. Pumps' ElementConsumers are not counted (they move, not convert).
    /// </summary>
    internal sealed class DefFacts
    {
        private static readonly Dictionary<BuildingDef, DefFacts> cache = new Dictionary<BuildingDef, DefFacts>();

        public float ConsumerW;
        public bool Intermittent;
        public float GeneratorW;
        public float BatteryJ;
        public bool IsTransformer;
        public bool HasPowerIn;
        public bool HasPowerOut;
        public float WireLimitW;
        public float HeatKDTU;
        public bool IsBridge;
        public CellOffset BridgeEndA;
        public CellOffset BridgeEndB;

        /// <summary>Element tag name -&gt; kg/s at full speed (negative used, positive made).</summary>
        public readonly Dictionary<string, float> Flows = new Dictionary<string, float>();

        public string PerUseIn;
        public float PerUseInKg;
        public string PerUseOut;
        public float PerUseOutKg;

        public static DefFacts Of(BuildingDef def)
        {
            if (cache.TryGetValue(def, out DefFacts facts))
            {
                return facts;
            }
            facts = new DefFacts();
            try
            {
                facts.Read(def);
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.DefFacts." + def.PrefabID, e);
            }
            cache[def] = facts;
            return facts;
        }

        private void Read(BuildingDef def)
        {
            GameObject prefab = def.BuildingComplete;
            HasPowerIn = def.RequiresPowerInput;
            HasPowerOut = def.RequiresPowerOutput;
            HeatKDTU = def.ExhaustKilowattsWhenActive + def.SelfHeatKilowattsWhenActive;
            if (prefab == null)
            {
                return;
            }
            IsTransformer = prefab.GetComponent<PowerTransformer>() != null;
            if (IsTransformer)
            {
                GeneratorW = def.GeneratorWattageRating;
            }
            else
            {
                if (def.RequiresPowerInput && def.EnergyConsumptionWhenActive > 0f)
                {
                    ConsumerW = def.EnergyConsumptionWhenActive;
                    Intermittent = prefab.GetComponent<Door>() != null;
                }
                if (def.RequiresPowerOutput && def.GeneratorWattageRating > 0f)
                {
                    GeneratorW = def.GeneratorWattageRating;
                }
                Battery battery = prefab.GetComponent<Battery>();
                if (battery != null)
                {
                    BatteryJ = battery.capacity;
                }
            }
            Wire wire = prefab.GetComponent<Wire>();
            if (wire != null)
            {
                WireLimitW = Wire.GetMaxWattageAsFloat(wire.MaxWattageRating);
            }
            WireUtilityNetworkLink wireLink = prefab.GetComponent<WireUtilityNetworkLink>();
            if (wireLink != null)
            {
                WireLimitW = Wire.GetMaxWattageAsFloat(wireLink.maxWattageRating);
            }
            UtilityNetworkLink link = prefab.GetComponent<UtilityNetworkLink>();
            if (link != null)
            {
                IsBridge = true;
                BridgeEndA = link.link1;
                BridgeEndB = link.link2;
            }
            else if (prefab.GetComponent<ConduitBridge>() != null || prefab.GetComponent<SolidConduitBridge>() != null)
            {
                IsBridge = true;
                BridgeEndA = def.UtilityInputOffset;
                BridgeEndB = def.UtilityOutputOffset;
            }
            ElementConverter converter = prefab.GetComponent<ElementConverter>();
            if (converter != null)
            {
                if (converter.consumedElements != null)
                {
                    foreach (ElementConverter.ConsumedElement c in converter.consumedElements)
                    {
                        AddFlow(c.Tag.Name, -c.MassConsumptionRate);
                    }
                }
                if (converter.outputElements != null)
                {
                    foreach (ElementConverter.OutputElement o in converter.outputElements)
                    {
                        Element element = ElementLoader.FindElementByHash(o.elementHash);
                        if (element != null)
                        {
                            AddFlow(element.tag.Name, o.massGenerationRate);
                        }
                    }
                }
            }
            EnergyGenerator generator = prefab.GetComponent<EnergyGenerator>();
            if (generator != null)
            {
                if (generator.formula.inputs != null)
                {
                    foreach (EnergyGenerator.InputItem input in generator.formula.inputs)
                    {
                        AddFlow(input.tag.Name, -input.consumptionRate);
                    }
                }
                if (generator.formula.outputs != null)
                {
                    foreach (EnergyGenerator.OutputItem output in generator.formula.outputs)
                    {
                        Element element = ElementLoader.FindElementByHash(output.element);
                        if (element != null)
                        {
                            AddFlow(element.tag.Name, output.creationRate);
                        }
                    }
                }
            }
            FlushToilet toilet = prefab.GetComponent<FlushToilet>();
            if (toilet != null)
            {
                Element water = ElementLoader.FindElementByHash(SimHashes.Water);
                Element dirty = ElementLoader.FindElementByHash(SimHashes.DirtyWater);
                if (water != null && dirty != null)
                {
                    PerUseIn = water.tag.Name;
                    PerUseInKg = toilet.massConsumedPerUse;
                    PerUseOut = dirty.tag.Name;
                    PerUseOutKg = toilet.massEmittedPerUse;
                }
            }
        }

        private void AddFlow(string element, float kgPerSecond)
        {
            if (string.IsNullOrEmpty(element) || float.IsNaN(kgPerSecond))
            {
                return;
            }
            Flows.TryGetValue(element, out float v);
            Flows[element] = v + kgPerSecond;
        }
    }
}
