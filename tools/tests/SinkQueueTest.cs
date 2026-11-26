// QueueForSinks: two germy Duplicants are sent through the same wash station, the second while the first is washing.
// Watches the second one's reaction: a QueueForSinks wait, then washing (or walking past).
// arg: "list" | "run:<sinkCell>[:<seconds>]"
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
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

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("SinkQueue " + arg, output);
            string[] a = arg.Split(':');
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
                r.Summary();
                yield break;
            }
            int cell = int.Parse(a[1]);
            float secs = a.Length > 2 ? float.Parse(a[2]) : 120f;
            HandSanitizer sink = Grid.Objects[cell, (int)ObjectLayer.Building].GetComponent<HandSanitizer>();
            int world = sink.GetMyWorldId();
            int left = Grid.OffsetCell(cell, -3, 0), right = Grid.OffsetCell(cell, 4, 0);
            var dupes = Kit.Dupes().Where(d => d.GetMyWorldId() == world)
                .OrderBy(d => (d.transform.position - sink.transform.position).sqrMagnitude).Take(2).ToList();
            foreach (var d in dupes) r.Info(d.name + " nav cost to start=" + d.GetComponent<Navigator>().GetNavigationCost(left));
            if (!r.Require(dupes.Count == 2, "two Duplicants can reach the station")) { r.Summary(); yield break; }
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
                if (w != null && w.gameObject == B.gameObject) bWashed = true;
                if (Grid.PosToCell(B) == right) break;
                yield return null;
            }
            Kit.Pause();
            r.Check(waited, "B waited at the busy station");
            r.Check(bWashed, "B then washed there");
            r.Summary();
        }
    }
}

