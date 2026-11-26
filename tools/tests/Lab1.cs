// Test-session setup helper (session 1, 2026-11-22): an open lab next to a small start base, and powered buildings in it.
// arg: ';'-separated steps, grid coordinates of the active world:
//   carve:<x>,<y>,<w>,<h>          open air (Oxygen 1 kg, 20 C) in the rectangle, Granite floor under it and walls at both
//                                  ends (for a fresh colony whose start room leaves no space for test buildings); revealed
//   cam:<x>,<y>[,<zoom>]           camera to that cell
//   powered:<Def>:<x>,<y>          finished <Def> with its origin at x,y, a DevGenerator 3 cells to its left on the same row,
//                                  and a wire dragged between their power ports (camera must show the cells); prints origin cell
//   spawn:<Def>:<x>,<y>            finished <Def> at x,y (no power)
//   cell:<x>,<y>                   prints the cell number and what is there
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class Lab1
    {
        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("Lab1 " + arg, output);
            foreach (string step in (arg ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] p = step.Split(':');
                switch (p[0])
                {
                    case "carve":
                    {
                        int[] v = Ints(p[1]);
                        int x0 = v[0], y0 = v[1], w = v[2], h = v[3];
                        for (int x = x0 - 1; x <= x0 + w; x++)
                        {
                            for (int y = y0 - 1; y <= y0 + h; y++)
                            {
                                int cell = Grid.XYToCell(x, y);
                                if (!Grid.IsValidCell(cell))
                                {
                                    continue;
                                }
                                bool inside = x >= x0 && x < x0 + w && y >= y0 && y < y0 + h;
                                if (inside)
                                {
                                    SimMessages.ReplaceAndDisplaceElement(cell, SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1f, 293f);
                                }
                                else if (!Grid.Solid[cell])
                                {
                                    SimMessages.ReplaceAndDisplaceElement(cell, SimHashes.Granite, CellEventLogger.Instance.SandBoxTool, 1000f, 293f);
                                }
                                Grid.Reveal(cell, byte.MaxValue, true);
                            }
                        }
                        yield return Kit.Frames(10);
                        r.Info("carved " + w + "x" + h + " at " + x0 + "," + y0 + "; origin cell " + Grid.XYToCell(x0, y0));
                        break;
                    }
                    case "cam":
                    {
                        int[] v = Ints(p[1]);
                        Vector3 pos = Grid.CellToPosCCC(Grid.XYToCell(v[0], v[1]), Grid.SceneLayer.Move);
                        CameraController cc = CameraController.Instance;
                        cc.SnapTo(new Vector3(pos.x, pos.y, cc.transform.position.z), v.Length > 2 ? v[2] : Camera.main.orthographicSize);
                        yield return Kit.Frames(3);
                        break;
                    }
                    case "spawn":
                    case "powered":
                    {
                        int[] v = Ints(p[2]);
                        int origin = Grid.XYToCell(v[0], v[1]);
                        GameObject b = Kit.SpawnBuilding(p[1], origin, out string fail);
                        if (!r.Check(b != null, p[1] + " built at " + origin, fail))
                        {
                            break;
                        }
                        r.Info(p[1] + " origin " + origin);
                        if (p[0] == "spawn")
                        {
                            break;
                        }
                        int genCell = Grid.XYToCell(v[0] - 3, v[1]);
                        GameObject gen = Kit.SpawnBuilding("DevGenerator", genCell, out string gfail);
                        if (!r.Check(gen != null, "DevGenerator at " + genCell, gfail))
                        {
                            break;
                        }
                        CellOffset inOff = Assets.GetBuildingDef(p[1]).PowerInputOffset;
                        int tx = v[0] + inOff.x, ty = v[1] + inOff.y;
                        List<int> path = new List<int>();
                        for (int x = v[0] - 3; x <= tx; x++)
                        {
                            path.Add(Grid.XYToCell(x, v[1]));
                        }
                        for (int y = v[1] + 1; y <= ty; y++)
                        {
                            path.Add(Grid.XYToCell(tx, y));
                        }
                        yield return Kit.DragUtility("Wire", path);
                        yield return Kit.Frames(5);
                        r.Check(Grid.Objects[Grid.XYToCell(tx, ty), (int)ObjectLayer.Wire] != null, "wire reaches the power input");
                        break;
                    }
                    case "cell":
                    {
                        int[] v = Ints(p[1]);
                        int cell = Grid.XYToCell(v[0], v[1]);
                        r.Info("cell " + cell + " " + Grid.Element[cell].id + " " + Grid.Mass[cell].ToString("F1") + " kg solid=" + Grid.Solid[cell]
                            + " building=" + (Grid.Objects[cell, (int)ObjectLayer.Building] != null ? Grid.Objects[cell, (int)ObjectLayer.Building].name : "-"));
                        break;
                    }
                    case "unlock":
                    {
                        // unlock[:<Element>,<Element>...]: every technology researched, and those elements discovered
                        // (a young colony cannot place most blueprint parts otherwise). Test save only.
                        int n = 0;
                        foreach (Tech tech in Db.Get().Techs.resources)
                        {
                            TechInstance ti = Research.Instance.Get(tech);
                            if (ti != null && !ti.IsComplete())
                            {
                                ti.Purchased();
                                n++;
                            }
                        }
                        if (p.Length > 1)
                        {
                            foreach (string el in p[1].Split(','))
                            {
                                DiscoveredResources.Instance.Discover(((SimHashes)Enum.Parse(typeof(SimHashes), el)).CreateTag());
                            }
                        }
                        yield return Kit.Frames(3);
                        r.Info("researched " + n + " technologies");
                        break;
                    }
                    case "tool":
                        // tool:clear | tool:select : activates the Sweep tool (what the K key does) or the select tool
                        PlayerController.Instance.ActivateTool(p[1] == "clear" ? (InterfaceTool)ClearTool.Instance : SelectTool.Instance);
                        yield return Kit.Frames(3);
                        break;
                    case "scan":
                    {
                        // scan:<x0>,<y0>,<x1>,<y1>,<step>: one line per row, temperature in C ('#' marks solid cells)
                        int[] v = Ints(p[1]);
                        for (int y = v[3]; y >= v[1]; y -= v[4])
                        {
                            StringBuilder line = new StringBuilder("y" + y + ":");
                            for (int x = v[0]; x <= v[2]; x += v[4])
                            {
                                int cell = Grid.XYToCell(x, y);
                                line.Append(' ').Append(Grid.IsValidCell(cell) ? (Grid.Temperature[cell] - 273.15f).ToString("F0") + (Grid.Solid[cell] ? "#" : "") : "-");
                            }
                            r.Info(line.ToString());
                        }
                        break;
                    }
                    default:
                        r.Check(false, "unknown step " + p[0]);
                        break;
                }
            }
            r.Summary();
        }

        private static int[] Ints(string s) => Array.ConvertAll(s.Split(','), int.Parse);
    }
}
