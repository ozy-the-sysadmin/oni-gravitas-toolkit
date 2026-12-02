// RealTimeClock: the computer's time after the frame rate meter in the colony meters, with a clock icon.
// arg: steps separated by ';' (default "on;format;tip;fpsoff;off;spare")
//   on       the clock is there, after the frame rate meter in the same group, shows the time, hands at that time,
//            icon set with two hands (its look: shot)
//   format   each format writes the time as expected, live
//   tip      the tooltip: time, session and colony play time
//   fpsoff   frame rate meter off: the clock stays alone; back on: the meter comes back before it
//   off      option off removes the clock and leaves no group once the meter is off too; on brings it back
//   spare    a narrow row (management buttons moved over the meters) sends the group to the row below, both entries
//            together, and back
using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using System.Text;
using GravitasToolkit.Core;
using GravitasToolkit.Features;
using GravitasToolkit.Features.PerfMonitor;
using UnityEngine;
using UnityEngine.UI;

namespace OniTests
{
    public static class RealTimeClockTest
    {
        static ClockMeter C => ClockMeter.Current;

        static string Expected(ClockFormat f) => ClockMeter.TimeText(System.DateTime.Now, f);

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("RealTimeClock", o);
            Options opts = Options.Instance;
            bool wasClock = opts.RealTimeClock, wasPerf = opts.PerfMonitor;
            ClockFormat wasFormat = opts.RealTimeClockFormat;
            try
            {
                TestLab.SetOpt("RealTimeClock=True", o);
                TestLab.SetOpt("PerfMonitor=True", o);
                yield return Kit.Frames(10);
                foreach (string step in (string.IsNullOrEmpty(arg) ? "on;format;tip;fpsoff;off;spare" : arg).Split(';'))
                {
                    string[] p = step.Split(':');
                    switch (p[0])
                    {
                        case "on":
                        {
                            r.Check(C != null, "clock present");
                            if (C == null) break;
                            r.Equal(Expected(opts.RealTimeClockFormat), C.Text, "shows the time");
                            PerfMeter m = PerfMeter.Current;
                            r.Check(m != null && m.transform.parent == C.transform.parent, "same group as the frame rate meter");
                            if (m != null) r.Check(m.transform.GetSiblingIndex() < C.transform.GetSiblingIndex(), "after the frame rate meter");
                            r.Equal("GravitasToolkitMeters", C.transform.parent.name, "group name");
                            Image glyph = C.GetComponentsInChildren<Image>(true).FirstOrDefault(i => i.name == "Glyph");
                            r.Check(glyph != null && glyph.sprite != null, "icon set");
                            Transform hour = C.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "HourHand");
                            Transform minute = C.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "MinuteHand");
                            r.Check(hour != null && minute != null, "two hands");
                            if (minute != null)
                            {
                                var now = System.DateTime.Now;
                                float want = (360f - now.Minute * 6f) % 360f;
                                r.Check(Mathf.Abs(Mathf.DeltaAngle(minute.localEulerAngles.z, want)) < 7f, "minute hand at the minute", minute.localEulerAngles.z + " vs " + want);
                                float hwant = (360f - ((now.Hour % 12) + now.Minute / 60f) * 30f) % 360f;
                                r.Check(Mathf.Abs(Mathf.DeltaAngle(hour.localEulerAngles.z, hwant)) < 1f, "hour hand at the hour", hour.localEulerAngles.z + " vs " + hwant);
                            }
                            RectTransform rt = (RectTransform)C.transform;
                            r.Info("clock rect " + rt.rect + " text [" + C.Text + "]");
                            break;
                        }
                        case "format":
                            foreach (ClockFormat f in Enum.GetValues(typeof(ClockFormat)))
                            {
                                TestLab.SetOpt("RealTimeClockFormat=" + f, o);
                                yield return null;
                                r.Equal(Expected(f), C != null ? C.Text : null, "format " + f);
                            }
                            var t1720 = new System.DateTime(2026, 1, 1, 17, 20, 0);
                            var t0905 = new System.DateTime(2026, 1, 1, 9, 5, 0);
                            r.Equal("17:20", ClockMeter.TimeText(t1720, ClockFormat.TwentyFourHour), "17:20");
                            r.Equal("5:20 PM", ClockMeter.TimeText(t1720, ClockFormat.TwelveHour), "5:20 PM");
                            r.Equal("17h20", ClockMeter.TimeText(t1720, ClockFormat.HourLetter), "17h20");
                            r.Equal("9:05", ClockMeter.TimeText(t0905, ClockFormat.TwentyFourHour), "9:05");
                            r.Equal("9:05 AM", ClockMeter.TimeText(t0905, ClockFormat.TwelveHour), "9:05 AM");
                            r.Equal("9h05", ClockMeter.TimeText(t0905, ClockFormat.HourLetter), "9h05");
                            r.Equal("7 min", ClockMeter.Duration(7 * 60 + 30), "duration under an hour");
                            r.Equal("2 h 5 min", ClockMeter.Duration(2 * 3600 + 5 * 60), "duration over an hour");
                            TestLab.SetOpt("RealTimeClockFormat=" + wasFormat, o);
                            break;
                        case "tip":
                        {
                            ToolTip tt = C != null ? C.GetComponent<ToolTip>() : null;
                            r.Check(tt != null && tt.OnToolTip != null, "tooltip callback");
                            if (tt == null) break;
                            tt.OnToolTip();
                            var lines = Enumerable.Range(0, tt.multiStringCount).Select(tt.GetMultiString).ToList();
                            r.Info("tooltip: " + string.Join(" | ", lines));
                            r.Check(lines.Count == 4, "four lines (time, blank, session, colony)", lines.Count.ToString());
                            r.Check(lines.Any(l => l.StartsWith("Time: ")), "time line");
                            r.Check(lines.Any(l => l.StartsWith("Played this session: ")), "session line");
                            r.Check(lines.Any(l => l.StartsWith("Played in this colony: ")), "colony line");
                            break;
                        }
                        case "fpsoff":
                            TestLab.SetOpt("PerfMonitor=False", o);
                            yield return Kit.Frames(3);
                            r.Check(PerfMeter.Current == null, "meter gone");
                            r.Check(C != null && C.transform.parent.childCount == 1, "clock alone in its group");
                            TestLab.SetOpt("PerfMonitor=True", o);
                            yield return Kit.Frames(10);
                            r.Check(PerfMeter.Current != null && C != null && PerfMeter.Current.transform.parent == C.transform.parent
                                && PerfMeter.Current.transform.GetSiblingIndex() < C.transform.GetSiblingIndex(), "meter back, before the clock");
                            break;
                        case "off":
                        {
                            TestLab.SetOpt("RealTimeClock=False", o);
                            yield return Kit.Frames(3);
                            r.Check(C == null && GameObject.Find("GravitasToolkitClock") == null, "clock removed");
                            r.Check(PerfMeter.Current != null, "frame rate meter stays");
                            TestLab.SetOpt("PerfMonitor=False", o);
                            yield return Kit.Frames(3);
                            r.Check(GameObject.Find("GravitasToolkitMeters") == null, "no group left with both off");
                            TestLab.SetOpt("RealTimeClock=True", o);
                            yield return Kit.Frames(3);
                            r.Check(C != null && C.Text == Expected(opts.RealTimeClockFormat), "clock back");
                            TestLab.SetOpt("PerfMonitor=True", o);
                            yield return Kit.Frames(10);
                            r.Check(PerfMeter.Current != null && C != null && PerfMeter.Current.transform.GetSiblingIndex() < C.transform.GetSiblingIndex(), "meter before the clock again");
                            break;
                        }
                        case "spare":
                        {
                            // Widen the left of the management buttons' row past the meters: shift the menu left.
                            RectTransform menu = (RectTransform)ManagementMenu.Instance.transform;
                            Vector2 was = menu.anchoredPosition;
                            float shift = 0f;
                            try
                            {
                                Vector3[] c = new Vector3[4];
                                ((RectTransform)C.transform).GetWorldCorners(c);
                                float left = float.MaxValue;
                                foreach (KToggle k in ManagementMenu.Instance.toggles) { if (k == null || !k.gameObject.activeInHierarchy) continue; var cc = new Vector3[4]; ((RectTransform)k.transform).GetWorldCorners(cc); left = Mathf.Min(left, cc[0].x); }
                                shift = (left - c[0].x) / menu.lossyScale.x;
                                menu.anchoredPosition = was - new Vector2(shift, 0f);
                            }
                            catch (Exception e) { r.Check(false, "shift menu", e.Message); }
                            yield return Kit.RealSeconds(1.2f);
                            r.Check(C != null && C.InSpareRow && PerfMeter.Current != null && PerfMeter.Current.InSpareRow, "both in the row below", "clock " + C?.InSpareRow + " meter " + PerfMeter.Current?.InSpareRow);
                            menu.anchoredPosition = was;
                            yield return Kit.RealSeconds(1.2f);
                            r.Check(C != null && !C.InSpareRow && PerfMeter.Current != null && !PerfMeter.Current.InSpareRow, "both back in the meter row");
                            break;
                        }
                        default:
                            r.Check(false, "unknown step " + step);
                            break;
                    }
                }
            }
            finally
            {
                opts.RealTimeClock = wasClock;
                opts.PerfMonitor = wasPerf;
                opts.RealTimeClockFormat = wasFormat;
                FeatureRegistry.ApplyOptions();
            }
            r.Summary();
        }
    }
}
