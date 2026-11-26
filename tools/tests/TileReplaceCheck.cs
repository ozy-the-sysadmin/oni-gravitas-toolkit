// Base-game facts about tile replacement (2026-11-25, build-order research): no GravitasToolkit feature is involved.
// Entry points (ToolkitTests.TileReplaceCheck.<Method> "<arg>"), in this order:
//   Run "setup"   finds an empty place on the active world whose x/y line up with the 16x16 render chunks, carves a closed
//                 lab (air, granite floor and walls) and in it builds, finished:
//                   - A1: a Ladder, a Plastic Ladder (LadderFast) and a Fire Pole standing on the lab floor;
//                   - A2: six rows of 5 tiles hanging 2 above the floor, the middle one an Airflow Tile (GasPermeableMembrane):
//                     R1 Tile, middle at x = 16k-1 (built by a Duplicant)   R2 Insulated Tile, middle not on a border (Duplicant)
//                     R3 Tile, middle at x = 16k (Duplicant)               R4 Insulated Tile (instant build)
//                     R5 Tile, middle at x = 16k-1 (instant build)         R6 Tile, middle not on a border (instant build)
//                     all rows at y = 16k.
//                 One Duplicant is moved into the lab (all its schedule blocks set to work), tile material is spawned.
//                 Lab position and the Duplicant are written to tilecheck.txt in the state folder.
//   Run "order"   with the build tool's own code (BuildTool.TryBuild): a Tile over each ladder and over the middle of
//                 R1-R3 (instant build off), and over the middle of R4-R6 with instant build on; unpauses at speed 3 until
//                 the Duplicant has built everything (at most 240 s real), then pauses.
//   Run "check"   A1: tile built, ladder gone, HasLadder/HasPole cleared, ladder material dropped, nav table updated.
//                 A2: for every tile of every row, the connection bits of the mesh the renderer last drew (vertex
//                 positions: an unconnected side is drawn 0.25 wider) against BlockTileRenderer.GetConnectionBits now,
//                 plus Grid.Foundation. Leaves the camera on the lab for a screenshot ("cam" again moves it there).
//   Run "cam"     camera on the lab rows.
//   Save ""       saves the colony as TileCheck.sav in the test save folder;  Load ""  loads it (then "check" again).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Rendering;
using UnityEngine;

namespace ToolkitTests
{
    public static class TileReplaceCheck
    {
        private const int W = 64, H = 8;
        private static string StateFile => Path.Combine(Kit.StateDir, "tilecheck.txt");

        // Row middles relative to 16a; Duplicant-built rows first.
        private static readonly int[] RowMid = { -1, 6, 16, 24, 31, 38 };
        private static readonly string[] RowDef = { "Tile", "InsulationTile", "Tile", "InsulationTile", "Tile", "Tile" };
        private static readonly bool[] RowInstant = { false, false, false, true, true, true };
        private static readonly string[] LadderDefs = { "Ladder", "LadderFast", "FirePole" };

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("TileReplaceCheck " + arg, output);
            IEnumerator body = arg == "setup" ? Setup(r) : arg == "order" ? Order(r) : arg == "check" ? Check(r) : arg == "cam" ? Cam(r)
                : arg == "drops" ? Drops(r) : null;
            if (body == null)
            {
                r.Check(false, "unknown step " + arg);
            }
            else
            {
                while (body.MoveNext())
                {
                    yield return body.Current;
                }
            }
            r.Summary();
        }

        public static string Save(string arg)
        {
            string path = Kit.SaveDir + "TileCheck.sav";
            Kit.Pause();
            SaveLoader.Instance.Save(path, false, false);
            return "saved " + path + "\nRESULT PASS 1/1";
        }

        public static string Load(string arg)
        {
            string path = Kit.SaveDir + "TileCheck.sav";
            if (!File.Exists(path)) return "ERR no " + path + "\nRESULT FAIL";
            LoadScreen.DoLoad(path);
            return "loading " + path + "\nRESULT PASS 1/1";
        }

        // ---------------------------------------------------------------- setup

        private static IEnumerator Setup(Report r)
        {
            Kit.Pause();
            MinionIdentity dupe = Kit.Dupes().FirstOrDefault(d => d.GetMyWorldId() == Kit.ActiveWorld);
            if (!r.Require(dupe != null, "a Duplicant on the active world")) yield break;
            if (!r.Require(Lab.Find(W, H, 16, -20, -2, out int x0, out int y0), "found a place for the lab")) yield break;
            r.Info("lab at " + x0 + "," + y0 + " size " + W + "x" + H + " (16a = " + (x0 + 20) + ", row y = " + (y0 + 2) + ")");
            yield return Lab.Carve(x0, y0, W, H);
            int a16 = x0 + 20, rowY = y0 + 2;
            for (int i = 0; i < LadderDefs.Length; i++)
            {
                int c = Grid.XYToCell(x0 + 8 + 2 * i, y0);
                r.Check(Kit.SpawnBuilding(LadderDefs[i], c, out string fail) != null, "A1: " + LadderDefs[i] + " built", fail);
            }
            for (int row = 0; row < RowMid.Length; row++)
            {
                int mid = a16 + RowMid[row];
                for (int dx = -2; dx <= 2; dx++)
                {
                    string def = dx == 0 ? "GasPermeableMembrane" : RowDef[row];
                    r.Check(Kit.SpawnBuilding(def, Grid.XYToCell(mid + dx, rowY), out string fail) != null, "R" + (row + 1) + " " + def + " at dx " + dx, fail);
                }
            }
            Lab.MoveIn(dupe, Grid.XYToCell(x0 + 2, y0));
            Lab.AllWork(dupe);
            foreach (string id in new[] { "Tile", "InsulationTile" })
            {
                Tag mat = Assets.GetBuildingDef(id).DefaultElements()[0];
                ElementLoader.GetElement(mat).substance.SpawnResource(Grid.CellToPosCCC(Grid.XYToCell(x0 + 3, y0), Grid.SceneLayer.Ore), 2000f, 293.15f, byte.MaxValue, 0);
                r.Info(id + " material " + mat);
            }
            File.WriteAllText(StateFile, x0 + "," + y0 + "," + dupe.GetComponent<KPrefabID>().InstanceID);
            yield return Kit.Frames(10);
            yield return Cam(r);
        }

        // ---------------------------------------------------------------- order

        private static IEnumerator Order(Report r)
        {
            if (!ReadState(r, out int x0, out int y0, out MinionIdentity dupe)) yield break;
            int a16 = x0 + 20, rowY = y0 + 2;
            Kit.Pause();
            bool instantWas = DebugHandler.InstantBuildMode;
            try
            {
                var waits = new List<KeyValuePair<int, string>>();
                int pile = Grid.XYToCell(x0 + 3, y0);
                for (int i = 0; i < LadderDefs.Length; i++)
                {
                    int c = Grid.XYToCell(x0 + 8 + 2 * i, y0);
                    yield return Open("Tile", pile);
                    r.Check(Place("Tile", c, false), "A1: Tile ordered over the " + LadderDefs[i], Describe(c));
                    waits.Add(new KeyValuePair<int, string>(c, "Tile"));
                }
                for (int row = 0; row < RowMid.Length; row++)
                {
                    int c = Grid.XYToCell(a16 + RowMid[row], rowY);
                    yield return Open(RowDef[row], pile);
                    bool ok = Place(RowDef[row], c, RowInstant[row]);
                    r.Check(ok, "R" + (row + 1) + ": " + RowDef[row] + " ordered over the Airflow Tile" + (RowInstant[row] ? " (instant)" : ""), Describe(c));
                    if (!RowInstant[row]) waits.Add(new KeyValuePair<int, string>(c, RowDef[row]));
                }
                if (PlanScreen.Instance.ProductInfoScreen.currentDef != null) PlanScreen.Instance.ProductInfoScreen.Close();
                DebugHandler.InstantBuildMode = false;
                SelectTool.Instance.Activate();
                yield return Kit.Frames(5);
                Kit.Unpause();
                SpeedControlScreen.Instance.SetSpeed(2);
                float t0 = GameClock.Instance.GetTime();
                bool[] done = new bool[1];
                yield return Kit.Until(() => waits.All(w => Built(w.Key, w.Value)), 240f, done);
                Kit.Pause();
                r.Check(done[0], "Duplicant built every order", done[0] ? (GameClock.Instance.GetTime() - t0).ToString("F0") + " s game time"
                    : string.Join("; ", waits.Where(w => !Built(w.Key, w.Value)).Select(w => Describe(w.Key)).ToArray()));
            }
            finally
            {
                DebugHandler.InstantBuildMode = instantWas;
                SelectTool.Instance.Activate();
                Kit.Pause();
            }
            yield return Kit.Frames(10);
        }

        /// <summary>Opens the building's card in the build menu (as a player does; the tool reads its priority) and puts
        /// 1000 kg of the material it picked in the lab, so the Duplicant has it.</summary>
        private static IEnumerator Open(string defId, int pile)
        {
            ProductInfoScreen card = PlanScreen.Instance.ProductInfoScreen;
            if (card.currentDef != null)
            {
                card.Close();
                SelectTool.Instance.Activate();
                yield return Kit.Frames(3);
            }
            PlanScreen.Instance.CopyBuildingOrder(Assets.GetBuildingDef(defId), "DEFAULT_FACADE");
            yield return Kit.Frames(5);
            IList<Tag> mats = BuildTool.Instance.selectedElements;
            if (mats != null && mats.Count > 0 && ElementLoader.GetElement(mats[0]) is Element el)
            {
                el.substance.SpawnResource(Grid.CellToPosCCC(pile, Grid.SceneLayer.Ore), 1000f, 293.15f, byte.MaxValue, 0);
            }
        }

        /// <summary>One click of the build tool at cell, through its own TryBuild (replacement included).</summary>
        private static bool Place(string defId, int cell, bool instant)
        {
            BuildingDef def = Assets.GetBuildingDef(defId);
            GameObject pendingSite = Grid.Objects[cell, (int)def.ReplacementLayer];
            if (pendingSite != null && pendingSite.GetComponent<Constructable>() != null)
            {
                return true;
            }
            DebugHandler.InstantBuildMode = instant;
            if (PlayerController.Instance.ActiveTool != BuildTool.Instance || BuildTool.Instance.def != def)
            {
                BuildTool.Instance.Activate(def, def.DefaultElements().ToArray());
            }
            BuildTool.Instance.lastDragCell = -1;
            BuildTool.Instance.TryBuild(cell);
            GameObject site = Grid.Objects[cell, (int)def.ReplacementLayer];
            DebugHandler.InstantBuildMode = false;
            return instant ? true : site != null && site.GetComponent<Constructable>() != null;
        }

        private static bool Built(int cell, string defId)
        {
            GameObject go = Grid.Objects[cell, (int)ObjectLayer.FoundationTile];
            return go != null && go.GetComponent<BuildingComplete>() != null && go.GetComponent<Building>().Def.PrefabID == defId;
        }

        private static string Describe(int cell)
        {
            var parts = new List<string> { Grid.CellToXY(cell).ToString() };
            foreach (ObjectLayer l in new[] { ObjectLayer.Building, ObjectLayer.FoundationTile, ObjectLayer.LadderTile, ObjectLayer.ReplacementTile, ObjectLayer.ReplacementLadder })
            {
                GameObject go = Grid.Objects[cell, (int)l];
                if (go != null) parts.Add(l + "=" + go.name + (go.GetComponent<BuildingComplete>() != null ? "" : "(site)"));
            }
            return string.Join(" ", parts.ToArray());
        }

        // ---------------------------------------------------------------- check

        private static IEnumerator Check(Report r)
        {
            if (!ReadState(r, out int x0, out int y0, out MinionIdentity dupe)) yield break;
            int a16 = x0 + 20, rowY = y0 + 2;
            Kit.Pause();
            NavTable nav = Pathfinding.Instance.GetNavGrid("MinionNavGrid").NavTable;

            // A1
            for (int i = 0; i < LadderDefs.Length; i++)
            {
                int c = Grid.XYToCell(x0 + 8 + 2 * i, y0);
                string what = "A1 " + LadderDefs[i] + ": ";
                r.Check(Built(c, "Tile"), what + "Tile built", Describe(c));
                r.Check(Grid.Objects[c, (int)ObjectLayer.LadderTile] == null, what + "ladder gone from LadderTile layer");
                r.Check(!Grid.HasLadder[c] && !Grid.HasPole[c], what + "Grid.HasLadder/HasPole cleared", "HasLadder=" + Grid.HasLadder[c] + " HasPole=" + Grid.HasPole[c]);
                r.Check(!nav.IsValid(c, NavType.Ladder) && !nav.IsValid(c, NavType.Pole), what + "no Ladder/Pole nav in the cell");
                r.Check(nav.IsValid(Grid.CellAbove(c), NavType.Floor), what + "Floor nav on top of the new tile");
                r.Check(Grid.Solid[c] && Grid.Foundation[c], what + "cell solid and foundation", "Solid=" + Grid.Solid[c] + " Foundation=" + Grid.Foundation[c]);
                BuildingDef ladderDef = Assets.GetBuildingDef(LadderDefs[i]);
                float dropped = 0f;
                foreach (Pickupable p in Components.Pickupables.Items)
                {
                    if (p != null && !p.storage && Math.Abs(Grid.CellToXY(Grid.PosToCell(p)).x - (x0 + 8 + 2 * i)) <= 1
                        && Math.Abs(Grid.CellToXY(Grid.PosToCell(p)).y - y0) <= 2 && p.GetComponent<PrimaryElement>() is PrimaryElement pe
                        && MaterialMatches(ladderDef, pe.Element))
                    {
                        dropped += pe.Mass;
                    }
                }
                // A Tile material dropped here may be carried off for the next order: the "drops" step checks drops.
                r.Info(what + "ladder material near the cell " + dropped.ToString("F1") + " kg of " + ladderDef.Mass[0] + " kg");
            }

            // A2
            BlockTileRenderer btr = World.Instance.blockTileRenderer;
            for (int row = 0; row < RowMid.Length; row++)
            {
                int mid = a16 + RowMid[row];
                CamOn(Grid.XYToCell(mid, rowY), 10f);
                yield return Kit.Frames(6);
                BuildingDef def = Assets.GetBuildingDef(RowDef[row]);
                var key = new KeyValuePair<BuildingDef, BlockTileRenderer.RenderInfoLayer>(def, BlockTileRenderer.RenderInfoLayer.Built);
                btr.renderInfo.TryGetValue(key, out BlockTileRenderer.RenderInfo info);
                StringBuilder line = new StringBuilder();
                int bad = 0;
                for (int dx = -2; dx <= 2; dx++)
                {
                    int x = mid + dx;
                    int cell = Grid.XYToCell(x, rowY);
                    BlockTileRenderer.Bits truth = btr.GetConnectionBits(x, rowY, (int)def.TileLayer);
                    string drawn = Drawn(info, x, rowY, out bool left, out bool right);
                    bool wantLeft = (truth & BlockTileRenderer.Bits.Left) != 0, wantRight = (truth & BlockTileRenderer.Bits.Right) != 0;
                    bool match = drawn == "ok" && left == wantLeft && right == wantRight;
                    if (!match) bad++;
                    GameObject go = Grid.Objects[cell, (int)ObjectLayer.FoundationTile];
                    line.Append(" [dx").Append(dx).Append(' ').Append(go == null ? "-" : go.GetComponent<Building>().Def.PrefabID)
                        .Append(" truth L").Append(wantLeft ? 1 : 0).Append("R").Append(wantRight ? 1 : 0)
                        .Append(" drawn ").Append(drawn == "ok" ? "L" + (left ? 1 : 0) + "R" + (right ? 1 : 0) : drawn)
                        .Append(Grid.Foundation[cell] ? "" : " FOUNDATION=false").Append(']');
                }
                r.Info("R" + (row + 1) + " " + RowDef[row] + (RowInstant[row] ? " instant" : " Duplicant") + " mid x=" + mid + " (x mod 16 = " + (((mid % 16) + 16) % 16) + "), y=" + rowY + " (y mod 16 = " + (rowY % 16) + "):" + line);
                r.Check(bad == 0, "A2 R" + (row + 1) + ": drawn connections match the grid", bad + " tile(s) differ");
                r.Check(Built(Grid.XYToCell(mid, rowY), RowDef[row]), "A2 R" + (row + 1) + ": replacement built");
                r.Check(Enumerable.Range(-2, 5).All(dx => Grid.Foundation[Grid.XYToCell(mid + dx, rowY)]), "A2 R" + (row + 1) + ": Grid.Foundation set on all 5");
                r.Check(Enumerable.Range(-1, 3).All(dx => btr.GetConnectionBits(mid + dx, rowY, (int)def.TileLayer) != 0), "A2 R" + (row + 1) + ": middle three connect (grid)");
            }
            yield return Cam(r);
        }

        /// <summary>
        /// A1, materials: a wooden Ladder, a plastic ladder and a Fire Pole (materials a Tile cannot be built of, so the
        /// Duplicant does not carry the drop off to the next order) at free walkway cells, a Tile ordered over each and
        /// built by the Duplicant; then the loose items of those materials next to each cell are counted.
        /// </summary>
        private static IEnumerator Drops(Report r)
        {
            if (!ReadState(r, out int x0, out int y0, out MinionIdentity dupe)) yield break;
            Kit.Pause();
            string[] defs = { "Ladder", "LadderFast", "FirePole" };
            Tag[] mats = { SimHashes.WoodLog.CreateTag(), SimHashes.Polypropylene.CreateTag(), SimHashes.Copper.CreateTag() };
            int[] xs = { x0 + 5, x0 + 14, x0 + 16 };
            for (int i = 0; i < defs.Length; i++)
            {
                BuildingDef def = Assets.GetBuildingDef(defs[i]);
                GameObject go = def.Build(Grid.XYToCell(xs[i], y0), Orientation.Neutral, null, new[] { mats[i] }, 293.15f, playsound: false, timeBuilt: GameClock.Instance.GetTime());
                r.Check(go != null, "drops: " + defs[i] + " of " + mats[i] + " built");
            }
            yield return Kit.Frames(5);
            int pile = Grid.XYToCell(x0 + 3, y0);
            var cells = xs.Select(x => Grid.XYToCell(x, y0)).ToList();
            foreach (int c in cells)
            {
                yield return Open("Tile", pile);
                r.Check(Place("Tile", c, false), "drops: Tile ordered over " + Describe(c));
            }
            if (PlanScreen.Instance.ProductInfoScreen.currentDef != null) PlanScreen.Instance.ProductInfoScreen.Close();
            SelectTool.Instance.Activate();
            Kit.Unpause();
            SpeedControlScreen.Instance.SetSpeed(2);
            bool[] done = new bool[1];
            yield return Kit.Until(() => cells.All(c => Built(c, "Tile")), 200f, done);
            yield return Kit.GameSeconds(3f, 10f);
            Kit.Pause();
            r.Check(done[0], "drops: all three Tiles built");
            for (int i = 0; i < defs.Length; i++)
            {
                float mass = 0f;
                var seen = new List<string>();
                foreach (Pickupable p in Components.Pickupables.Items)
                {
                    if (p == null || p.storage != null) continue;
                    Vector2I xy = Grid.CellToXY(Grid.PosToCell(p));
                    if (Math.Abs(xy.x - xs[i]) > 2 || Math.Abs(xy.y - y0) > 2 || !(p.GetComponent<PrimaryElement>() is PrimaryElement pe)) continue;
                    seen.Add(pe.Element.id + " " + pe.Mass.ToString("F0"));
                    if (pe.Element.tag == mats[i]) mass += pe.Mass;
                }
                BuildingDef def = Assets.GetBuildingDef(defs[i]);
                r.Check(mass >= def.Mass[0] - 0.5f, "drops: " + defs[i] + " material dropped", mass.ToString("F1") + " kg of " + def.Mass[0] + "; near: " + string.Join(", ", seen.ToArray()));
                int c = cells[i];
                r.Check(!Grid.HasLadder[c] && !Grid.HasPole[c] && Grid.Objects[c, (int)ObjectLayer.LadderTile] == null, "drops: " + defs[i] + " gone, HasLadder/HasPole clear");
            }
        }

        private static bool MaterialMatches(BuildingDef def, Element e)
        {
            foreach (string tag in def.MaterialCategory[0].Split('&'))
            {
                if (e.tag.Name == tag || e.HasTag(new Tag(tag))) return true;
            }
            return false;
        }

        /// <summary>Connection of the tile at x,y as last drawn: the quad's left/right edges (0.25 wider where unconnected).</summary>
        private static string Drawn(BlockTileRenderer.RenderInfo info, int x, int y, out bool left, out bool right)
        {
            left = right = false;
            if (info == null) return "no-renderinfo";
            Vector2I chunk = BlockTileRenderer.GetChunkIdx(Grid.XYToCell(x, y));
            Mesh mesh = info.meshChunks[chunk.x, chunk.y];
            if (mesh == null) return "no-mesh";
            if (info.dirtyChunks[chunk.x, chunk.y]) return "chunk-dirty";
            Vector3[] v = mesh.vertices;
            for (int i = 0; i + 3 < v.Length; i += 4)
            {
                float cx = (v[i].x + v[i + 2].x) * 0.5f, cy = (v[i].y + v[i + 2].y) * 0.5f;
                if (Mathf.FloorToInt(cx) == x && Mathf.FloorToInt(cy) == y)
                {
                    left = Mathf.Abs(v[i].x - x) < 0.01f;
                    right = Mathf.Abs(v[i + 2].x - (x + 1)) < 0.01f;
                    return "ok";
                }
            }
            return "no-quad";
        }

        private static IEnumerator Cam(Report r)
        {
            if (!File.Exists(StateFile)) yield break;
            int[] v = Array.ConvertAll(File.ReadAllText(StateFile).Split(','), int.Parse);
            CamOn(Grid.XYToCell(v[0] + 30, v[1] + 3), 9f);
            yield return Kit.Frames(10);
        }

        private static void CamOn(int cell, float zoom)
        {
            Vector3 pos = Grid.CellToPosCCC(cell, Grid.SceneLayer.Move);
            CameraController cc = CameraController.Instance;
            cc.SnapTo(new Vector3(pos.x, pos.y, cc.transform.position.z), zoom);
        }

        private static bool ReadState(Report r, out int x0, out int y0, out MinionIdentity dupe)
        {
            x0 = y0 = 0;
            dupe = null;
            if (!r.Require(File.Exists(StateFile), "state file from setup")) return false;
            int[] v = Array.ConvertAll(File.ReadAllText(StateFile).Split(','), int.Parse);
            x0 = v[0];
            y0 = v[1];
            int id = v[2];
            dupe = Kit.Dupes().FirstOrDefault(d => d.GetComponent<KPrefabID>().InstanceID == id);
            return true;
        }
    }

    /// <summary>Lab helpers shared in spirit with SafeRowDeconstructTest (each test file compiles on its own).</summary>
    internal static class Lab
    {
        /// <summary>
        /// A W x H interior (plus a 1-cell border) on the active world with no building, pipe, wire or Duplicant in or
        /// near it, at least 4 cells inside the world's edges. x0 = 16a + xMod, y0 = 16b + yMod when align is 16.
        /// Nearest the first Duplicant first.
        /// </summary>
        public static bool Find(int w, int h, int align, int xMod, int yMod, out int x0, out int y0)
        {
            WorldContainer world = ClusterManager.Instance.activeWorld;
            Vector2I min = world.WorldOffset, size = world.WorldSize;
            Vector2I from = Grid.CellToXY(Grid.PosToCell(Kit.Dupes().First(d => d.GetMyWorldId() == world.id)));
            var dupes = Kit.Dupes().Select(d => Grid.CellToXY(Grid.PosToCell(d))).ToList();
            var candidates = new List<Vector2I>();
            for (int y = min.y + 4; y + h + 4 < min.y + size.y; y++)
            {
                for (int x = min.x + 4; x + w + 4 < min.x + size.x; x++)
                {
                    if (align > 1 && (((x - xMod) % align + align) % align != 0 || ((y - yMod) % align + align) % align != 0)) continue;
                    if (align <= 1 && (x % 4 != 0 || y % 4 != 0)) continue;
                    candidates.Add(new Vector2I(x, y));
                }
            }
            foreach (Vector2I c in candidates.OrderBy(c => Math.Abs(c.x + w / 2 - from.x) + Math.Abs(c.y + h / 2 - from.y)))
            {
                if (dupes.Any(d => d.x >= c.x - 6 && d.x <= c.x + w + 6 && d.y >= c.y - 6 && d.y <= c.y + h + 6)) continue;
                if (Clear(c.x - 2, c.y - 2, w + 4, h + 4, world.id))
                {
                    x0 = c.x;
                    y0 = c.y;
                    return true;
                }
            }
            x0 = y0 = 0;
            return false;
        }

        private static readonly ObjectLayer[] Busy =
        {
            ObjectLayer.Building, ObjectLayer.FoundationTile, ObjectLayer.LadderTile, ObjectLayer.Backwall, ObjectLayer.Wire,
            ObjectLayer.GasConduit, ObjectLayer.LiquidConduit, ObjectLayer.SolidConduit, ObjectLayer.LogicWire, ObjectLayer.Plants,
        };

        private static bool Clear(int x0, int y0, int w, int h, int world)
        {
            for (int y = y0; y < y0 + h; y++)
            {
                for (int x = x0; x < x0 + w; x++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (!Grid.IsValidCell(cell) || Grid.WorldIdx[cell] != world || Grid.Element[cell].id == SimHashes.Unobtanium) return false;
                    foreach (ObjectLayer l in Busy)
                    {
                        if (Grid.Objects[cell, (int)l] != null) return false;
                    }
                }
            }
            return true;
        }

        /// <summary>Open air inside, granite in the 1-cell border (where not already solid), all revealed.</summary>
        public static IEnumerator Carve(int x0, int y0, int w, int h)
        {
            for (int x = x0 - 1; x <= x0 + w; x++)
            {
                for (int y = y0 - 1; y <= y0 + h; y++)
                {
                    int cell = Grid.XYToCell(x, y);
                    bool inside = x >= x0 && x < x0 + w && y >= y0 && y < y0 + h;
                    if (inside)
                    {
                        SimMessages.ReplaceAndDisplaceElement(cell, SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1f, 293f);
                    }
                    else if (!Grid.Solid[cell] || Grid.Element[cell].id != SimHashes.Granite)
                    {
                        SimMessages.ReplaceAndDisplaceElement(cell, SimHashes.Granite, CellEventLogger.Instance.SandBoxTool, 1000f, 293f);
                    }
                    Grid.Reveal(cell, byte.MaxValue, true);
                }
            }
            yield return Kit.Frames(10);
        }

        public static void Fill(int x0, int y0, int w, int h)
        {
            for (int x = x0; x < x0 + w; x++)
            {
                for (int y = y0; y < y0 + h; y++)
                {
                    SimMessages.ReplaceAndDisplaceElement(Grid.XYToCell(x, y), SimHashes.Granite, CellEventLogger.Instance.SandBoxTool, 1000f, 293f);
                }
            }
        }

        public static void MoveIn(MinionIdentity dupe, int cell)
        {
            ChoreDriver driver = dupe.GetComponent<ChoreDriver>();
            if (driver != null) driver.StopChore();
            Navigator nav = dupe.GetComponent<Navigator>();
            nav.Stop();
            dupe.transform.SetPosition(Grid.CellToPosCBC(cell, Grid.SceneLayer.Move));
            nav.SetCurrentNavType(NavType.Floor);
        }

        /// <summary>Every block of the Duplicant's schedule set to work (test save only).</summary>
        public static void AllWork(MinionIdentity dupe)
        {
            Schedule s = dupe.GetComponent<Schedulable>().GetSchedule();
            for (int i = 0; i < s.GetBlocks().Count; i++)
            {
                s.SetBlockGroup(i, Db.Get().ScheduleGroups.Worktime);
            }
        }
    }
}
