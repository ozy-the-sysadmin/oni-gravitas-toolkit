// GeyserCalculator. arg: "list" | "check:<index>" (index into Kit.Find of geysers; prints config, expected figures and the
// descriptor lines; selects the geyser so the panel can be screenshotted)
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class GeyserTest
    {
        static List<Geyser> All() => Object.FindObjectsByType<Geyser>(FindObjectsSortMode.None).OrderBy(g => g.GetMyWorldId()).ThenBy(g => Grid.PosToCell(g)).ToList();

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("Geyser " + arg, output);
            string[] a = arg.Split(':');
            var all = All();
            if (a[0] == "list")
            {
                for (int i = 0; i < all.Count; i++)
                {
                    var s = all[i].GetComponent<Studyable>();
                    r.Info(i + ": " + all[i].PrefabID() + " world=" + all[i].GetMyWorldId() + " cell=" + Grid.PosToCell(all[i]) + " studied=" + (s == null ? "n/a" : s.Studied.ToString()));
                }
                r.Summary();
                yield break;
            }
            Geyser g = all[int.Parse(a[1])];
            var c = g.configuration;
            float emit = c.GetEmitRate(), on = c.GetOnDuration(), iter = c.GetIterationLength(), yon = c.GetYearOnDuration(), yoff = c.GetYearOffDuration(), avg = c.GetAverageEmission();
            r.Info(g.PrefabID() + " emitRate=" + emit + " kg/s on=" + on + " s iteration=" + iter + " s yearOn=" + yon + " s yearOff=" + yoff + " s avg=" + avg + " kg/s massPerCycle=" + c.GetMassPerCycle());
            float per = emit * on;
            r.Info("expected: per eruption=" + GameUtil.GetFormattedMass(per) + " | while active=" + GameUtil.GetFormattedMass(per / iter, GameUtil.TimeSlice.PerSecond)
                + " | per active period=" + GameUtil.GetFormattedMass(per / iter * yon) + " | dormancy stock=" + GameUtil.GetFormattedMass(avg * yoff));
            r.Info("cross-check: eruptions per active period=" + (yon / iter).ToString("F2") + ", lifetime avg * year length=" + GameUtil.GetFormattedMass(avg * (yon + yoff)));
            var list = new List<Descriptor>();
            g.CollectDescriptors(g.gameObject, list);
            foreach (var d in list) r.Info("desc: " + ToolkitProbe.Ui.StripTags(d.text));
            Kit.Focus(g.gameObject, 10f);
            Kit.Select(g.gameObject);
            yield return Kit.Frames(10);
            r.Summary();
        }
    }
}

