// AutoEject (Neural Vacillator). arg:
//   "run:<cell>[:<seconds>]" charge the vacillator at cell if needed, assign the nearest Duplicant of its world,
//                           unpause at speed 3 and watch the state machine until it is consumed (no button press)
using System.Collections;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OniTests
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
            int cell = int.Parse(a[1]);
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

