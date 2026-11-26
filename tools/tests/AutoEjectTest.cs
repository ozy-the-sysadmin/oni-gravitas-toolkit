// AutoEject (Neural Vacillator). arg:
//   "state"                 vacillators: cell, world, consumed, state; Duplicants per world
//   "run:<cell>[:<seconds>]" charge the vacillator at cell if needed, assign the nearest Duplicant of its world,
//                           unpause at speed 3 and watch the state machine until it is consumed (no button press)
using System.Collections;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class AutoEjectTest
    {
        static string State(GeneShuffler g)
        {
            var smi = g.geneShufflerSMI;
            return smi == null ? "?" : smi.GetCurrentState().name;
        }

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("AutoEject " + arg, output);
            string[] a = arg.Split(':');
            if (a[0] == "state")
            {
                foreach (GameObject go in Kit.Find("GeneShuffler"))
                {
                    var g = go.GetComponent<GeneShuffler>();
                    r.Info("cell=" + Kit.Cell(go) + " world=" + go.GetMyWorldId() + " consumed=" + g.IsConsumed + " state=" + State(g) + " assignee=" + g.assignable.assignee);
                }
                foreach (var grp in Kit.Dupes().GroupBy(d => d.GetMyWorldId()))
                    r.Info("world " + grp.Key + ": " + grp.Count() + " dupes");
                r.Summary();
                yield break;
            }
            int cell = int.Parse(a[1]);
            if (a[0] == "finish")
            {
                // What the side screen's button does.
                var g0 = Grid.Objects[cell, (int)ObjectLayer.Building].GetComponent<GeneShuffler>();
                g0.SetWorkTime(0f);
                Kit.Unpause();
                yield return Kit.RealSeconds(3f);
                Kit.Pause();
                r.Info("after button: state=" + State(g0) + " consumed=" + g0.IsConsumed);
                r.Summary();
                yield break;
            }
            float secs = a.Length > 2 ? float.Parse(a[2]) : 150f;
            GameObject vac = Grid.Objects[cell, (int)ObjectLayer.Building];
            var gs = vac.GetComponent<GeneShuffler>();
            if (gs.IsConsumed)
            {
                GameObject charge = Util.KInstantiate(Assets.GetPrefab("GeneShufflerRecharge"), vac.transform.GetPosition());
                charge.SetActive(true);
                gs.storage.Store(charge, true);
                yield return Kit.Frames(10);
                r.Info("recharged: consumed=" + gs.IsConsumed + " state=" + State(gs));
                Kit.Unpause();
                yield return Kit.RealSeconds(4f);
                Kit.Pause();
                r.Info("after recharge anim: state=" + State(gs));
            }
            int world = vac.GetMyWorldId();
            // Prefer a Duplicant still missing one of the vacillator's traits, so the run consumes the charge.
            var dupe = Kit.Dupes().Where(d => d.GetMyWorldId() == world && d.GetComponent<Klei.AI.Traits>() != null)
                .OrderBy(d => TUNING.DUPLICANTSTATS.GENESHUFFLERTRAITS.All(t => d.GetComponent<Klei.AI.Traits>().HasTrait(t.id)) ? 1 : 0)
                .ThenBy(d => (d.transform.position - vac.transform.position).sqrMagnitude).FirstOrDefault();
            if (!r.Require(dupe != null, "a Duplicant on the vacillator's world")) { r.Summary(); yield break; }
            var traitsBefore = dupe.GetComponent<Klei.AI.Traits>().TraitList.Select(t => t.Id).ToList();
            gs.assignable.Assign(dupe.assignableProxy.Get());
            r.Info("assigned " + dupe.name + " state=" + State(gs));
            SpeedControlScreen.Instance.SetSpeed(2);
            Kit.Unpause();
            float t0 = Time.realtimeSinceStartup;
            bool sawComplete = false;
            float completeAt = -1f;
            while (Time.realtimeSinceStartup - t0 < secs)
            {
                string s = State(gs);
                if (s.Contains("complete") && !sawComplete) { sawComplete = true; completeAt = Time.realtimeSinceStartup; r.Info("entered complete at game time " + GameClock.Instance.GetTime()); }
                if (gs.IsConsumed) break;
                if (sawComplete && !s.Contains("complete")) { r.Info("left complete after " + (Time.realtimeSinceStartup - completeAt).ToString("F1") + " s real, state " + s); break; }
                yield return null;
            }
            Kit.Pause();
            r.Info("final state=" + State(gs) + " consumed=" + gs.IsConsumed + " sawComplete=" + sawComplete
                + " left complete after " + (completeAt > 0 ? (Time.realtimeSinceStartup - completeAt).ToString("F1") + " s real" : "-"));
            var gained = dupe.GetComponent<Klei.AI.Traits>().TraitList.Select(t => t.Id).Except(traitsBefore).ToList();
            r.Check(sawComplete && !State(gs).Contains("complete"), "vacillator finished without the button", "consumed=" + gs.IsConsumed + " new traits: " + string.Join(",", gained));
            r.Summary();
        }
    }
}

