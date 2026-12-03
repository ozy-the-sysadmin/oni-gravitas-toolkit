// DrywallHidesPipes. arg: "list" (Drywall cells that also hold a pipe/rail/wire, z of each) | "make:<cell>"
// (builds a Drywall over a horizontal run of 6 cells starting at cell, then drags a liquid pipe, a wire, a rail and
// an automation wire through rows of it; reports z) | "z" (z of every drywall: in front / vanilla)
// | "show[:keep]" (in a free spot: a Sticker Bomb, a food splat and a plugged-in sleeping Plug Slug on Drywall are drawn in front
// of it, and go back to the game's depth when the option is turned off in game; launch pad towers if the save has any)
// | "tiles" (Drywall can be ordered and built in the cells of a Mesh Tile, an Airflow Tile and a Tile, with a pipe in them)
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text;
using UnityEngine;

namespace OniTests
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
                int s = FindFree();
                r.Info(s == Grid.InvalidCell ? "none found" : "free start cell=" + s);
            }
            else if (a[0] == "show")
            {
                yield return Show(r, front, a.Length > 1 && a[1] == "keep");
            }
            else if (a[0] == "tiles")
            {
                yield return Tiles(r);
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

        // A free 10 x 6 block (no solid, no building or backwall, no utility) near the camera, in the
        // camera's world; the start cell is 2 cells in from its left and 1 up from its bottom.
        static int FindFree()
        {
            int near = Kit.CameraCell();
            Vector2I c0 = Grid.CellToXY(near);
            for (int rad = 0; rad < 120; rad++)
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
                if (ok) return s;
            }
            return Grid.InvalidCell;
        }

        // A free spot near the camera, or a 12 x 8 lab carved around it (a young colony has little open space).
        static int spot;
        static IEnumerator Spot(Report r)
        {
            spot = FindFree();
            if (spot != Grid.InvalidCell) yield break;
            Vector2I c = Grid.CellToXY(Kit.CameraCell());
            yield return TestLab.Carve(c.x - 6, c.y - 4, 12, 8, new[] { new[] { 1, 1, 10, 6 } }, new int[1], backwalls: false);
            spot = Grid.XYToCell(c.x - 6 + 3, c.y - 4 + 2);
            r.Info("carved a lab, start cell=" + spot);
        }

        static float Z(GameObject go) => go.transform.GetPosition().z;

        static IEnumerator Show(Report r, float wallFront, bool keep)
        {
            yield return Spot(r);
            int start = spot;
            if (!r.Check(start != Grid.InvalidCell, "free spot found")) yield break;
            var made = new List<GameObject>();
            bool wasOn = GravitasToolkit.Core.Options.Instance.DrywallHidesPipes;
            try
            {
                if (!wasOn) TestLab.SetOpt("DrywallHidesPipes=True", null);
                int stickerCell = start, splatCell = Grid.OffsetCell(start, 2, 0), slugCell = Grid.OffsetCell(start, 4, 0);
                foreach (int c in new[] { stickerCell, splatCell, slugCell })
                {
                    GameObject w = Kit.SpawnBuilding("ExteriorWall", c, out string fail);
                    if (r.Check(w != null, "drywall built at " + c, fail)) made.Add(w);
                }
                GameObject wall = made.FirstOrDefault();
                if (wall == null) yield break;
                Kit.Focus(wall, 8f);

                // A Sticker Bomb as StickerBomber.PlaceSticker makes one: 2.5 in front of the cell's z of 0 (the Gas depth).
                GameObject sticker = Util.KInstantiate(Assets.GetPrefab("StickerBomb".ToTag()), Grid.CellToPos(stickerCell) + new Vector3(0.5f, 0.5f, -2.5f));
                sticker.GetComponent<StickerBomb>().SetStickerType(null);
                sticker.SetActive(true);
                made.Add(sticker);
                // A food splat as a food fight's FoodComet makes one: at the comet's position (z 0 when it hits a Duplicant).
                GameObject splat = Util.KInstantiate(Assets.GetPrefab("FoodSplat".ToTag()), Grid.CellToPos(splatCell) + new Vector3(0.5f, 0.5f, 0f));
                splat.SetActive(true);
                made.Add(splat);

                // A Plug Slug falling asleep plugged into a wire: ConduitSleepStates' connected state calls
                // SetSceneLayer(GetSleepingLayer(smi)). The chore-driven state machine needs night and a wire connector,
                // so the test calls the same method with a state instance bound to a real Plug Slug.
                GameObject slug = null;
                Grid.SceneLayer sleepLayer = Grid.SceneLayer.NoLayer;
                GameObject slugPrefab = Assets.TryGetPrefab("Staterpillar".ToTag());
                if (slugPrefab != null)
                {
                    slug = Util.KInstantiate(slugPrefab, Grid.CellToPosCBC(slugCell, Grid.SceneLayer.Creatures));
                    slug.SetActive(true);
                    made.Add(slug);
                }
                yield return Kit.Frames(3);
                if (slug != null)
                {
                    var smi = (ConduitSleepStates.Instance)FormatterServices.GetUninitializedObject(typeof(ConduitSleepStates.Instance));
                    smi.animController = slug.GetComponent<KBatchedAnimController>();
                    smi.staterpillar = slug.GetComponent<Staterpillar>();
                    MethodInfo getLayer = typeof(ConduitSleepStates).GetMethod("GetSleepingLayer", BindingFlags.NonPublic | BindingFlags.Static);
                    sleepLayer = (Grid.SceneLayer)getLayer.Invoke(null, new object[] { smi });
                    smi.animController.SetSceneLayer(sleepLayer);
                    r.Info("plug slug conduit layer=" + smi.staterpillar.conduitLayer + " sleeping layer=" + sleepLayer);
                }
                else r.Info("no Plug Slug in this game (Spaced Out content): slug checks skipped");
                yield return Kit.Frames(3);

                float wallZ = Z(wall);
                r.Check(Mathf.Approximately(wallZ, wallFront), "drywall in front of the wires", "z=" + wallZ);
                r.Check(Z(sticker) < wallZ, "sticker bomb in front of the drywall", "z=" + Z(sticker));
                r.Check(Z(splat) < wallZ, "food splat in front of the drywall", "z=" + Z(splat));
                r.Check(Z(sticker) > Grid.GetLayerZ(Grid.SceneLayer.Building), "sticker bomb behind ordinary buildings", "z=" + Z(sticker));
                if (slug != null)
                {
                    r.Equal(Grid.SceneLayer.GasFront, sleepLayer, "sleeping plug slug's layer");
                    r.Check(Z(slug) < wallZ && Z(slug) < Grid.GetLayerZ(Grid.SceneLayer.Wires), "sleeping plug slug in front of the drywall and its wire", "z=" + Z(slug));
                }

                // Off in game: everything back where the game puts it.
                TestLab.SetOpt("DrywallHidesPipes=False", null);
                yield return Kit.Frames(2);
                r.Check(Mathf.Approximately(Z(wall), Grid.GetLayerZ(Grid.SceneLayer.Backwall)), "off: drywall back on the Backwall depth", "z=" + Z(wall));
                r.Check(Mathf.Approximately(Z(sticker), Grid.GetLayerZ(Grid.SceneLayer.Gas)), "off: sticker bomb back on its own depth", "z=" + Z(sticker));
                r.Check(Mathf.Approximately(Z(splat), 0f), "off: food splat back on its own depth", "z=" + Z(splat));
                if (slug != null)
                    r.Equal(Grid.SceneLayer.SolidConduitBridges, slug.GetComponent<KBatchedAnimController>().sceneLayer, "off: sleeping plug slug back behind its wire");

                // On again in game.
                TestLab.SetOpt("DrywallHidesPipes=True", null);
                yield return Kit.Frames(2);
                r.Check(Mathf.Approximately(Z(wall), wallFront), "on again: drywall in front", "z=" + Z(wall));
                r.Check(Z(sticker) < Z(wall) && Z(splat) < Z(wall), "on again: sticker and splat in front of the drywall", "");
                if (slug != null)
                    r.Equal(Grid.SceneLayer.GasFront, slug.GetComponent<KBatchedAnimController>().sceneLayer, "on again: sleeping plug slug in front");

                foreach (LaunchPad pad in Components.LaunchPads.Items)
                {
                    foreach (Transform row in pad.transform)
                    {
                        if (row.name != "LaunchPadTowerRow") continue;
                        r.Check(row.position.z < wallFront, "launch pad tower row in front of drywall", "z=" + row.position.z);
                        break;
                    }
                }
            }
            finally
            {
                if (!keep) foreach (GameObject go in made) if (go != null) Util.KDestroyGameObject(go);
                if (GravitasToolkit.Core.Options.Instance.DrywallHidesPipes != wasOn) TestLab.SetOpt("DrywallHidesPipes=" + wasOn, null);
            }
        }

        // The base game already lets Drywall go into a tile's cell (BuildingDef.IsValidPlaceLocation and IsValidBuildLocation
        // check only the Backwall object layer for a BuildLocationRule.Anywhere building): proven here for an order and a build.
        static IEnumerator Tiles(Report r)
        {
            yield return Spot(r);
            int start = spot;
            if (!r.Check(start != Grid.InvalidCell, "free spot found")) yield break;
            var made = new List<GameObject>();
            BuildingDef wallDef = Assets.GetBuildingDef("ExteriorWall");
            string[] tiles = { "MeshTile", "GasPermeableMembrane", "Tile" };
            try
            {
                for (int i = 0; i < tiles.Length; i++)
                {
                    GameObject t = Kit.SpawnBuilding(tiles[i], Grid.OffsetCell(start, i * 2, 0), out string fail);
                    if (r.Check(t != null, tiles[i] + " built", fail)) made.Add(t);
                }
                if (made.Count < tiles.Length) yield break;
                yield return Kit.Frames(3);
                Kit.Focus(made[0], 8f);
                yield return Kit.Frames(3);
                var pipeCells = new List<int>();
                for (int x = -1; x < 6; x++) pipeCells.Add(Grid.OffsetCell(start, x, 0));
                yield return Kit.DragUtility("LiquidConduit", pipeCells);
                for (int i = 0; i < tiles.Length; i++)
                {
                    int c = Grid.OffsetCell(start, i * 2, 0);
                    r.Check(Grid.Objects[c, (int)ObjectLayer.LiquidConduit] != null, "pipe runs through the " + tiles[i]);
                    r.Check(wallDef.IsValidPlaceLocation(null, c, Orientation.Neutral, out string whyPlace), "drywall can be ordered in the " + tiles[i], whyPlace);
                    r.Check(wallDef.IsValidBuildLocation(null, c, Orientation.Neutral, false, out string whyBuild), "drywall can be built in the " + tiles[i], whyBuild);
                }
                // An order, as the build tool places one: no dig, not flagged as an invalid location.
                GameObject order = wallDef.TryPlace(null, Grid.CellToPosCBC(start, Grid.SceneLayer.Building), Orientation.Neutral, wallDef.DefaultElements().ToArray());
                if (r.Check(order != null, "drywall order placed in the Mesh Tile"))
                {
                    yield return Kit.Frames(5);
                    r.Check(!order.GetComponent<KSelectable>().HasStatusItem(Db.Get().BuildingStatusItems.InvalidBuildingLocation), "order not flagged invalid location");
                    r.Check(Grid.Objects[start, (int)ObjectLayer.DigPlacer] == null, "order asks for no dig");
                    Util.KDestroyGameObject(order);
                    yield return Kit.Frames(2);
                }
                // Built in the Airflow Tile: in front of the pipe there, behind the tile.
                int wallCell = Grid.OffsetCell(start, 2, 0);
                GameObject wall = Kit.SpawnBuilding("ExteriorWall", wallCell, out string wf);
                if (r.Check(wall != null, "drywall built in the Airflow Tile", wf))
                {
                    made.Add(wall);
                    yield return Kit.Frames(3);
                    GameObject pipe = Grid.Objects[wallCell, (int)ObjectLayer.LiquidConduit];
                    r.Check(pipe != null && Z(wall) < Z(pipe), "drywall in front of the pipe in the tile", "wall z=" + Z(wall) + " pipe z=" + (pipe != null ? Z(pipe).ToString() : "none"));
                    r.Check(Z(made[1]) < Z(wall), "the tile still drawn in front of the drywall", "tile z=" + Z(made[1]));
                }
            }
            finally
            {
                for (int x = -1; x < 6; x++)
                {
                    GameObject p = Grid.Objects[Grid.OffsetCell(start, x, 0), (int)ObjectLayer.LiquidConduit];
                    if (p != null) made.Add(p);
                }
                foreach (GameObject go in made) if (go != null) Util.KDestroyGameObject(go);
            }
        }
    }
}
