// BuildableBackwall: build one (finished building via BuildingDef.Build) on a cell without backwall; the cell becomes
// natural backwall and nothing is left behind.
using System.Collections;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class BackwallBuildTest
    {
        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("BackwallBuild", output);
            const string id = "GravitasToolkit_NaturalBackwall";
            BuildingDef def = Assets.GetBuildingDef(id);
            if (!r.Require(def != null, "def registered")) { r.Summary(); yield break; }
            int near = Kit.CameraCell();
            int cell = Grid.InvalidCell;
            Vector2I c0 = Grid.CellToXY(near);
            for (int rad = 0; rad < 25 && cell == Grid.InvalidCell; rad++)
                for (int dy = -rad; dy <= rad && cell == Grid.InvalidCell; dy++)
                    for (int dx = -rad; dx <= rad; dx++)
                    {
                        int c = Grid.XYToCell(c0.x + dx, c0.y + dy);
                        if (Grid.IsValidCell(c) && Grid.IsVisible(c) && !Grid.Solid[c] && !BackwallManager.HasBackwall(c)
                            && Grid.Objects[c, (int)ObjectLayer.Backwall] == null && Grid.Objects[c, (int)ObjectLayer.Building] == null
                            && def.IsValidPlaceLocation(null, c, Orientation.Neutral, out _)) { cell = c; break; }
                    }
            if (!r.Require(cell != Grid.InvalidCell, "found a cell without backwall")) { r.Summary(); yield break; }
            r.Info("cell " + cell + " " + Grid.CellToXY(cell));
            GameObject go = Kit.SpawnBuilding(id, cell, out string fail);
            r.Check(go != null, "built", fail);
            yield return Kit.Frames(10);
            r.Check(BackwallManager.HasBackwall(cell), "cell now has natural backwall");
            var idx = BackwallManager.At(cell);
            r.Info("backwall at cell: " + idx);
            r.Check(go == null, "building object removed");
            r.Check(Grid.Objects[cell, (int)ObjectLayer.Backwall] == null, "no object left on the backwall layer");
            r.Check(Kit.Find(id).Count == 0, "no " + id + " objects left anywhere");
            CameraController.Instance.SetPosition(Grid.CellToPosCCC(cell, Grid.SceneLayer.Front));
            r.Summary();
        }
    }
}
