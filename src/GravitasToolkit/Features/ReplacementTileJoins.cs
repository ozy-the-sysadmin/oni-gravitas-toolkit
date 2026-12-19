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
    /// kind around it, as a tile planned on an empty cell does. Drawing only; nothing saved.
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
        }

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
            return target != null && src.TryGetComponent(out Rendering.IBlockTileInfo a) && target.TryGetComponent(out Rendering.IBlockTileInfo b)
                && a.GetBlockTileConnectorID() == b.GetBlockTileConnectorID() ? bit : 0;
        }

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
