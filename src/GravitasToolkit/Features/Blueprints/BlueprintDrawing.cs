using System;
using System.Collections.Generic;
using UnityEngine;

namespace GravitasToolkit.Features.Blueprints
{
    public enum DrawableKind : byte
    {
        /// <summary>A building drawn from its kanim: frame 0 of <see cref="Drawable.AnimName"/> (the def's
        /// DefaultAnimState, "off"), composed from its symbols (see <see cref="BlueprintDrawing"/> for the composer spec).</summary>
        Building,
        /// <summary>A pipe, rail, wire, automation wire or tube segment: the conduit kanim's anim named by its
        /// connections (<see cref="BlueprintDrawing.UtilityAnimName"/>).</summary>
        Utility,
        /// <summary>A block tile (tiles, insulated, mesh, airflow...): one quad from the def's BlockTileAtlas item picked
        /// by its same-def neighbours, as BlockTileRenderer meshes it.</summary>
        Tile,
        /// <summary>No art may be shown: a missing mod part (show its stored name) or DLC content (grey box, no name).</summary>
        Placeholder,
    }

    /// <summary>Everything the UI needs to draw one part with the game's art. Coordinates are blueprint-local cells,
    /// (0,0) bottom-left; one unit is one cell.</summary>
    public struct Drawable
    {
        /// <summary>Index into <see cref="Blueprint.Parts"/> and <see cref="BlueprintAnalysis.Parts"/>.</summary>
        public int Part;

        public BlueprintLayer Layer;

        public DrawableKind Kind;

        /// <summary>Null for placeholders.</summary>
        public BuildingDef Def;

        /// <summary>The game's draw order (Grid.SceneLayer: Backwall 1 ... GasConduits 3 ... Building 19 ... TileMain 30).
        /// <see cref="BlueprintDrawing.Ordered"/> is sorted by it, back to front.</summary>
        public Grid.SceneLayer SceneLayer;

        /// <summary>Origin cell (Building.GetCell()).</summary>
        public int X;

        public int Y;

        /// <summary>Footprint bounds, inclusive (the art can overhang them).</summary>
        public int MinX;

        public int MinY;

        public int MaxX;

        public int MaxY;

        public Orientation Orientation;

        /// <summary>As Rotatable.OrientVisualizer sets the anim controller: rotation in degrees (only for R90/R360
        /// buildings: -90 × orientation), FlipX for FlipH, FlipY for FlipV, around <see cref="Pivot"/>, moved by <see cref="Offset"/>.</summary>
        public float RotationDegrees;

        public bool FlipX;

        public bool FlipY;

        /// <summary>Rotatable pivot (cells, from the anim origin): (-0.5, 0.5) for even widths, (0, 0.5) for odd; x negated for FlipH.</summary>
        public Vector2 Pivot;

        /// <summary>Rotatable visualizer offset (cells): (0.5, 0) for even widths, x negated for FlipH, y = 1 for FlipV.</summary>
        public Vector2 Offset;

        /// <summary>The anim origin in cells: bottom centre of the origin cell (Grid.CellToPosCBC), i.e. (X + 0.5, Y).</summary>
        public Vector2 AnimOrigin => new Vector2(X + 0.5f, Y);

        /// <summary>The kanim: the owned facade's anim, else def.AnimFiles[0]. Null for placeholders and tiles.</summary>
        public KAnimFile Anim;

        /// <summary>Anim to show: DefaultAnimState for buildings; "L", "LR", "LRUD", "None"... for utilities. For a planned
        /// utility the game plays name + "_place" when the kanim has it (KAnimGraphTileVisualizer.Refresh).</summary>
        public string AnimName;

        /// <summary>Facade id actually used (owned and existing), or null.</summary>
        public string Facade;

        /// <summary>Tiles: BlockTileRenderer.Bits of same-def neighbours inside the blueprint (UpLeft 0x80, Up 0x40,
        /// UpRight 0x20, Left 0x10, Right 8, DownLeft 4, Down 2, DownRight 1).</summary>
        public int TileBits;

        /// <summary>Tiles: the atlas (BlockTilePlaceAtlas for planned tiles, as the game draws unbuilt tiles) and the item
        /// chosen for <see cref="TileBits"/>; -1 when none matches.</summary>
        public TextureAtlas Atlas;

        public int AtlasItem;

        /// <summary>Buildings with AnimTileable (drywall, ladders...): sides whose end-cap symbols the game hides because a
        /// same building is next to it (UtilityConnections bits: Left 1, Right 2, Up 4, Down 8). Hide "cap_left",
        /// "cap_left_fg", "cap_left_place" for Left, and likewise right, top, bottom.</summary>
        public int HiddenCaps;

        public bool Planned;

        public PartAvailability Availability;
    }

    /// <summary>
    /// Drawing data for the viewer, the placement ghost and thumbnails (the UI renders, this only describes).
    /// Built once per blueprint revision. Main thread (reads defs and assets).
    ///
    /// <para><b>Building sprite composer</b> (Def.GetUISprite is the build-menu icon, not the
    /// placed pose). Input: KAnimFile + anim name + facade-free def. Steps: <c>KAnimFileData data = anim.GetData()</c>;
    /// <c>KAnim.Anim a = data.GetAnim(animName)</c> (fall back to "off", "idle", "ui", then the first anim);
    /// <c>a.TryGetFrame(data.animBatchTag, 0, out KAnim.Anim.Frame frame)</c> (FP/KAnim.cs), then for
    /// i in [frame.firstElementIdx, +frame.numElements) <c>KAnimBatchManager.Instance().GetBatchGroupData(data.animBatchTag)
    /// .GetFrameElement(i)</c>; each KAnim.Anim.FrameElement gives a symbol hash, a frame
    /// number and a Matrix2x3 transform; resolve the symbol with <c>data.build.GetSymbol(symbol)</c> and
    /// <c>symbol.GetFrame(frame)</c> (KAnim.Build.SymbolFrameInstance: uvMin/uvMax into <c>build.GetTexture(0)</c>,
    /// bboxMin/bboxMax in anim units), and draw elements back to front with the matrix (anim units: 100 per cell, y up,
    /// origin at the cell's bottom centre). Skip symbols hidden by <see cref="Drawable.HiddenCaps"/>. Render once into
    /// a RenderTexture at a fixed pixels-per-cell with Graphics.DrawTexture (the atlas need not be readable), cache by
    /// (anim, anim name, hidden caps) for the session, and draw the cached sprite with the drawable's rotation, flips,
    /// pivot and offset. Not verified in game: symbol pivots and the frame-element table lookup should be checked
    /// against a live KBatchedAnimController before relying on them.</para>
    /// </summary>
    public sealed class BlueprintDrawing
    {
        private static readonly Dictionary<TextureAtlas, int[]> atlasMasks = new Dictionary<TextureAtlas, int[]>();
        private static readonly Color UnknownElementColour = new Color(0.7f, 0.7f, 0.7f, 1f);

        private readonly int revision;
        private readonly List<Drawable> ordered;
        private readonly List<int>[] byLayer;

        private BlueprintDrawing(Blueprint bp)
        {
            revision = bp.Revision;
            IReadOnlyList<ResolvedPart> parts = BlueprintAnalysis.For(bp).Parts;
            ordered = new List<Drawable>(parts.Count);
            Dictionary<int, BuildingDef> tileAt = new Dictionary<int, BuildingDef>();
            Dictionary<int, string> idAt = new Dictionary<int, string>();
            foreach (ResolvedPart r in parts)
            {
                foreach (Vector2I c in r.Cells)
                {
                    int key = c.y * bp.Width + c.x;
                    if (r.Def != null && r.Def.BlockTileAtlas != null)
                    {
                        tileAt[key] = r.Def;
                    }
                    if (r.Layer == BlueprintLayer.Background || r.Layer == BlueprintLayer.Buildings)
                    {
                        idAt[Key(r.Layer, key)] = r.Part.PrefabId;
                    }
                }
            }
            foreach (ResolvedPart r in parts)
            {
                ordered.Add(Make(bp, r, tileAt, idAt));
            }
            ordered.Sort((a, b) =>
            {
                int c = ((int)a.SceneLayer).CompareTo((int)b.SceneLayer);
                return c != 0 ? c : a.Part.CompareTo(b.Part);
            });
            byLayer = new List<int>[BlueprintLayers.Count];
            for (int i = 0; i < byLayer.Length; i++)
            {
                byLayer[i] = new List<int>();
            }
            for (int i = 0; i < ordered.Count; i++)
            {
                byLayer[(int)ordered[i].Layer].Add(i);
            }
        }

        /// <summary>The drawing data of a blueprint, cached on it until it changes.</summary>
        public static BlueprintDrawing For(Blueprint bp)
        {
            if (bp.DrawingCache is BlueprintDrawing cached && cached.revision == bp.Revision)
            {
                return cached;
            }
            BlueprintDrawing drawing = new BlueprintDrawing(bp);
            bp.DrawingCache = drawing;
            return drawing;
        }

        /// <summary>Every part, back to front in the game's draw order. With a layer selection, draw the others faint
        /// first and the selected ones on top, still in this order.</summary>
        public IReadOnlyList<Drawable> Ordered => ordered;

        /// <summary>Indices into <see cref="Ordered"/> of one layer's drawables, in draw order.</summary>
        public IReadOnlyList<int> ByLayer(BlueprintLayer layer)
        {
            return byLayer[(int)layer];
        }

        private static int Key(BlueprintLayer layer, int cell)
        {
            return ((int)layer << 20) | cell;
        }

        private static Drawable Make(Blueprint bp, ResolvedPart r, Dictionary<int, BuildingDef> tileAt, Dictionary<int, string> idAt)
        {
            Drawable d = new Drawable
            {
                Part = r.Index,
                Layer = r.Layer,
                X = r.Part.X,
                Y = r.Part.Y,
                Orientation = r.Part.Orientation,
                Planned = r.Part.Planned,
                Availability = r.Availability,
                AtlasItem = -1,
                MinX = int.MaxValue,
                MinY = int.MaxValue,
                MaxX = int.MinValue,
                MaxY = int.MinValue,
            };
            foreach (Vector2I c in r.Cells)
            {
                d.MinX = Mathf.Min(d.MinX, c.x);
                d.MinY = Mathf.Min(d.MinY, c.y);
                d.MaxX = Mathf.Max(d.MaxX, c.x);
                d.MaxY = Mathf.Max(d.MaxY, c.y);
            }
            BuildingDef def = r.Def;
            if (def == null || !r.MayShow)
            {
                d.Kind = DrawableKind.Placeholder;
                d.SceneLayer = Grid.SceneLayer.Building;
                return d;
            }
            d.Def = def;
            d.SceneLayer = def.SceneLayer;
            Orient(ref d, def);
            if (def.isUtility && def.WidthInCells == 1 && def.HeightInCells == 1)
            {
                d.Kind = DrawableKind.Utility;
                d.Anim = FirstAnim(def);
                d.AnimName = UtilityAnimName(r.Part.Connections);
                return d;
            }
            if (def.BlockTileAtlas != null)
            {
                d.Kind = DrawableKind.Tile;
                d.TileBits = TileBits(bp, r.Part.X, r.Part.Y, def, tileAt);
                d.Atlas = d.Planned && def.BlockTilePlaceAtlas != null ? def.BlockTilePlaceAtlas : def.BlockTileAtlas;
                d.AtlasItem = PickAtlasItem(d.Atlas, d.TileBits);
                return d;
            }
            d.Kind = DrawableKind.Building;
            d.AnimName = string.IsNullOrEmpty(def.DefaultAnimState) ? "off" : def.DefaultAnimState;
            Database.BuildingFacadeResource facade = BlueprintGame.OwnedFacade(r.Part.Facade, def);
            if (facade != null && Assets.TryGetAnim(facade.AnimFile, out KAnimFile facadeAnim))
            {
                d.Anim = facadeAnim;
                d.Facade = facade.Id;
            }
            else
            {
                d.Anim = FirstAnim(def);
            }
            if (def.BuildingComplete != null && def.BuildingComplete.GetComponent<AnimTileable>() != null)
            {
                int cell = r.Part.Y * bp.Width + r.Part.X;
                d.HiddenCaps = SameNeighbours(bp, r, idAt, cell);
            }
            return d;
        }

        private static KAnimFile FirstAnim(BuildingDef def)
        {
            return def.AnimFiles != null && def.AnimFiles.Length > 0 ? def.AnimFiles[0] : null;
        }

        /// <summary>Rotatable.GetVisualizerRotation / Pivot / Offset for the def's width and permitted rotations.</summary>
        private static void Orient(ref Drawable d, BuildingDef def)
        {
            bool even = def.WidthInCells % 2 == 0;
            Vector2 pivot = even ? new Vector2(-0.5f, 0.5f) : new Vector2(0f, 0.5f);
            Vector2 offset = even ? new Vector2(0.5f, 0f) : Vector2.zero;
            PermittedRotations permitted = def.PermittedRotations;
            d.RotationDegrees = (permitted == PermittedRotations.R90 || permitted == PermittedRotations.R360)
                && d.Orientation <= Orientation.R270 ? -90f * (int)d.Orientation : 0f;
            d.FlipX = d.Orientation == Orientation.FlipH;
            d.FlipY = d.Orientation == Orientation.FlipV;
            if (d.FlipX)
            {
                pivot.x = -pivot.x;
                offset.x = -offset.x;
            }
            else if (d.FlipY)
            {
                offset.y = 1f;
            }
            d.Pivot = pivot;
            d.Offset = offset;
        }

        /// <summary>The conduit kanim anim for a connection mask: L, R, U, D in that order, "None" when empty
        /// (UtilityNetworkManager.GetVisualizerString).</summary>
        public static string UtilityAnimName(int mask)
        {
            string s = ((mask & 1) != 0 ? "L" : "") + ((mask & 2) != 0 ? "R" : "") + ((mask & 4) != 0 ? "U" : "") + ((mask & 8) != 0 ? "D" : "");
            return s.Length == 0 ? "None" : s;
        }

        /// <summary>Same-def neighbours inside the blueprint, as BlockTileRenderer.GetConnectionBits reads the world.</summary>
        public static int TileBits(Blueprint bp, int x, int y, BuildingDef def, IReadOnlyDictionary<int, BuildingDef> tileAt)
        {
            int bits = 0;
            bits |= Same(bp, x - 1, y + 1, def, tileAt) ? 0x80 : 0;
            bits |= Same(bp, x, y + 1, def, tileAt) ? 0x40 : 0;
            bits |= Same(bp, x + 1, y + 1, def, tileAt) ? 0x20 : 0;
            bits |= Same(bp, x - 1, y, def, tileAt) ? 0x10 : 0;
            bits |= Same(bp, x + 1, y, def, tileAt) ? 0x08 : 0;
            bits |= Same(bp, x - 1, y - 1, def, tileAt) ? 0x04 : 0;
            bits |= Same(bp, x, y - 1, def, tileAt) ? 0x02 : 0;
            bits |= Same(bp, x + 1, y - 1, def, tileAt) ? 0x01 : 0;
            return bits;
        }

        private static bool Same(Blueprint bp, int x, int y, BuildingDef def, IReadOnlyDictionary<int, BuildingDef> tileAt)
        {
            return x >= 0 && y >= 0 && x < bp.Width && y < bp.Height && tileAt.TryGetValue(y * bp.Width + x, out BuildingDef other) && other == def;
        }

        private static int SameNeighbours(Blueprint bp, ResolvedPart r, Dictionary<int, string> idAt, int cell)
        {
            int caps = 0;
            int x = r.Part.X;
            int y = r.Part.Y;
            string id = r.Part.PrefabId;
            caps |= x > 0 && Is(idAt, r.Layer, cell - 1, id) ? 1 : 0;
            caps |= x < bp.Width - 1 && Is(idAt, r.Layer, cell + 1, id) ? 2 : 0;
            caps |= y < bp.Height - 1 && Is(idAt, r.Layer, cell + bp.Width, id) ? 4 : 0;
            caps |= y > 0 && Is(idAt, r.Layer, cell - bp.Width, id) ? 8 : 0;
            return caps;
        }

        private static bool Is(Dictionary<int, string> idAt, BlueprintLayer layer, int cell, string id)
        {
            return idAt.TryGetValue(Key(layer, cell), out string other) && other == id;
        }

        /// <summary>The first atlas item whose required neighbours are all present and forbidden ones absent, read from
        /// the item names as BlockTileRenderer.RenderInfo does (two 8-digit binary fields before the 4-character
        /// extension). -1 when none matches. Parsed once per atlas.</summary>
        public static int PickAtlasItem(TextureAtlas atlas, int bits)
        {
            if (atlas == null || atlas.items == null || atlas.items.Length == 0)
            {
                return -1;
            }
            if (!atlasMasks.TryGetValue(atlas, out int[] masks))
            {
                masks = new int[atlas.items.Length * 2];
                try
                {
                    int forbiddenAt = atlas.items[0].name.Length - 4 - 8;
                    int requiredAt = forbiddenAt - 1 - 8;
                    for (int k = 0; k < atlas.items.Length; k++)
                    {
                        string name = atlas.items[k].name;
                        masks[2 * k] = Convert.ToInt32(name.Substring(requiredAt, 8), 2);
                        masks[2 * k + 1] = Convert.ToInt32(name.Substring(forbiddenAt, 8), 2);
                    }
                }
                catch (Exception e)
                {
                    GravitasToolkit.Core.Log.WarnOnce("Blueprints.Atlas." + atlas.name, e);
                    masks = Array.Empty<int>();
                }
                atlasMasks[atlas] = masks;
            }
            for (int k = 0; k < masks.Length / 2; k++)
            {
                if ((masks[2 * k] & bits) == masks[2 * k] && (masks[2 * k + 1] & bits) == 0)
                {
                    return k;
                }
            }
            return -1;
        }

        /// <summary>A tile quad as BlockTileRenderer.AddVertexInfo builds it: the cell grown by 0.25 on every side
        /// without a same-def neighbour, and the atlas item's uvBox corners as AddVertexInfo uses them ((x, w) for the
        /// quad's min corner, (z, y) for its max corner), trimmed by 1/32 on every side that has a neighbour. Gives the
        /// quad in cells and the UVs of its min and max corners.</summary>
        public static void TileQuad(int x, int y, int bits, Vector4 uvBox, out Rect quad, out Vector2 uvMin, out Vector2 uvMax)
        {
            const float Grow = 0.25f;
            const float Trim = 1f / 32f;
            Vector2 min = new Vector2(x, y);
            Vector2 max = min + Vector2.one;
            uvMin = new Vector2(uvBox.x, uvBox.w);
            uvMax = new Vector2(uvBox.z, uvBox.y);
            if ((bits & 0x10) == 0)
            {
                min.x -= Grow;
            }
            else
            {
                uvMin.x += Trim;
            }
            if ((bits & 0x08) == 0)
            {
                max.x += Grow;
            }
            else
            {
                uvMax.x -= Trim;
            }
            if ((bits & 0x40) == 0)
            {
                max.y += Grow;
            }
            else
            {
                uvMax.y -= Trim;
            }
            if ((bits & 0x02) == 0)
            {
                min.y -= Grow;
            }
            else
            {
                uvMin.y += Trim;
            }
            quad = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        /// <summary>The colour the game uses for a liquid or gas icon (Element.substance.uiColour), for pipe-contents
        /// markers; grey for items and unknown elements.</summary>
        public static Color ElementColour(string element)
        {
            if (!string.IsNullOrEmpty(element) && BlueprintGame.TryMaterial(element, out Tag _, out Element e) && e != null && e.substance != null)
            {
                return e.substance.uiColour;
            }
            return UnknownElementColour;
        }
    }
}
