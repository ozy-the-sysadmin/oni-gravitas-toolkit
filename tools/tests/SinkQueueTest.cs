// QueueForSinks: two germy Duplicants are sent through the same wash station, the second while the first is washing.
// Watches the second one's reaction: a QueueForSinks wait, then washing (or walking past).
// arg: one step, or several separated by ';'
//   list                       wash stations with three walkable cells on each side
//   make                       carves a sealed lab 50 cells left of a Duplicant with a watered Wash Basin; prints its cell
//   mode:<Manual|Always>       sets QueueForSinksMode (in memory, through the mod's options path)
//   default                    a fresh Options has QueueForSinks on in Manual mode
//   queue:<cell>:<on|off>      sets the station's Enable Queue switch
//   save:<name>                saves the colony into the test saves (load it with TestLab.Load)
//   has:<cell>:<on|off>        the station's switch is there and set so (after a load)
//   ui:<cell>:<on|off>         selects the station: the button names the other state, the status shows "Queue Enabled"
//                              only when on (Manual mode); in Always mode neither button nor status
//   run:<cell>[:<seconds>[:nowait]]  the walk-through; nowait: B must walk past without waiting
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OniTests
{
    public static class SinkQueueTest
    {
        static bool Walkable(int c) => Grid.IsValidCell(c) && !Grid.Solid[c] && Grid.IsValidCell(Grid.CellBelow(c)) && Grid.Solid[Grid.CellBelow(c)];

        static string ReactName(MinionIdentity d)
        {
            var m = d.GetSMI<ReactionMonitor.Instance>();
            if (m == null || !m.IsReacting()) return "-";
            Reactable re = m.sm.reactable.Get(m);
            return re == null ? "?" : re.GetType().Name + ":" + re.id;
        }

        static GravitasToolkit.Features.SinkQueueSwitch Switch(int cell) =>
            Grid.Objects[cell, (int)ObjectLayer.Building].GetComponent<GravitasToolkit.Features.SinkQueueSwitch>();

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("SinkQueue " + arg, output);
            foreach (string step in arg.Split(';'))
            {
                IEnumerator e = Step(step, r, output);
                while (e.MoveNext()) yield return e.Current;
            }
            r.Summary();
        }

        static IEnumerator Step(string arg, Report r, StringBuilder output)
        {
            string[] a = arg.Split(':');
            r.Info("== " + arg);
            if (a[0] == "make")
            {
                // A sealed lab 50 cells left of a Duplicant: granite floor, a 14 x 3 room, the Wash Basin in its middle.
                Grid.CellToXY(Grid.PosToCell(Kit.Dupes()[0]), out int dx, out int dy);
                int x0 = dx - 50, y0 = dy;
                int[] deleted = new int[1];
                IEnumerator carve = TestLab.Carve(x0, y0, 16, 5, new[] { new[] { 1, 1, 14, 3 } }, deleted);
                while (carve.MoveNext()) yield return carve.Current;
                int found = Grid.XYToCell(x0 + 8, y0 + 1);
                GameObject go = Kit.SpawnBuilding("WashBasin", found, out string fail);
                if (!r.Require(go != null, "Wash Basin built", fail)) yield break;
                yield return Kit.Frames(5);
                go.GetComponent<Storage>().AddLiquid(SimHashes.Water, 200f, 293f, byte.MaxValue, 0);
                yield return Kit.Frames(5);
                r.Info("STATION " + Grid.PosToCell(go));
                yield break;
            }
            if (a[0] == "mode")
            {
                TestLab.SetOpt("QueueForSinksMode=" + a[1], output);
                yield return Kit.Frames(2);
                yield break;
            }
            if (a[0] == "default")
            {
                var fresh = new GravitasToolkit.Core.Options();
                r.Check(fresh.QueueForSinks && fresh.QueueForSinksMode == GravitasToolkit.Core.SinkQueueMode.Manual, "default: on, Manual mode");
                yield break;
            }
            if (a[0] == "queue")
            {
                var sw = Switch(int.Parse(a[1]));
                if (!r.Require(sw != null, "station has its switch")) yield break;
                sw.SetQueue(a[2] == "on");
                yield break;
            }
            if (a[0] == "save")
            {
                Kit.Pause();
                r.Info("saved " + SaveLoader.Instance.Save(Kit.SaveDir + a[1] + ".sav", false, false));
                yield break;
            }
            if (a[0] == "has")
            {
                var sw = Switch(int.Parse(a[1]));
                r.Check(sw != null && sw.queue == (a[2] == "on"), "station's switch " + a[2] + " after the load", sw == null ? "no switch" : "queue " + sw.queue);
                yield break;
            }
            if (a[0] == "ui")
            {
                int c = int.Parse(a[1]);
                GameObject go = Grid.Objects[c, (int)ObjectLayer.Building];
                bool manual = GravitasToolkit.Core.Options.Instance.QueueForSinksMode == GravitasToolkit.Core.SinkQueueMode.Manual;
                bool on = a[2] == "on";
                Kit.Select(go);
                yield return Kit.Frames(5);
                Game.Instance.userMenu.Refresh(go);
                yield return Kit.Frames(5);
                var texts = Object.FindObjectsByType<LocText>(FindObjectsSortMode.None).Where(t => t.isActiveAndEnabled).Select(t => t.text).ToList();
                bool enable = texts.Contains("Enable Queue"), disable = texts.Contains("Disable Queue");
                bool status = go.GetComponent<KSelectable>().HasStatusItem(GravitasToolkit.Features.QueueForSinks.QueueStatus);
                if (manual)
                {
                    r.Check(on ? disable && !enable : enable && !disable, "button names the other state", "enable " + enable + " disable " + disable);
                    r.Check(status == on, "status shown only when on", "status " + status);
                }
                else
                {
                    r.Check(!enable && !disable, "no button in Always mode");
                    r.Check(!status, "no status in Always mode");
                }
                Kit.Deselect();
                yield break;
            }
            if (a[0] == "list")
            {
                foreach (HandSanitizer h in Object.FindObjectsByType<HandSanitizer>(FindObjectsSortMode.None))
                {
                    int c = Grid.PosToCell(h);
                    bool ok = Enumerable.Range(1, 3).All(i => Walkable(Grid.OffsetCell(c, -i, 0)) && Walkable(Grid.OffsetCell(c, i + 1, 0)));
                    if (!ok) continue;
                    var dir = h.GetComponent<DirectionControl>();
                    r.Info(h.PrefabID() + " cell=" + c + " world=" + h.GetMyWorldId() + " ready=" + h.smi.IsReady() + " dir=" + (dir != null ? dir.allowedDirection.ToString() : "?") + " alwaysUse=" + h.alwaysUse);
                }
                yield break;
            }
            int cell = int.Parse(a[1]);
            float secs = a.Length > 2 ? float.Parse(a[2]) : 120f;
            bool expectWait = !(a.Length > 3 && a[3] == "nowait");
            HandSanitizer sink = Grid.Objects[cell, (int)ObjectLayer.Building].GetComponent<HandSanitizer>();
            int world = sink.GetMyWorldId();
            int left = Grid.OffsetCell(cell, -3, 0), right = Grid.OffsetCell(cell, 4, 0);
            var dupes = Kit.Dupes().Where(d => d.GetMyWorldId() == world)
                .OrderBy(d => (d.transform.position - sink.transform.position).sqrMagnitude).Take(2).ToList();
            foreach (var d in dupes) r.Info(d.name + " nav cost to start=" + d.GetComponent<Navigator>().GetNavigationCost(left));
            if (!r.Require(dupes.Count == 2, "two Duplicants can reach the station")) yield break;
            MinionIdentity A = dupes[0], B = dupes[1];
            byte germ = Db.Get().Diseases.GetIndex(Db.Get().Diseases.FoodGerms.id);
            foreach (var d in dupes) d.GetComponent<PrimaryElement>().AddDisease(germ, 5000, "test");
            // Both are put on the left of the station (teleported, as the sandbox does), then walk to the right through it.
            A.transform.SetPosition(Grid.CellToPosCBC(left, Grid.SceneLayer.Move));
            B.transform.SetPosition(Grid.CellToPosCBC(Grid.OffsetCell(left, -1, 0), Grid.SceneLayer.Move));
            A.GetComponent<Navigator>().Stop(); B.GetComponent<Navigator>().Stop();
            A.GetSMI<MoveToLocationMonitor.Instance>().MoveToLocation(left);
            B.GetSMI<MoveToLocationMonitor.Instance>().MoveToLocation(Grid.OffsetCell(left, -1, 0));
            SpeedControlScreen.Instance.SetSpeed(2);
            Kit.Unpause();
            bool[] res = new bool[1];
            yield return Kit.RealSeconds(2f);
            r.Info("start: A at " + (Grid.PosToCell(A) - cell) + ", B at " + (Grid.PosToCell(B) - cell));
            A.GetSMI<MoveToLocationMonitor.Instance>().MoveToLocation(right);
            yield return Kit.Until(() => sink.smi.IsInsideState(sink.smi.sm.ready.occupied), 30f, res);
            r.Info("A washing: " + res[0] + " (state " + sink.smi.GetCurrentState().name + ")");
            B.GetSMI<MoveToLocationMonitor.Instance>().MoveToLocation(right);
            float t0 = Time.realtimeSinceStartup;
            string last = "";
            bool waited = false, bWashed = false;
            while (Time.realtimeSinceStartup - t0 < secs)
            {
                string s = "B cell=" + (Grid.PosToCell(B) - cell) + " react=" + ReactName(B) + " sink=" + sink.smi.GetCurrentState().name + " worker=" + (sink.GetComponent<Workable>().worker != null ? sink.GetComponent<Workable>().worker.name : "-");
                if (s != last) { r.Info((Time.realtimeSinceStartup - t0).ToString("F1") + " s: " + s); last = s; }
                if (ReactName(B).Contains("WaitReactable")) waited = true;
                var w = sink.GetComponent<Workable>().worker;
                // A Wash Basin washes through its reactable, a Sink also through its workable.
                if ((w != null && w.gameObject == B.gameObject) || (waited && ReactName(B).StartsWith("WashHands"))) bWashed = true;
                if (Grid.PosToCell(B) == right) break;
                yield return null;
            }
            Kit.Pause();
            if (expectWait)
            {
                r.Check(waited, "B waited at the busy station");
                r.Check(bWashed, "B then washed there");
            }
            else
            {
                r.Check(!waited, "B walked past without waiting");
            }
        }
    }
}

