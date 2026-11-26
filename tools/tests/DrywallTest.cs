// DrywallHidesPipes. arg: "list" (Drywall cells that also hold a pipe/rail/wire, z of each) | "make:<cell>"
// (builds a Drywall over a horizontal run of 6 cells starting at cell, then drags a liquid pipe, a wire, a rail and
// an automation wire through rows of it; reports z) | "z" (z of every drywall: in front / vanilla)
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class DrywallTest
    {
        static readonly ObjectLayer[] Utils = { ObjectLayer.LiquidConduit, ObjectLayer.GasConduit, ObjectLayer.SolidConduit, ObjectLayer.Wire, ObjectLayer.LogicWire };

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("Drywall " + arg, output);
            string[] a = arg.Split(':');
            float front = (Grid.GetLayerZ(Grid.SceneLayer.LogicWires) + Grid.GetLayerZ(Grid.SceneLayer.LogicGates)) * 0.5f;
            r.Info("front z=" + front + " backwall z=" + Grid.GetLayerZ(Grid.SceneLayer.Backwall) + " liquid conduit z=" + Grid.GetLayerZ(Grid.SceneLayer.LiquidConduits)
                + " wire z=" + Grid.GetLayerZ(Grid.SceneLayer.Wires) + " logic wire z=" + Grid.GetLayerZ(Grid.SceneLayer.LogicWires) + " building z=" + Grid.GetLayerZ(Grid.SceneLayer.Building));
            if (a[0] == "z")
            {
                int inFront = 0, vanilla = 0, other = 0;
                foreach (BuildingComplete b in Components.BuildingCompletes.Items)
                {
                    if (b == null || b.Def.PrefabID != "ExteriorWall") continue;
                    float z = b.transform.GetPosition().z;
                    if (Mathf.Approximately(z, front)) inFront++; else if (Mathf.Approximately(z, Grid.GetLayerZ(Grid.SceneLayer.Backwall))) vanilla++; else other++;
                }
                r.Info("drywalls in front=" + inFront + " at backwall z=" + vanilla + " other=" + other);
            }
            else if (a[0] == "list")
            {
                int n = 0;
                foreach (BuildingComplete b in Components.BuildingCompletes.Items)
                {
                    if (b == null || b.Def.PrefabID != "ExteriorWall") continue;
                    int cell = Grid.PosToCell(b);
                    var hits = Utils.Where(l => Grid.Objects[cell, (int)l] != null).Select(l => l.ToString()).ToList();
                    if (hits.Count == 0) continue;
                    if (n++ < 15) r.Info("drywall cell=" + cell + " world=" + Grid.WorldIdx[cell] + " z=" + b.transform.GetPosition().z + " with " + string.Join(",", hits));
                }
                r.Info("total drywalls over utilities: " + n);
            }
            else if (a[0] == "gas")
            {
                // Drywall cells holding a dense non-oxygen gas, to see whether the gas tint still shows over the wall.
                var seen = new HashSet<string>();
                foreach (BuildingComplete b in Components.BuildingCompletes.Items)
                {
                    if (b == null || b.Def.PrefabID != "ExteriorWall") continue;
                    int cell = Grid.PosToCell(b);
                    Element e = Grid.Element[cell];
                    if (!e.IsGas || e.id == SimHashes.Oxygen || Grid.Mass[cell] < 0.5f) continue;
                    if (seen.Add(e.id.ToString()) || seen.Count < 8) r.Info("cell=" + cell + " world=" + Grid.WorldIdx[cell] + " gas=" + e.id + " mass=" + Grid.Mass[cell]);
                    if (seen.Count > 6) break;
                }
            }
            else if (a[0] == "free")
            {
                // A free 10 x 6 block (no solid, no building or backwall, no utility) near the camera, in the camera's world.
                int near = Kit.CameraCell();
                Vector2I c0 = Grid.CellToXY(near);
                for (int rad = 0; rad < 60; rad++)
                for (int dy = -rad; dy <= rad; dy++)
                for (int dx = -rad; dx <= rad; dx++)
                {
                    if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != rad) continue;
                    int s = Grid.XYToCell(c0.x + dx, c0.y + dy);
                    bool ok = true;
                    for (int y = -1; y < 5 && ok; y++)
                    for (int x = -2; x < 8 && ok; x++)
                    {
                        int c = Grid.OffsetCell(s, x, y);
                        ok = Grid.IsValidCell(c) && Grid.WorldIdx[c] == Grid.WorldIdx[near] && Grid.IsVisible(c) && !Grid.Solid[c] && !Grid.Foundation[c]
                            && Grid.Objects[c, (int)ObjectLayer.Building] == null && Grid.Objects[c, (int)ObjectLayer.Backwall] == null
                            && !Utils.Any(l => Grid.Objects[c, (int)l] != null) && Grid.Objects[c, (int)ObjectLayer.Plants] == null;
                    }
                    if (ok) { r.Info("free start cell=" + s); r.Summary(); yield break; }
                }
                r.Info("none found");
            }
            else if (a[0] == "make")
            {
                int start = int.Parse(a[1]);
                var walls = new List<GameObject>();
                for (int dy = 0; dy < 4; dy++)
                {
                    for (int dx = 0; dx < 6; dx++)
                    {
                        int c = Grid.OffsetCell(start, dx, dy);
                        GameObject w = Kit.SpawnBuilding("ExteriorWall", c, out string fail);
                        if (w == null) r.Info("wall at " + c + " failed: " + fail); else walls.Add(w);
                    }
                }
                yield return Kit.Frames(3);
                Kit.Focus(walls[0], 8f);
                yield return Kit.Frames(3);
                string[] defs = { "LiquidConduit", "Wire", "SolidConduit", "LogicWire" };
                for (int dy = 0; dy < 4; dy++)
                {
                    var cells = new List<int>();
                    for (int dx = -1; dx < 7; dx++) cells.Add(Grid.OffsetCell(start, dx, dy));
                    yield return Kit.DragUtility(defs[dy], cells);
                }
                yield return Kit.Frames(5);
                for (int dy = 0; dy < 4; dy++)
                {
                    int c = Grid.OffsetCell(start, 2, dy);
                    GameObject w = Grid.Objects[c, (int)ObjectLayer.Backwall];
                    r.Info("row " + dy + " (" + defs[dy] + "): wall z=" + (w != null ? w.transform.GetPosition().z.ToString() : "none")
                        + " utility present=" + Utils.Any(l => Grid.Objects[c, (int)l] != null));
                }
            }
            r.Summary();
        }
    }
}
