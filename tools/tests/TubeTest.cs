// TubeCrossings (batch 4). arg: ';'-separated steps; cells as x,y.
//   paint:<rect>:<Element>                   sim-replace cells (Granite 1000 kg for walls, Oxygen for air)
//   drag:<Def>:<x,y>-<x,y>[-<x,y>...]        real build-tool drag (UtilityBuildTool for tubes/wires, BuildTool otherwise)
//                                            through the straight segments between the points, instant build on
//   dragsite:<Def>:<x,y>-<x,y>...            the same with instant build off (construction sites)
//   check:<Def>:<x,y>                        the placement checks the tool's preview uses at that cell, and the fail reason
//   hold:<Def>:<x,y>                         holds the build tool over the cell (for a screenshot); release with "release"
//   release
//   cell:<x,y>                               objects per layer, Grid flags, tube connections, network id, z depth
//   access:<x,y>                             fills the Transit Tube Access's stored power
//   goto:<name>:<x,y>:<s>                    Move To order; logs cells + nav type changes until arrival or s seconds (speed 3)
//   decon:<x,y>:<Building|LadderTile|TravelTubeTile>  instant deconstruction of that layer's object
//   click:<x,y>:<n>                          n clicks there with the select tool; logs what is selected after each
//   option:<on|off>
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class TubeTest
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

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
                        int[] r = Rect(p[1]);
                        SimHashes el = (SimHashes)Enum.Parse(typeof(SimHashes), p[2]);
                        float kg = ElementLoader.FindElementByHash(el).IsSolid ? 1000f : 1f;
                        for (int y = r[1]; y <= r[3]; y++)
                            for (int x = r[0]; x <= r[2]; x++)
                                SimMessages.ReplaceAndDisplaceElement(Grid.XYToCell(x, y), el, CellEventLogger.Instance.SandBoxTool, kg, 293f);
                        yield return Kit.Frames(10);
                        break;
                    }
                    case "drag":
                    case "dragsite":
                    {
                        List<int> cells = Path(p[2]);
                        BuildingDef def = Assets.GetBuildingDef(p[1]);
                        bool instant = DebugHandler.InstantBuildMode;
                        DebugHandler.InstantBuildMode = p[0] == "drag";
                        Vector3 mid = Grid.CellToPosCCC(cells[cells.Count / 2], Grid.SceneLayer.Move);
                        CameraController.Instance.SetPosition(new Vector3(mid.x, mid.y, CameraController.Instance.transform.position.z));
                        yield return Kit.Frames(5);
                        bool utility = def.isUtility;
                        if (utility) UtilityBuildTool.Instance.Activate(def, def.DefaultElements().ToArray());
                        else BuildTool.Instance.Activate(def, def.DefaultElements().ToArray());
                        yield return Kit.Frames(3);
                        var steps = new List<string>();
                        Vector2 p0 = Top(cells[0]);
                        steps.Add("move:" + p0.x.ToString("F1", Inv) + ":" + p0.y.ToString("F1", Inv));
                        steps.Add("wait:3");
                        steps.Add("down:Mouse0");
                        steps.Add("wait:3");
                        for (int i = 1; i < cells.Count; i++)
                        {
                            Vector2 q = Top(cells[i]);
                            steps.Add("move:" + q.x.ToString("F1", Inv) + ":" + q.y.ToString("F1", Inv));
                            steps.Add("wait:3");
                        }
                        steps.Add("up:Mouse0");
                        steps.Add("wait:3");
                        steps.Add("release");
                        yield return ToolkitProbe.VirtualInput.RunSequence(steps.ToArray(), new StringBuilder());
                        SelectTool.Instance.Activate();
                        DebugHandler.InstantBuildMode = instant;
                        yield return Kit.Frames(5);
                        o.Append("  ").Append(utility ? "utility" : "build").Append(" tool, ").Append(cells.Count).Append(" cells\n");
                        break;
                    }
                    case "check":
                    {
                        BuildingDef def = Assets.GetBuildingDef(p[1]);
                        int cell = Cell(p[2]);
                        bool place = def.IsValidPlaceLocation(null, cell, Orientation.Neutral, out string f1);
                        bool build = def.IsValidBuildLocation(null, cell, Orientation.Neutral, false, out string f2);
                        o.Append("  place=").Append(place).Append(place ? "" : " (" + ToolkitProbe.Ui.StripTags(f1) + ")")
                            .Append(" build=").Append(build).Append(build ? "" : " (" + ToolkitProbe.Ui.StripTags(f2) + ")").Append('\n');
                        break;
                    }
                    case "hold":
                    {
                        BuildingDef def = Assets.GetBuildingDef(p[1]);
                        int cell = Cell(p[2]);
                        Vector3 pos = Grid.CellToPosCCC(cell, Grid.SceneLayer.Move);
                        CameraController.Instance.SetPosition(new Vector3(pos.x, pos.y, CameraController.Instance.transform.position.z));
                        yield return Kit.Frames(5);
                        bool utility = def.isUtility;
                        if (utility) UtilityBuildTool.Instance.Activate(def, def.DefaultElements().ToArray());
                        else BuildTool.Instance.Activate(def, def.DefaultElements().ToArray());
                        Vector2 t = Top(cell);
                        yield return ToolkitProbe.VirtualInput.RunSequence(new[] { "move:" + t.x.ToString("F1", Inv) + ":" + t.y.ToString("F1", Inv), "wait:10" }, new StringBuilder());
                        o.Append("  holding at screen ").Append(t).Append('\n');
                        break;
                    }
                    case "reveal":
                    {
                        int[] r = Rect(p[1]);
                        for (int y = r[1]; y <= r[3]; y++)
                            for (int x = r[0]; x <= r[2]; x++)
                                Grid.Reveal(Grid.XYToCell(x, y));
                        break;
                    }
                    case "reach":
                    {
                        // reach:<name>:<x,y> can the Duplicant reach the cell, and at what cost
                        var m = Components.LiveMinionIdentities.Items.First(x => x.GetProperName() == p[1]);
                        var nav = m.GetComponent<Navigator>();
                        int c = Cell(p[2]);
                        o.Append("  canReach=").Append(nav.CanReach(c)).Append(" cost=").Append(nav.GetNavigationCost(c)).Append(" at ").Append(XY(Grid.PosToCell(m))).Append(" chore=").Append(m.GetComponent<ChoreDriver>().GetCurrentChore()?.choreType.Id).Append('\n');
                        break;
                    }
                    case "complete":
                    {
                        // complete:<Prefab> finishes every construction site of that prefab as a Duplicant's last work tick does
                        foreach (var go in Kit.Find(p[1]))
                        {
                            o.Append("  completing ").Append(Kit.Describe(go)).Append('\n');
                            go.GetComponent<Constructable>().OnCompleteWork(null);
                            yield return Kit.Frames(3);
                        }
                        yield return Kit.Frames(5);
                        break;
                    }
                    case "cancelsites":
                    {
                        // cancelsites:<Prefab> what the Cancel tool sends to each construction site of that prefab
                        foreach (var go in Kit.Find(p[1])) go.Trigger(2127324410);
                        yield return Kit.Frames(5);
                        break;
                    }
                    case "cutride":
                    {
                        // cutride:<name>:<x,y>:<target x,y> sends the Duplicant to target; the moment it is in the tube at x,y the
                        // tube there is deconstructed; then logs where it goes for 15 s
                        var m = Components.LiveMinionIdentities.Items.First(x => x.GetProperName() == p[1]);
                        int cut = Cell(p[2]);
                        m.GetSMI<MoveToLocationMonitor.Instance>().MoveToLocation(Cell(p[3]));
                        var nav = m.GetComponent<Navigator>();
                        SpeedControlScreen.Instance.SetSpeed(0);
                        Kit.Unpause();
                        float deadline = Time.realtimeSinceStartup + 120f;
                        bool done = false;
                        while (!done && Time.realtimeSinceStartup < deadline)
                        {
                            if (Grid.PosToCell(m) == Grid.CellRight(cut) && nav.CurrentNavType == NavType.Tube)
                            {
                                GameObject tube = Grid.Objects[cut, (int)ObjectLayer.TravelTubeTile];
                                o.Append("  in tube at ").Append(XY(Grid.CellRight(cut))).Append(", one cell before ").Append(XY(cut)).Append(", deconstructing ").Append(tube == null ? "nothing" : tube.PrefabID().Name).Append('\n');
                                bool ib = DebugHandler.InstantBuildMode;
                                DebugHandler.InstantBuildMode = true;
                                tube.GetComponent<Deconstructable>().QueueDeconstruction(true);
                                DebugHandler.InstantBuildMode = ib;
                                done = true;
                            }
                            yield return null;
                        }
                        float t0 = GameClock.Instance.GetTime();
                        int lastCell = -1; NavType lastNav = NavType.NumNavTypes;
                        while (GameClock.Instance.GetTime() - t0 < 15f && Time.realtimeSinceStartup < deadline)
                        {
                            int c = Grid.PosToCell(m);
                            if (c != lastCell || nav.CurrentNavType != lastNav)
                            {
                                o.Append("  t=").Append((GameClock.Instance.GetTime() - t0).ToString("F2", Inv)).Append(' ').Append(XY(c)).Append(' ').Append(nav.CurrentNavType).Append('\n');
                                lastCell = c; lastNav = nav.CurrentNavType;
                            }
                            yield return null;
                        }
                        Kit.Pause();
                        break;
                    }
                    case "release":
                        yield return ToolkitProbe.VirtualInput.RunSequence(new[] { "release" }, new StringBuilder());
                        SelectTool.Instance.Activate();
                        break;
                    case "cell":
                        Describe(o, Cell(p[1]));
                        break;
                    case "access":
                    {
                        GameObject go = Grid.Objects[Cell(p[1]), (int)ObjectLayer.Building];
                        var e = go.GetComponent<TravelTubeEntrance>();
                        e.availableJoules = e.jouleCapacity; e.UpdateCharge(); Pathfinding.Instance.AddDirtyNavGridCell(Grid.PosToCell(go));
                        o.Append("  access joules=").Append(e.availableJoules).Append('\n');
                        break;
                    }
                    case "goto":
                    {
                        var m = Components.LiveMinionIdentities.Items.First(x => x.GetProperName() == p[1]);
                        int target = Cell(p[2]);
                        m.GetSMI<MoveToLocationMonitor.Instance>().MoveToLocation(target);
                        var nav = m.GetComponent<Navigator>();
                        SpeedControlScreen.Instance.SetSpeed(2);
                        Kit.Unpause();
                        float t0 = GameClock.Instance.GetTime();
                        float deadline = Time.realtimeSinceStartup + 250f;
                        int lastCell = -1; NavType lastNav = NavType.NumNavTypes;
                        while (GameClock.Instance.GetTime() - t0 < float.Parse(p[3], Inv) && Time.realtimeSinceStartup < deadline)
                        {
                            int c = Grid.PosToCell(m);
                            if (c != lastCell || nav.CurrentNavType != lastNav)
                            {
                                o.Append("  t=").Append((GameClock.Instance.GetTime() - t0).ToString("F2", Inv)).Append(' ').Append(XY(c)).Append(' ').Append(nav.CurrentNavType).Append('\n');
                                lastCell = c; lastNav = nav.CurrentNavType;
                            }
                            if (c == target && !nav.IsMoving()) break;
                            yield return null;
                        }
                        Kit.Pause();
                        o.Append("  end at ").Append(XY(Grid.PosToCell(m))).Append(" moving=").Append(nav.IsMoving()).Append('\n');
                        break;
                    }
                    case "decon":
                    {
                        int layer = (int)(ObjectLayer)Enum.Parse(typeof(ObjectLayer), p[2]);
                        GameObject go = Grid.Objects[Cell(p[1]), layer];
                        if (go == null) { o.Append("  nothing\n"); break; }
                        o.Append("  ").Append(Kit.Describe(go)).Append('\n');
                        bool ib = DebugHandler.InstantBuildMode;
                        DebugHandler.InstantBuildMode = true;
                        go.GetComponent<Deconstructable>().QueueDeconstruction(true);
                        DebugHandler.InstantBuildMode = ib;
                        yield return Kit.Frames(10);
                        break;
                    }
                    case "click":
                    {
                        int cell = Cell(p[1]);
                        int n = int.Parse(p[2]);
                        Vector3 pos = Grid.CellToPosCCC(cell, Grid.SceneLayer.Move);
                        CameraController.Instance.SetPosition(new Vector3(pos.x, pos.y, CameraController.Instance.transform.position.z));
                        yield return Kit.Frames(5);
                        for (int i = 0; i < n; i++)
                        {
                            yield return Kit.ClickWorld(pos);
                            yield return Kit.Frames(5);
                            o.Append("  click ").Append(i + 1).Append(": ").Append(Kit.Selected == null ? "none" : Kit.Selected.PrefabID().Name).Append('\n');
                        }
                        break;
                    }
                    case "option":
                    {
                        GravitasToolkit.Core.Options.Instance.TubeCrossings = p[1] == "on";
                        GravitasToolkit.Core.FeatureRegistry.ApplyOptions();
                        o.Append("  TubeCrossings=").Append(GravitasToolkit.Core.Options.Instance.TubeCrossings).Append(" active=").Append(Kit.Feature("TubeCrossings").Active).Append('\n');
                        break;
                    }
                    default:
                        o.Append("  unknown\n");
                        break;
                }
            }
            o.Append("RESULT PASS 1/1\n");
        }

        private static void Describe(StringBuilder o, int cell)
        {
            o.Append("  ").Append(XY(cell)).Append(':');
            foreach (ObjectLayer l in new[] { ObjectLayer.Building, ObjectLayer.LadderTile, ObjectLayer.TravelTubeTile, ObjectLayer.FoundationTile, ObjectLayer.ReplacementTravelTube, ObjectLayer.ReplacementLadder, ObjectLayer.ReplacementTile })
            {
                GameObject go = Grid.Objects[cell, (int)l];
                if (go != null) o.Append(' ').Append(l).Append('=').Append(go.PrefabID().Name).Append("#").Append(go.GetInstanceID()).Append(" z=").Append(go.transform.GetPosition().z.ToString("F2", Inv));
            }
            var sys = Game.Instance.travelTubeSystem;
            var net = sys.GetNetworkForCell(cell);
            o.Append(" | ladder=").Append(Grid.HasLadder[cell]).Append(" pole=").Append(Grid.HasPole[cell]).Append(" tube=").Append(Grid.HasTube[cell])
                .Append(" conn=").Append(sys.GetConnections(cell, false)).Append(" net=").Append(net == null ? "none" : net.id.ToString()).Append('\n');
        }

        private static Vector2 Top(int cell) => ToolkitProbe.Coords.ToTopLeft(ToolkitProbe.Coords.CellToScreen(cell));

        private static string XY(int cell) { Vector2I v = Grid.CellToXY(cell); return v.x + "," + v.y; }

        private static int Cell(string xy) { string[] a = xy.Split(','); return Grid.XYToCell(int.Parse(a[0]), int.Parse(a[1])); }

        private static int[] Rect(string s)
        {
            string[] ab = s.Split('-');
            string[] a = ab[0].Split(','); string[] b = (ab.Length > 1 ? ab[1] : ab[0]).Split(',');
            int x1 = int.Parse(a[0]), y1 = int.Parse(a[1]), x2 = int.Parse(b[0]), y2 = int.Parse(b[1]);
            return new[] { Math.Min(x1, x2), Math.Min(y1, y2), Math.Max(x1, x2), Math.Max(y1, y2) };
        }

        /// <summary>All cells along straight segments between the given points.</summary>
        private static List<int> Path(string s)
        {
            var pts = s.Split('-').Select(t => t.Split(',')).Select(a => new Vector2I(int.Parse(a[0]), int.Parse(a[1]))).ToList();
            var cells = new List<int> { Grid.XYToCell(pts[0].x, pts[0].y) };
            for (int i = 1; i < pts.Count; i++)
            {
                Vector2I a = pts[i - 1], b = pts[i];
                int dx = Math.Sign(b.x - a.x), dy = Math.Sign(b.y - a.y);
                Vector2I c = a;
                while (c.x != b.x || c.y != b.y) { c = new Vector2I(c.x + dx, c.y + dy); cells.Add(Grid.XYToCell(c.x, c.y)); }
            }
            return cells;
        }
    }
}



