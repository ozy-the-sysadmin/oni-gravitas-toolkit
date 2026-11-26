// BetterAirFilters. args:
//  "tool"            build tool on Deodorizer: CanRotate, permitted rotations, TryRotate sequence
//  "build:<cell>"    near cell: build one Deodorizer in each orientation where valid; prints cells
//  "run:<c1,c2,..>"  feed polluted oxygen at those Deodorizers for a while, report consumption, sand, delivery
//  "state:<c1,..>"   status items, orientation, storage
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class AirFilterTest
    {
        static readonly Orientation[] All = { Orientation.Neutral, Orientation.R90, Orientation.R180, Orientation.R270 };

        static string Info(GameObject go)
        {
            var st = go.GetComponent<Storage>();
            var rot = go.GetComponent<Rotatable>();
            var md = go.GetComponent<ManualDeliveryKG>();
            return Grid.PosToCell(go) + " " + (rot != null ? rot.GetOrientation().ToString() : "no Rotatable") +
                " storage=[" + string.Join(", ", st.items.Select(i => i.PrefabID() + " " + i.GetComponent<PrimaryElement>().Mass.ToString("F2")).ToArray()) + "]" +
                " fetch=" + (md != null && md.fetchList != null) + " op=" + go.GetComponent<Operational>().IsOperational +
                " status=[" + string.Join("; ", Kit.StatusItems(go).ToArray()) + "]";
        }

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("AirFilter " + arg, output);
            string[] a = arg.Split(':');
            BuildingDef def = Assets.GetBuildingDef("AirFilter");
            if (a[0] == "tool")
            {
                r.Info("def rule=" + def.BuildLocationRule + " rotations=" + def.PermittedRotations);
                BuildTool.Instance.Activate(def, def.DefaultElements().ToArray());
                yield return Kit.Frames(3);
                r.Check(BuildTool.Instance.CanRotate(), "build tool can rotate", "active=" + GravitasToolkit.Core.FeatureRegistry.All.First(f => f.Id == "BetterAirFilters").Active);
                var seen = new List<string>();
                for (int i = 0; i < 4; i++)
                {
                    BuildTool.Instance.TryRotate();
                    yield return Kit.Frames(2);
                    seen.Add(BuildTool.Instance.GetBuildingOrientation.ToString());
                }
                r.Info("rotations: " + string.Join(" ", seen.ToArray()));
                r.Check(seen.Distinct().Count() == (BuildTool.Instance.CanRotate() ? 4 : 1), "orientations seen");
                SelectTool.Instance.Activate();
            }
            else if (a[0] == "build")
            {
                int near = int.Parse(a[1]);
                Vector2I c = Grid.CellToXY(near);
                foreach (var o in All)
                {
                    int found = Grid.InvalidCell;
                    for (int rr = 0; rr <= 12 && found == Grid.InvalidCell; rr++)
                        for (int dy = -rr; dy <= rr && found == Grid.InvalidCell; dy++)
                            for (int dx = -rr; dx <= rr && found == Grid.InvalidCell; dx++)
                            {
                                if (System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dy)) != rr) continue;
                                int cell = Grid.XYToCell(c.x + dx, c.y + dy);
                                if (Grid.IsValidCell(cell) && Grid.IsVisible(cell) && def.IsValidPlaceLocation(null, cell, o, out _)
                                    && def.IsValidBuildLocation(null, cell, o, false, out _))
                                    found = cell;
                            }
                    if (found == Grid.InvalidCell) { r.Info(o + ": no valid cell"); continue; }
                    var go = def.Build(found, o, null, def.DefaultElements().ToArray(), 293.15f, playsound: false, timeBuilt: GameClock.Instance.GetTime());
                    yield return Kit.Frames(3);
                    r.Check(go != null, o + " built", go != null ? Info(go) : "");
                }
            }
            else if (a[0] == "deliver")
            {
                var gos = a[1].Split(',').Select(s => Grid.Objects[int.Parse(s), (int)ObjectLayer.Building]).ToList();
                foreach (var g in gos) g.GetComponent<Prioritizable>().SetMasterPriority(new PrioritySetting(PriorityScreen.PriorityClass.basic, 9));
                Kit.Unpause();
                SpeedControlScreen.Instance.SetSpeed(2);
                bool[] ok = { false };
                yield return Kit.Until(() => gos.All(g => g.GetComponent<Storage>().MassStored() > 0f), float.Parse(a[2]), ok);
                Kit.Pause();
                r.Check(ok[0], "filtration medium delivered to every Deodorizer");
                foreach (var g in gos) r.Info(Info(g));
            }
            else if (a[0] == "wire")
            {
                // A wire straight down from each Deodorizer's power port to the first existing wire below.
                foreach (string s in a[1].Split(','))
                {
                    var go = Grid.Objects[int.Parse(s), (int)ObjectLayer.Building];
                    int start = go.GetComponent<Building>().GetPowerInputCell();
                    var path = new List<int> { start };
                    int c = start;
                    bool hit = false;
                    for (int i = 0; i < 14 && !hit; i++)
                    {
                        c = Grid.CellBelow(c);
                        path.Add(c);
                        hit = Grid.Objects[c, (int)ObjectLayer.Wire] != null;
                    }
                    r.Check(hit, "wire below " + s, "path " + path.Count);
                    if (hit) yield return Kit.DragUtility("Wire", path);
                }
            }
            else if (a[0] == "state" || a[0] == "run")
            {
                var gos = a[1].Split(',').Select(s => Grid.Objects[int.Parse(s), (int)ObjectLayer.Building]).ToList();
                if (a[0] == "run")
                {
                    var before = gos.Select(g => g.GetComponent<Storage>().GetMassAvailable(SimHashes.Clay.CreateTag())).ToList();
                    Kit.Unpause();
                    for (int i = 0; i < 30; i++)
                    {
                        foreach (var g in gos)
                            SimMessages.AddRemoveSubstance(Grid.PosToCell(g), SimHashes.ContaminatedOxygen, CellEventLogger.Instance.OxygenModifierSimUpdate, 0.5f, 293f, byte.MaxValue, 0);
                        yield return Kit.GameSeconds(1f, 5f);
                    }
                    Kit.Pause();
                    for (int i = 0; i < gos.Count; i++)
                    {
                        float clay = gos[i].GetComponent<Storage>().GetMassAvailable(SimHashes.Clay.CreateTag());
                        r.Info("clay " + before[i].ToString("F2") + " -> " + clay.ToString("F2"));
                    }
                }
                foreach (var g in gos) r.Info(Info(g));
            }
            r.Summary();
        }
    }
}

