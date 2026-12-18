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
        }

        private static void GetConnectionBits_Postfix(int x, int y, int query_layer, ref Rendering.BlockTileRenderer.Bits __result)
        {
            if (!instance.Active)
            {
                return;
            }
            try
            {
                GameObject go = Grid.Objects[y * Grid.WidthInCells + x, query_layer];
                if (go == null || !go.TryGetComponent(out Building building) || (int)building.Def.ReplacementLayer != query_layer)
                {
                    return;
                }
                BuildingDef def = building.Def;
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
            if (x < 0 || y < 0 || x >= Grid.WidthInCells || y >= Grid.HeightInCells)
            {
                return 0;
            }
            GameObject go = Grid.Objects[y * Grid.WidthInCells + x, layer];
            return go != null && go.TryGetComponent(out Building building) && building.Def == def ? bit : 0;
        }
    }
}
