using System;
using System.Collections.Generic;
using UnityEngine;

namespace GravitasToolkit.Features.Blueprints
{
    /// <summary>What a capture reads. The Save prompt always saves settings and context.</summary>
    public sealed class CaptureOptions
    {
        /// <summary>Include construction sites, flagged as planned.</summary>
        public bool IncludePlanned = true;

        /// <summary>Natural solid and liquid cells, saved for the drawing only.</summary>
        public bool IncludeContext = true;

        public bool IncludeSettings = true;

        /// <summary>What each pipe and rail network carries now.</summary>
        public bool IncludeCarried = true;

        /// <summary>Layers to read (the Save prompt's chips).</summary>
        public byte Layers = BlueprintLayers.All;
    }

    public sealed class CaptureResult
    {
        /// <summary>The blueprint (null for <see cref="BlueprintCapture.Preview"/>). Its name is a suggestion.</summary>
        public Blueprint Blueprint;

        /// <summary>Parts per layer (index = (int)BlueprintLayer).</summary>
        public readonly int[] CountByLayer = new int[BlueprintLayers.Count];

        /// <summary>Buildings left out because the box cuts their footprint.</summary>
        public int CutByEdge;

        /// <summary>Buildings left out because blueprints never hold them (Printing Pod, POI props, rocket parts...).</summary>
        public int NotCapturable;

        /// <summary>The box after clamping to the world and to the maximum size (world cells, inclusive).</summary>
        public int X0;

        public int Y0;

        public int X1;

        public int Y1;

        public int PartCount
        {
            get
            {
                int n = 0;
                foreach (int c in CountByLayer)
                {
                    n += c;
                }
                return n;
            }
        }

        public bool Empty => PartCount == 0;
    }

    /// <summary>
    /// Reads a box of the world into a <see cref="Blueprint"/>: every building, tile, background wall, pipe, rail,
    /// wire, bridge, gate and automation wire whose whole footprint is inside, with orientation, materials, skin,
    /// connection masks (bits leaving the box cleared and recorded as edge ports), settings, optional natural
    /// context and what each network carries. Reads only the box's cells × <see cref="BlueprintLayers.ScanLayers"/>
    /// once (no scan of all buildings). A pure read of game state: nothing in the world changes. Main thread only.
    /// </summary>
    public static class BlueprintCapture
    {
        /// <summary>Largest side of a capture, in cells (the file format's limit).</summary>
        public const int MaxSize = BlueprintFormat.MaxSize;

        private const string DefaultFacade = "DEFAULT_FACADE";

        /// <summary>Clamps a box to the world's bounds and to <see cref="MaxSize"/> (keeping the corner
        /// <paramref name="x0"/>, <paramref name="y0"/> where the drag started). False when nothing is left.</summary>
        public static bool ClampRect(int worldId, ref int x0, ref int y0, ref int x1, ref int y1)
        {
            WorldContainer world = ClusterManager.Instance != null ? ClusterManager.Instance.GetWorld(worldId) : null;
            int minX = 0, minY = 0, maxX = Grid.WidthInCells - 1, maxY = Grid.HeightInCells - 1;
            if (world != null)
            {
                minX = world.WorldOffset.x;
                minY = world.WorldOffset.y;
                maxX = minX + world.WorldSize.x - 1;
                maxY = minY + world.WorldSize.y - 1;
            }
            x1 = Mathf.Clamp(x1, x0 - MaxSize + 1, x0 + MaxSize - 1);
            y1 = Mathf.Clamp(y1, y0 - MaxSize + 1, y0 + MaxSize - 1);
            if (x0 > x1)
            {
                (x0, x1) = (x1, x0);
            }
            if (y0 > y1)
            {
                (y0, y1) = (y1, y0);
            }
            x0 = Mathf.Max(x0, minX);
            y0 = Mathf.Max(y0, minY);
            x1 = Mathf.Min(x1, maxX);
            y1 = Mathf.Min(y1, maxY);
            return x0 <= x1 && y0 <= y1;
        }

        /// <summary>Counts for the capture tool's hover card (parts per layer, cut by the edge) without building
        /// the blueprint. Same cost order as a capture minus materials, settings, context and contents.</summary>
        public static CaptureResult Preview(int worldId, int x0, int y0, int x1, int y1, CaptureOptions options = null)
        {
            return Run(worldId, x0, y0, x1, y1, options ?? new CaptureOptions(), true);
        }

        /// <summary>Captures the box (world cells, inclusive, any corner order) on <paramref name="worldId"/>.
        /// The result's blueprint is empty when nothing capturable is inside (the tool then shows a toast).</summary>
        public static CaptureResult Capture(int worldId, int x0, int y0, int x1, int y1, CaptureOptions options = null)
        {
            return Run(worldId, x0, y0, x1, y1, options ?? new CaptureOptions(), false);
        }

        private static CaptureResult Run(int worldId, int x0, int y0, int x1, int y1, CaptureOptions options, bool countOnly)
        {
            CaptureResult result = new CaptureResult();
            if (!ClampRect(worldId, ref x0, ref y0, ref x1, ref y1))
            {
                result.Blueprint = countOnly ? null : NewBlueprint(1, 1);
                return result;
            }
            result.X0 = x0;
            result.Y0 = y0;
            result.X1 = x1;
            result.Y1 = y1;
            int w = x1 - x0 + 1;
            int h = y1 - y0 + 1;
            Blueprint bp = countOnly ? null : NewBlueprint(w, h);
            HashSet<int> seen = new HashSet<int>();
            // Utility cells (per layer) that were in the box but left out, so masks pointing at them are cleared.
            HashSet<int> skippedUtility = new HashSet<int>();
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (!Grid.IsValidCell(cell) || Grid.WorldIdx[cell] != worldId)
                    {
                        continue;
                    }
                    foreach (ObjectLayer scan in BlueprintLayers.ScanLayers)
                    {
                        GameObject go = Grid.Objects[cell, (int)scan];
                        if (go == null || !seen.Add(go.GetInstanceID()))
                        {
                            continue;
                        }
                        ReadObject(go, worldId, x0, y0, x1, y1, options, countOnly, bp, result, skippedUtility);
                    }
                }
            }
            if (countOnly)
            {
                return result;
            }
            bp.Parts.Sort(BuildOrder);
            ClipConnections(bp, skippedUtility);
            if (options.IncludeContext)
            {
                ReadContext(bp, worldId, x0, y0);
            }
            if (options.IncludeCarried)
            {
                ReadCarried(bp, x0, y0);
            }
            bp.Name = SuggestName(bp, worldId, x0, y0, x1, y1);
            bp.Touch();
            result.Blueprint = bp;
            return result;
        }

        private static Blueprint NewBlueprint(int w, int h)
        {
            BlueprintGame.StartAsteroid(out string asteroid, out string asteroidId);
            return new Blueprint
            {
                Width = w,
                Height = h,
                Creator = BlueprintGame.DefaultCreator(),
                StartAsteroid = asteroid,
                StartAsteroidId = asteroidId,
                SavedGame = BlueprintGame.GameVersion(),
                SavedCycle = BlueprintGame.CurrentCycle(),
                SavedUtc = System.DateTime.UtcNow,
                SavedMod = BlueprintGame.ModVersion(),
            };
        }

        private static void ReadObject(GameObject go, int worldId, int x0, int y0, int x1, int y1, CaptureOptions options,
            bool countOnly, Blueprint bp, CaptureResult result, HashSet<int> skippedUtility)
        {
            Building building = go.GetComponent<Building>();
            if (building == null || building.Def == null)
            {
                return;
            }
            BuildingDef def = building.Def;
            Constructable site = go.GetComponent<Constructable>();
            bool planned = building is BuildingUnderConstruction || site != null;
            BlueprintLayer? layerOf = BlueprintLayers.Of(def);
            if (!BlueprintGame.IsCapturable(def) || !layerOf.HasValue)
            {
                result.NotCapturable++;
                return;
            }
            BlueprintLayer layer = layerOf.Value;
            int origin = building.GetCell();
            Grid.CellToXY(origin, out int ox, out int oy);
            bool isSegment = def.isUtility && def.WidthInCells == 1 && def.HeightInCells == 1;
            // A replacement site (a tile replacing a ladder...) is skipped: the finished part it replaces is kept.
            if ((planned && !options.IncludePlanned) || (site != null && site.IsReplacementTile) || !BlueprintLayers.Contains(options.Layers, layer))
            {
                if (isSegment)
                {
                    skippedUtility.Add(Key(layer, ox - x0, oy - y0));
                }
                return;
            }
            foreach (int cell in building.PlacementCells)
            {
                Grid.CellToXY(cell, out int cx, out int cy);
                if (cx < x0 || cx > x1 || cy < y0 || cy > y1 || !Grid.IsValidCell(cell) || Grid.WorldIdx[cell] != worldId)
                {
                    result.CutByEdge++;
                    return;
                }
            }
            result.CountByLayer[(int)layer]++;
            if (countOnly)
            {
                return;
            }
            BlueprintPart part = new BlueprintPart
            {
                PrefabId = def.PrefabID,
                X = ox - x0,
                Y = oy - y0,
                Orientation = building.Orientation,
                Planned = planned,
            };
            part.Materials = ReadMaterials(go, def, planned, site);
            BuildingFacade facade = go.GetComponent<BuildingFacade>();
            if (facade != null && !facade.IsOriginal && facade.CurrentFacade != DefaultFacade)
            {
                part.Facade = facade.CurrentFacade;
            }
            if (def.isUtility)
            {
                KAnimGraphTileVisualizer visualizer = go.GetComponent<KAnimGraphTileVisualizer>();
                if (visualizer != null)
                {
                    part.Connections = (int)visualizer.Connections & 15;
                }
            }
            // Pipe, rail and wire segments have no settings: skip ~25 component lookups for each of them.
            if (options.IncludeSettings && !isSegment)
            {
                if (!planned)
                {
                    part.Settings = SettingsConverters.CaptureAll(go);
                }
                else if (site != null && site.reconstructableState != null && site.reconstructableState.Count > 0)
                {
                    // A site placed from a blueprint (or rebuilt by the game) carries its settings in the vanilla field.
                    part.Settings = CopyLimited(site.reconstructableState);
                }
            }
            string[] dlc = def.GetRequiredDlcIds();
            if (dlc != null && dlc.Length > 0)
            {
                part.Dlc = (string[])dlc.Clone();
            }
            if (BlueprintGame.NeedsStoredIdentity(def))
            {
                part.Name = BlueprintFormat.Clip(STRINGS.UI.StripLinkFormatting(def.Name ?? string.Empty), BlueprintFormat.MaxString);
                part.Width = def.WidthInCells;
                part.Height = def.HeightInCells;
                part.StoredLayer = layer;
            }
            bp.Parts.Add(part);
        }

        /// <summary>One material per recipe ingredient: Deconstructable.constructionElements for a finished building
        /// (read up to Def.Mass.Length: world-generated buildings can list more construction elements than masses),
        /// Constructable.SelectedElementsTags for a site, the PrimaryElement as a last resort.</summary>
        private static string[] ReadMaterials(GameObject go, BuildingDef def, bool planned, Constructable site)
        {
            int count = def.Mass != null ? def.Mass.Length : 0;
            IList<Tag> tags = null;
            if (planned && site != null)
            {
                tags = site.SelectedElementsTags;
            }
            else
            {
                Deconstructable deconstructable = go.GetComponent<Deconstructable>();
                if (deconstructable != null)
                {
                    tags = deconstructable.constructionElements;
                }
            }
            string[] result = new string[Mathf.Min(count, BlueprintFormat.MaxMaterials)];
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = tags != null && i < tags.Count && tags[i].IsValid ? tags[i].Name : string.Empty;
            }
            if (result.Length > 0 && result[0].Length == 0)
            {
                PrimaryElement primary = go.GetComponent<PrimaryElement>();
                if (primary != null && primary.Element != null)
                {
                    result[0] = primary.Element.tag.Name;
                }
            }
            return result;
        }

        private static Dictionary<string, string> CopyLimited(Dictionary<string, string> source)
        {
            Dictionary<string, string> copy = new Dictionary<string, string>();
            foreach (KeyValuePair<string, string> pair in source)
            {
                if (copy.Count < BlueprintFormat.MaxSettings && pair.Key != null && pair.Value != null
                    && pair.Key.Length <= BlueprintFormat.MaxString && pair.Value.Length <= BlueprintFormat.MaxLongString)
                {
                    copy[pair.Key] = pair.Value;
                }
            }
            return copy.Count > 0 ? copy : null;
        }

        private static int Key(BlueprintLayer layer, int x, int y)
        {
            return ((int)layer << 24) | ((y & 0xFFF) << 12) | (x & 0xFFF);
        }

        /// <summary>Build order (layer), then bottom to top, left to right: deterministic files, and the order
        /// placement wants.</summary>
        private static int BuildOrder(BlueprintPart a, BlueprintPart b)
        {
            int c = LayerOf(a).CompareTo(LayerOf(b));
            if (c != 0)
            {
                return c;
            }
            c = a.Y.CompareTo(b.Y);
            if (c != 0)
            {
                return c;
            }
            c = a.X.CompareTo(b.X);
            return c != 0 ? c : string.CompareOrdinal(a.PrefabId, b.PrefabId);
        }

        private static int LayerOf(BlueprintPart part)
        {
            BlueprintLayer? layer = BlueprintLayers.Of(BlueprintGame.Def(part.PrefabId));
            return (int)(layer ?? part.StoredLayer ?? BlueprintLayer.Buildings);
        }

        /// <summary>Clears mask bits that leave the box (recorded as edge ports for pipes, rails, wires and automation)
        /// or point at a utility that was left out.</summary>
        private static void ClipConnections(Blueprint bp, HashSet<int> skippedUtility)
        {
            foreach (BlueprintPart part in bp.Parts)
            {
                if (part.Connections == 0)
                {
                    continue;
                }
                BlueprintLayer layer = (BlueprintLayer)LayerOf(part);
                int mask = part.Connections;
                mask = Clip(bp, part, layer, mask, (int)UtilityConnections.Left, -1, 0, PortSide.Left, skippedUtility);
                mask = Clip(bp, part, layer, mask, (int)UtilityConnections.Right, 1, 0, PortSide.Right, skippedUtility);
                mask = Clip(bp, part, layer, mask, (int)UtilityConnections.Up, 0, 1, PortSide.Up, skippedUtility);
                mask = Clip(bp, part, layer, mask, (int)UtilityConnections.Down, 0, -1, PortSide.Down, skippedUtility);
                part.Connections = mask;
            }
        }

        private static int Clip(Blueprint bp, BlueprintPart part, BlueprintLayer layer, int mask, int bit, int dx, int dy, PortSide side, HashSet<int> skipped)
        {
            if ((mask & bit) == 0)
            {
                return mask;
            }
            int nx = part.X + dx;
            int ny = part.Y + dy;
            if (nx < 0 || ny < 0 || nx >= bp.Width || ny >= bp.Height)
            {
                if (BlueprintLayers.IsNetworked(layer) && bp.Ports.Count < BlueprintFormat.MaxPorts)
                {
                    bp.Ports.Add(new EdgePort { Layer = layer, X = part.X, Y = part.Y, Side = side });
                }
                return mask & ~bit;
            }
            return skipped.Contains(Key(layer, nx, ny)) ? mask & ~bit : mask;
        }

        /// <summary>Natural solid cells (not tiles, not Neutronium) and liquids, by element.</summary>
        private static void ReadContext(Blueprint bp, int worldId, int x0, int y0)
        {
            List<string> palette = new List<string>();
            Dictionary<SimHashes, int> index = new Dictionary<SimHashes, int>();
            byte[] cells = new byte[bp.Width * bp.Height];
            bool any = false;
            for (int y = 0; y < bp.Height; y++)
            {
                for (int x = 0; x < bp.Width; x++)
                {
                    cells[y * bp.Width + x] = Blueprint.NoContext;
                    int cell = Grid.XYToCell(x0 + x, y0 + y);
                    if (!Grid.IsValidCell(cell) || Grid.WorldIdx[cell] != worldId)
                    {
                        continue;
                    }
                    Element element = Grid.Element[cell];
                    if (element == null || element.id == SimHashes.Unobtanium || element.id == SimHashes.Vacuum)
                    {
                        continue;
                    }
                    bool natural = (element.IsSolid && Grid.Objects[cell, (int)ObjectLayer.FoundationTile] == null) || element.IsLiquid;
                    if (!natural)
                    {
                        continue;
                    }
                    if (!index.TryGetValue(element.id, out int i))
                    {
                        if (palette.Count >= 62)
                        {
                            continue;
                        }
                        i = palette.Count;
                        palette.Add(element.tag.Name);
                        index[element.id] = i;
                    }
                    cells[y * bp.Width + x] = (byte)i;
                    any = true;
                }
            }
            if (any)
            {
                bp.ContextPalette = palette.ToArray();
                bp.ContextCells = cells;
            }
        }

        /// <summary>For each pipe and rail network, the element (or item) with the most mass in it now.</summary>
        private static void ReadCarried(Blueprint bp, int x0, int y0)
        {
            Game game = Game.Instance;
            if (game == null)
            {
                return;
            }
            Dictionary<string, float> mass = new Dictionary<string, float>();
            foreach (UtilityNetwork network in BlueprintAnalysis.For(bp).Networks)
            {
                ConduitType type = BlueprintLayers.ConduitOf(network.Layer);
                if (type == ConduitType.None || network.Cells.Count == 0)
                {
                    continue;
                }
                mass.Clear();
                foreach (Vector2I c in network.Cells)
                {
                    int cell = Grid.XYToCell(x0 + c.x, y0 + c.y);
                    try
                    {
                        if (type == ConduitType.Solid)
                        {
                            SolidConduitFlow.ConduitContents contents = game.solidConduitFlow.GetContents(cell);
                            Pickupable item = game.solidConduitFlow.GetPickupable(contents.pickupableHandle);
                            if (item != null && item.PrimaryElement != null)
                            {
                                Add(mass, item.KPrefabID.PrefabTag.Name, item.PrimaryElement.Mass);
                            }
                        }
                        else
                        {
                            ConduitFlow flow = type == ConduitType.Gas ? game.gasConduitFlow : game.liquidConduitFlow;
                            ConduitFlow.ConduitContents contents = flow.GetContents(cell);
                            if (contents.mass > 0f)
                            {
                                Element element = ElementLoader.FindElementByHash(contents.element);
                                if (element != null)
                                {
                                    Add(mass, element.tag.Name, contents.mass);
                                }
                            }
                        }
                    }
                    catch (Exception e)
                    {
                        OniKit.Log.WarnOnce("Blueprints.Capture.Carried", e);
                    }
                }
                string best = string.Empty;
                float bestMass = 0f;
                foreach (KeyValuePair<string, float> pair in mass)
                {
                    if (pair.Value > bestMass)
                    {
                        best = pair.Key;
                        bestMass = pair.Value;
                    }
                }
                Vector2I at = network.Cells[0];
                bp.Carried.Add(new CarriedEntry { Layer = network.Layer, X = at.x, Y = at.y, Element = best });
            }
            bp.Touch();
        }

        private static void Add(Dictionary<string, float> mass, string key, float value)
        {
            mass.TryGetValue(key, out float v);
            mass[key] = v + value;
        }

        /// <summary>The room type that fills most of the box ("Barracks"), else "Electrolyzer setup" after the most
        /// numerous building (the larger one on a tie), else "New blueprint".</summary>
        public static string SuggestName(Blueprint bp, int worldId, int x0, int y0, int x1, int y1)
        {
            string name = MainRoomType(worldId, x0, y0, x1, y1);
            if (name == null)
            {
                Dictionary<BuildingDef, int> counts = new Dictionary<BuildingDef, int>();
                BuildingDef best = null;
                int bestCount = 0;
                foreach (BlueprintPart part in bp.Parts)
                {
                    BuildingDef def = BlueprintGame.Def(part.PrefabId);
                    if (def == null || def.isUtility || BlueprintLayers.Of(def) != BlueprintLayer.Buildings)
                    {
                        continue;
                    }
                    counts.TryGetValue(def, out int count);
                    counts[def] = ++count;
                    if (best == null || count > bestCount
                        || (count == bestCount && def.WidthInCells * def.HeightInCells > best.WidthInCells * best.HeightInCells))
                    {
                        best = def;
                        bestCount = count;
                    }
                }
                name = best != null ? string.Format(BlueprintsText.SuggestedNameFormat, best.Name) : BlueprintsText.NewBlueprint;
            }
            return BlueprintLibrary.MakeSafeName(STRINGS.UI.StripLinkFormatting(name), BlueprintsText.NewBlueprint);
        }

        /// <summary>The name of the room type covering the most cells of the box when rooms cover at least a third of
        /// it, else null. Plain cavities (no room type) do not count.</summary>
        private static string MainRoomType(int worldId, int x0, int y0, int x1, int y1)
        {
            RoomProber prober = Game.Instance != null ? Game.Instance.roomProber : null;
            if (prober == null)
            {
                return null;
            }
            RoomType neutral = Db.Get().RoomTypes.Neutral;
            Dictionary<RoomType, int> cells = new Dictionary<RoomType, int>();
            int inRooms = 0;
            int total = 0;
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (!Grid.IsValidCell(cell) || Grid.WorldIdx[cell] != worldId)
                    {
                        continue;
                    }
                    total++;
                    RoomType type = prober.GetCavityForCell(cell)?.room?.roomType;
                    if (type == null || type == neutral)
                    {
                        continue;
                    }
                    cells.TryGetValue(type, out int n);
                    cells[type] = n + 1;
                    inRooms++;
                }
            }
            if (inRooms * 3 < total)
            {
                return null;
            }
            RoomType best = null;
            int bestCells = 0;
            foreach (KeyValuePair<RoomType, int> pair in cells)
            {
                if (pair.Value > bestCells)
                {
                    best = pair.Key;
                    bestCells = pair.Value;
                }
            }
            return best?.Name;
        }
    }
}
