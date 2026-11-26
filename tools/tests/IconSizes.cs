using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class IconSizes
    {
        public static string Run(string arg)
        {
            var sb = new StringBuilder();
            foreach (string id in new[] { "ExteriorWall", "Tile", "BunkerTile", "CarpetTile", "StorageTile", "MiniPod", "Ladder", "GravitasToolkit_NaturalBackwall" })
            {
                BuildingDef def = Assets.GetBuildingDef(id);
                if (def == null) { sb.AppendLine(id + " no def"); continue; }
                Sprite s = def.GetUISprite();
                sb.AppendLine(id + " rect=" + s.rect + " ppu=" + s.pixelsPerUnit + " native=" + (s.rect.size / s.pixelsPerUnit * 100f));
            }
            sb.AppendLine("RESULT PASS 1/1");
            return sb.ToString();
        }
    }
}

