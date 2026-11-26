using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.PerfMonitor
{
    /// <summary>The groups of the Colony tab's "What costs the most" list.</summary>
    internal static class PerfGroups
    {
        public const int Duplicants = 0, Critters = 1, Plants = 2, Loose = 3, Storage = 4, Pipes = 5, Rails = 6, Power = 7,
            Automation = 8, Rockets = 9, Rooms = 10, Doors = 11, Buildings = 12, Paths = 13, Sim = 14, Anim = 15, World = 16,
            Other = 17, Drawing = 18, Self = 19, Count = 20;

        /// <summary>Groups of things the player has and could have fewer of (an estimate of the gain is shown for these).</summary>
        public static bool Removable(int g) => g <= Buildings;

        /// <summary>Groups whose "if all gone" estimate is shown: not Duplicants (validated in game: removing them gives more
        /// than their own work, as their animations, drawing and path finding are in other rows).</summary>
        public static bool GainShown(int g) => Removable(g) && g != Duplicants;

        /// <summary>Rows that are not split by what the colony has (shown last, in a fixed order).</summary>
        public static bool Remainder(int g) => g >= Anim;
    }

    /// <summary>One group's measured cost.</summary>
    internal sealed class PerfGroupCost
    {
        public int Id;
        public double Ms, SimMs, FrameMs;
        public int Count = -1;
        public double GainFps = -1;
        public readonly List<PerfPart> Parts = new List<PerfPart>();
    }

    internal sealed class PerfPart
    {
        public string Name;
        public string Mod;
        public double Ms;
    }

    /// <summary>The result of one measuring pass.</summary>
    internal sealed class PerfScanResult
    {
        public float At;
        public object Colony;
        public double Seconds;
        public double FrameMs;
        public double Fps;
        public double SpeedReached;
        public double KeepUp;
        public int Speed;
        public bool SpeedChanged;
        public bool HeldByWork;
        public double HeldScreenShare;
        public int Vsync;
        public double SimMsTotal;
        public double SumMs;
        public int Wrapped;
        public double WrapNs;
        public string NotTimed = "";
        public bool GapPipes;
        public double BuildMs;
        /// <summary>Stutters and freezes by cause during the pass (the simulation wait is named while the timers run).</summary>
        public readonly int[] Causes = new int[PerfHitches.CauseCount];
        public readonly PerfGroupCost[] Groups = new PerfGroupCost[PerfGroups.Count];
        public readonly Dictionary<string, double> Mods = new Dictionary<string, double>();
        public PerfColonyCounts Counts;

        /// <summary>
        /// The frame rate if a share of a group's own measured work were gone and everything else stayed the same: one frame
        /// minus that work. Checked in game (McBench copy, Moono, speed 3): removing all critters gave +10 to +15 fps where
        /// this gave +12; removing half the Duplicants gave +9 to +12 where it gave +7 (their animations, drawing and path
        /// finding are counted in other rows), so no figure is shown for Duplicants.
        /// </summary>
        public double FpsWithout(PerfGroupCost g, double share)
        {
            double f = FrameMs - g.Ms * share;
            return f > 0.05 ? 1000.0 / f : -1;
        }
    }
    /// <summary>
    /// The Colony tab's measuring pass, on request only ("Measure"): puts timing wrappers on the game's update buckets and
    /// lets the Frame tab's timers (with their finer parts) run, counts 20 s of play, sorts every measured millisecond into a
    /// group, then takes the wrappers out. Nothing of it runs before the player asks or after the result is in, so the cost
    /// with the window closed does not change. Timing is pass-through only: the same game work runs in the same order.
    /// </summary>
    internal static class PerfScan
    {
        public enum Phase { Idle, Preparing, Measuring }

        public const float Seconds = 20f;
        private const double WrapBudgetMs = 1.0;
        private const float PrepareTimeout = 20f;

        public static Phase State { get; private set; }
        public static float Counted { get; private set; }
        public static PerfScanResult Result { get; private set; }
        public static string Problem { get; private set; }

        /// <summary>Tests: a pass's own cost per frame while it counted (feature + timers + wrappers), ms.</summary>
        public static double LastPassOwnMs;

        /// <summary>Tests: the longest single frame of the pass's own work (wrapping, calibration, the result), ms.</summary>
        public static double WorstTickMs;

        public static bool Busy => State != Phase.Idle;
        public static bool NeedsTimers => State != Phase.Idle;
        public static bool WantsCounting => State == Phase.Measuring && PerfTrack.InColony && (!PerfTrack.Paused || TestCountWhilePaused);

        /// <summary>Tests only: count while paused (the exactness check runs game ticks inside one paused frame).</summary>
        public static bool TestCountWhilePaused { get; set; }

        private static float prepTime;
        private static bool calibrated;
        private static PerfColonyCounts counts;
        private static object colony;
        private static double gameAtLast = -1;
        private static double gameAdvanced;
        private static long heldWork, heldScreen, heldFrames;
        private static int speedAtStart;
        private static bool speedChanged;
        private static bool countedLast;
        private static readonly int[] causeStart = new int[PerfHitches.CauseCount];

        /// <summary>Starts a pass (the "Measure" button). Does nothing outside a colony or while one runs.</summary>
        public static void Start()
        {
            if (!PerfTrack.InColony || Busy)
            {
                return;
            }
            if (PerfFrame.DisabledReason != null)
            {
                Problem = PerfText.ScanMcCore;
                return;
            }
            Problem = null;
            counts = PerfColonyCounts.Take();
            colony = Game.Instance;
            PerfBuckets.Begin();
            prepTime = 0f;
            Counted = 0f;
            WorstTickMs = 0;
            State = Phase.Preparing;
            Log.Info("PerfMonitor: measuring pass started");
        }

        /// <summary>A load began or the colony went away: the pass stops and the wrappers come out now.</summary>
        public static void OnLoadBegan()
        {
            if (State != Phase.Idle)
            {
                Stop("a load began");
            }
            if (Result != null && !ReferenceEquals(Result.Colony, Game.Instance))
            {
                Result = null;
            }
        }

        public static void Shutdown()
        {
            if (State != Phase.Idle)
            {
                Stop("the option was switched off");
            }
        }

        private static void Stop(string why)
        {
            PerfBuckets.UnwrapAll();
            PerfBuckets.Clear();
            PerfFrame.ScanAcc = null;
            State = Phase.Idle;
            Log.Info("PerfMonitor: measuring pass stopped: " + why);
        }

        /// <summary>Once a frame from the feature's callback, after <see cref="PerfFrame.Tick"/>.</summary>
        public static void Tick(float dt)
        {
            if (State == Phase.Idle)
            {
                return;
            }
            long t0 = Stopwatch.GetTimestamp();
            try
            {
                if (!PerfTrack.InColony || !ReferenceEquals(colony, Game.Instance))
                {
                    Stop("the colony was closed");
                    return;
                }
                if (State == Phase.Preparing)
                {
                    Prepare(dt);
                }
                else
                {
                    Measure(dt);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PerfMonitor.Scan", e);
                Problem = PerfText.ScanFailed;
                Stop("error: " + e.GetType().Name);
            }
            finally
            {
                double ms = (Stopwatch.GetTimestamp() - t0) / PerfFrame.TicksPerMs;
                if (ms > WorstTickMs) WorstTickMs = ms;
            }
        }

        private static void Prepare(float dt)
        {
            prepTime += dt;
            if (PerfFrame.DisabledReason != null)
            {
                Problem = PerfText.ScanMcCore;
                Stop("timers not available");
                return;
            }
            if (prepTime > PrepareTimeout)
            {
                Problem = PerfText.ScanFailed;
                Stop("timers did not start");
                return;
            }
            long deadline = Stopwatch.GetTimestamp() + (long)(WrapBudgetMs * PerfFrame.TicksPerMs);
            if (!PerfBuckets.WrapStep(deadline))
            {
                return;
            }
            if (!calibrated)
            {
                calibrated = PerfFrame.CalibrateWrap();
                return;
            }
            if (!PerfFrame.Live)
            {
                return;
            }
            PerfBuckets.ClearTimes();
            PerfFrame.ScanAcc = new PerfFrame.Acc();
            gameAtLast = -1;
            gameAdvanced = 0;
            heldWork = heldScreen = heldFrames = 0;
            speedAtStart = PerfTrack.Speed;
            speedChanged = false;
            countedLast = false;
            Array.Copy(PerfHitches.CauseTimes, causeStart, PerfHitches.CauseCount);
            State = Phase.Measuring;
            Log.Info("PerfMonitor: measuring: " + PerfBuckets.Wrapped.Count + " buckets wrapped in " + prepTime.ToString("F2", CultureInfo.InvariantCulture) + " s");
        }

        private static void Measure(float dt)
        {
            // The frame that just ended was counted if counting was on at its start (PerfFrame books it the same way).
            double game = GameSeconds();
            if (countedLast)
            {
                Counted += dt;
                if (gameAtLast >= 0 && game >= gameAtLast)
                {
                    gameAdvanced += game - gameAtLast;
                }
                heldFrames++;
                if (PerfTrack.Held == PerfHeld.Work) heldWork++;
                else if (PerfTrack.Held == PerfHeld.Screen) heldScreen++;
                if (PerfTrack.Speed != speedAtStart) speedChanged = true;
            }
            gameAtLast = game;
            countedLast = PerfFrame.Counting;
            if (Counted >= Seconds)
            {
                Finish();
            }
        }

        private static double GameSeconds()
        {
            try
            {
                GameClock c = GameClock.Instance;
                return c.GetCycle() * 600.0 + c.GetTimeSinceStartOfCycle();
            }
            catch (Exception)
            {
                return -1;
            }
        }

        private static void Finish()
        {
            PerfFrame.Acc acc = PerfFrame.ScanAcc;
            PerfFrame.ScanAcc = null;
            PerfBuckets.UnwrapAll();
            long b0 = Stopwatch.GetTimestamp();
            var r = Build(acc);
            r.BuildMs = (Stopwatch.GetTimestamp() - b0) / PerfFrame.TicksPerMs;
            PerfBuckets.Clear();
            State = Phase.Idle;
            Result = r;
            Log.Info("PerfMonitor: measuring pass done: " + Describe(r));
        }

        private static PerfScanResult Build(PerfFrame.Acc a)
        {
            var r = new PerfScanResult
            {
                At = Time.realtimeSinceStartup,
                Colony = colony,
                Counts = counts,
                Speed = speedAtStart,
                SpeedChanged = speedChanged,
                Vsync = PerfEnvironment.EffectiveVsync(),
                Wrapped = PerfBuckets.Wrapped.Count,
                WrapNs = PerfFrame.WrapPairTicks / PerfFrame.TicksPerMs * 1e6,
            };
            for (int g = 0; g < PerfGroups.Count; g++)
            {
                r.Groups[g] = new PerfGroupCost { Id = g };
            }
            if (a == null || a.Frames <= 0)
            {
                return r;
            }
            double k = 1.0 / (a.Frames * PerfFrame.TicksPerMs);
            r.FrameMs = a.FrameTicks * k;
            r.Fps = 1000.0 / r.FrameMs;
            r.Seconds = a.FrameTicks / Stopwatch.Frequency;
            r.SpeedReached = r.Seconds > 0 ? gameAdvanced / r.Seconds : 0;
            r.KeepUp = speedAtStart > 0 ? r.SpeedReached / speedAtStart : 0;
            r.HeldByWork = heldFrames > 0 && heldWork >= heldFrames * 0.8;
            r.HeldScreenShare = heldFrames > 0 ? heldScreen / (double)heldFrames : 0;

            var parts = new Dictionary<string, PerfPart>[PerfGroups.Count];
            for (int g = 0; g < PerfGroups.Count; g++)
            {
                parts[g] = new Dictionary<string, PerfPart>();
            }
            void Add(int g, string name, string mod, double ms, bool sim)
            {
                if (ms <= 0)
                {
                    return;
                }
                PerfGroupCost gc = r.Groups[g];
                gc.Ms += ms;
                if (sim) gc.SimMs += ms; else gc.FrameMs += ms;
                string key = name + "|" + mod;
                if (!parts[g].TryGetValue(key, out PerfPart p))
                {
                    p = new PerfPart { Name = name, Mod = mod };
                    parts[g][key] = p;
                }
                p.Ms += ms;
                if (mod != null)
                {
                    r.Mods.TryGetValue(mod, out double m);
                    r.Mods[mod] = m + ms;
                }
            }

            // Bucket wrappers: each bucket's time split by the owners of its sampled entries.
            foreach (PerfTimedBucket w in PerfBuckets.Wrapped)
            {
                if (w.Ticks <= 0 || w.Info == null)
                {
                    continue;
                }
                double ms = w.Ticks * k;
                bool sim = PerfFrame.SimSlot(w.Slot);
                float total = 0f;
                foreach (float x in w.Info.Weights) total += x;
                if (total <= 0f)
                {
                    Add(PerfGroups.Other, w.Info.Name, w.Info.Mod, ms, sim);
                    continue;
                }
                for (int g = 0; g < PerfGroups.Count; g++)
                {
                    if (w.Info.Weights[g] > 0f)
                    {
                        Add(g, w.Info.Name, w.Info.Mod, ms * w.Info.Weights[g] / total, sim);
                    }
                }
            }

            // The timed methods.
            double S(int s) => Math.Max(0, a.Self[s] * k);
            void Slot(int s, int g, string name) => Add(g, name, null, S(s), PerfFrame.SimSlot(s));
            Slot(PerfFrame.SPipeFlow, PerfGroups.Pipes, PerfFrame.GapPipes ? PerfText.PartPipeRailGap : PerfText.PartPipeFlow);
            Slot(PerfFrame.SPipeHeat, PerfGroups.Pipes, PerfText.PartPipeHeat);
            Slot(PerfFrame.SPipeGerms, PerfGroups.Pipes, PerfText.PartPipeGerms);
            Slot(PerfFrame.SPipeDraw, PerfGroups.Pipes, PerfText.PartPipeDraw);
            Slot(PerfFrame.SRailFlow, PerfGroups.Rails, PerfText.PartRailFlow);
            Slot(PerfFrame.SRailDraw, PerfGroups.Rails, PerfText.PartRailDraw);
            Slot(PerfFrame.SPowerSim, PerfGroups.Power, PerfText.PartPowerSim);
            Slot(PerfFrame.SPowerFrame, PerfGroups.Power, PerfText.PartPowerFrame);
            Slot(PerfFrame.SLogic, PerfGroups.Automation, PerfText.PartLogic);
            Slot(PerfFrame.SNavGrid, PerfGroups.Paths, PerfText.PartNavGrid);
            Slot(PerfFrame.SPathFrame, PerfGroups.Paths, PerfText.PartPathFrame);
            Slot(PerfFrame.SPathProbe, PerfGroups.Paths, PerfText.PartPathProbe);
            Slot(PerfFrame.SMoveTrack, PerfGroups.Paths, PerfText.PartMoveTrack);
            Slot(PerfFrame.SSimApply, PerfGroups.Sim, PerfText.PartSimApply);
            Slot(PerfFrame.SWait, PerfGroups.Sim, PerfText.PartWait);
            Slot(PerfFrame.SBrainDupe, PerfGroups.Duplicants, PerfText.PartBrainDupe);
            Slot(PerfFrame.SBrainCritter, PerfGroups.Critters, PerfText.PartBrainCritter);
            Slot(PerfFrame.SPlantAbsorb, PerfGroups.Plants, PerfText.PartPlantAbsorb);
            Slot(PerfFrame.SFetch, PerfGroups.Storage, PerfText.PartFetch);
            Slot(PerfFrame.SAccum, PerfGroups.Other, PerfText.PartAccum);
            Slot(PerfFrame.SUpdate, PerfGroups.Other, PerfText.PartGameUpdate);
            Slot(PerfFrame.SLate, PerfGroups.Other, PerfText.PartLateUpdate);
            for (int s = 0; s < 5; s++) Slot(PerfFrame.SSim0 + s, PerfGroups.Other, PerfText.PartScheduler);
            for (int s = 0; s < 3; s++) Slot(PerfFrame.SRender0 + s, PerfGroups.Other, PerfText.PartScheduler);
            Slot(PerfFrame.SAnim, PerfGroups.Anim, PerfText.PartAnim);
            Slot(PerfFrame.SWorld, PerfGroups.World, PerfText.PartWorld);
            double self = (a.Overhead + a.Ui) * k;
            Add(PerfGroups.Self, PerfText.PartSelf, null, self, false);
            double known = 0;
            for (int g = 0; g < PerfGroups.Count; g++) known += r.Groups[g].Ms;
            Add(PerfGroups.Drawing, PerfText.PartDrawing, null, Math.Max(0, r.FrameMs - known), false);
            LastPassOwnMs = self;

            for (int g = 0; g < PerfGroups.Count; g++)
            {
                PerfGroupCost gc = r.Groups[g];
                r.SumMs += gc.Ms;
                r.SimMsTotal += gc.SimMs;
                gc.Parts.AddRange(parts[g].Values);
                gc.Parts.Sort((x, y) => y.Ms.CompareTo(x.Ms));
                gc.Count = CountFor(g, counts);
            }
            for (int g = 0; g < PerfGroups.Count; g++)
            {
                PerfGroupCost gc = r.Groups[g];
                if (PerfGroups.GainShown(g) && r.HeldByWork && gc.Ms > 0)
                {
                    double without = r.FpsWithout(gc, 1.0);
                    gc.GainFps = without > 0 ? Math.Max(0, without - r.Fps) : -1;
                }
            }
            var missing = new List<string>();
            for (int t = PerfFrame.FirstPart; PerfFrame.TargetCount > t; t++)
            {
                string tn = PerfFrame.TargetName(t);
                if (PerfFrame.Timed(t)) continue;
                if (PerfFrame.GapPipes && (tn == "ConduitFlow.Sim200ms" || tn == "SolidConduitFlow.Sim200ms")) continue;
                if (PerfFrame.GapLogic && tn == "LogicCircuitManager.RenderEveryTick") continue;
                missing.Add(tn);
            }
            r.NotTimed = string.Join(", ", missing.ToArray());
            r.GapPipes = PerfFrame.GapPipes;
            for (int c = 0; c < PerfHitches.CauseCount; c++) r.Causes[c] = Math.Max(0, PerfHitches.CauseTimes[c] - causeStart[c]);
            return r;
        }

        private static int CountFor(int g, PerfColonyCounts c)
        {
            switch (g)
            {
                case PerfGroups.Duplicants: return c.Duplicants;
                case PerfGroups.Critters: return c.Critters;
                case PerfGroups.Plants: return c.Plants;
                case PerfGroups.Loose: return c.LooseItems;
                case PerfGroups.Storage: return c.StorageBuildings;
                case PerfGroups.Pipes: return c.Pipes;
                case PerfGroups.Rails: return c.Rails;
                case PerfGroups.Power: return c.Wires;
                case PerfGroups.Automation: return c.LogicWires;
                case PerfGroups.Rockets: return c.Rockets;
                case PerfGroups.Rooms: return c.Rooms;
                case PerfGroups.Doors: return c.Doors;
                case PerfGroups.Buildings: return c.Buildings;
                case PerfGroups.Paths: return c.Duplicants >= 0 && c.Critters >= 0 ? c.Duplicants + c.Critters : -1;
                default: return -1;
            }
        }

        /// <summary>Whether the group's count is a number of the things whose cost it is (a cost "each" is shown).</summary>
        public static bool PerUnit(int g)
        {
            switch (g)
            {
                case PerfGroups.Duplicants:
                case PerfGroups.Critters:
                case PerfGroups.Plants:
                case PerfGroups.Loose:
                case PerfGroups.Pipes:
                case PerfGroups.Rails:
                case PerfGroups.Doors:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>The log line and the tests' reading of a result.</summary>
        public static string Describe(PerfScanResult r)
        {
            if (r == null)
            {
                return "none";
            }
            var c = CultureInfo.InvariantCulture;
            var sb = new System.Text.StringBuilder();
            sb.AppendFormat(c, "build={14:F2}ms worstTick={15:F2}ms frame={0:F3}ms fps={1:F1} sum={2:F3}ms seconds={3:F1} speed={4} reached={5:F2} keepUp={6:F3} heldByWork={7} screenShare={8:F2} vsync={9} simMs={10:F3} wrapped={11} wrapNs={12:F1} notTimed=[{13}]\n",
                r.FrameMs, r.Fps, r.SumMs, r.Seconds, r.Speed, r.SpeedReached, r.KeepUp, r.HeldByWork, r.HeldScreenShare, r.Vsync, r.SimMsTotal, r.Wrapped, r.WrapNs, r.NotTimed, r.BuildMs, WorstTickMs);
            for (int g = 0; g < PerfGroups.Count; g++)
            {
                PerfGroupCost gc = r.Groups[g];
                sb.AppendFormat(c, "  G{0} {1}: {2:F3}ms (sim {3:F3}, frame {4:F3}) count={5} gain={6:F1} top:", g, PerfText.GroupNameEnglish(g), gc.Ms, gc.SimMs, gc.FrameMs, gc.Count, gc.GainFps);
                for (int i = 0; i < gc.Parts.Count && i < 8; i++)
                {
                    sb.AppendFormat(c, " [{0}{1} {2:F3}]", gc.Parts[i].Name, gc.Parts[i].Mod != null ? " (" + gc.Parts[i].Mod + ")" : "", gc.Parts[i].Ms);
                }
                sb.Append('\n');
            }
            foreach (var kv in r.Mods)
            {
                sb.AppendFormat(c, "  mod {0}: {1:F3}ms\n", kv.Key, kv.Value);
            }
            return sb.ToString();
        }
    }
}
