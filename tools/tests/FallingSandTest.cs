// FallingSand (batch 4). arg: ';'-separated steps. Cells are given as x,y (world 0 grid coordinates).
//   paint:<x>,<y>[-<x2>,<y2>]:<Element>[:<kg>]   sim-replace a rectangle of cells (e.g. Sand 1000, Oxygen 1, Granite 1000)
//   dig:<x>,<y>:<priority>                       a dig errand as the Dig tool places it (DigTool.PlaceDig + priority)
//   cells:<x>,<y>[-<x2>,<y2>]                    element, mass, dig errand (+priority) per cell, top row first
//   run:<seconds>                                unpause at speed 3 for that much game time, then pause
//   until:<x>,<y>-<x2>,<y2>:<seconds>            run until no cell of the rectangle holds a solid (or time out)
//   filter:<param>=<on|off>                      DigTool filter parameter (e.g. TILES)
//   cancel:<x>,<y>                               cancels the dig errand there as the Cancel tool does
//   build:<x>,<y>:<Def>                          a build order (construction site, not instant)
//   destroy:<x>,<y>                              sandbox destroy of the cell (as SandboxDestroyerTool does)
//   pending                                      FallingSand's internal lists
using System;
using System.Collections;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class FallingSandTest
    {
        public static IEnumerator Run(string arg, StringBuilder o)
        {
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                o.Append("> ").Append(step).Append('\n');
                string[] p = step.Split(':');
                switch (p[0])
                {
                    case "paint":
                    {
                        var r = Rect(p[1]);
                        SimHashes el = (SimHashes)Enum.Parse(typeof(SimHashes), p[2]);
                        float kg = p.Length > 3 ? float.Parse(p[3]) : (ElementLoader.FindElementByHash(el).IsSolid ? 1000f : 1f);
                        for (int y = r[1]; y <= r[3]; y++)
                            for (int x = r[0]; x <= r[2]; x++)
                                SimMessages.ReplaceAndDisplaceElement(Grid.XYToCell(x, y), el, CellEventLogger.Instance.SandBoxTool, kg, 293f);
                        yield return Kit.Frames(10);
                        break;
                    }
                    case "dig":
                    {
                        int cell = Cell(p[1]);
                        GameObject d = DigTool.PlaceDig(cell);
                        if (d != null) d.GetComponent<Prioritizable>().SetMasterPriority(new PrioritySetting(PriorityScreen.PriorityClass.basic, int.Parse(p[2])));
                        o.Append("  placed=").Append(d != null).Append('\n');
                        yield return Kit.Frames(3);
                        break;
                    }
                    case "cells":
                        Cells(o, Rect(p[1]));
                        break;
                    case "run":
                    {
                        SpeedControlScreen.Instance.SetSpeed(2);
                        Kit.Unpause();
                        yield return Kit.GameSeconds(float.Parse(p[1]), 200f);
                        Kit.Pause();
                        break;
                    }
                    case "until":
                    {
                        var r = Rect(p[1]);
                        SpeedControlScreen.Instance.SetSpeed(2);
                        Kit.Unpause();
                        float t0 = GameClock.Instance.GetTime();
                        float limit = float.Parse(p[2]);
                        float deadline = Time.realtimeSinceStartup + 250f;
                        while (GameClock.Instance.GetTime() - t0 < limit && Time.realtimeSinceStartup < deadline)
                        {
                            bool any = false;
                            for (int y = r[1]; y <= r[3] && !any; y++)
                                for (int x = r[0]; x <= r[2] && !any; x++)
                                    any = Grid.Solid[Grid.XYToCell(x, y)];
                            if (!any) break;
                            yield return null;
                        }
                        Kit.Pause();
                        o.Append("  after ").Append((GameClock.Instance.GetTime() - t0).ToString("F1")).Append(" s game time\n");
                        break;
                    }
                    case "filter":
                    {
                        string[] kv = p[1].Split('=');
                        var tool = DigTool.Instance;
                        if (tool.currentFilters == null || tool.currentFilters.Length == 0) tool.GetDefaultFilters(out tool.currentFilters);
                        foreach (var t in tool.currentFilters)
                            if (t.name == kv[0]) t.state = kv[1] == "on" ? ToolParameterMenu.ToggleState.On : ToolParameterMenu.ToggleState.Off;
                        o.Append("  ").Append(string.Join(",", tool.currentFilters.Select(e => e.name + "=" + e.state).ToArray())).Append('\n');
                        break;
                    }
                    case "cancel":
                    {
                        int cell = Cell(p[1]);
                        GameObject d = Grid.Objects[cell, (int)ObjectLayer.DigPlacer];
                        if (d != null) d.Trigger(2127324410); // what the Cancel tool sends
                        yield return Kit.Frames(3);
                        o.Append("  digplacer now=").Append(Grid.Objects[cell, (int)ObjectLayer.DigPlacer] != null).Append('\n');
                        break;
                    }
                    case "build":
                    {
                        int cell = Cell(p[1]);
                        BuildingDef def = Assets.GetBuildingDef(p[2]);
                        GameObject site = def.TryPlace(null, Grid.CellToPosCBC(cell, def.SceneLayer), Orientation.Neutral, def.DefaultElements().ToArray(), null, 0);
                        o.Append("  site=").Append(site == null ? "null" : site.name).Append('\n');
                        yield return Kit.Frames(3);
                        break;
                    }
                    case "destroy":
                    {
                        int cell = Cell(p[1]);
                        // SandboxDestroyerTool.OnPaintCell: the falling-sand part.
                        World.Instance.GetComponent<UnstableGroundManager>().ClearCell(cell);
                        SimMessages.ReplaceElement(cell, SimHashes.Vacuum, CellEventLogger.Instance.SandBoxTool, 0f);
                        yield return Kit.Frames(5);
                        break;
                    }
                    case "watch":
                    {
                        // watch:<rect>:<seconds> runs at speed 3 and logs each dig errand appearing / disappearing in the rectangle
                        var r = Rect(p[1]);
                        var seen = new System.Collections.Generic.Dictionary<int, GameObject>();
                        SpeedControlScreen.Instance.SetSpeed(2);
                        Kit.Unpause();
                        float t0 = GameClock.Instance.GetTime();
                        float deadline = Time.realtimeSinceStartup + 250f;
                        while (GameClock.Instance.GetTime() - t0 < float.Parse(p[2]) && Time.realtimeSinceStartup < deadline)
                        {
                            for (int y = r[1]; y <= r[3]; y++)
                                for (int x = r[0]; x <= r[2]; x++)
                                {
                                    int c = Grid.XYToCell(x, y);
                                    GameObject d = Grid.Objects[c, (int)ObjectLayer.DigPlacer];
                                    seen.TryGetValue(c, out GameObject was);
                                    if (d != was)
                                    {
                                        o.Append("  t=").Append((GameClock.Instance.GetTime() - t0).ToString("F1")).Append(' ').Append(x).Append(',').Append(y)
                                            .Append(d == null ? " dig gone" : " dig placed p=" + d.GetComponent<Prioritizable>().GetMasterPriority().priority_value)
                                            .Append(" cell=").Append(Grid.Element[c].id).Append(Grid.Solid[c] ? "" : "~").Append('\n');
                                        seen[c] = d;
                                    }
                                }
                            yield return null;
                        }
                        Kit.Pause();
                        break;
                    }
                    case "cancelon":
                    {
                        // cancelon:<rect>:<seconds> runs; each dig errand that appears in the rectangle on a cell with no errand
                        // before is cancelled at once (Cancel event), and logged; keeps running to see whether any comes back
                        var r = Rect(p[1]);
                        var before = new System.Collections.Generic.HashSet<int>(); var cancelled = new System.Collections.Generic.HashSet<int>();
                        for (int y = r[1]; y <= r[3]; y++)
                            for (int x = r[0]; x <= r[2]; x++)
                                if (Grid.Objects[Grid.XYToCell(x, y), (int)ObjectLayer.DigPlacer] != null) before.Add(Grid.XYToCell(x, y));
                        SpeedControlScreen.Instance.SetSpeed(2);
                        Kit.Unpause();
                        float t0 = GameClock.Instance.GetTime();
                        float deadline = Time.realtimeSinceStartup + 250f;
                        while (GameClock.Instance.GetTime() - t0 < float.Parse(p[2]) && Time.realtimeSinceStartup < deadline)
                        {
                            for (int y = r[1]; y <= r[3]; y++)
                                for (int x = r[0]; x <= r[2]; x++)
                                {
                                    int c = Grid.XYToCell(x, y);
                                    GameObject d = Grid.Objects[c, (int)ObjectLayer.DigPlacer];
                                    if (d != null && !before.Contains(c) && cancelled.Add(d.GetInstanceID()))
                                    {
                                        o.Append("  t=").Append((GameClock.Instance.GetTime() - t0).ToString("F1")).Append(' ').Append(x).Append(',').Append(y)
                                            .Append(" new dig p=").Append(d.GetComponent<Prioritizable>().GetMasterPriority().priority_value).Append(" -> cancelled\n");
                                        d.Trigger(2127324410); // what the Cancel tool sends
                                    }
                                }
                            yield return null;
                        }
                        Kit.Pause();
                        break;
                    }
                    case "fakedig":
                    {
                        // fakedig:<x>,<y>:<priority>[:destroy] records the cell as dug by an errand (what the DoDigTick postfix does,
                        // checked separately with real digs) and removes it in the sim; with "destroy", the first falling object
                        // is cleared mid-air like the sandbox Destroy tool does
                        int cell = Cell(p[1]);
                        var f = (GravitasToolkit.Features.FallingSand)Kit.Feature("FallingSand");
                        f.CheckColony();
                        f.AddSource(cell, new PrioritySetting(PriorityScreen.PriorityClass.basic, int.Parse(p[2])));
                        SimMessages.ReplaceElement(cell, SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1f, 293f);
                        if (p.Length > 3 && p[3] == "destroy")
                        {
                            var ugm = World.Instance.GetComponent<UnstableGroundManager>();
                            SpeedControlScreen.Instance.SetSpeed(0);
                            Kit.Unpause();
                            float deadline = Time.realtimeSinceStartup + 20f;
                            while (ugm.fallingObjects.Count == 0 && Time.realtimeSinceStartup < deadline) yield return null;
                            yield return Kit.Frames(10);
                            Kit.Pause();
                            if (ugm.fallingObjects.Count == 0) { o.Append("  nothing fell\n"); break; }
                            GameObject fo = ugm.fallingObjects[0];
                            int fc = Grid.PosToCell(fo.transform.GetPosition());
                            o.Append("  falling at ").Append(Grid.CellToXY(fc)).Append(" tagged=").Append(f.tagged.ContainsKey(fo)).Append(" pendingSpawns=").Append(f.pendingSpawns.Count).Append('\n');
                            ugm.ClearCell(fc);
                            SimMessages.ReplaceElement(fc, SimHashes.Vacuum, CellEventLogger.Instance.SandBoxTool, 0f);
                            o.Append("  destroyed; falling now=").Append(ugm.fallingObjects.Count).Append(" tagged=").Append(f.tagged.Count).Append(" landings=").Append(f.pendingLandings.Count).Append('\n');
                        }
                        yield return Kit.Frames(3);
                        break;
                    }
                    case "sources":
                    {
                        // sources:<rect>:<priority> marks every cell as just dug by an errand (FallingSand.AddSource)
                        var r = Rect(p[1]);
                        var f = (GravitasToolkit.Features.FallingSand)Kit.Feature("FallingSand");
                        f.CheckColony();
                        for (int y = r[1]; y <= r[3]; y++)
                            for (int x = r[0]; x <= r[2]; x++)
                                f.AddSource(Grid.XYToCell(x, y), new PrioritySetting(PriorityScreen.PriorityClass.basic, int.Parse(p[2])));
                        o.Append("  sources=").Append(f.sources.Count).Append('\n');
                        break;
                    }
                    case "comet":
                    {
                        // comet:<x>,<y>:<Prefab> a meteor at that position, flying straight down
                        string[] a = p[1].Split(',');
                        GameObject go = Util.KInstantiate(Assets.GetPrefab(new Tag(p[2])), new Vector3(float.Parse(a[0]) + 0.5f, float.Parse(a[1]), Grid.GetLayerZ(Grid.SceneLayer.FXFront)));
                        go.SetActive(true);
                        var comet = go.GetComponent<Comet>();
                        if (comet != null) comet.Velocity = new Vector2(0f, -comet.Velocity.magnitude);
                        o.Append("  comet ").Append(go.name).Append('\n');
                        yield return Kit.Frames(2);
                        break;
                    }
                    case "pending":
                    {
                        var f = (GravitasToolkit.Features.FallingSand)Kit.Feature("FallingSand");
                        o.Append("  sources=").Append(f.sources.Count).Append(" spawns=").Append(f.pendingSpawns.Count).Append(" tagged=").Append(f.tagged.Count)
                            .Append(" landings=").Append(f.pendingLandings.Count).Append(" ticking=").Append(f.ticking).Append('\n');
                        break;
                    }
                    default:
                        o.Append("  unknown\n");
                        break;
                }
            }
            o.Append("RESULT PASS 1/1\n");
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

        private static void Cells(StringBuilder o, int[] r)
        {
            for (int y = r[3]; y >= r[1]; y--)
            {
                o.Append("  y=").Append(y).Append(": ");
                for (int x = r[0]; x <= r[2]; x++)
                {
                    int c = Grid.XYToCell(x, y);
                    Element e = Grid.Element[c];
                    GameObject d = Grid.Objects[c, (int)ObjectLayer.DigPlacer];
                    string pr = "";
                    if (d != null) pr = "*" + d.GetComponent<Prioritizable>().GetMasterPriority().priority_value;
                    o.Append(e.id.ToString().Substring(0, Math.Min(6, e.id.ToString().Length))).Append(pr).Append(Grid.Solid[c] ? "" : "~").Append(' ');
                }
                o.Append('\n');
            }
        }
    }
}

