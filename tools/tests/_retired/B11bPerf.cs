// Batch 11b (2026-11-19): PerfMonitor. arg: ';'-separated steps. Run on ToolkitTest.sav (big colony) at speed 3.
// Steps:
//   env                      frame cap / vsync / resolution / speed, other mods' patches, nothing of the monitor installed
//   warm:<s>                 unpause, speed 3, wait s real seconds (camera is not touched)
//   win:<s>:<modes>          one measuring window per letter: C closed, L live (panel shown), R recording (panel hidden);
//                            each: switch, 4 s settle (dropped), then s seconds of frames from unscaledDeltaTime.
//                            Prints mean/median/p95/max frame ms, sim speed, and for L/R the Monitor row's own claim.
//   hitch:<n>                n times open live / close with a Stopwatch around the call and the next frames' times
//   live                     open the live view and leave it open        | close    close it
//   rows                     live report checks: rows + Monitor add up, Monitor share, not-measurable rows, hooks never called
//   expand:<cat,cat>         toggle panel rows (category numbers or Buildings/Duplicants/Critters...)
//   text                     print the current report's full text     | copy     the Copy button, then print the clipboard
//   rec:<s>:<pauseAt>:<for>  Record through the panel (s seconds), optionally paused at pauseAt for "for" real seconds, wait for the report
//   recearly:<after>         Record, then after N s the counter-click path (Toggle) ends it early
//   clean:<label>            nothing of the monitor left: no patch of its Harmony id anywhere, no wrapper, no boundary, no recorders
//   owners                   while live: every method patched by the monitor and the other owners on it
//   fps:<on|off>             FpsCounter option at run time      | fpsrect  the counter's screen rect (for a real os click)
//   state                    mode, panel, session flags
//   menuquit                 PauseScreen.TriggerQuitGame (with the monitor open)
// Every step that needs the monitor open refuses to run when it is not (no fallback).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using GravitasToolkit.Features;
using UnityEngine;
using UnityEngine.LowLevel;

namespace ToolkitTests
{
    public static class B11bPerf
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private const string Id = "GravitasToolkit.PerfMonitor.Timing";

        private static string F2(double v) => v.ToString("0.00", Inv);
        private static string F3(double v) => v.ToString("0.000", Inv);
        private static float Fl(string s) => float.Parse(s, Inv);

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("B11bPerf " + arg, o);
            PerfMonitor f = Kit.Feature("PerfMonitor") as PerfMonitor;
            if (!r.Require(f != null && f.Active, "PerfMonitor feature active"))
            {
                r.Summary();
                yield break;
            }
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                o.Append("> ").Append(step).Append('\n');
                string[] p = step.Split(':');
                IEnumerator e = null;
                switch (p[0])
                {
                    case "env": Env(o, r); break;
                    case "vsync": QualitySettings.vSyncCount = int.Parse(p[1]); o.Append("  vSyncCount=").Append(QualitySettings.vSyncCount).Append('\n'); break;
                    case "warm": Kit.Unpause(); SpeedControlScreen.Instance.SetSpeed(2); e = Kit.RealSeconds(Fl(p[1])); break;
                    case "win": e = Windows(f, Fl(p[1]), p[2], o, r); break;
                    case "hitch": e = Hitch(f, int.Parse(p[1]), o, r); break;
                    case "live": f.StartLive(); yield return Kit.Frames(3); State(f, o); r.Check(f.mode.ToString() == "Live" && f.panel.Visible, "live view open with panel"); break;
                    case "close": f.Close(); yield return Kit.Frames(3); State(f, o); break;
                    case "rows": if (!Open(f, r, "Live")) break; Rows(f, o, r); break;
                    case "expand": if (!Open(f, r, null)) break; Expand(f, p[1], o); yield return Kit.Frames(2); break;
                    case "text":
                    {
                        PerfReport rep = f.mode.ToString() == "Live" ? PerfReport.Build(true, PerfCounts.Take()) : f.lastReport;
                        if (r.Require(rep != null, "a report exists")) o.Append(rep.ToText().Replace("\r", "")).Append('\n');
                        break;
                    }
                    case "copy":
                    {
                        if (!Open(f, r, null)) break;
                        string before = Clip();
                        f.Copy();
                        string clip = Clip();
                        r.Check(!string.IsNullOrEmpty(clip) && clip != before && clip.StartsWith("Oxygen Not Included performance report"), "Copy report put the report on the clipboard");
                        o.Append("---- clipboard ----\n").Append((clip ?? "").Replace("\r", "")).Append("---- end ----\n");
                        break;
                    }
                    case "rec": e = Rec(f, Fl(p[1]), p.Length > 2 ? Fl(p[2]) : -1f, p.Length > 3 ? Fl(p[3]) : 0f, o, r); break;
                    case "recearly": e = RecEarly(f, Fl(p[1]), o, r); break;
                    case "clean": Clean(r, p.Length > 1 ? p[1] : "now"); break;
                    case "owners": if (!Open(f, r, null)) break; Owners(o); break;
                    case "fps": SetOpt("FpsCounter", p[1] == "on" ? "True" : "False", o); yield return Kit.Frames(5); break;
                    case "fpsrect": FpsRect(o, r); break;
                    case "state": State(f, o); break;
                    case "menuquit": PauseScreen.TriggerQuitGame(); o.Append("  quitting to the main menu\n"); break;
                    default: r.Check(false, "known step " + step); break;
                }
                if (e != null) yield return e;
            }
            r.Summary();
        }

        private static string Clip()
        {
            Type t = Type.GetType("UnityEngine.GUIUtility, UnityEngine.IMGUIModule");
            return t?.GetProperty("systemCopyBuffer", BindingFlags.Public | BindingFlags.Static)?.GetValue(null, null) as string;
        }

        private static bool Open(PerfMonitor f, Report r, string mode)
        {
            string m = f.mode.ToString();
            bool ok = mode == null ? m != "Closed" : m == mode;
            if (!ok) r.Check(false, "monitor is open (" + (mode ?? "any") + ") for this step", "mode=" + m);
            return ok;
        }

        private static void State(PerfMonitor f, StringBuilder o)
        {
            o.Append("  mode=").Append(f.mode).Append(" panelVisible=").Append(f.panel.Visible).Append(" running=").Append(PerfSession.Running)
                .Append(" recording=").Append(PerfSession.Recording).Append(" detail=").Append(PerfSession.Detail).Append(" dropped=").Append(PerfSession.DetailDropped)
                .Append(" boundaryInLoop=").Append(PerfSession.BoundaryInLoop).Append(" engineOn=").Append(PerfSession.EngineOn)
                .Append(" wrappers=").Append(PerfBuckets.WrapperCount).Append(" hooks=").Append(PerfHooks.patched.Count)
                .Append(" paused=").Append(Kit.Paused).Append(" speed=").Append(SpeedControlScreen.Instance.GetSpeed()).Append('\n');
        }

        // ------------------------------------------------------------------ environment

        private static void Env(StringBuilder o, Report r)
        {
            o.Append("  vSyncCount=").Append(QualitySettings.vSyncCount).Append(" targetFrameRate=").Append(Application.targetFrameRate)
                .Append(" screen=").Append(Screen.width).Append('x').Append(Screen.height).Append(" fullScreenMode=").Append(Screen.fullScreenMode)
                .Append(" runInBackground=").Append(Application.runInBackground).Append(" focused=").Append(Application.isFocused)
                .Append(" unity=").Append(Application.unityVersion).Append(" debugBuild=").Append(UnityEngine.Debug.isDebugBuild).Append('\n');
            o.Append("  FpsCounter option=").Append(GravitasToolkit.Core.Options.Instance.FpsCounter).Append(" RecordSeconds=").Append(GravitasToolkit.Core.Options.Instance.PerfMonitorRecordSeconds).Append('\n');
            var owners = new Dictionary<string, int>();
            foreach (MethodBase m in Harmony.GetAllPatchedMethods())
            {
                Patches info = Harmony.GetPatchInfo(m);
                if (info == null) continue;
                foreach (string ow in info.Owners) { owners.TryGetValue(ow, out int n); owners[ow] = n + 1; }
            }
            o.Append("  Harmony owners (methods patched): ").Append(string.Join(", ", owners.Select(kv => kv.Key + "=" + kv.Value).ToArray())).Append('\n');
            Clean(r, "before opening");
        }

        private static void Owners(StringBuilder o)
        {
            foreach (MethodBase m in Harmony.GetAllPatchedMethods())
            {
                Patches info = Harmony.GetPatchInfo(m);
                if (info == null || !info.Owners.Contains(Id)) continue;
                var others = info.Owners.Where(x => x != Id).ToArray();
                if (others.Length == 0) continue;
                var pre = info.Prefixes.Where(x => x.owner != Id).Select(x => x.owner + ":prefix(prio " + x.priority + ")");
                o.Append("  ").Append(m.DeclaringType?.Name).Append('.').Append(m.Name).Append(" also patched by ").Append(string.Join(", ", others))
                    .Append(" [").Append(string.Join(", ", pre.ToArray())).Append("]\n");
            }
        }

        private static void Clean(Report r, string when)
        {
            int ours = 0;
            var where = new List<string>();
            foreach (MethodBase m in Harmony.GetAllPatchedMethods())
            {
                Patches info = Harmony.GetPatchInfo(m);
                if (info != null && info.Owners.Contains(Id)) { ours++; if (where.Count < 5) where.Add(m.DeclaringType?.Name + "." + m.Name); }
            }
            r.Equal(0, ours, when + ": no method carries a " + Id + " patch" + (where.Count > 0 ? " (" + string.Join(", ", where.ToArray()) + ")" : ""));
            int wrappers = 0;
            StateMachineUpdater up = Singleton<StateMachineUpdater>.Instance;
            if (up != null && up.bucketGroups != null)
                foreach (StateMachineUpdater.BucketGroup g in up.bucketGroups)
                    foreach (List<StateMachineUpdater.BaseUpdateBucket> slot in g.bucketFrames)
                        foreach (StateMachineUpdater.BaseUpdateBucket b in slot)
                            if (b is PerfTimedBucket) wrappers++;
            r.Equal(0, wrappers, when + ": no PerfTimedBucket in the scheduler");
            r.Check(!HasBoundary(PlayerLoop.GetCurrentPlayerLoop()), when + ": no PerfFrameBoundary in the player loop");
            r.Check(!PerfEngine.Started && !PerfSession.Running && !PerfProbe.Live, when + ": no recorders, no session, probe off");
        }

        private static bool HasBoundary(PlayerLoopSystem s)
        {
            if (s.type != null && s.type.Name == "PerfFrameBoundary") return true;
            if (s.subSystemList == null) return false;
            foreach (PlayerLoopSystem sub in s.subSystemList) if (HasBoundary(sub)) return true;
            return false;
        }

        // ------------------------------------------------------------------ timing windows

        private sealed class Win
        {
            public char Mode;
            public int Frames;
            public double MeanMs, MedianMs, P95Ms, MaxMs, SimSpeed;
            public double MonMs = -1, MonPct = -1, RepFrameMs = -1, Calls = -1;
            public int Wrappers = -1;
            public bool Dropped;
        }

        private static IEnumerator Windows(PerfMonitor f, float seconds, string modes, StringBuilder o, Report r)
        {
            if (f.mode.ToString() != "Closed") { r.Check(false, "monitor closed before the windows", "mode=" + f.mode); yield break; }
            if (!r.Require(seconds >= 5 && seconds <= 60 && modes.All(c => c == 'C' || c == 'L' || c == 'R'), "window spec valid", seconds + ":" + modes)) yield break;
            GravitasToolkit.Core.Options.Instance.PerfMonitorRecordSeconds = 600;
            Kit.Unpause();
            SpeedControlScreen.Instance.SetSpeed(2);
            var results = new List<Win>();
            var dts = new List<float>(8192);
            foreach (char mode in modes)
            {
                // Switch.
                var sw = Stopwatch.StartNew();
                if (f.mode.ToString() != "Closed") f.Close();
                if (mode != 'C')
                {
                    f.StartLive();
                    if (mode == 'R') f.Record();
                }
                sw.Stop();
                string want = mode == 'C' ? "Closed" : mode == 'L' ? "Live" : "Recording";
                if (!r.Require(f.mode.ToString() == want, "switched to " + want, "mode=" + f.mode + " in " + F2(sw.Elapsed.TotalMilliseconds) + " ms")) break;
                if (mode == 'L' && !r.Require(f.panel.Visible, "live panel visible")) break;
                if (mode == 'R' && !r.Require(!f.panel.Visible && PerfSession.Recording, "recording: panel hidden, recording flag")) break;
                yield return Kit.RealSeconds(4f);
                if (Kit.Paused || SpeedControlScreen.Instance.GetSpeed() != 2)
                {
                    r.Check(false, "still unpaused at speed 3 after settling", "paused=" + Kit.Paused + " speed=" + SpeedControlScreen.Instance.GetSpeed());
                    break;
                }
                if (mode != 'C') { PerfSession.ResetTotals(); }
                // Measure.
                dts.Clear();
                float g0 = GameClock.Instance.GetTime();
                float t0 = Time.realtimeSinceStartup;
                double real = 0;
                while (real < seconds)
                {
                    yield return null;
                    float dt = Time.unscaledDeltaTime;
                    dts.Add(dt * 1000f);
                    real += dt;
                }
                float wall = Time.realtimeSinceStartup - t0;
                float g1 = GameClock.Instance.GetTime();
                var w = new Win { Mode = mode, Frames = dts.Count };
                w.MeanMs = dts.Sum(x => (double)x) / dts.Count;
                var sorted = dts.OrderBy(x => x).ToList();
                w.MedianMs = sorted[sorted.Count / 2];
                w.P95Ms = sorted[(int)(sorted.Count * 0.95)];
                w.MaxMs = sorted[sorted.Count - 1];
                w.SimSpeed = (g1 - g0) / Math.Max(0.001, wall);
                if (mode != 'C')
                {
                    PerfReport rep = PerfReport.Build(mode == 'L', null);
                    w.MonMs = rep.MonitorMs; w.MonPct = rep.MonitorPercent; w.RepFrameMs = rep.FrameMs; w.Calls = rep.CallsPerFrame;
                    w.Wrappers = rep.Wrappers; w.Dropped = rep.DetailDropped;
                }
                results.Add(w);
                o.Append("  WIN ").Append(mode).Append(" frames=").Append(w.Frames).Append(" mean=").Append(F3(w.MeanMs)).Append(" median=").Append(F3(w.MedianMs))
                    .Append(" p95=").Append(F2(w.P95Ms)).Append(" max=").Append(F2(w.MaxMs)).Append(" sim=").Append(F3(w.SimSpeed)).Append("x");
                if (mode != 'C')
                    o.Append(" | monitor=").Append(F3(w.MonMs)).Append("ms ").Append(F3(w.MonPct)).Append("% repFrame=").Append(F3(w.RepFrameMs))
                        .Append(" calls/frame=").Append(w.Calls.ToString("0", Inv)).Append(" wrappers=").Append(w.Wrappers).Append(" dropped=").Append(w.Dropped);
                o.Append(" switch=").Append(F2(sw.Elapsed.TotalMilliseconds)).Append("ms\n");
            }
            if (f.mode.ToString() != "Closed") f.Close();
            GravitasToolkit.Core.Options.Instance.PerfMonitorRecordSeconds = 30;
            yield return Kit.Frames(3);
            Clean(r, "after the windows");
        }

        // ------------------------------------------------------------------ hitch

        private static IEnumerator Hitch(PerfMonitor f, int n, StringBuilder o, Report r)
        {
            if (f.mode.ToString() != "Closed") { r.Check(false, "monitor closed before hitch", "mode=" + f.mode); yield break; }
            Kit.Unpause();
            SpeedControlScreen.Instance.SetSpeed(2);
            var dts = new List<float>(512);
            for (int i = 0; i < n; i++)
            {
                dts.Clear();
                for (int k = 0; k < 90; k++) { yield return null; dts.Add(Time.unscaledDeltaTime * 1000f); }
                float baseMed = dts.OrderBy(x => x).ElementAt(dts.Count / 2);
                var sw = Stopwatch.StartNew();
                f.StartLive();
                sw.Stop();
                double openMs = sw.Elapsed.TotalMilliseconds;
                float maxOpen = 0;
                for (int k = 0; k < 10; k++) { yield return null; maxOpen = Math.Max(maxOpen, Time.unscaledDeltaTime * 1000f); }
                yield return Kit.RealSeconds(2f);
                sw = Stopwatch.StartNew();
                f.Close();
                sw.Stop();
                double closeMs = sw.Elapsed.TotalMilliseconds;
                float maxClose = 0;
                for (int k = 0; k < 10; k++) { yield return null; maxClose = Math.Max(maxClose, Time.unscaledDeltaTime * 1000f); }
                o.Append("  HITCH ").Append(i).Append(" baseline median=").Append(F2(baseMed)).Append("ms open call=").Append(F2(openMs)).Append("ms max frame after open=")
                    .Append(F2(maxOpen)).Append("ms close call=").Append(F2(closeMs)).Append("ms max frame after close=").Append(F2(maxClose)).Append("ms\n");
            }
            Clean(r, "after hitch runs");
        }

        // ------------------------------------------------------------------ report checks

        private static int Cat(string s)
        {
            if (int.TryParse(s, out int n)) return n;
            for (int c = 0; c < PerfCat.Count; c++) if (PerfCat.Names[c].StartsWith(s, StringComparison.OrdinalIgnoreCase)) return c;
            return -1;
        }

        private static void Expand(PerfMonitor f, string list, StringBuilder o)
        {
            foreach (string s in list.Split(','))
            {
                int c = Cat(s);
                if (c < 0) { o.Append("  unknown category ").Append(s).Append('\n'); continue; }
                f.panel.ToggleRow(c);
                o.Append("  toggled ").Append(PerfCat.Names[c]).Append(" expanded=").Append(f.panel.rows[c].Expanded).Append('\n');
            }
        }

        private static void Rows(PerfMonitor f, StringBuilder o, Report r)
        {
            PerfReport rep = PerfReport.Build(true, PerfCounts.Take());
            double sum = 0;
            foreach (PerfRow row in rep.Rows) if (!row.NotMeasurable) sum += row.Ms;
            o.Append("  frames=").Append(rep.Frames).Append(" frameMs=").Append(F3(rep.FrameMs)).Append(" sumRows=").Append(F3(sum)).Append(" monitor=").Append(F3(rep.MonitorMs))
                .Append(" (").Append(F3(rep.MonitorPercent)).Append("%) engineData=").Append(rep.EngineData).Append(" hookNs=").Append(rep.HookNs.ToString("0", Inv))
                .Append(" bucketNs=").Append(rep.BucketNs.ToString("0", Inv)).Append(" calls/frame=").Append(rep.CallsPerFrame.ToString("0", Inv)).Append(" wrappers=").Append(rep.Wrappers).Append('\n');
            r.Check(rep.Frames > 100, "enough frames for the checks", rep.Frames.ToString());
            r.Check(Math.Abs(sum - rep.FrameMs) <= rep.FrameMs * 0.02 + 0.02, "rows + Monitor add up to the header ms within 2%", "sum=" + F3(sum) + " frame=" + F3(rep.FrameMs));
            r.Check(rep.MonitorPercent < 0.5, "Monitor under 0.5% of the frame (live)", F3(rep.MonitorPercent) + "%");
            r.Check(!rep.DetailDropped, "per-type detail not dropped");
            for (int c = 0; c < PerfCat.Count; c++)
            {
                PerfRow row = rep.Rows[c];
                o.Append("  ROW ").Append(PerfCat.Names[c]).Append(": ").Append(row.NotMeasurable ? "n/a" : F3(row.Ms) + " ms " + row.Percent.ToString("0.0", Inv) + "%")
                    .Append(row.Note != null ? " [" + row.Note + "]" : "").Append(" top=").Append(row.Top.Count).Append('\n');
            }
            for (int i = 0; i < PerfEngine.Count; i++)
                o.Append("  ENGINE ").Append(PerfEngine.Names[i]).Append(" usable=").Append(PerfEngine.usable[i]).Append(" valid=").Append(PerfEngine.recorders[i].Valid)
                    .Append(" last=").Append(PerfEngine.Value[i]).Append('\n');
            foreach (PerfEntry e in PerfHooks.S)
            {
                if (!e.Installed) o.Append("  HOOK not installed: ").Append(e.Name).Append('\n');
                else if (e.Calls == 0) o.Append("  HOOK installed, never called: ").Append(e.Name).Append('\n');
                if (e.OffThread) o.Append("  HOOK called off the main thread: ").Append(e.Name).Append('\n');
            }
            o.Append("  stack resets=").Append(PerfProbe.StackResets).Append('\n');
        }

        // ------------------------------------------------------------------ recording

        private static IEnumerator Rec(PerfMonitor f, float seconds, float pauseAt, float pauseFor, StringBuilder o, Report r)
        {
            if (!Open(f, r, "Live")) yield break;
            GravitasToolkit.Core.Options.Instance.PerfMonitorRecordSeconds = (int)seconds;
            Kit.Unpause();
            SpeedControlScreen.Instance.SetSpeed(2);
            float t0 = Time.realtimeSinceStartup;
            f.Record(); // the panel's Record button handler (deferred in game; direct here)
            r.Check(f.mode.ToString() == "Recording" && !f.panel.Visible, "Record hides the panel", "mode=" + f.mode + " visible=" + f.panel.Visible);
            if (pauseAt > 0)
            {
                yield return Kit.RealSeconds(pauseAt);
                Kit.Pause();
                yield return Kit.RealSeconds(pauseFor);
                Kit.Unpause();
            }
            bool[] done = new bool[1];
            yield return Kit.Until(() => f.mode.ToString() == "Report", seconds + pauseFor + 20f, done);
            float wall = Time.realtimeSinceStartup - t0;
            GravitasToolkit.Core.Options.Instance.PerfMonitorRecordSeconds = 30;
            if (!r.Require(done[0], "recording ended by itself and shows the report", "mode=" + f.mode)) yield break;
            PerfReport rep = f.lastReport;
            o.Append("  wall=").Append(F2(wall)).Append("s report seconds=").Append(F2(rep.Seconds)).Append(" paused left out=").Append(F2(rep.PausedSeconds))
                .Append(" frames=").Append(rep.Frames).Append(" panelVisible=").Append(f.panel.Visible).Append('\n');
            r.Check(f.panel.Visible, "report panel shown");
            r.Check(Math.Abs(rep.Seconds - seconds) < 1.0, "report covers the recording length", F2(rep.Seconds) + " s");
            if (pauseAt > 0)
            {
                r.Check(Math.Abs(rep.PausedSeconds - pauseFor) < 1.5, "paused time left out and reported", F2(rep.PausedSeconds) + " s");
                r.Check(wall > seconds + pauseFor - 1.5, "pausing stretched the recording", F2(wall) + " s wall");
                r.Check(rep.ToText().Contains("paused left out"), "header says paused left out");
            }
            double sum = 0;
            foreach (PerfRow row in rep.Rows) if (!row.NotMeasurable) sum += row.Ms;
            r.Check(Math.Abs(sum - rep.FrameMs) <= rep.FrameMs * 0.02 + 0.02, "recording: rows + Monitor add up", "sum=" + F3(sum) + " frame=" + F3(rep.FrameMs));
            o.Append("  recording monitor=").Append(F3(rep.MonitorMs)).Append(" ms ").Append(F3(rep.MonitorPercent)).Append("%\n");
            Clean(r, "after the recording ended");
        }

        private static IEnumerator RecEarly(PerfMonitor f, float after, StringBuilder o, Report r)
        {
            if (!Open(f, r, null)) yield break;
            if (f.mode.ToString() != "Live") { f.StartLive(); yield return Kit.Frames(2); }
            GravitasToolkit.Core.Options.Instance.PerfMonitorRecordSeconds = 120;
            Kit.Unpause();
            f.Record();
            yield return Kit.RealSeconds(after);
            f.Toggle(); // what a click on the frame rate counter runs (deferred in game)
            yield return Kit.Frames(2);
            GravitasToolkit.Core.Options.Instance.PerfMonitorRecordSeconds = 30;
            PerfReport rep = f.lastReport;
            r.Check(f.mode.ToString() == "Report" && f.panel.Visible, "counter click during a recording ends it with a report", "mode=" + f.mode);
            if (rep != null)
            {
                o.Append("  report seconds=").Append(F2(rep.Seconds)).Append(" frames=").Append(rep.Frames).Append('\n');
                r.Check(rep.Seconds > after - 1.5 && rep.Seconds < after + 0.5, "early report covers what was recorded", F2(rep.Seconds) + " s");
            }
            Clean(r, "after the early end");
        }

        // ------------------------------------------------------------------ FPS counter

        private static void SetOpt(string name, string value, StringBuilder o)
        {
            var opts = GravitasToolkit.Core.Options.Instance;
            PropertyInfo pi = opts.GetType().GetProperty(name);
            pi.SetValue(opts, Convert.ChangeType(value, pi.PropertyType, Inv));
            GravitasToolkit.Core.FeatureRegistry.ApplyOptions();
            o.Append("  ").Append(name).Append(" = ").Append(pi.GetValue(opts)).Append('\n');
        }

        private static void FpsRect(StringBuilder o, Report r)
        {
            FpsCounter c = FpsCounter.current;
            if (!r.Require(c != null && c.panel != null && c.root != null && c.root.activeInHierarchy, "frame rate counter shown")) return;
            var corners = new Vector3[4];
            c.panel.GetWorldCorners(corners);
            // Screen-space overlay canvas: world corners are screen pixels, origin bottom-left.
            float x0 = corners[0].x, x1 = corners[2].x, yTop = Screen.height - corners[1].y, yBot = Screen.height - corners[0].y;
            o.Append("  counter rect x ").Append(x0.ToString("0", Inv)).Append("..").Append(x1.ToString("0", Inv)).Append(" y ").Append(yTop.ToString("0", Inv)).Append("..")
                .Append(yBot.ToString("0", Inv)).Append(" centre ").Append(((x0 + x1) / 2).ToString("0", Inv)).Append(',').Append(((yTop + yBot) / 2).ToString("0", Inv))
                .Append(" raycaster=").Append(c.raycaster != null && c.raycaster.enabled).Append(" raycastTarget=").Append(c.background != null && c.background.raycastTarget).Append('\n');
        }
    }
}
