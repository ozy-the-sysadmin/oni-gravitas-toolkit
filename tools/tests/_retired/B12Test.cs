// Batch 12 (2026-11-19): PerfMonitor fixes (scene-change close, McCore coexistence, polish). Run on ToolkitTest.sav.
// Steps (';'-separated); use B11bPerf for env/vsync/win/rows/text/clean/owners/menuquit/rec:
//   untimed              each timed entry: installed / left untimed (reason) / fallback name; the other owners on its method
//   counts               PerfCounts as shown, and the raw BuildingCompletes count with what the building rule left out
//   cats:<label>         bucket entries that are chores, with their category; written to %TEMP%\ToolkitProbe\b12cats_<label>.txt
//   catcmp:<a>:<b>       compares two cats files (same names must have the same category)
//   spike:<s>            live view: per-frame Monitor cost (frame boundary incl. rescan and refresh) for s seconds: max, p99, mean;
//                        and the rescan alone (boundary frames that did a rescan step)
//   report               the live report text (separators, untimed lines)
//   menu                 PauseScreen.TriggerQuitGame (Main Menu) with whatever is open
//   loadsave:<name>      LoadScreen.DoLoad of a ToolkitTest save (what the pause menu's Load does once a save is picked)
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using GravitasToolkit.Features;
using UnityEngine;

namespace ToolkitTests
{
    public static class B12Test
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly string SaveDir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) + "\\Klei\\OxygenNotIncluded\\save_files\\ToolkitTest\\";
        private static string F3(double v) => v.ToString("0.000", Inv);

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("B12 " + arg, o);
            PerfMonitor f = Kit.Feature("PerfMonitor") as PerfMonitor;
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                o.Append("> ").Append(step).Append('\n');
                string[] p = step.Split(':');
                IEnumerator e = null;
                switch (p[0])
                {
                    case "untimed": Untimed(o); break;
                    case "counts": Counts(o, r); break;
                    case "cats": Cats(p[1], o, r); break;
                    case "catcmp": CatCmp(p[1], p[2], o, r); break;
                    case "spike": e = Spike(f, float.Parse(p[1], Inv), o, r); break;
                    case "report":
                    {
                        PerfReport rep = f.mode.ToString() == "Live" ? PerfReport.Build(true, PerfCounts.Take()) : f.lastReport;
                        if (r.Require(rep != null, "a report exists")) o.Append(rep.ToText().Replace("\r", "")).Append('\n');
                        break;
                    }
                    case "menu": PauseScreen.TriggerQuitGame(); o.Append("  quitting to the main menu\n"); break;
                    case "record":
                        GravitasToolkit.Core.Options.Instance.PerfMonitorRecordSeconds = 120;
                        f.Record();
                        o.Append("  mode=").Append(f.mode).Append(" recording=").Append(PerfSession.Recording).Append('\n');
                        r.Check(f.mode.ToString() == "Recording", "recording");
                        break;
                    case "loadsave":
                    {
                        string path = SaveDir + p[1] + ".sav";
                        if (!r.Require(File.Exists(path), "save exists", path)) break;
                        LoadScreen.DoLoad(path);
                        o.Append("  loading ").Append(path).Append('\n');
                        break;
                    }
                    default: r.Check(false, "known step " + step); break;
                }
                if (e != null) yield return e;
            }
            r.Summary();
        }

        private static void Untimed(StringBuilder o)
        {
            for (int i = 0; i < PerfHooks.S.Length; i++)
            {
                PerfEntry e = PerfHooks.S[i];
                o.Append("  [").Append(i).Append("] ").Append(e.Name).Append(" installed=").Append(e.Installed)
                    .Append(e.SkipReason != null ? " UNTIMED: " + e.SkipReason : "").Append(e.Name != e.BaseName ? " (fallback for: " + e.BaseName + ")" : "").Append('\n');
            }
            o.Append("  McCore has patches: ").Append(Harmony.GetAllPatchedMethods().Any(m => Harmony.GetPatchInfo(m).Owners.Any(w => w.EndsWith(".McCore")))).Append('\n');
            foreach (MethodBase m in PerfHooks.patched)
            {
                Patches info = Harmony.GetPatchInfo(m);
                var others = info.Owners.Where(x => x != "GravitasToolkit.PerfMonitor.Timing").ToArray();
                if (others.Length == 0) continue;
                o.Append("  timed ").Append(m.DeclaringType?.Name).Append('.').Append(m.Name).Append(" also patched by ")
                    .Append(string.Join(", ", info.Prefixes.Concat(info.Postfixes).Concat(info.Transpilers).Concat(info.Finalizers)
                        .Where(x => x.owner != "GravitasToolkit.PerfMonitor.Timing").Select(x => x.owner + ":" + Kind(info, x)).ToArray())).Append('\n');
            }
        }

        private static string Kind(Patches info, Patch x) =>
            info.Prefixes.Contains(x) ? "prefix" : info.Postfixes.Contains(x) ? "postfix" : info.Transpilers.Contains(x) ? "transpiler" : "finalizer";

        private static void Counts(StringBuilder o, Report r)
        {
            PerfCounts c = PerfCounts.Take();
            o.Append("  shown: dupes=").Append(c.Duplicants).Append(" critters=").Append(c.CrittersAndRobots).Append(" plants=").Append(c.Plants)
                .Append(" buildings=").Append(c.Buildings).Append(" rooms=").Append(c.Rooms).Append(" loose=").Append(c.LooseItems)
                .Append(" pipes=").Append(c.PipeSegments).Append(" rails=").Append(c.RailSegments).Append(" worlds=").Append(c.Worlds).Append('\n');
            int raw = Components.BuildingCompletes.Count;
            var excluded = new Dictionary<string, int>();
            int kept = 0;
            foreach (BuildingComplete b in Components.BuildingCompletes.Items)
            {
                BuildingDef d = b != null ? b.Def : null;
                if (d == null) continue;
                string why = d.isUtility ? "utility" : (d.IsTilePiece || d.isKAnimTile) && d.BuildingComplete.GetComponent<Door>() == null ? "tile"
                    : d.BuildingComplete.GetComponent<Ladder>() != null && d.BuildingComplete.GetComponent<Assignable>() == null ? "ladder" : null;
                if (why == null) { kept++; continue; }
                string key = why + ":" + d.PrefabID;
                excluded.TryGetValue(key, out int n);
                excluded[key] = n + 1;
            }
            o.Append("  raw BuildingCompletes=").Append(raw).Append(" kept=").Append(kept).Append('\n');
            foreach (var kv in excluded.OrderByDescending(x => x.Value).Take(25)) o.Append("    excluded ").Append(kv.Key).Append(' ').Append(kv.Value).Append('\n');
            r.Equal(kept, c.Buildings, "shown building count follows the rule");
            r.Check(c.Buildings < raw, "tiles, wires and pipes left out", c.Buildings + " < " + raw);
            o.Append("  formatted: ").Append(GameUtil.GetStandardFloat(c.Buildings)).Append(" / ").Append(GameUtil.GetStandardFloat(64345)).Append('\n');
        }

        private static string CatsFile(string label) => Path.Combine(Path.GetTempPath(), "ToolkitProbe", "b12cats_" + label + ".txt");

        private static void Cats(string label, StringBuilder o, Report r)
        {
            var lines = new List<string>();
            foreach (PerfEntry e in PerfBuckets.Entries)
            {
                if (e.Name.IndexOf("Chore", StringComparison.OrdinalIgnoreCase) < 0) continue;
                lines.Add(e.Name + "\t" + PerfCat.Names[e.Category]);
            }
            lines.Sort(StringComparer.Ordinal);
            foreach (string l in lines) o.Append("  ").Append(l.Replace('\t', '=')).Append('\n');
            r.Check(lines.Count > 0, "chore entries found", lines.Count.ToString());
            r.Check(lines.Where(l => l.Contains("(errands")).All(l => l.EndsWith("\t" + PerfCat.Names[PerfCat.Duplicants])), "every errand entry (chores, chore driver) is under Duplicants");
            Directory.CreateDirectory(Path.GetDirectoryName(CatsFile(label)));
            File.WriteAllLines(CatsFile(label), lines.ToArray());
        }

        private static void CatCmp(string a, string b, StringBuilder o, Report r)
        {
            var da = File.ReadAllLines(CatsFile(a)).Select(l => l.Split('\t')).GroupBy(x => x[0]).ToDictionary(g => g.Key, g => string.Join("+", g.Select(x => x[1]).OrderBy(x => x).ToArray()));
            var db = File.ReadAllLines(CatsFile(b)).Select(l => l.Split('\t')).GroupBy(x => x[0]).ToDictionary(g => g.Key, g => string.Join("+", g.Select(x => x[1]).OrderBy(x => x).ToArray()));
            int same = 0, diff = 0;
            foreach (var kv in da)
            {
                if (!db.TryGetValue(kv.Key, out string cb)) continue;
                if (cb == kv.Value) same++;
                else { diff++; o.Append("  differs: ").Append(kv.Key).Append(' ').Append(kv.Value).Append(" / ").Append(cb).Append('\n'); }
            }
            o.Append("  common=").Append(same + diff).Append(" same=").Append(same).Append(" onlyA=").Append(da.Keys.Count(k => !db.ContainsKey(k))).Append(" onlyB=").Append(db.Keys.Count(k => !da.ContainsKey(k))).Append('\n');
            r.Check(diff == 0 && same > 0, "chore categories identical across runs");
        }

        private static IEnumerator Spike(PerfMonitor f, float seconds, StringBuilder o, Report r)
        {
            if (!r.Require(f.mode.ToString() == "Live" && PerfSession.Running, "live view open")) yield break;
            Kit.Unpause();
            SpeedControlScreen.Instance.SetSpeed(2);
            var all = new List<double>(4096);
            var rescanFrames = new List<double>(512);
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < seconds)
            {
                bool before = PerfSession.rescanning;
                yield return null;
                double ms = PerfSession.boundaryCostTicks / PerfSession.TicksPerMs;
                all.Add(ms);
                if (before || PerfSession.rescanning) rescanFrames.Add(ms);
            }
            all.Sort();
            rescanFrames.Sort();
            double mean = all.Average();
            o.Append("  boundary frames=").Append(all.Count).Append(" mean=").Append(F3(mean)).Append("ms p99=").Append(F3(all[(int)(all.Count * 0.99)]))
                .Append("ms max=").Append(F3(all[all.Count - 1])).Append("ms\n");
            if (rescanFrames.Count > 0)
                o.Append("  rescan frames=").Append(rescanFrames.Count).Append(" max=").Append(F3(rescanFrames[rescanFrames.Count - 1])).Append("ms median=")
                    .Append(F3(rescanFrames[rescanFrames.Count / 2])).Append("ms\n");
            PerfReport rep = PerfReport.Build(true, null);
            o.Append("  Monitor row: ").Append(F3(rep.MonitorMs)).Append(" ms/frame, most in one frame ").Append(F3(rep.Rows[PerfCat.Monitor].SpikeMs))
                .Append(" ms, wrappers=").Append(rep.Wrappers).Append('\n');
            r.Check(rescanFrames.Count == 0 || rescanFrames[rescanFrames.Count - 1] < 3.0, "no rescan frame above 3 ms",
                rescanFrames.Count > 0 ? F3(rescanFrames[rescanFrames.Count - 1]) : "none");
        }
    }
}
