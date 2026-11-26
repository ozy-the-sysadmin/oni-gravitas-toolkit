// SafeRowDeconstruct (2026-11-25). Option set at run time (Options.Instance + FeatureRegistry.ApplyOptions, never written to
// the file); left off at the end, as by default.
// Entry points (ToolkitTests.SafeRowDeconstructTest.<Method> "<arg>"):
//   Run "setup"            carves a closed lab (26x12) away from the base: a granite ledge 4 wide and 6 high on the left, a pit
//                          to the right of it. One Duplicant is moved onto the ledge, all its schedule blocks set to work.
//                          Lab and Duplicant are written to saferow.txt in the state folder.
//   Run "<case>;<case>..." each case builds its structure finished (instant), puts the Duplicant at its start, orders every
//                          piece deconstructed (left to right, as a drag would), runs at speed 3 until all are gone or
//                          nothing changed for 40 game seconds, and records the order, the time and where the Duplicant ended:
//     tiles-on / tiles-off          8 Tiles at ledge height out over the pit, held at the ledge only; Duplicant on the ledge
//     tiles-far-on / tiles-far-off  same, Duplicant starting out on the row, over the 7th tile
//     <case>-two                    a second Duplicant starts on the ledge as well (both must end there)
//     <case>-rev                    ordered right to left instead (from the far end towards the ledge): the base game
//                                   breaks ties by the newest errand, so the drag direction decides what a Duplicant
//                                   standing on the row takes first (e.g. tiles-far-rev-off, tiles-far-rev-on)
//     ladders-on / ladders-off      8 Ladders in a row level with the top of the ledge, held at the ledge only
//     build                         8 Tiles ordered built out from the ledge (option on; the feature does not touch building)
//     both-on / both-off            a second ledge closes the pit on the right: the row is held at both ends
//                          On: every piece removed, the far piece first, the Duplicant on the ledge at the end and never below
//                          it. Off: recorded (the base game's order). Both ends: on and off give the same order and the
//                          feature keeps nothing for that row.
//   Run "pending"          (option on) a held-at-one-end row ordered for deconstruction and left pending, then Save writes
//                          RowPending.sav. In a later launch with every option off: Load, then PendingCheck: the orders are
//                          still there and every piece has the game's own work-cell table again.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GravitasToolkit.Features;
using UnityEngine;

namespace ToolkitTests
{
    public static class SafeRowDeconstructTest
    {
        private const int W = 26, H = 12, Pieces = 8;
        private static string StateFile => Path.Combine(Kit.StateDir, "saferow.txt");
        private static readonly Dictionary<string, string> Results = new Dictionary<string, string>();

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("SafeRowDeconstruct " + arg, output);
            var feature = Kit.Feature("SafeRowDeconstruct");
            if (!r.Require(feature != null && !feature.Broken && feature.Installed, "feature registered and patched"))
            {
                r.Summary();
                yield break;
            }
            bool wasOn = GravitasToolkit.Core.Options.Instance.SafeRowDeconstruct;
            bool instantWas = DebugHandler.InstantBuildMode;
            var orders = new Dictionary<string, List<int>>();
            try
            {
                foreach (string step in arg.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    IEnumerator body = step == "setup" ? Setup(r) : step == "pending" ? Pending(r) : Case(r, step, orders);
                    while (body.MoveNext())
                    {
                        yield return body.Current;
                    }
                }
                if (orders.ContainsKey("both-on") && orders.ContainsKey("both-off"))
                {
                    // Recorded, not asserted: the base game's own choice between the two nearest pieces depends on where
                    // the Duplicant stands at the moment it picks (both are in reach of the ledge).
                    r.Info("both ends: order on " + string.Join(",", orders["both-on"].Select(x => x.ToString()).ToArray())
                        + ", off " + string.Join(",", orders["both-off"].Select(x => x.ToString()).ToArray()));
                }
            }
            finally
            {
                if (arg != "pending")
                {
                    SetOption(wasOn);
                }
                DebugHandler.InstantBuildMode = instantWas;
                Kit.Pause();
            }
            r.Summary();
        }

        public static string Save(string arg)
        {
            Kit.Pause();
            string path = Kit.SaveDir + "RowPending.sav";
            SaveLoader.Instance.Save(path, false, false);
            return "saved " + path + "\nRESULT PASS 1/1";
        }

        public static string Load(string arg)
        {
            string path = Kit.SaveDir + "RowPending.sav";
            if (!File.Exists(path)) return "ERR no " + path + "\nRESULT FAIL";
            LoadScreen.DoLoad(path);
            return "loading " + path + "\nRESULT PASS 1/1";
        }

        /// <summary>After Load with the option off: orders kept, the game's own work cells.</summary>
        public static string PendingCheck(string arg)
        {
            StringBuilder o = new StringBuilder();
            Report r = new Report("SafeRowDeconstruct.PendingCheck", o);
            int[] v = Array.ConvertAll(File.ReadAllText(StateFile).Split(','), int.Parse);
            int x0 = v[0], y0 = v[1];
            r.Check(!Kit.Feature("SafeRowDeconstruct").Active, "option off in this launch");
            int marked = 0, vanillaTable = 0;
            for (int i = 0; i < Pieces; i++)
            {
                GameObject go = Grid.Objects[Grid.XYToCell(x0 + 4 + i, y0 + 5), (int)ObjectLayer.FoundationTile];
                Deconstructable d = go == null ? null : go.GetComponent<Deconstructable>();
                if (d == null) continue;
                if (d.IsMarkedForDeconstruction()) marked++;
                Building b = d.GetComponent<Building>();
                CellOffset[][] game = OffsetGroups.BuildReachabilityTable(d.placementOffsets, OffsetGroups.InvertedStandardTableWithCorners, b.Def.ConstructionOffsetFilter);
                if (d.offsetTracker is OffsetTableTracker t && t.table == game) vanillaTable++;
            }
            r.Equal(Pieces, marked, "deconstruct orders kept through save and load");
            r.Equal(Pieces, vanillaTable, "every piece has the game's own work-cell table");
            r.Equal(0, SafeRowDeconstruct.members.Count, "nothing ranked with the option off");
            r.Summary();
            return o.ToString();
        }

        // ---------------------------------------------------------------- setup

        private static IEnumerator Setup(Report r)
        {
            Kit.Pause();
            MinionIdentity dupe = Kit.Dupes().FirstOrDefault(d => d.GetMyWorldId() == Kit.ActiveWorld);
            if (!r.Require(dupe != null, "a Duplicant on the active world")) yield break;
            if (!r.Require(Lab.Find(W, H, 1, 0, 0, out int x0, out int y0), "found a place for the lab")) yield break;
            yield return Lab.Carve(x0, y0, W, H);
            Lab.Fill(x0, y0, 4, 6);
            yield return Kit.Frames(10);
            Lab.MoveIn(dupe, Grid.XYToCell(x0 + 1, y0 + 6));
            Lab.AllWork(dupe);
            File.WriteAllText(StateFile, x0 + "," + y0 + "," + dupe.GetComponent<KPrefabID>().InstanceID);
            r.Info("lab at " + x0 + "," + y0 + "; Duplicant " + dupe.GetProperName());
            CamOn(Grid.XYToCell(x0 + 10, y0 + 6));
            yield return Kit.Frames(10);
            r.Check(Grid.Solid[Grid.XYToCell(x0 + 3, y0 + 5)] && !Grid.Solid[Grid.XYToCell(x0 + 4, y0 + 5)], "ledge built");
        }

        // ---------------------------------------------------------------- cases

        private static IEnumerator Case(Report r, string name, Dictionary<string, List<int>> orders)
        {
            if (!ReadState(r, out int x0, out int y0, out MinionIdentity dupe)) yield break;
            bool on = name.EndsWith("-on") || name == "build";
            bool ladders = name.StartsWith("ladders");
            bool both = name.StartsWith("both");
            bool far = name.Contains("-far");
            bool build = name == "build";
            string defId = ladders ? "Ladder" : "Tile";
            ObjectLayer layer = ladders ? ObjectLayer.LadderTile : ObjectLayer.FoundationTile;
            int rowY = ladders ? y0 + 6 : y0 + 5;
            Kit.Pause();
            yield return Clear(x0, y0);
            if (both)
            {
                Lab.Fill(x0 + 4 + Pieces, y0, 4, 6);
                yield return Kit.Frames(10);
            }
            SetOption(on);
            var cells = Enumerable.Range(0, Pieces).Select(i => Grid.XYToCell(x0 + 4 + i, rowY)).ToList();
            if (!build)
            {
                foreach (int c in cells)
                {
                    if (!r.Require(Kit.SpawnBuilding(defId, c, out string fail) != null, name + ": " + defId + " built at " + Grid.CellToXY(c), fail)) yield break;
                }
            }
            yield return Kit.Frames(5);
            int start = far ? Grid.XYToCell(x0 + 4 + Pieces - 2, y0 + 6) : Grid.XYToCell(x0 + 1, y0 + 6);
            Lab.MoveIn(dupe, start);
            // -two: a second Duplicant joins on the ledge (it stays in the lab afterwards).
            MinionIdentity second = null;
            if (name.Contains("-two"))
            {
                second = Kit.Dupes().FirstOrDefault(d => d != dupe && d.GetMyWorldId() == dupe.GetMyWorldId());
                if (!r.Require(second != null, name + ": a second Duplicant")) yield break;
                Lab.MoveIn(second, Grid.XYToCell(x0 + 2, y0 + 6));
                Lab.AllWork(second);
            }
            if (build)
            {
                // The build card open as a player has it (the tool reads its priority), its material put on the ledge.
                BuildingDef def = Assets.GetBuildingDef("Tile");
                PlanScreen.Instance.CopyBuildingOrder(def, "DEFAULT_FACADE");
                yield return Kit.Frames(5);
                Tag mat = SimHashes.SandStone.CreateTag();
                ElementLoader.GetElement(mat).substance.SpawnResource(Grid.CellToPosCCC(Grid.XYToCell(x0 + 2, y0 + 6), Grid.SceneLayer.Ore), def.Mass[0] * Pieces + 100f, 293.15f, byte.MaxValue, 0);
                BuildTool.Instance.Activate(def, new[] { mat });
                foreach (int c in cells)
                {
                    BuildTool.Instance.lastDragCell = -1;
                    BuildTool.Instance.TryBuild(c);
                }
                PlanScreen.Instance.ProductInfoScreen.Close();
                SelectTool.Instance.Activate();
                int sites = cells.Count(c => Grid.Objects[c, (int)ObjectLayer.Building] is GameObject g && g.GetComponent<Constructable>() != null);
                r.Info("build: " + sites + " sites placed with " + mat);
            }
            else
            {
                // The game breaks ties between errands of equal cost by the newest one, i.e. the last cell of the drag.
                foreach (int c in name.Contains("-rev") ? Enumerable.Reverse(cells) : cells)
                {
                    Grid.Objects[c, (int)layer].GetComponent<Deconstructable>().QueueDeconstruction(true);
                }
            }
            yield return Kit.Frames(3);
            CamOn(Grid.XYToCell(x0 + 10, y0 + 6));

            // Run until every piece is done or nothing changed for 40 game seconds.
            Func<int, bool> done = c => build
                ? Grid.Objects[c, (int)ObjectLayer.FoundationTile] is GameObject g && g.GetComponent<BuildingComplete>() != null
                : Grid.Objects[c, (int)layer] == null;
            var order = new List<int>();
            float t0 = GameClock.Instance.GetTime(), lastChange = t0, realStart = Time.realtimeSinceStartup;
            int lowest = int.MaxValue;
            int ranked = 0;
            Kit.Unpause();
            SpeedControlScreen.Instance.SetSpeed(2);
            var chores = new List<string>();
            int untouchedFailures = 0;
            while (order.Count < cells.Count && GameClock.Instance.GetTime() - lastChange < 60f && Time.realtimeSinceStartup - realStart < 280f)
            {
                yield return null;
                foreach (int c in cells)
                {
                    if (!order.Contains(c) && done(c))
                    {
                        order.Add(c);
                        lastChange = GameClock.Instance.GetTime();
                    }
                }
                lowest = Math.Min(lowest, Grid.CellToXY(Grid.PosToCell(dupe)).y);
                if (second != null) lowest = Math.Min(lowest, Grid.CellToXY(Grid.PosToCell(second)).y);
                ranked = Math.Max(ranked, SafeRowDeconstruct.members.Count);
                if (both && !build)
                {
                    foreach (int c in cells)
                    {
                        if (Grid.Objects[c, (int)layer] is GameObject g && g.GetComponent<Deconstructable>() is Deconstructable d && !HasGameTable(d))
                        {
                            untouchedFailures++;
                        }
                    }
                }
                Chore current = dupe.GetComponent<ChoreDriver>().GetCurrentChore();
                string id = current == null ? "none" : current.choreType.Id;
                if (chores.Count == 0 || chores[chores.Count - 1] != id) chores.Add(id);
            }
            float took = (order.Count == cells.Count ? lastChange : GameClock.Instance.GetTime()) - t0;
            yield return Kit.GameSeconds(3f, 10f);
            Kit.Pause();
            Vector2I end = Grid.CellToXY(Grid.PosToCell(dupe));
            List<int> xs = order.Select(c => Grid.CellToXY(c).x - x0 - 4 + 1).ToList();   // 1 = next to the ledge
            orders[name] = xs;
            string summary = name + ": " + order.Count + "/" + cells.Count + " done in " + took.ToString("F0") + " s game time, order "
                + string.Join(",", xs.Select(x => x.ToString()).ToArray()) + "; Duplicant ends at (" + (end.x - x0) + "," + (end.y - y0)
                + ") lab coords, lowest y " + (lowest - y0) + ", ranked pieces seen " + ranked
                + "; errands " + string.Join(">", chores.Take(30).ToArray());
            r.Info(summary);
            Results[name] = summary;
            bool onLedge = end.x - x0 <= 3 && end.y - y0 == 6;
            if (second != null)
            {
                Vector2I end2 = Grid.CellToXY(Grid.PosToCell(second));
                r.Info(name + ": second Duplicant ends at (" + (end2.x - x0) + "," + (end2.y - y0) + ")");
                onLedge &= end2.x - x0 <= 3 && end2.y - y0 == 6;
            }
            if (build)
            {
                foreach (int c in cells)
                {
                    if (Grid.Objects[c, (int)ObjectLayer.Building] is GameObject g && g.GetComponent<Constructable>() != null)
                    {
                        r.Info("site " + (Grid.CellToXY(c).x - x0) + ": " + string.Join(" | ", Kit.StatusItems(g).ToArray()));
                        break;
                    }
                }
                bool onTop = end.y - y0 == 6 && end.x - x0 <= 3 + order.Count;
                r.Info("build (base game behaviour, recorded): " + (order.Count == cells.Count ? "all built" : "not all built")
                    + (onTop ? ", Duplicant on the ledge or on the built row (connected)" : ", Duplicant cut off"));
            }
            else if (both)
            {
                // The right ledge is a dead end, so from the left ledge only the first two pieces can be reached, with
                // the option on or off: the feature must leave this row exactly as the base game does.
                r.Info(name + ": " + order.Count + " removed (the rest is out of reach from the left ledge, as in the base game)");
                if (on) r.Equal(0, ranked, name + ": nothing ranked for a row held at both ends");
                if (on) r.Equal(0, untouchedFailures, name + ": every piece kept the game's work-cell table");
            }
            else if (on)
            {
                r.Equal(cells.Count, order.Count, name + ": every piece removed");
                r.Check(order.Count > 0 && xs[0] == Pieces, name + ": far end first", "first " + (xs.Count > 0 ? xs[0].ToString() : "-"));
                r.Check(onLedge, name + ": Duplicant ends on the ledge", "(" + (end.x - x0) + "," + (end.y - y0) + ")");
                r.Check(lowest - y0 >= 6, name + ": Duplicant never fell into the pit", "lowest y " + (lowest - y0));
                r.Check(ranked == Pieces, name + ": the row was ranked", ranked.ToString());
            }
            else
            {
                r.Info(name + " (base game, recorded): " + (order.Count == cells.Count ? "all removed" : (cells.Count - order.Count) + " left")
                    + (onLedge ? ", Duplicant on the ledge" : ", Duplicant stranded/fell"));
                r.Equal(0, ranked, name + ": nothing ranked with the option off");
            }
            if (both)
            {
                // Open the pit again for later cases.
                for (int x = x0 + 4 + Pieces; x < x0 + 8 + Pieces; x++)
                {
                    for (int y = y0; y < y0 + 6; y++)
                    {
                        SimMessages.ReplaceAndDisplaceElement(Grid.XYToCell(x, y), SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1f, 293f);
                    }
                }
                yield return Kit.Frames(10);
            }
        }

        private static IEnumerator Pending(Report r)
        {
            if (!ReadState(r, out int x0, out int y0, out MinionIdentity dupe)) yield break;
            Kit.Pause();
            yield return Clear(x0, y0);
            SetOption(true);
            var cells = Enumerable.Range(0, Pieces).Select(i => Grid.XYToCell(x0 + 4 + i, y0 + 5)).ToList();
            foreach (int c in cells)
            {
                Kit.SpawnBuilding("Tile", c, out _);
            }
            // Every Duplicant in the lab waits in the pit, where it cannot reach the row: the orders stay pending.
            foreach (MinionIdentity d in Kit.Dupes())
            {
                Vector2I xy = Grid.CellToXY(Grid.PosToCell(d));
                if (d == dupe || (xy.x >= x0 && xy.x < x0 + W && xy.y >= y0 && xy.y < y0 + H))
                {
                    Lab.MoveIn(d, Grid.XYToCell(x0 + 20, y0));
                }
            }
            yield return Kit.Frames(5);
            foreach (int c in cells)
            {
                Grid.Objects[c, (int)ObjectLayer.FoundationTile].GetComponent<Deconstructable>().QueueDeconstruction(true);
            }
            Kit.Unpause();
            yield return Kit.GameSeconds(5f, 20f);
            Kit.Pause();
            r.Equal(Pieces, SafeRowDeconstruct.members.Count, "pending: row ranked");
            int filtered = cells.Count(c => SafeRowDeconstruct.members.TryGetValue(Grid.Objects[c, (int)ObjectLayer.FoundationTile].GetComponent<Deconstructable>(), out var m) && m.Away != 0);
            r.Equal(Pieces, filtered, "pending: work cells filtered");
            yield return Kit.Frames(5);
        }

        private static bool HasGameTable(Deconstructable d)
        {
            CellOffset[][] game = OffsetGroups.BuildReachabilityTable(d.placementOffsets, OffsetGroups.InvertedStandardTableWithCorners,
                d.GetComponent<Building>().Def.ConstructionOffsetFilter);
            return d.offsetTracker is OffsetTableTracker t && t.table == game;
        }

        /// <summary>Removes every row piece and loose item left in the lab (instant), and lets the sim settle.</summary>
        private static IEnumerator Clear(int x0, int y0)
        {
            bool instant = DebugHandler.InstantBuildMode;
            for (int x = x0; x < x0 + W; x++)
            {
                for (int y = y0; y < y0 + H; y++)
                {
                    int cell = Grid.XYToCell(x, y);
                    foreach (ObjectLayer l in new[] { ObjectLayer.FoundationTile, ObjectLayer.LadderTile, ObjectLayer.ReplacementTile, ObjectLayer.Building })
                    {
                        GameObject go = Grid.Objects[cell, (int)l];
                        if (go == null) continue;
                        if (go.GetComponent<Constructable>() != null)
                        {
                            go.Trigger((int)GameHashes.Cancel);
                        }
                        else if (go.GetComponent<Deconstructable>() is Deconstructable d)
                        {
                            DebugHandler.InstantBuildMode = true;
                            d.CancelDeconstruction();
                            d.QueueDeconstruction(true);
                            DebugHandler.InstantBuildMode = instant;
                        }
                    }
                }
            }
            DebugHandler.InstantBuildMode = instant;
            yield return Kit.Frames(10);
            foreach (Pickupable p in Components.Pickupables.Items.ToList())
            {
                if (p == null || p.GetComponent<MinionIdentity>() != null || p.storage != null) continue;
                Vector2I xy = Grid.CellToXY(Grid.PosToCell(p));
                if (xy.x >= x0 && xy.x < x0 + W && xy.y >= y0 && xy.y < y0 + H) Util.KDestroyGameObject(p.gameObject);
            }
            yield return Kit.Frames(5);
        }

        private static void SetOption(bool on)
        {
            GravitasToolkit.Core.Options.Instance.SafeRowDeconstruct = on;
            GravitasToolkit.Core.FeatureRegistry.ApplyOptions();
        }

        private static void CamOn(int cell)
        {
            Vector3 pos = Grid.CellToPosCCC(cell, Grid.SceneLayer.Move);
            CameraController cc = CameraController.Instance;
            cc.SnapTo(new Vector3(pos.x, pos.y, cc.transform.position.z), 9f);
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
            return r.Require(dupe != null, "the lab Duplicant");
        }
    }

    internal static class Lab
    {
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
                if (Clear(c.x - 2, c.y - 2, w + 4, h + 4, world.id) && !Used(c.x - 2, c.y - 2, w + 4, h + 4))
                {
                    x0 = c.x;
                    y0 = c.y;
                    return true;
                }
            }
            x0 = y0 = 0;
            return false;
        }

        /// <summary>Overlaps the TileReplaceCheck lab of this session (its state file)?</summary>
        private static bool Used(int x0, int y0, int w, int h)
        {
            string other = Path.Combine(Kit.StateDir, "tilecheck.txt");
            if (!File.Exists(other)) return false;
            int[] v = Array.ConvertAll(File.ReadAllText(other).Split(','), int.Parse);
            return x0 < v[0] + 64 + 2 && v[0] - 2 < x0 + w && y0 < v[1] + 8 + 2 && v[1] - 2 < y0 + h;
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
            // Path costs come from the navigator's probe, run from where it stood: run it again from here.
            nav.UpdateProbe(true);
            // The lab has no food, bed or toilet: keep needs from interrupting (and, over a long session, starving) it.
            Database.Amounts amounts = Db.Get().Amounts;
            foreach (Klei.AI.Amount a in new[] { amounts.Calories, amounts.Stamina })
            {
                Klei.AI.AmountInstance ai = a.Lookup(dupe.gameObject);
                if (ai != null) ai.value = ai.GetMax();
            }
            foreach (Klei.AI.Amount a in new[] { amounts.Bladder, amounts.Stress })
            {
                Klei.AI.AmountInstance ai = a.Lookup(dupe.gameObject);
                if (ai != null) ai.value = 0f;
            }
        }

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
