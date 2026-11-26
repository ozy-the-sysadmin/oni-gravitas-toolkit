// StuckRecovery. arg: ';'-separated steps. Cells are x,y (grid coordinates of the Duplicant's world). Toggle the option
// between runs with ToggleHelper ("StuckRecovery=false") to compare with the base game.
//   dupe:<index>                              pick the Duplicant to act on (Kit.Dupes() order; default 0)
//   paint:<x>,<y>[-<x2>,<y2>]:<Element>[:<kg>]  sim-replace a rectangle (Granite 1000 = wall, Oxygen 1 = open)
//   place:<x>,<y>                             teleport the Duplicant there standing on the floor (clears its history)
//   walk:<x>,<y>:<seconds>                    a player Move To order; runs at speed 3 until it arrives (or times out)
//   history                                   the remembered spots, newest first
//   entomb:<x>,<y>[-<x2>,<y2>]:<Element>      snapshot history, fill the rectangle with a solid, run 2 s, report where
//                                             the Duplicant ended up and check (option on) it is a remembered spot
//                                             within 4 cells, not inside the rectangle, not stuck
//   expect:<x>,<y>                            check the Duplicant stands in that cell
//   state                                     FallMonitor state, nav type, cell
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class StuckRecoveryTest
    {
        public static IEnumerator Run(string arg, StringBuilder o)
        {
            var r = new Report("StuckRecovery " + arg, o);
            var feature = (GravitasToolkit.Features.StuckRecovery)Kit.Feature("StuckRecovery");
            if (!r.Require(feature != null, "feature registered")) { r.Summary(); yield break; }
            MinionIdentity dupe = Kit.Dupes()[0];
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                o.Append("> ").Append(step).Append('\n');
                string[] p = step.Split(':');
                Navigator nav = dupe.GetComponent<Navigator>();
                switch (p[0])
                {
                    case "dupe":
                        dupe = Kit.Dupes()[int.Parse(p[1])];
                        r.Info(dupe.name + " active=" + feature.Active + " layer=" + (GravitasToolkit.Features.StuckRecovery.Find(dupe.GetComponent<Navigator>()) != null));
                        break;
                    case "paint":
                    {
                        int[] rc = Rect(p[1]);
                        SimHashes el = (SimHashes)Enum.Parse(typeof(SimHashes), p[2]);
                        float kg = p.Length > 3 ? float.Parse(p[3]) : (ElementLoader.FindElementByHash(el).IsSolid ? 1000f : 1f);
                        Paint(rc, el, kg);
                        yield return Kit.Frames(10);
                        break;
                    }
                    case "place":
                    {
                        int cell = Cell(p[1]);
                        nav.Stop();
                        dupe.transform.SetPosition(Grid.CellToPosCBC(cell, Grid.SceneLayer.Move));
                        nav.SetCurrentNavType(NavType.Floor);
                        var h = GravitasToolkit.Features.StuckRecovery.Find(nav);
                        if (h != null) { h.count = 0; h.newest = -1; }
                        yield return Kit.Frames(5);
                        r.Info("at " + Grid.CellToXY(Grid.PosToCell(dupe)));
                        break;
                    }
                    case "walk":
                    {
                        int cell = Cell(p[1]);
                        dupe.GetSMI<MoveToLocationMonitor.Instance>().MoveToLocation(cell);
                        SpeedControlScreen.Instance.SetSpeed(2);
                        Kit.Unpause();
                        bool[] ok = { false };
                        yield return Kit.Until(() => Grid.PosToCell(dupe) == cell && !nav.IsMoving(), float.Parse(p[2]), ok);
                        Kit.Pause();
                        r.Check(ok[0], "walked to " + p[1], "at " + Grid.CellToXY(Grid.PosToCell(dupe)));
                        break;
                    }
                    case "history":
                        r.Info(History(nav));
                        break;
                    case "entomb":
                    case "entombhere":
                    {
                        // entombhere:<Element>: the Duplicant's own cell and the one above it, wherever it stands now
                        // (a Move To order is not always obeyed in a young colony: other errands take over).
                        // entombhere:<Element>:<r> also fills r cells to each side and r rows above the head, so the
                        // game's own one-cell escapes are blocked too.
                        Vector2I here = Grid.CellToXY(Grid.PosToCell(dupe));
                        int rad = p[0] == "entombhere" && p.Length > 2 ? int.Parse(p[2]) : 0;
                        int[] rc = p[0] == "entombhere" ? new[] { here.x - rad, here.y, here.x + rad, here.y + 1 + rad } : Rect(p[1]);
                        var before = Spots(nav);
                        int from = Grid.PosToCell(dupe);
                        r.Info("from " + Grid.CellToXY(from) + " history " + History(nav));
                        Paint(rc, (SimHashes)Enum.Parse(typeof(SimHashes), p[p[0] == "entombhere" ? 1 : 2]), 1000f);
                        SpeedControlScreen.Instance.SetSpeed(0);
                        Kit.Unpause();
                        yield return Kit.GameSeconds(2f, 20f);
                        Kit.Pause();
                        int to = Grid.PosToCell(dupe);
                        Vector2I a = Grid.CellToXY(from), b = Grid.CellToXY(to);
                        var fm = dupe.GetSMI<FallMonitor.Instance>();
                        string where = "to " + b + " nav=" + nav.CurrentNavType + " state=" + fm.GetCurrentState().name;
                        r.Info(where);
                        bool inRect = b.x >= rc[0] && b.x <= rc[2] && b.y >= rc[1] && b.y <= rc[3];
                        r.Check(!inRect, "not left inside the filled area", where);
                        r.Check(fm.GetCurrentState() != fm.sm.entombed.stuck, "not stuck", where);
                        if (feature.Active && before.Count > 0)
                        {
                            r.Check(before.Contains(to), "moved to a remembered spot", where);
                            r.Check(Math.Abs(a.x - b.x) <= 4 && Math.Abs(a.y - b.y) <= 4, "within 4 cells", where);
                        }
                        break;
                    }
                    case "expect":
                    {
                        int cell = Cell(p[1]);
                        r.Check(Grid.PosToCell(dupe) == cell, "stands at " + p[1], "at " + Grid.CellToXY(Grid.PosToCell(dupe)));
                        break;
                    }
                    case "state":
                    {
                        var fm = dupe.GetSMI<FallMonitor.Instance>();
                        r.Info("cell " + Grid.CellToXY(Grid.PosToCell(dupe)) + " nav=" + nav.CurrentNavType + " state=" + fm.GetCurrentState().name);
                        break;
                    }
                    default:
                        r.Info("unknown step");
                        break;
                }
            }
            r.Summary();
        }

        private static List<int> Spots(Navigator nav)
        {
            var list = new List<int>();
            var h = GravitasToolkit.Features.StuckRecovery.Find(nav);
            if (h == null) return list;
            for (int age = 0; age < h.count; age++)
                list.Add(h.cells[(h.newest - age + h.cells.Length) % h.cells.Length]);
            return list;
        }

        private static string History(Navigator nav)
        {
            var h = GravitasToolkit.Features.StuckRecovery.Find(nav);
            if (h == null) return "(no layer)";
            var sb = new StringBuilder();
            for (int age = 0; age < h.count; age++)
            {
                int i = (h.newest - age + h.cells.Length) % h.cells.Length;
                sb.Append(Grid.CellToXY(h.cells[i])).Append(h.navTypes[i]).Append(' ');
            }
            return sb.Length == 0 ? "(empty)" : sb.ToString();
        }

        private static void Paint(int[] rc, SimHashes el, float kg)
        {
            for (int y = rc[1]; y <= rc[3]; y++)
                for (int x = rc[0]; x <= rc[2]; x++)
                    SimMessages.ReplaceAndDisplaceElement(Grid.XYToCell(x, y), el, CellEventLogger.Instance.SandBoxTool, kg, 293f);
        }

        private static int Cell(string xy)
        {
            string[] a = xy.Split(',');
            return Grid.XYToCell(int.Parse(a[0]), int.Parse(a[1]));
        }

        private static int[] Rect(string s)
        {
            string[] ab = s.Split('-');
            string[] a = ab[0].Split(',');
            string[] b = (ab.Length > 1 ? ab[1] : ab[0]).Split(',');
            int x1 = int.Parse(a[0]), y1 = int.Parse(a[1]), x2 = int.Parse(b[0]), y2 = int.Parse(b[1]);
            return new[] { Math.Min(x1, x2), Math.Min(y1, y2), Math.Max(x1, x2), Math.Max(y1, y2) };
        }
    }
}
