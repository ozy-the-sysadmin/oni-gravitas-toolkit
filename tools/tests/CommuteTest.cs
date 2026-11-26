// NoLongCommutes: raises travel time in the last three daily reports above the 40% that Tutorial.LongTravelTimes
// checks, waits, and reports whether the "Long Commutes" notification is up. arg: "force" | "check" | "restore"
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class CommuteTest
    {
        static readonly List<float> saved = new List<float>();

        static List<string> Notes() => NotificationManager.Instance.notifications.Concat(NotificationManager.Instance.pendingNotifications)
            .Where(n => n != null).Select(n => n.titleText).Where(t => t != null && t.ToUpperInvariant().Contains("COMMUTE")).ToList();

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("Commute " + arg, output);
            var reports = ReportManager.Instance.reports;
            if (arg == "force")
            {
                saved.Clear();
                for (int i = reports.Count - 1; i >= reports.Count - 3; i--)
                {
                    var e = reports[i].GetEntry(ReportManager.ReportType.TravelTime);
                    saved.Add(e.accPositive);
                    e.accPositive = 0.9f * 600f * Mathf.Max(1, e.contextEntries.Count);
                    r.Info("report " + i + " contexts=" + e.contextEntries.Count + " travel " + saved[saved.Count - 1] + " -> " + e.accPositive);
                }
            }
            else if (arg == "restore")
            {
                for (int k = 0, i = reports.Count - 1; k < saved.Count; k++, i--)
                    reports[i].GetEntry(ReportManager.ReportType.TravelTime).accPositive = saved[k];
                r.Info("restored " + saved.Count);
            }
            Kit.Unpause();
            yield return Kit.RealSeconds(3f);
            Kit.Pause();
            r.Info("LongTravelTimes() says fine=" + Tutorial.Instance.LongTravelTimes() + "; Long Commutes notifications: " + string.Join(" | ", Notes()));
            r.Summary();
        }
    }
}
