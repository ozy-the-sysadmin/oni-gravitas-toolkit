// GravitasToolkit PerfMonitor (NOT COMPILED YET: written without the harness; fix names if the test build complains).
// Checks that the monitor installs and removes everything, that its report adds up, and how much it costs.
// Run at speed 3 on ToolkitTest.sav:  tools\probe.ps1 test tools\tests\PerfMonitorTest.cs ToolkitTests.PerfMonitorTest.Run 20
// The argument is the length in seconds of each measuring window (default 20).
using System.Collections;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using GravitasToolkit.Features;
using UnityEngine;
using UnityEngine.LowLevel;

namespace ToolkitTests
{
    public static class PerfMonitorTest
    {
        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("PerfMonitor", output);
            float window = 20f;
            if (!string.IsNullOrEmpty(arg))
            {
                float.TryParse(arg, out window);
            }
            var feature = Kit.Feature("PerfMonitor") as PerfMonitor;
            if (!r.Require(feature != null && feature.Active, "feature is active"))
            {
                r.Summary();
                yield break;
            }
            Kit.Unpause();
            SpeedControlScreen.Instance.SetSpeed(2);
            yield return Kit.RealSeconds(5f);

            // A. Closed: nothing installed.
            CheckClean(r, "before opening");
            float closed1 = 0f;
            yield return Fps(window, v => closed1 = v);
            r.Info("closed: " + closed1.ToString("F2") + " FPS");

            // B. Live view.
            feature.Open();
            yield return Kit.Frames(2);
            r.Check(PerfSession.Running && PerfHooks.Installed, "live: session running, hooks installed");
            r.Check(PerfBuckets.WrapperCount > 0, "live: buckets wrapped", "wrappers=" + PerfBuckets.WrapperCount);
            r.Info("boundary in player loop: " + PerfSession.BoundaryInLoop + ", engine recorders: " + PerfSession.EngineOn);
            r.Info("calibrated hook " + (PerfSession.HookCost / PerfSession.TicksPerMs * 1e6).ToString("F0") + " ns, wrapper "
                + (PerfSession.BucketCost / PerfSession.TicksPerMs * 1e6).ToString("F0") + " ns");
            foreach (PerfEntry e in PerfHooks.S)
            {
                if (!e.Installed)
                {
                    r.Info("not installed: " + e.Name);
                }
            }
            float live = 0f;
            yield return Fps(window, v => live = v);
            r.Info("live: " + live.ToString("F2") + " FPS");
            foreach (PerfEntry e in PerfHooks.S)
            {
                if (e.Installed && e.Calls == 0)
                {
                    r.Info("installed but never called: " + e.Name);
                }
            }

            // C. Recording (panel hidden).
            GravitasToolkit.Core.Options.Instance.PerfMonitorRecordSeconds = (int)window;
            feature.Record();
            float recording = 0f;
            yield return Fps(window * 0.9f, v => recording = v);
            r.Info("recording: " + recording.ToString("F2") + " FPS");
            bool[] done = new bool[1];
            yield return Kit.Until(() => !PerfSession.Running, window + 10f, done);
            r.Check(done[0], "recording ended by itself");
            PerfReport report = feature.lastReport;
            if (r.Require(report != null, "a report was made"))
            {
                double sum = 0;
                foreach (PerfRow row in report.Rows)
                {
                    sum += row.Ms;
                }
                r.Check(System.Math.Abs(sum - report.FrameMs) <= report.FrameMs * 0.02 + 0.05, "categories add up to the frame",
                    "sum=" + sum.ToString("F2") + " frame=" + report.FrameMs.ToString("F2"));
                r.Check(report.MonitorPercent < 1.5, "monitor under 1.5 % of the frame", report.MonitorPercent.ToString("F3") + " %");
                r.Check(report.Frames > 100, "frames counted", report.Frames.ToString());
                foreach (PerfRow row in report.Rows)
                {
                    if (row.NotMeasurable)
                    {
                        r.Info("not measurable: " + PerfCat.Names[row.Category] + " (" + row.Note + ")");
                    }
                }
                output.Append(report.ToText());
            }

            // D. Closed again: everything removed, frame rate back.
            feature.Close();
            yield return Kit.Frames(3);
            CheckClean(r, "after closing");
            float closed2 = 0f;
            yield return Fps(window, v => closed2 = v);
            r.Info("closed again: " + closed2.ToString("F2") + " FPS");
            r.Info("live vs closed: " + Pct(live, (closed1 + closed2) / 2) + ", recording vs closed: " + Pct(recording, (closed1 + closed2) / 2)
                + ", closed drift: " + Pct(closed2, closed1));
            r.Summary();
        }

        private static string Pct(float a, float b) => b > 0 ? ((a / b - 1f) * 100f).ToString("+0.0;-0.0") + " %" : "-";

        /// <summary>Average FPS over unpaused real time, from unscaledDeltaTime (independent of the monitor).</summary>
        private static IEnumerator Fps(float seconds, System.Action<float> result)
        {
            float time = 0f;
            int frames = 0;
            while (time < seconds)
            {
                yield return null;
                time += Time.unscaledDeltaTime;
                frames++;
            }
            result(frames / time);
        }

        private static void CheckClean(Report r, string when)
        {
            r.Check(!PerfSession.Running && !PerfHooks.Installed, when + ": no session, no hooks");
            Patches info = Harmony.GetPatchInfo(AccessTools.Method(typeof(Game), "Update"));
            bool ours = false;
            if (info != null)
            {
                foreach (string owner in info.Owners)
                {
                    ours |= owner == "GravitasToolkit.PerfMonitor.Timing";
                }
            }
            r.Check(!ours, when + ": Game.Update carries no timing patch");
            int wrappers = 0;
            foreach (StateMachineUpdater.BucketGroup group in Singleton<StateMachineUpdater>.Instance.bucketGroups)
            {
                foreach (List<StateMachineUpdater.BaseUpdateBucket> slot in group.bucketFrames)
                {
                    foreach (StateMachineUpdater.BaseUpdateBucket b in slot)
                    {
                        if (b is PerfTimedBucket)
                        {
                            wrappers++;
                        }
                    }
                }
            }
            r.Equal(0, wrappers, when + ": no bucket wrappers");
            r.Check(!HasBoundary(PlayerLoop.GetCurrentPlayerLoop()), when + ": no frame boundary in the player loop");
        }

        private static bool HasBoundary(PlayerLoopSystem system)
        {
            if (system.type != null && system.type.Name == "PerfFrameBoundary")
            {
                return true;
            }
            if (system.subSystemList == null)
            {
                return false;
            }
            foreach (PlayerLoopSystem sub in system.subSystemList)
            {
                if (HasBoundary(sub))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
