using System;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// A tile ordered over another tile (a tile over a mesh, airflow or insulated tile) draws its construction sketch on the
    /// replacement layer, and BlockTileRenderer.GetConnectionBits joins it only to other replacements of the same kind on
    /// that layer: it stood as a lone framed block in the middle of its row. Here it also joins the built tiles of its own
    /// kind around it, as a tile planned on an empty cell does. The other way round too: on the tile layer, a cell with
    /// such an order counts as the kind it will be, so the tiles beside it, and the old tile below the sketch, draw no end
    /// frame between them. Drawing only; nothing saved.
    /// Finished tiles of the same kind and material always join: True Tiles joins by a material it keeps per cell, and
    /// loses it when a tile replaces a mesh or airflow tile (the game removes the old tile after building the new one).
    /// </summary>
    [FeatureInfo(FeatureCategory.Interface, "building:Tile")]
    internal sealed class ReplacementTileJoins : Feature
    {
        private static ReplacementTileJoins instance;

        public ReplacementTileJoins()
        {
            instance = this;
        }

        public override string Id => "ReplacementTileJoins";

        public override bool IsWanted(Options options) => options.ReplacementTileJoins;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(Rendering.BlockTileRenderer), nameof(Rendering.BlockTileRenderer.GetConnectionBits)),
                nameof(GetConnectionBits_Postfix), "BlockTileRenderer.GetConnectionBits");
            Postfix(AccessTools.Method(typeof(Rendering.BlockTileRenderer), nameof(Rendering.BlockTileRenderer.GetDecorConnectionBits)),
                nameof(GetDecorConnectionBits_Postfix), "BlockTileRenderer.GetDecorConnectionBits");
            Postfix(AccessTools.Method(typeof(Constructable), nameof(Constructable.UnmarkArea)),
                nameof(UnmarkArea_Postfix), "Constructable.UnmarkArea");
        }

        protected override void OnActiveChanged()
        {
            Rendering.BlockTileRenderer renderer = World.Instance != null ? World.Instance.blockTileRenderer : null;
            if (renderer == null)
            {
                return;
            }
            foreach (Rendering.BlockTileRenderer.RenderInfo info in renderer.renderInfo.Values)
            {
                foreach (int cell in info.occupiedCells.Keys)
                {
                    info.MarkDirty(cell);
                }
            }
        }

        /// <summary>The game redraws the row when an order is placed or built, not when it is cancelled.</summary>
        private static void UnmarkArea_Postfix(Constructable __instance)
        {
            if (!instance.Active || !__instance.IsReplacementTile || World.Instance == null || World.Instance.blockTileRenderer == null)
            {
                return;
            }
            try
            {
                BuildingDef def = __instance.building.Def;
                if (def.BlockTileAtlas != null)
                {
                    TileVisualizer.RefreshCell(Grid.PosToCell(__instance), def.TileLayer, def.ReplacementLayer);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ReplacementTileJoins.Cancel", e);
            }
        }

        /// <summary>The tile ordered over the one at x, y, or null.</summary>
        private static GameObject OrderAt(int x, int y)
        {
            GameObject go = At(x, y, (int)ObjectLayer.ReplacementTile);
            return go != null && go.TryGetComponent(out Constructable _) ? go : null;
        }

        /// <summary>
        /// The sides on which a tile of the tile layer meets one of the same kind once the orders over either are built;
        /// <paramref name="trim"/>: of the same trim. Pairs without an order are the game's, and join when of one material.
        /// </summary>
        private static Rendering.BlockTileRenderer.Bits JoinsOnceBuilt(int x, int y, int layer, bool trim, Rendering.BlockTileRenderer.Bits joined)
        {
            Rendering.BlockTileRenderer.Bits bits = 0;
            GameObject tile = At(x, y, layer);
            if (tile == null || layer != (int)ObjectLayer.FoundationTile)
            {
                return bits;
            }
            GameObject order = OrderAt(x, y);
            for (int i = 0; i < Around.Length; i++)
            {
                (int dx, int dy, Rendering.BlockTileRenderer.Bits bit) = Around[i];
                if ((joined & bit) != 0 || (trim && dy != 0))
                {
                    continue;
                }
                GameObject beside = OrderAt(x + dx, y + dy);
                if (order == null && beside == null)
                {
                    if (!trim && SameTile(tile, At(x + dx, y + dy, layer)))
                    {
                        bits |= bit;
                    }
                    continue;
                }
                GameObject self = order != null ? order : tile;
                if (beside == null)
                {
                    beside = At(x + dx, y + dy, layer);
                }
                if (beside != null && (trim ? SameTrim(self, beside)
                    : self.TryGetComponent(out Building a) && beside.TryGetComponent(out Building b) && a.Def == b.Def))
                {
                    bits |= bit;
                }
            }
            return bits;
        }

        private static bool SameTile(GameObject a, GameObject b) =>
            b != null && a.TryGetComponent(out Building tile) && b.TryGetComponent(out Building other) && tile.Def == other.Def
                && a.TryGetComponent(out PrimaryElement material) && b.TryGetComponent(out PrimaryElement otherMaterial)
                && material.ElementID == otherMaterial.ElementID;

        private static readonly (int, int, Rendering.BlockTileRenderer.Bits)[] Around =
        {
            (-1, -1, Rendering.BlockTileRenderer.Bits.DownLeft),
            (0, -1, Rendering.BlockTileRenderer.Bits.Down),
            (1, -1, Rendering.BlockTileRenderer.Bits.DownRight),
            (-1, 0, Rendering.BlockTileRenderer.Bits.Left),
            (1, 0, Rendering.BlockTileRenderer.Bits.Right),
            (-1, 1, Rendering.BlockTileRenderer.Bits.UpLeft),
            (0, 1, Rendering.BlockTileRenderer.Bits.Up),
            (1, 1, Rendering.BlockTileRenderer.Bits.UpRight),
        };

        /// <summary>The top and bottom trims: as the game's for a built tile, with the built tiles beside and above.</summary>
        private static void GetDecorConnectionBits_Postfix(int x, int y, int query_layer, ref Rendering.BlockTileRenderer.Bits __result)
        {
            if (!instance.Active)
            {
                return;
            }
            try
            {
                if (!(Replacement(x, y, query_layer) is BuildingDef def))
                {
                    __result |= JoinsOnceBuilt(x, y, query_layer, trim: true, joined: __result);
                    return;
                }
                GameObject go = Grid.Objects[y * Grid.WidthInCells + x, query_layer];
                int layer = (int)def.TileLayer;
                __result |= Any(x - 1, y - 1, layer, Rendering.BlockTileRenderer.Bits.DownLeft)
                    | Any(x, y - 1, layer, Rendering.BlockTileRenderer.Bits.Down)
                    | Any(x + 1, y - 1, layer, Rendering.BlockTileRenderer.Bits.DownRight)
                    | Any(x - 1, y + 1, layer, Rendering.BlockTileRenderer.Bits.UpLeft)
                    | Any(x, y + 1, layer, Rendering.BlockTileRenderer.Bits.Up)
                    | Any(x + 1, y + 1, layer, Rendering.BlockTileRenderer.Bits.UpRight)
                    | SameTrim(go, x - 1, y, layer, Rendering.BlockTileRenderer.Bits.Left)
                    | SameTrim(go, x + 1, y, layer, Rendering.BlockTileRenderer.Bits.Right);
            }
            catch (Exception e)
            {
                Log.WarnOnce("ReplacementTileJoins.Decor", e);
            }
        }

        /// <summary>The kind of the replacement tile drawn at x, y when <paramref name="query_layer"/> is its replacement layer.</summary>
        private static BuildingDef Replacement(int x, int y, int query_layer)
        {
            GameObject go = Grid.Objects[y * Grid.WidthInCells + x, query_layer];
            return go != null && go.TryGetComponent(out Building building) && (int)building.Def.ReplacementLayer == query_layer ? building.Def : null;
        }

        private static GameObject At(int x, int y, int layer) =>
            x < 0 || y < 0 || x >= Grid.WidthInCells || y >= Grid.HeightInCells ? null : Grid.Objects[y * Grid.WidthInCells + x, layer];

        private static Rendering.BlockTileRenderer.Bits Any(int x, int y, int layer, Rendering.BlockTileRenderer.Bits bit) =>
            At(x, y, layer) != null ? bit : 0;

        /// <summary>BlockTileRenderer.IsDecorConnectable: trims join between tiles of the same connector.</summary>
        private static Rendering.BlockTileRenderer.Bits SameTrim(GameObject src, int x, int y, int layer, Rendering.BlockTileRenderer.Bits bit)
        {
            GameObject target = At(x, y, layer);
            return target != null && SameTrim(src, target) ? bit : 0;
        }

        private static bool SameTrim(GameObject src, GameObject target) =>
            TrimOf(src) is int trim && trim == TrimOf(target);

        /// <summary>The trim's connector, read from the finished building: the game leaves it unset on one under construction.</summary>
        private static int? TrimOf(GameObject go) =>
            go.TryGetComponent(out Building building) && building.Def.BuildingComplete != null
                && building.Def.BuildingComplete.TryGetComponent(out Rendering.IBlockTileInfo info) ? info.GetBlockTileConnectorID() : (int?)null;

        private static void GetConnectionBits_Postfix(int x, int y, int query_layer, ref Rendering.BlockTileRenderer.Bits __result)
        {
            if (!instance.Active)
            {
                return;
            }
            try
            {
                if (!(Replacement(x, y, query_layer) is BuildingDef def))
                {
                    __result |= JoinsOnceBuilt(x, y, query_layer, trim: false, joined: __result);
                    return;
                }
                int layer = (int)def.TileLayer;
                __result |= Join(x - 1, y - 1, layer, def, Rendering.BlockTileRenderer.Bits.DownLeft)
                    | Join(x, y - 1, layer, def, Rendering.BlockTileRenderer.Bits.Down)
                    | Join(x + 1, y - 1, layer, def, Rendering.BlockTileRenderer.Bits.DownRight)
                    | Join(x - 1, y, layer, def, Rendering.BlockTileRenderer.Bits.Left)
                    | Join(x + 1, y, layer, def, Rendering.BlockTileRenderer.Bits.Right)
                    | Join(x - 1, y + 1, layer, def, Rendering.BlockTileRenderer.Bits.UpLeft)
                    | Join(x, y + 1, layer, def, Rendering.BlockTileRenderer.Bits.Up)
                    | Join(x + 1, y + 1, layer, def, Rendering.BlockTileRenderer.Bits.UpRight);
            }
            catch (Exception e)
            {
                Log.WarnOnce("ReplacementTileJoins", e);
            }
        }

        private static Rendering.BlockTileRenderer.Bits Join(int x, int y, int layer, BuildingDef def, Rendering.BlockTileRenderer.Bits bit)
        {
            GameObject go = At(x, y, layer);
            return go != null && go.TryGetComponent(out Building building) && building.Def == def ? bit : 0;
        }
    }
}
