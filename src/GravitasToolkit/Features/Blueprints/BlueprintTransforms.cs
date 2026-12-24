using System;
using System.Collections.Generic;
using UnityEngine;

namespace GravitasToolkit.Features.Blueprints
{
    public enum MaterialMode
    {
        /// <summary>The saved materials, with an automatic substitute where the colony has none or does not know it.</summary>
        AsSaved,
        /// <summary>For every ingredient, the valid discovered material the colony has most of.</summary>
        MostInStock,
    }

    /// <summary>The player's material choices for a placement (session only; the file is never changed).</summary>
    public sealed class MaterialChoices
    {
        public MaterialMode Mode = MaterialMode.AsSaved;

        /// <summary>Saved material name -&gt; chosen replacement, applied everywhere in the placement.</summary>
        public readonly Dictionary<string, Tag> Swaps = new Dictionary<string, Tag>();
    }

    /// <summary>Empty lines cut from a blueprint's edges, in cells.</summary>
    public struct BlueprintTrim
    {
        public int Left;

        public int Right;

        public int Bottom;

        public int Top;
    }

    /// <summary>
    /// Transformations applied before placing: left-right mirroring (whole blueprint only; rotation is not
    /// offered), keeping a layer selection, and choosing each part's materials.
    /// Pure functions of the blueprint and the game's defs; main thread (defs, discovery and stock are game state).
    /// </summary>
    public static class BlueprintTransforms
    {
        private static readonly List<Vector2I> scratchA = new List<Vector2I>(16);
        private static readonly List<Vector2I> scratchB = new List<Vector2I>(16);

        /// <summary>
        /// The part mirrored left-right within a blueprint <paramref name="width"/> wide. True when the result is
        /// faithful: the footprint is the mirror image and every port (pipe, power, automation, particle) lands on the
        /// mirrored cell. The orientations tried are the def's permitted ones, preferring FlipH (the mirrored look),
        /// then the current one. Buildings that can turn freely (R360: bridges, gates) and have no exact match follow
        /// one rule: a horizontal one turns R180 so its input and output swap, a vertical one keeps its
        /// orientation. False (blocking) for anything else, such as an unrotatable building with ports off its centre
        /// line (Electrolyzer). <paramref name="mirrored"/> is always set: on false it keeps the orientation and only
        /// moves the footprint, which is right for the drawing but not for placing.
        /// Utility segments swap their Left and Right bits. Parts unknown to this game mirror by their stored footprint.
        /// </summary>
        public static bool TryMirrorPart(BlueprintPart part, BuildingDef def, int width, out BlueprintPart mirrored)
        {
            mirrored = part.Clone();
            MirrorSettings(mirrored);
            if (def == null || (def.isUtility && def.WidthInCells == 1 && def.HeightInCells == 1))
            {
                if (def == null && (part.Width > 1 || part.Height > 1))
                {
                    PlaceByFootprint(part, null, part.Orientation, width, mirrored);
                }
                else
                {
                    mirrored.X = width - 1 - part.X;
                }
                int c = part.Connections;
                mirrored.Connections = (c & ~3) | ((c & 1) != 0 ? 2 : 0) | ((c & 2) != 0 ? 1 : 0);
                return true;
            }
            DefPort[] ports = BlueprintGame.PortsOf(def);
            foreach (Orientation candidate in Candidates(def.PermittedRotations, part.Orientation))
            {
                if (Matches(part, def, ports, candidate, width, out int x, out int y))
                {
                    mirrored.X = x;
                    mirrored.Y = y;
                    mirrored.Orientation = candidate;
                    return true;
                }
            }
            if (def.PermittedRotations == PermittedRotations.R360)
            {
                Orientation o = part.Orientation;
                Orientation turned = o == Orientation.Neutral ? Orientation.R180 : o == Orientation.R180 ? Orientation.Neutral : o;
                PlaceByFootprint(part, def, turned, width, mirrored);
                return true;
            }
            PlaceByFootprint(part, def, part.Orientation, width, mirrored);
            return false;
        }

        /// <summary>The whole blueprint mirrored left-right (parts, context, carried, edge ports). Parts that cannot be
        /// mirrored faithfully are mirrored by footprint only; check <see cref="BlueprintAnalysis.MirrorCheck"/> first.</summary>
        public static Blueprint Mirror(Blueprint bp)
        {
            Blueprint copy = bp.Clone();
            int w = bp.Width;
            for (int i = 0; i < copy.Parts.Count; i++)
            {
                TryMirrorPart(bp.Parts[i], BlueprintGame.Def(bp.Parts[i].PrefabId), w, out BlueprintPart mirrored);
                copy.Parts[i] = mirrored;
            }
            if (copy.ContextCells != null)
            {
                for (int y = 0; y < bp.Height; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        copy.ContextCells[y * w + x] = bp.ContextCells[y * w + (w - 1 - x)];
                    }
                }
            }
            foreach (CarriedEntry entry in copy.Carried)
            {
                entry.X = w - 1 - entry.X;
            }
            foreach (EdgePort port in copy.Ports)
            {
                port.X = w - 1 - port.X;
                port.Side = port.Side == PortSide.Left ? PortSide.Right : port.Side == PortSide.Right ? PortSide.Left : port.Side;
            }
            copy.Touch();
            return copy;
        }

        /// <summary>A copy holding only the parts of the layers in <paramref name="layerMask"/> (context, carried and
        /// ports kept for their layers). Parts keep their order, which is not the build order: use
        /// <see cref="BlueprintDrawing"/> or sort by <see cref="ResolvedPart.Layer"/>.</summary>
        public static Blueprint KeepLayers(Blueprint bp, byte layerMask)
        {
            Blueprint copy = bp.Clone();
            IReadOnlyList<ResolvedPart> resolved = BlueprintAnalysis.For(bp).Parts;
            copy.Parts.Clear();
            for (int i = 0; i < resolved.Count; i++)
            {
                if (BlueprintLayers.Contains(layerMask, resolved[i].Layer))
                {
                    copy.Parts.Add(bp.Parts[i].Clone());
                }
            }
            copy.Carried.RemoveAll(c => !BlueprintLayers.Contains(layerMask, c.Layer));
            copy.Ports.RemoveAll(p => !BlueprintLayers.Contains(layerMask, p.Layer));
            copy.Touch();
            return copy;
        }

        /// <summary>
        /// <see cref="Cut"/>, and the blueprint shrinks to fit what is left.
        /// </summary>
        public static Blueprint Without(Blueprint bp, ICollection<int> removed, out BlueprintTrim trim)
        {
            Blueprint copy = Cut(bp, removed);
            trim = EmptyEdges(copy);
            Crop(copy, trim);
            copy.Touch();
            return copy;
        }

        /// <summary>
        /// A copy without the parts at <paramref name="removed"/> (indices), the same size. Pipes and wires that ran into a
        /// removed piece end there.
        /// </summary>
        public static Blueprint Cut(Blueprint bp, ICollection<int> removed)
        {
            BlueprintAnalysis before = BlueprintAnalysis.For(bp);
            IReadOnlyList<ResolvedPart> parts = before.Parts;
            Blueprint copy = bp.Clone();
            copy.Parts.Clear();
            HashSet<long> cut = new HashSet<long>();
            HashSet<long> kept = new HashSet<long>();
            foreach (ResolvedPart part in parts)
            {
                bool gone = removed.Contains(part.Index);
                if (gone && part.Part.Connections != 0)
                {
                    cut.Add(CellKey(part.Layer, part.Part.X, part.Part.Y));
                }
                if (!gone)
                {
                    foreach (Vector2I cell in part.Cells)
                    {
                        kept.Add(CellKey(part.Layer, cell.x, cell.y));
                    }
                }
            }
            foreach (ResolvedPart part in parts)
            {
                if (removed.Contains(part.Index))
                {
                    continue;
                }
                BlueprintPart clone = part.Part.Clone();
                clone.Connections = Uncut(clone.Connections, UtilityConnections.Left, part, -1, 0, cut);
                clone.Connections = Uncut(clone.Connections, UtilityConnections.Right, part, 1, 0, cut);
                clone.Connections = Uncut(clone.Connections, UtilityConnections.Up, part, 0, 1, cut);
                clone.Connections = Uncut(clone.Connections, UtilityConnections.Down, part, 0, -1, cut);
                copy.Parts.Add(clone);
            }
            copy.Ports.RemoveAll(p => !kept.Contains(CellKey(p.Layer, p.X, p.Y)));
            copy.Touch();

            // A network may have lost the cell its contents were noted at, or come apart.
            copy.Carried.Clear();
            foreach (UtilityNetwork network in BlueprintAnalysis.For(copy).Networks)
            {
                if (network.Cells.Count == 0)
                {
                    continue;
                }
                Vector2I cell = network.Cells[0];
                string carried = before.NetworkAt(network.Layer, cell.x, cell.y)?.Carried;
                if (carried != null)
                {
                    copy.Carried.Add(new CarriedEntry { Layer = network.Layer, X = cell.x, Y = cell.y, Element = carried });
                }
            }
            return copy;
        }

        /// <summary>The blueprint inside a larger frame, its lower left corner at (left, bottom).</summary>
        public static Blueprint Framed(Blueprint bp, int left, int bottom, int width, int height)
        {
            Blueprint copy = bp.Clone();
            Crop(copy, new BlueprintTrim { Left = -left, Bottom = -bottom, Right = bp.Width + left - width, Top = bp.Height + bottom - height });
            copy.Touch();
            return copy;
        }

        private static long CellKey(BlueprintLayer layer, int x, int y) => ((long)layer << 40) | ((long)(y & 0xFFFFF) << 20) | (long)(x & 0xFFFFF);

        private static int Uncut(int connections, UtilityConnections side, ResolvedPart part, int dx, int dy, HashSet<long> cut)
        {
            return (connections & (int)side) != 0 && cut.Contains(CellKey(part.Layer, part.Part.X + dx, part.Part.Y + dy)) ? connections & ~(int)side : connections;
        }

        /// <summary>The empty lines around the parts; none when the blueprint holds nothing.</summary>
        private static BlueprintTrim EmptyEdges(Blueprint bp)
        {
            BlueprintTrim room = new BlueprintTrim { Left = bp.Width, Right = bp.Width, Bottom = bp.Height, Top = bp.Height };
            foreach (ResolvedPart part in BlueprintAnalysis.For(bp).Parts)
            {
                foreach (Vector2I cell in part.Cells)
                {
                    room.Left = Math.Min(room.Left, Math.Max(0, cell.x));
                    room.Right = Math.Min(room.Right, Math.Max(0, bp.Width - 1 - cell.x));
                    room.Bottom = Math.Min(room.Bottom, Math.Max(0, cell.y));
                    room.Top = Math.Min(room.Top, Math.Max(0, bp.Height - 1 - cell.y));
                }
            }
            return bp.Parts.Count > 0 ? room : default;
        }

        /// <summary>Moves the edges in, or out where the trim is negative.</summary>
        private static void Crop(Blueprint bp, BlueprintTrim trim)
        {
            int width = bp.Width - trim.Left - trim.Right;
            int height = bp.Height - trim.Bottom - trim.Top;
            if (bp.ContextCells != null)
            {
                byte[] cells = new byte[width * height];
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        int fromX = x + trim.Left;
                        int fromY = y + trim.Bottom;
                        bool inside = fromX >= 0 && fromY >= 0 && fromX < bp.Width && fromY < bp.Height;
                        cells[y * width + x] = inside ? bp.ContextCells[fromY * bp.Width + fromX] : Blueprint.NoContext;
                    }
                }
                bp.ContextCells = cells;
            }
            bp.Width = width;
            bp.Height = height;
            foreach (BlueprintPart part in bp.Parts)
            {
                part.X -= trim.Left;
                part.Y -= trim.Bottom;
            }
            foreach (CarriedEntry entry in bp.Carried)
            {
                entry.X -= trim.Left;
                entry.Y -= trim.Bottom;
            }
            foreach (EdgePort port in bp.Ports)
            {
                port.X -= trim.Left;
                port.Y -= trim.Bottom;
            }
        }

        /// <summary>
        /// The materials to place a part with, one per recipe ingredient. A swap is used when it is valid for that
        /// ingredient. Otherwise Most in stock picks the valid discovered material with the most stock; As saved keeps
        /// the saved one unless it is unknown here, undiscovered or out of stock, and then substitutes the best-stocked
        /// valid one (undiscovered materials are never chosen). <paramref name="substituted"/> is true when any
        /// ingredient differs from the file. Null when the part has no def.
        /// </summary>
        public static Tag[] MaterialsForPlacement(ResolvedPart r, MaterialChoices choices, out bool substituted)
        {
            substituted = false;
            if (r.Def == null || r.Def.MaterialCategory == null)
            {
                return null;
            }
            int count = r.Def.MaterialCategory.Length;
            Tag[] result = new Tag[count];
            for (int i = 0; i < count; i++)
            {
                string saved = i < r.Part.Materials.Length ? r.Part.Materials[i] : string.Empty;
                List<Tag> valid = BlueprintGame.MaterialsFor(r.Def.MaterialCategory[i]);
                bool savedOk = BlueprintGame.TryMaterial(saved, out Tag savedTag, out Element _) && valid.Contains(savedTag);
                Tag chosen = Tag.Invalid;
                if (choices != null && choices.Swaps.TryGetValue(saved, out Tag swap) && valid.Contains(swap))
                {
                    chosen = swap;
                }
                else if (choices != null && choices.Mode == MaterialMode.MostInStock)
                {
                    chosen = BestInStock(valid, savedOk ? savedTag : Tag.Invalid);
                }
                else if (savedOk && BlueprintGame.IsDiscovered(savedTag) && BlueprintGame.Stock(savedTag) > 0f)
                {
                    chosen = savedTag;
                }
                else
                {
                    chosen = BestInStock(valid, Tag.Invalid);
                    if (!chosen.IsValid && savedOk)
                    {
                        chosen = savedTag;
                    }
                }
                if (!chosen.IsValid)
                {
                    chosen = valid.Count > 0 ? valid[0] : new Tag(saved);
                }
                result[i] = chosen;
                substituted |= !savedOk || chosen != savedTag;
            }
            return result;
        }

        private static Tag BestInStock(List<Tag> valid, Tag prefer)
        {
            Tag best = Tag.Invalid;
            float bestStock = -1f;
            foreach (Tag tag in valid)
            {
                if (!BlueprintGame.IsDiscovered(tag))
                {
                    continue;
                }
                float stock = BlueprintGame.Stock(tag);
                if (stock > bestStock || (stock == bestStock && tag == prefer))
                {
                    best = tag;
                    bestStock = stock;
                }
            }
            return best;
        }

        // ---- Mirroring helpers -----------------------------------------------------------------------

        private static IEnumerable<Orientation> Candidates(PermittedRotations permitted, Orientation current)
        {
            if (permitted == PermittedRotations.FlipH)
            {
                yield return current == Orientation.FlipH ? Orientation.Neutral : Orientation.FlipH;
            }
            yield return current;
            switch (permitted)
            {
                case PermittedRotations.R90:
                    yield return current == Orientation.R90 ? Orientation.Neutral : Orientation.R90;
                    break;
                case PermittedRotations.R360:
                    for (Orientation o = Orientation.Neutral; o <= Orientation.R270; o++)
                    {
                        if (o != current)
                        {
                            yield return o;
                        }
                    }
                    break;
                case PermittedRotations.FlipV:
                    yield return current == Orientation.FlipV ? Orientation.Neutral : Orientation.FlipV;
                    break;
            }
        }

        /// <summary>Does placing <paramref name="def"/> with <paramref name="candidate"/> reproduce the mirror image of
        /// <paramref name="part"/> (cells and ports)? Gives the origin that does.</summary>
        private static bool Matches(BlueprintPart part, BuildingDef def, DefPort[] ports, Orientation candidate, int width, out int x, out int y)
        {
            scratchA.Clear();
            BlueprintGame.Footprint(part, def, scratchA);
            for (int i = 0; i < scratchA.Count; i++)
            {
                scratchA[i] = new Vector2I(width - 1 - scratchA[i].x, scratchA[i].y);
            }
            BlueprintPart trial = new BlueprintPart { X = 0, Y = 0, Orientation = candidate };
            scratchB.Clear();
            BlueprintGame.Footprint(trial, def, scratchB);
            Bounds(scratchA, out int ax, out int ay);
            Bounds(scratchB, out int bx, out int by);
            x = ax - bx;
            y = ay - by;
            if (scratchA.Count != scratchB.Count)
            {
                return false;
            }
            for (int i = 0; i < scratchB.Count; i++)
            {
                if (!scratchA.Contains(new Vector2I(scratchB[i].x + x, scratchB[i].y + y)))
                {
                    return false;
                }
            }
            foreach (DefPort port in ports)
            {
                CellOffset was = Rotatable.GetRotatedCellOffset(port.Offset, part.Orientation);
                int wantX = width - 1 - (part.X + was.x);
                int wantY = part.Y + was.y;
                CellOffset now = Rotatable.GetRotatedCellOffset(port.Offset, candidate);
                if (x + now.x != wantX || y + now.y != wantY)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>Puts <paramref name="mirrored"/> with <paramref name="orientation"/> so its footprint's bounding
        /// box is the mirror of the original's.</summary>
        private static void PlaceByFootprint(BlueprintPart part, BuildingDef def, Orientation orientation, int width, BlueprintPart mirrored)
        {
            scratchA.Clear();
            BlueprintGame.Footprint(part, def, scratchA);
            int maxX = int.MinValue;
            int minY = int.MaxValue;
            foreach (Vector2I c in scratchA)
            {
                maxX = Mathf.Max(maxX, c.x);
                minY = Mathf.Min(minY, c.y);
            }
            BlueprintPart trial = new BlueprintPart { Orientation = orientation, Width = part.Width, Height = part.Height };
            scratchB.Clear();
            BlueprintGame.Footprint(trial, def, scratchB);
            Bounds(scratchB, out int bx, out int by);
            mirrored.X = width - 1 - maxX - bx;
            mirrored.Y = minY - by;
            mirrored.Orientation = orientation;
        }

        private static void Bounds(List<Vector2I> cells, out int minX, out int minY)
        {
            minX = int.MaxValue;
            minY = int.MaxValue;
            foreach (Vector2I c in cells)
            {
                minX = Mathf.Min(minX, c.x);
                minY = Mathf.Min(minY, c.y);
            }
        }

        private static void MirrorSettings(BlueprintPart part)
        {
            if (part.Settings == null)
            {
                return;
            }
            foreach (ISettingsConverter converter in SettingsConverters.All)
            {
                if (converter is IMirrorableSettings mirrorable)
                {
                    mirrorable.Mirror(part.Settings);
                }
            }
        }
    }
}
