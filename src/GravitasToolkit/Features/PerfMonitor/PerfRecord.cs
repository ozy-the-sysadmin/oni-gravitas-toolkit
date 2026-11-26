using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using PeterHan.PLib.Options;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.PerfMonitor
{
    /// <summary>
    /// The Frame tab's Record 60 s, Copy report and the comparison with the last recording, and the slow readings of the
    /// tab (memory clean-ups a minute, the game's processor use). A recording keeps the timers on (window open or not), books
    /// every timed frame of the 60 s into its own totals and writes a plain-text report into Gravitas Toolkit's own folder
    /// (mods\config\GravitasToolkit\PerfRecordings). Reports name no person, colony or folder of the player.
    /// </summary>
    internal static class PerfRecord
    {
        public const float RecordSeconds = 60f;

        /// <summary>The recording's totals while one runs (PerfFrame books into it), else null.</summary>
        public static PerfFrame.Acc Acc;
        public static float Left;
        public static string SavedShown;
        public static string Problem;

        /// <summary>Copies text (tests replace it so the player's clipboard is never touched).</summary>
        public static Action<string> CopyText = text => GUIUtility.systemCopyBuffer = text;

        private static float elapsed;
        private static object colony;
        private static readonly int[] causeStart = new int[PerfHitches.CauseCount];
        private static long stuttersStart;
        private static int gc0Start, gc2Start;
        private static double gameStart, cpuStart;
        private static readonly int[] hist = new int[PerfHitches.Bins];
        private static int frames;
        private static float play, worst;
        private static string startedAt;
        private static bool recordedThisSession;
        private static int vsyncStart;

        // ---- Every frame (from PerfFrame.Tick) ----

        public static void Frame(float dt)
        {
            SampleGc(dt);
            if (Acc == null)
            {
                return;
            }
            if (!PerfTrack.InColony || !ReferenceEquals(Game.Instance, colony))
            {
                Acc = null;
                Problem = PerfText.RecordStopped;
                Log.Info("PerfMonitor: recording stopped (the colony was closed)");
                return;
            }
            elapsed += dt;
            Left = Math.Max(0f, RecordSeconds - elapsed);
            if (!PerfTrack.Paused && dt < 1f)
            {
                float ms = dt * 1000f;
                hist[PerfHitches.Bin(ms)]++;
                frames++;
                play += dt;
                if (ms > worst)
                {
                    worst = ms;
                }
            }
            if (elapsed >= RecordSeconds)
            {
                Finish();
            }
        }

        public static bool Recording => Acc != null;

        public static bool Start()
        {
            if (Acc != null || !PerfTrack.InColony)
            {
                return false;
            }
            Acc = new PerfFrame.Acc();
            colony = Game.Instance;
            elapsed = 0f;
            Left = RecordSeconds;
            Problem = null;
            SavedShown = null;
            Array.Copy(PerfHitches.CauseTimes, causeStart, PerfHitches.CauseCount);
            stuttersStart = PerfTrack.TotalStutters;
            gc0Start = GC.CollectionCount(0);
            gc2Start = GC.MaxGeneration >= 2 ? GC.CollectionCount(2) : 0;
            gameStart = GameSeconds();
            cpuStart = CpuSeconds();
            Array.Clear(hist, 0, hist.Length);
            frames = 0;
            play = worst = 0f;
            startedAt = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            vsyncStart = PerfEnvironment.EffectiveVsync() > 0 ? 1 : 0;
            Log.Info("PerfMonitor: recording 60 s");
            return true;
        }

        private static void Finish()
        {
            PerfFrame.Acc acc = Acc;
            Acc = null;
            try
            {
                string text = Build(acc, true);
                string dir = Folder();
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, "perf-" + System.DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".txt");
                File.WriteAllText(path, text, new UTF8Encoding(false));
                SavedShown = Shown(path);
                recordedThisSession = true;
                filesRead = false;
                Log.Info("PerfMonitor: recording saved to " + SavedShown);
            }
            catch (Exception e)
            {
                Problem = string.Format(CultureInfo.InvariantCulture, PerfText.RecordFailed, e.Message);
                Log.Warn("PerfMonitor: recording not saved: " + e);
            }
        }

        /// <summary>Gravitas Toolkit's own folder (beside its config.json): mods\config\GravitasToolkit\PerfRecordings.</summary>
        public static string Folder()
        {
            return Path.Combine(Path.GetDirectoryName(POptions.GetConfigFilePath(typeof(Options))), "PerfRecordings");
        }

        /// <summary>The path from the game's mods folder on (no user name or personal folder).</summary>
        public static string Shown(string path)
        {
            string p = path.Replace('/', '\\');
            int i = p.IndexOf("\\mods\\", StringComparison.OrdinalIgnoreCase);
            return i >= 0 ? p.Substring(i + 1) : Path.GetFileName(p);
        }

        // ---- Copy report ----

        public static void Copy()
        {
            CopyText(Build(null, false));
        }

        /// <summary>The report as plain text: the recording's totals (<paramref name="acc"/>) or the tab's last 10 s.</summary>
        public static string Build(PerfFrame.Acc acc, bool recording)
        {
            var c = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            double[] rows = new double[PerfFrame.RowCount];
            double[] subs = new double[PerfFrame.SubCount];
            double frameMs, seconds, calls;
            if (acc != null)
            {
                PerfFrame.Rows(acc, rows, subs, out frameMs, out seconds, out calls);
            }
            else
            {
                PerfFrame.Read(rows, subs, out frameMs, out seconds, out calls, out _);
            }
            sb.Append("Gravitas Toolkit performance report\n");
            sb.Append("Date: ").Append(recording ? startedAt : System.DateTime.Now.ToString("yyyy-MM-dd HH:mm", c)).Append('\n');
            sb.Append("Engine: ").Append(PerfEnvironment.OnMoono ? "Moono (replacement engine)" : "the game's own Unity player").Append('\n');
            sb.Append("Game build: ").Append(GameBuild()).Append(", Gravitas Toolkit ").Append(typeof(PerfRecord).Assembly.GetName().Version).Append('\n');
            int vs = PerfEnvironment.EffectiveVsync();
            sb.AppendFormat(c, "Screen: {0}x{1}, {2} Hz, vertical sync {3}{4}\n", Screen.width, Screen.height, PerfTrack.ShownHz, vs > 0 ? "on" : "off",
                PerfEnvironment.MoonoVsyncOverride() >= 0 ? " (set by Moono)" : "");
            sb.AppendFormat(c, "Processor: {0} logical cores\n", SystemInfo.processorCount);
            PerfColonyCounts counts = PerfColonyCounts.Take();
            if (Game.Instance != null)
            {
                sb.AppendFormat(c, "Colony: cycle {0}, {1} duplicants, {2} critters, {3} loose items, {4} buildings, {5} pipes/wires/rails, {6} asteroids discovered\n",
                    counts.Cycle, counts.Duplicants, counts.Critters, counts.LooseItems, counts.Buildings, counts.Utilities, counts.Asteroids);
            }
            sb.AppendFormat(c, "Speed chosen: {0}\n", PerfTrack.Speed);
            sb.Append('\n');
            if (recording)
            {
                double realS = elapsed > 0 ? elapsed : RecordSeconds;
                double gameS = GameSeconds() - gameStart;
                sb.AppendFormat(c, "Recording: {0:F0} s ({1:F0} s of play)\n", realS, play);
                if (frames > 0 && play > 0)
                {
                    sb.AppendFormat(c, "Frame rate during play: {0:F0} fps, slowest 1 frame in 100: {1:F1} ms, longest frame: {2:F0} ms\n",
                        frames / play, Pct(0.99), worst);
                    sb.AppendFormat(c, "Typical frame (median): {0:F1} ms, 9 frames in 10 under {1:F1} ms\n", Pct(0.5), Pct(0.9));
                }
                if (play > 0)
                {
                    sb.AppendFormat(c, "Game time advanced: {0:F1} s in {1:F1} s of play at speed {2} ({3:F0}% of the speed)\n",
                        gameS, play, PerfTrack.Speed, 100.0 * gameS / Math.Max(0.001, play * PerfTrack.Speed));
                }
                sb.AppendFormat(c, "Small stutters: {0}\n", PerfTrack.TotalStutters - stuttersStart);
                sb.Append("Stutters and freezes by cause during the recording:");
                bool any = false;
                for (int i = 0; i < PerfHitches.CauseCount; i++)
                {
                    int n = PerfHitches.CauseTimes[i] - causeStart[i];
                    if (n > 0)
                    {
                        sb.Append(any ? ", " : " ").Append(PerfText.CauseNameEnglish(i)).Append(' ').Append(n);
                        any = true;
                    }
                }
                sb.Append(any ? "\n" : " none\n");
                int g0 = GC.CollectionCount(0) - gc0Start;
                int g2 = (GC.MaxGeneration >= 2 ? GC.CollectionCount(2) : 0) - gc2Start;
                sb.AppendFormat(c, "Memory clean-ups: {0}{1}\n", g0, GC.MaxGeneration >= 2 ? string.Format(c, " ({0} full)", g2) : "");
                double cpu = CpuSeconds() - cpuStart;
                if (cpuStart >= 0 && cpu >= 0)
                {
                    sb.AppendFormat(c, "Game's use of all cores: {0:F0}%\n", 100.0 * cpu / (realS * Math.Max(1, SystemInfo.processorCount)));
                }
            }
            else
            {
                sb.AppendFormat(c, "Frame rate: {0} fps (last half second)\n", PerfOverlay.FpsShown);
                PerfHitches.Spread(0, out float sp, out int sf, out float sw, out float sm, out float s90, out float s99);
                if (sp >= PerfHitches.ReadySeconds && sf >= 100)
                {
                    sb.AppendFormat(c, "Last 2 min of play: typical frame {0:F1} ms, 9 in 10 under {1:F1} ms, 99 in 100 under {2:F1} ms, longest {3:F0} ms\n", sm, s90, s99, sw);
                }
                int perMin = PerfTrack.StuttersPerMinute();
                sb.Append("Small stutters a minute: ").Append(perMin >= 0 ? perMin.ToString(c) : "measuring").Append('\n');
                sb.Append("Stutters and freezes by cause since loading:");
                bool any = false;
                for (int i = 0; i < PerfHitches.CauseCount; i++)
                {
                    if (PerfHitches.CauseTimes[i] > 0)
                    {
                        sb.AppendFormat(c, "{0}{1} {2} (longest {3:F0} ms)", any ? ", " : " ", PerfText.CauseNameEnglish(i), PerfHitches.CauseTimes[i], PerfHitches.CauseWorst[i]);
                        any = true;
                    }
                }
                sb.Append(any ? "\n" : " none\n");
                sb.AppendFormat(c, "Game's managed memory in use: {0:F2} GB\n", GC.GetTotalMemory(false) / 1073741824.0);
            }
            sb.Append('\n');
            if (frameMs > 0)
            {
                sb.AppendFormat(c, "Where each frame goes ({0}, {1:F0} s of timed frames; average frame {2:F2} ms):\n", recording ? "during the recording" : "last 10 s", seconds, frameMs);
                for (int r = 0; r < PerfFrame.RowCount; r++)
                {
                    sb.AppendFormat(c, "  {0}: {1:F2} ms ({2:F0}%)\n", PerfText.FrameRowEnglish(r), rows[r], 100.0 * rows[r] / frameMs);
                    if (r == PerfFrame.RowGame)
                    {
                        for (int s = 0; s < PerfFrame.SubCount; s++)
                        {
                            sb.AppendFormat(c, "      {0}: {1:F2} ms\n", PerfText.FrameSubRowEnglish(s), subs[s]);
                        }
                    }
                }
                sb.AppendFormat(c, "  Timed calls a frame: {0:F0}, {1:F0} ns each (in \"{2}\")\n", calls, PerfFrame.PairTicks / PerfFrame.TicksPerMs * 1e6, PerfText.FrameRowEnglish(PerfFrame.RowSelf));
                sb.Append("  Timed: ").Append(PerfFrame.Describe()).Append('\n');
            }
            else
            {
                sb.Append("Where each frame goes: not measured (the Frame tab's timers did not run)\n");
            }
            sb.Append("\n--- data for comparing (do not edit) ---\n");
            sb.Append("data.date=").Append(recording ? startedAt : System.DateTime.Now.ToString("yyyy-MM-dd HH:mm", c)).Append('\n');
            sb.AppendFormat(c, "data.frame={0:F4}\n", frameMs);
            sb.Append("data.colony=").Append(ColonyKey() ?? "none").Append('\n');
            // A recording during which vertical sync was switched is never compared (-1).
            int vsData = vs > 0 ? 1 : 0;
            if (recording && vsData != vsyncStart)
            {
                vsData = -1;
            }
            sb.Append("data.vsync=").Append(vsData.ToString(c)).Append('\n');
            for (int r = 0; r < PerfFrame.RowCount; r++)
            {
                sb.AppendFormat(c, "data.row.{0}={1:F4}\n", r, rows[r]);
            }
            return sb.ToString();
        }

        private static float Pct(double q)
        {
            int target = Math.Max(1, (int)Math.Ceiling(frames * q));
            int seen = 0;
            for (int b = 0; b < hist.Length; b++)
            {
                seen += hist[b];
                if (seen >= target)
                {
                    return Math.Min(PerfHitches.BinMs(b), worst);
                }
            }
            return worst;
        }

        private static string GameBuild()
        {
            try
            {
                Type t = HarmonyLib.AccessTools.TypeByName("KleiVersion");
                object v = t?.GetField("ChangeList")?.GetValue(null);
                return v != null ? v.ToString() : "unknown";
            }
            catch (Exception)
            {
                return "unknown";
            }
        }

        private static double GameSeconds()
        {
            GameClock clock = GameClock.Instance;
            return clock == null ? 0.0 : clock.GetCycle() * 600.0 + clock.GetTimeSinceStartOfCycle();
        }

        // ---- Compare ----

        private static bool filesRead;

        /// <summary>One saved recording's comparable data: rows, date, which colony (a hash, never the name) and whether
        /// vertical sync was on. Recordings older than these fields have no colony and are never compared.</summary>
        private sealed class Saved
        {
            public string Date;
            public double[] Rows;
            public string Colony;
            public int Vsync = -1;
        }

        /// <summary>Saved recordings, newest first (at most the 50 newest files are read).</summary>
        private static readonly List<Saved> saved = new List<Saved>();

        private static void ReadFiles()
        {
            filesRead = true;
            saved.Clear();
            try
            {
                string dir = Folder();
                if (!Directory.Exists(dir))
                {
                    return;
                }
                string[] files = Directory.GetFiles(dir, "perf-*.txt");
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                for (int i = files.Length - 1; i >= 0 && i >= files.Length - 50; i--)
                {
                    Saved s = Parse(files[i]);
                    if (s != null)
                    {
                        saved.Add(s);
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PerfMonitor.Recordings", e);
            }
        }

        /// <summary>Which colony this is, as a short hash of its name and world seed (reports never carry the name).</summary>
        public static string ColonyKey()
        {
            try
            {
                if (Game.Instance == null || SaveGame.Instance == null)
                {
                    return null;
                }
                string name = SaveGame.Instance.BaseName ?? "";
                int seed = SaveLoader.Instance != null && SaveLoader.Instance.clusterDetailSave != null ? SaveLoader.Instance.clusterDetailSave.globalWorldSeed : 0;
                uint h = 2166136261;
                foreach (char ch in name + "|" + seed.ToString(CultureInfo.InvariantCulture))
                {
                    h = (h ^ ch) * 16777619;
                }
                return h.ToString("x8", CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static Saved Parse(string path)
        {
            var s = new Saved { Date = Path.GetFileNameWithoutExtension(path), Rows = new double[PerfFrame.RowCount] };
            double[] rows = s.Rows;
            bool found = false;
            foreach (string line in File.ReadAllLines(path))
            {
                if (line.StartsWith("data.date=", StringComparison.Ordinal))
                {
                    s.Date = line.Substring(10).Trim();
                }
                else if (line.StartsWith("data.colony=", StringComparison.Ordinal))
                {
                    s.Colony = line.Substring(12).Trim();
                }
                else if (line.StartsWith("data.vsync=", StringComparison.Ordinal))
                {
                    if (int.TryParse(line.Substring(11).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int vs))
                    {
                        s.Vsync = vs;
                    }
                }
                else if (line.StartsWith("data.row.", StringComparison.Ordinal))
                {
                    int eq = line.IndexOf('=');
                    if (eq > 9 && int.TryParse(line.Substring(9, eq - 9), NumberStyles.Integer, CultureInfo.InvariantCulture, out int r) && r >= 0 && r < rows.Length
                        && double.TryParse(line.Substring(eq + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
                    {
                        rows[r] = v;
                        found = true;
                    }
                }
            }
            return found ? s : null;
        }

        /// <summary>The newest saved recording of this colony with this vertical sync state, skipping the first
        /// <paramref name="skip"/> such matches; null if none.</summary>
        private static Saved Match(string colony, int vsync, int skip)
        {
            foreach (Saved s in saved)
            {
                if (s.Colony == null || s.Colony != colony || s.Vsync != vsync)
                {
                    continue;
                }
                if (skip-- <= 0)
                {
                    return s;
                }
            }
            return null;
        }

        /// <summary>The footer's comparison, like with like only (same colony, same vertical sync state): this session's
        /// newest recording against the matching one before it, or the tab's rows now against the newest matching recording.
        /// The two rows that moved most. When nothing matches it says why no comparison is shown.</summary>
        public static string CompareLine(double[] liveRows, bool liveReady)
        {
            if (!filesRead)
            {
                ReadFiles();
            }
            string colony = ColonyKey();
            if (colony == null)
            {
                return PerfText.CompareNone;
            }
            int vsync = PerfEnvironment.EffectiveVsync() > 0 ? 1 : 0;
            string vsText = vsync > 0 ? PerfText.VsyncOnWord : PerfText.VsyncOffWord;
            var c = CultureInfo.InvariantCulture;
            if (recordedThisSession && saved.Count > 0)
            {
                Saved newest = saved[0];
                if (newest.Colony == colony && newest.Vsync == vsync)
                {
                    Saved before = Match(colony, vsync, 1);
                    return before != null
                        ? string.Format(c, PerfText.CompareRecorded, before.Date, Moved(newest.Rows, before.Rows))
                        : string.Format(c, PerfText.CompareRecordedNone, vsText);
                }
            }
            if (saved.Count == 0)
            {
                return PerfText.CompareNone;
            }
            Saved match = Match(colony, vsync, 0);
            if (match == null)
            {
                return string.Format(c, PerfText.CompareNoMatch, vsText);
            }
            if (!liveReady)
            {
                return string.Format(c, PerfText.CompareWaiting, match.Date);
            }
            return string.Format(c, PerfText.CompareNow, match.Date, Moved(liveRows, match.Rows));
        }

        private static string Moved(double[] now, double[] then)
        {
            int a = -1, b = -1;
            for (int r = 0; r < PerfFrame.RowCount; r++)
            {
                if (r == PerfFrame.RowSelf)
                {
                    continue;
                }
                double d = Math.Abs(now[r] - then[r]);
                if (d < 0.05)
                {
                    continue;
                }
                if (a < 0 || d > Math.Abs(now[a] - then[a]))
                {
                    b = a;
                    a = r;
                }
                else if (b < 0 || d > Math.Abs(now[b] - then[b]))
                {
                    b = r;
                }
            }
            if (a < 0)
            {
                return PerfText.CompareSame;
            }
            string s = Delta(a, now[a] - then[a]);
            return b >= 0 ? string.Format(PerfText.CompareTwo, s, Delta(b, now[b] - then[b])) : s;
        }

        private static string Delta(int row, double d)
        {
            return string.Format(CultureInfo.InvariantCulture, PerfText.CompareDelta, PerfText.FrameRow(row), d >= 0 ? "+" : "−", Math.Abs(d));
        }

        // ---- Slow readings ----

        private const int GcSlots = 61;
        private static readonly int[] gc0 = new int[GcSlots];
        private static readonly int[] gc2 = new int[GcSlots];
        private static int gcHead, gcFilled;
        private static float gcAge;

        private static void SampleGc(float dt)
        {
            gcAge += dt;
            if (gcAge < 1f)
            {
                return;
            }
            gcAge = 0f;
            gcHead = (gcHead + 1) % GcSlots;
            gc0[gcHead] = GC.CollectionCount(0);
            gc2[gcHead] = GC.MaxGeneration >= 2 ? GC.CollectionCount(2) : 0;
            if (gcFilled < GcSlots)
            {
                gcFilled++;
            }
        }

        /// <summary>Memory clean-ups over the last 60 s (false until 60 s are counted). Full: the runtime's full collections,
        /// where it has generations (Moono's .NET); the original player's collector has one kind only.</summary>
        public static bool CleanupsLastMinute(out int all, out int full, out bool generations)
        {
            generations = GC.MaxGeneration >= 2;
            all = full = 0;
            if (gcFilled < GcSlots)
            {
                return false;
            }
            int old = (gcHead + 1) % GcSlots;
            all = gc0[gcHead] - gc0[old];
            full = gc2[gcHead] - gc2[old];
            return true;
        }

        private static Process process;
        private static bool cpuFailed;
        private const int CpuSlots = 11;
        private static readonly double[] cpuAt = new double[CpuSlots];
        private static readonly double[] cpuUsed = new double[CpuSlots];
        private static int cpuHead = -1, cpuFilled;

        private static double CpuSeconds()
        {
            if (cpuFailed)
            {
                return -1;
            }
            try
            {
                if (process == null)
                {
                    process = Process.GetCurrentProcess();
                }
                return process.TotalProcessorTime.TotalSeconds;
            }
            catch (Exception)
            {
                cpuFailed = true;
                return -1;
            }
        }

        /// <summary>The game's processor time as a share of all logical cores over the last 10 s: -1 while measuring, -2 where
        /// the engine does not report it. Sampled once a second, only while the Frame tab shows.</summary>
        public static int ProcessorPercent()
        {
            double now = Time.realtimeSinceStartup;
            if (cpuHead >= 0 && now - cpuAt[cpuHead] > 3.0)
            {
                // The tab was not shown for a while: start again.
                cpuHead = -1;
                cpuFilled = 0;
            }
            if (cpuHead < 0 || now - cpuAt[cpuHead] >= 1.0)
            {
                double used = CpuSeconds();
                if (used < 0)
                {
                    return -2;
                }
                cpuHead = (cpuHead + 1) % CpuSlots;
                cpuAt[cpuHead] = now;
                cpuUsed[cpuHead] = used;
                if (cpuFilled < CpuSlots)
                {
                    cpuFilled++;
                }
            }
            if (cpuFilled < CpuSlots)
            {
                return -1;
            }
            int old = (cpuHead + 1) % CpuSlots;
            double span = cpuAt[cpuHead] - cpuAt[old];
            if (span <= 0)
            {
                return -1;
            }
            return (int)Math.Round(100.0 * (cpuUsed[cpuHead] - cpuUsed[old]) / (span * Math.Max(1, SystemInfo.processorCount)));
        }
    }
}
