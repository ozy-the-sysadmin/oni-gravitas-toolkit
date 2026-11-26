using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace GravitasToolkit.Features.PerfMonitor
{
    /// <summary>One finding shown on the Colony tab.</summary>
    internal struct PerfFinding
    {
        public string Id;
        public string Title;
        public string Body;
    }

    /// <summary>
    /// The Colony tab's findings: each is shown only when this colony's own measurements trigger it, and quotes them. Every
    /// trigger and threshold is in <see cref="Rules"/>; nothing here is a tip that shows regardless of the data, and no text
    /// claims a gain that was not measured (where an estimate is shown, it is the measured work's own share, worded as "at
    /// most").
    /// </summary>
    internal static class PerfFindings
    {
        /// <summary>A rule: its id, what triggers it (in words, for the report and the tests) and its threshold.</summary>
        internal sealed class Rule
        {
            public string Id;
            public string Trigger;
            public double Threshold;
        }

        /// <summary>The thresholds, in the order the findings are shown.</summary>
        public static readonly Rule[] Rules =
        {
            new Rule { Id = "slow", Threshold = 0.90, Trigger = "Game speed reached / speed chosen below this, in the last measurement or live while the light is red" },
            new Rule { Id = "autosave", Threshold = 1.0, Trigger = "Average freeze of the autosaves measured since loading at least this many seconds (autosave not switched off)" },
            new Rule { Id = "group", Threshold = 0.25, Trigger = "A part of the colony (Duplicants ... Buildings) takes at least this share of the measured frame" },
            new Rule { Id = "wait", Threshold = 0.20, Trigger = "Waiting for the simulation step takes at least this share of the measured frame" },
            new Rule { Id = "stutters", Threshold = 0.50, Trigger = "At least 10 stutters a minute now, and one named cause (saving, memory, waiting for the simulation, switching) has at least this share of the stutters and freezes since loading (loading and settling left out)" },
            new Rule { Id = "memory", Threshold = 1000, Trigger = "Memory clean-up hitches since loading: at least 3 and at least this many ms in all, or one of 250 ms or more" },
            new Rule { Id = "switching", Threshold = 1000, Trigger = "Freezes from switching asteroid since loading: at least this many ms in all" },
            new Rule { Id = "mod", Threshold = 0.03, Trigger = "One mod's own update types take at least this share of the measured frame" },
            new Rule { Id = "drawing", Threshold = 0.50, Trigger = "\"Drawing and the rest\" takes at least this share of the measured frame while the game's own work sets the frame rate" },
            new Rule { Id = "screen", Threshold = 0.70, Trigger = "The screen held the frame rate in 80% of the measured frames, and the game's own work was below this share of the frame" },
            new Rule { Id = "loading", Threshold = 30, Trigger = "Loading this colony took at least this many seconds" },
        };

        public const int StutterMinPerMinute = 10;
        public const int MemoryMinTimes = 3;
        public const float MemoryOneLongMs = 250f;
        public const double ScreenHeldShare = 0.80;

        private static string F(string format, params object[] args) => string.Format(CultureInfo.InvariantCulture, format, args);

        /// <summary>The findings for the colony now (from the last measurement of this colony, if any, and the session's
        /// hitch and loading data).</summary>
        public static void Evaluate(List<PerfFinding> into)
        {
            into.Clear();
            if (!PerfTrack.InColony)
            {
                return;
            }
            PerfScanResult r = PerfScan.Result;
            if (r != null && !ReferenceEquals(r.Colony, Game.Instance))
            {
                r = null;
            }
            bool haveScan = r != null && r.FrameMs > 0;

            foreach (Rule rule in Rules)
            {
                try
                {
                    switch (rule.Id)
                    {
                        case "slow": Slow(into, r, haveScan, rule.Threshold); break;
                        case "autosave": Autosave(into, rule.Threshold); break;
                        case "group": if (haveScan) Groups(into, r, rule.Threshold); break;
                        case "wait": if (haveScan) Wait(into, r, rule.Threshold); break;
                        case "stutters": Stutters(into, haveScan ? r : null, rule.Threshold); break;
                        case "memory": Memory(into, rule.Threshold); break;
                        case "switching": Switching(into, rule.Threshold); break;
                        case "mod": if (haveScan) Mods(into, r, rule.Threshold); break;
                        case "drawing": if (haveScan) Drawing(into, r, rule.Threshold); break;
                        case "screen": if (haveScan) Screen(into, r, rule.Threshold); break;
                        case "loading": Loading(into, rule.Threshold); break;
                    }
                }
                catch (Exception e)
                {
                    GravitasToolkit.Core.Log.WarnOnce("PerfMonitor.Finding." + rule.Id, e);
                }
            }
        }

        private static void Add(List<PerfFinding> into, string id, string title, string body)
        {
            into.Add(new PerfFinding { Id = id, Title = title, Body = body });
        }

        private static void Slow(List<PerfFinding> into, PerfScanResult r, bool haveScan, double th)
        {
            int speed;
            double reached;
            if (PerfTrack.Light == 2 && !PerfTrack.Paused && !PerfTrack.Measuring && PerfTrack.KeepUp >= 0f && PerfTrack.KeepUp < th)
            {
                speed = PerfTrack.Speed;
                reached = PerfTrack.KeepUp * speed;
            }
            else if (haveScan && !r.SpeedChanged && r.KeepUp > 0 && r.KeepUp < th)
            {
                speed = r.Speed;
                reached = r.SpeedReached;
            }
            else
            {
                return;
            }
            int pct = Mathf.RoundToInt((float)(reached / speed * 100.0));
            string body = speed > 1 && reached > speed - 1 + 0.05
                ? F(PerfText.FSlowBodyLower, reached, speed, pct, speed - 1)
                : F(PerfText.FSlowBody, reached, speed, pct);
            body += haveScan ? PerfText.FSlowNextRows : PerfText.FSlowNextMeasure;
            Add(into, "slow", F(PerfText.FSlowTitle, speed), body);
        }

        private static void Autosave(List<PerfFinding> into, double th)
        {
            int n = PerfHitches.Autosaves;
            if (n <= 0)
            {
                return;
            }
            double avgS = PerfHitches.AutosaveTotalMs / n / 1000.0;
            if (avgS < th)
            {
                return;
            }
            int interval = 1;
            try
            {
                interval = SaveGame.Instance.AutoSaveCycleInterval;
            }
            catch (Exception)
            {
            }
            if (interval <= 0)
            {
                // Autosave switched off since: nothing more to freeze.
                return;
            }
            int speed = Math.Max(1, PerfTrack.Speed);
            // A cycle lasts 600 game seconds: at speed s, 6 s cycles an hour.
            double perHour = 6.0 * speed / interval * avgS;
            string times = n == 1 ? (string)PerfText.FAutosaveOnce : F(PerfText.FAutosaveTimes, n);
            string every = interval == 1 ? (string)PerfText.FCycle : F(PerfText.FCycles, interval);
            Add(into, "autosave", F(PerfText.FAutosaveTitle, avgS), F(PerfText.FAutosaveBody, times, PerfHitches.AutosaveWorstMs / 1000.0, every, speed, perHour));
        }

        private static void Groups(List<PerfFinding> into, PerfScanResult r, double th)
        {
            var list = new List<PerfGroupCost>();
            for (int g = 0; g < PerfGroups.Count; g++)
            {
                if (PerfGroups.Removable(g) && r.Groups[g].Ms >= th * r.FrameMs)
                {
                    list.Add(r.Groups[g]);
                }
            }
            list.Sort((a, b) => b.Ms.CompareTo(a.Ms));
            foreach (PerfGroupCost gc in list)
            {
                int pct = Mathf.RoundToInt((float)(gc.Ms / r.FrameMs * 100.0));
                string body = gc.Count > 0 && PerfScan.PerUnit(gc.Id)
                    ? F(PerfText.FGroupBodyEach, gc.Ms, r.FrameMs, gc.Count.ToString("N0", CultureInfo.InvariantCulture), PerfText.GroupUnit(gc.Id), EachText(gc.Ms / gc.Count))
                    : F(PerfText.FGroupBody, gc.Ms, r.FrameMs);
                if (gc.GainFps >= 1 && PerfGroups.GainShown(gc.Id))
                {
                    body += F(PerfText.FGroupGain, gc.GainFps);
                }
                body += PerfText.FGroupNext;
                Add(into, "group:" + gc.Id, F(PerfText.FGroupTitle, PerfText.GroupName(gc.Id), pct), body);
            }
        }

        /// <summary>A time per unit in ms, as text.</summary>
        public static string EachText(double ms)
        {
            double us = ms * 1000.0;
            if (us >= 10) return F(PerfText.MicroEach0, us);
            if (us >= 0.1) return F(PerfText.MicroEach, us);
            return F(PerfText.NanoEach, us * 1000.0);
        }

        private static void Wait(List<PerfFinding> into, PerfScanResult r, double th)
        {
            double wait = 0;
            foreach (PerfPart p in r.Groups[PerfGroups.Sim].Parts)
            {
                if (p.Name == (string)PerfText.PartWait) wait += p.Ms;
            }
            if (wait < th * r.FrameMs)
            {
                return;
            }
            Add(into, "wait", F(PerfText.FWaitTitle, Mathf.RoundToInt((float)(wait / r.FrameMs * 100.0))), F(PerfText.FWaitBody, wait));
        }

        private static void Stutters(List<PerfFinding> into, PerfScanResult r, double th)
        {
            // Preferably the measuring pass's own window (its timers name the waits for the simulation); else since loading.
            int[] times = PerfHitches.CauseTimes;
            bool scan = false;
            if (r != null && r.Seconds > 0)
            {
                int n0 = 0;
                foreach (int x in r.Causes) n0 += x;
                if (n0 / (r.Seconds / 60.0) >= StutterMinPerMinute)
                {
                    times = r.Causes;
                    scan = true;
                }
            }
            if (!scan && PerfTrack.StuttersPerMinute() < StutterMinPerMinute)
            {
                return;
            }
            int[] named = { (int)HitchCause.Saving, (int)HitchCause.Memory, (int)HitchCause.Waiting, (int)HitchCause.Switching };
            int total = 0;
            for (int c = 0; c < PerfHitches.CauseCount; c++)
            {
                if (c == (int)HitchCause.Loading || c == (int)HitchCause.Settling || c == (int)HitchCause.FirstFrames)
                {
                    continue;
                }
                total += times[c];
            }
            if (total <= 0)
            {
                return;
            }
            int best = -1;
            foreach (int c in named)
            {
                if (best < 0 || times[c] > times[best]) best = c;
            }
            int n = times[best];
            if (n < th * total)
            {
                return;
            }
            Add(into, "stutters", F(PerfText.FStutterTitle, PerfText.StutterCauseWord(best)), F(scan ? PerfText.FStutterBodyScan : PerfText.FStutterBody, n, total, Mathf.RoundToInt(100f * n / total)) + PerfText.StutterNext(best));
        }
        private static void Memory(List<PerfFinding> into, double th)
        {
            int c = (int)HitchCause.Memory;
            int n = PerfHitches.CauseTimes[c];
            float total = PerfHitches.CauseTotal[c], worst = PerfHitches.CauseWorst[c];
            if (n <= 0 || !((n >= MemoryMinTimes && total >= th) || worst >= MemoryOneLongMs))
            {
                return;
            }
            Add(into, "memory", F(PerfText.FMemoryTitle, n), F(PerfText.FMemoryBody, worst, total / 1000.0));
        }

        private static void Switching(List<PerfFinding> into, double th)
        {
            int c = (int)HitchCause.Switching;
            if (PerfHitches.CauseTotal[c] < th)
            {
                return;
            }
            Add(into, "switching", F(PerfText.FSwitchTitle, PerfHitches.CauseTimes[c]), F(PerfText.FSwitchBody, PerfHitches.CauseWorst[c], PerfHitches.CauseTotal[c] / 1000.0));
        }

        private static void Mods(List<PerfFinding> into, PerfScanResult r, double th)
        {
            foreach (KeyValuePair<string, double> kv in r.Mods)
            {
                if (kv.Value >= th * r.FrameMs)
                {
                    Add(into, "mod:" + kv.Key, F(PerfText.FModTitle, kv.Key, Mathf.RoundToInt((float)(kv.Value / r.FrameMs * 100.0))), F(PerfText.FModBody, kv.Value, kv.Key));
                }
            }
        }

        private static void Drawing(List<PerfFinding> into, PerfScanResult r, double th)
        {
            double d = r.Groups[PerfGroups.Drawing].Ms;
            if (!r.HeldByWork || d < th * r.FrameMs)
            {
                return;
            }
            Add(into, "drawing", F(PerfText.FDrawTitle, Mathf.RoundToInt((float)(d / r.FrameMs * 100.0))), F(PerfText.FDrawBody, d));
        }

        private static void Screen(List<PerfFinding> into, PerfScanResult r, double th)
        {
            if (r.HeldScreenShare < ScreenHeldShare)
            {
                return;
            }
            double work = r.FrameMs - r.Groups[PerfGroups.Drawing].Ms - r.Groups[PerfGroups.Self].Ms;
            if (work <= 0 || work >= th * r.FrameMs)
            {
                return;
            }
            int hz = PerfTrack.ShownHz > 0 ? PerfTrack.ShownHz : Mathf.RoundToInt((float)r.Fps);
            Add(into, "screen", F(PerfText.FScreenTitle, hz), F(PerfText.FScreenBody, work, r.FrameMs, 1000.0 / work));
        }

        private static void Loading(List<PerfFinding> into, double th)
        {
            if (PerfHitches.LoadSeconds < th)
            {
                return;
            }
            Add(into, "loading", F(PerfText.FLoadingTitle, PerfHitches.LoadSeconds), PerfText.FLoadingBody);
        }
    }
}
