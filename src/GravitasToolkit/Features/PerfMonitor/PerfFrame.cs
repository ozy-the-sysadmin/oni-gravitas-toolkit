using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.PerfMonitor
{
    /// <summary>
    /// The Frame tab's timers: where the time of each frame goes, from pass-through Harmony prefixes and postfixes on a
    /// few large game methods that each run once or a few dozen times a frame. A timer only reads the clock; it never skips,
    /// replaces or changes a method, its arguments or its result.
    ///
    /// Timed (each one fails soft on its own; a method that is not timed leaves its time in "the rest of the frame"):
    /// Game.Update; StateMachineUpdater.BucketGroup.AdvanceOneSubTick (each update rate's buckets, inside Game.Update for
    /// the simulation rates and inside Game.LateUpdate for the render rates); Sim.HandleMessage(SimMessageHashes, int,
    /// byte[]) (the game's call that waits for the simulation step, from Game.StepTheSim); Game.LateUpdate; Global.Update
    /// and Global.LateUpdate (input, animation events, animations); World.LateUpdate and PropertyTextures.LateUpdate.
    /// None of them is a method a Moono tweak guards (checked against Moono's own list at run time when it can be read: a
    /// guarded method would make that tweak step aside), and a method another mod already patches is left alone.
    ///
    /// Timers exist only while needed: they are patched in (one method a frame) the first time the window shows the Frame or
    /// Hitches tab in a colony, or a recording starts; they stop timing at once when no longer needed and are taken out 20 s
    /// later (one method a frame). Times are exclusive (nested timed calls taken out) and the timers' own cost, measured by
    /// a calibration when they go in, is taken out of each row and shown on its own row, so the rows add up to the frame.
    /// The frame is the time between two runs of Gravitas Toolkit's per-frame callback (Stopwatch).
    /// </summary>
    internal static class PerfFrame
    {
        // Slots: what each timer books into.
        public const int SUpdate = 0;
        public const int SSim0 = 1; // 1..5: simulation update rates (every tick, 33 ms, 200 ms, 1 s, 4 s)
        public const int SWait = 6;
        public const int SLate = 7;
        public const int SRender0 = 8; // 8..10: render rates (every frame, 200 ms, 1 s)
        public const int SAnim = 11;
        public const int SWorld = 12;
        /// <summary>Slots the Frame tab shows. The ones after it are finer parts used by the Colony tab's measurement; on the
        /// Frame tab their time is given back to the slot of the timed call they ran inside.</summary>
        public const int TabSlots = 13;
        public const int SPipeFlow = 13, SPipeHeat = 14, SPipeGerms = 15, SPipeDraw = 16, SRailFlow = 17, SRailDraw = 18,
            SPowerSim = 19, SPowerFrame = 20, SLogic = 21, SNavGrid = 22, SPathProbe = 23, SMoveTrack = 24, SSimApply = 25,
            SBrainDupe = 26, SBrainCritter = 27, SPlantAbsorb = 28, SFetch = 29, SAccum = 30, SPathFrame = 31;
        public const int Slots = 32;

        /// <summary>Whether a slot's work follows the game clock (it runs per game second, so its share of a frame shrinks
        /// as the frame rate rises) rather than once per frame.</summary>
        public static bool SimSlot(int s)
        {
            switch (s)
            {
                case SSim0: case SSim0 + 1: case SSim0 + 2: case SSim0 + 3: case SSim0 + 4:
                case SWait: case SPipeFlow: case SPipeHeat: case SPipeGerms: case SRailFlow: case SPowerSim: case SNavGrid:
                case SSimApply: case SPlantAbsorb: case SAccum:
                    return true;
                default:
                    return false;
            }
        }

        // Rows as the tab shows them.
        public const int RowGame = 0, RowWait = 1, RowLate = 2, RowAnim = 3, RowWorld = 4, RowRest = 5, RowSelf = 6, RowCount = 7;
        public const int SubCount = 6;

        private const string HarmonyId = "GravitasToolkit.PerfMonitor.Timing";
        private const int MaxDepth = 16;
        private const float BucketSeconds = 0.5f;
        private const int BucketCount = 20;
        public const float ReadySeconds = 5f;
        private const float UnpatchAfter = 20f;
        private const int CalCalls = 1000;

        /// <summary>Timers time while true; otherwise every installed timer is a pass-through.</summary>
        public static bool Live;
        private static int mainThread = -1;
        public static readonly double TicksPerMs = Stopwatch.Frequency / 1000.0;

        // ---- The hot path ----

        private static readonly long[] stackStart = new long[MaxDepth];
        private static readonly long[] stackChild = new long[MaxDepth];
        // The part of the direct children's timer cost that falls outside their measured span (it lands in this scope).
        private static readonly double[] stackOut = new double[MaxDepth];
        // Time of finer parts (slots after TabSlots, bucket wrappers) inside this scope, given back to it on the Frame tab.
        private static readonly double[] stackCredit = new double[MaxDepth];
        private static int depth;

        // This frame: true exclusive time per slot (timer cost taken out), the Frame tab's view (finer parts given back to
        // the slot they ran inside), calls, and the cost of all timers (one timed call = PairTicks, a wrapper WrapPairTicks).
        private static readonly double[] fSelf = new double[Slots];
        private static readonly double[] fTab = new double[Slots];
        private static readonly int[] fCalls = new int[Slots];
        private static double fOver;
        private static int fWrapCalls;

        /// <summary>The Colony tab's measuring pass is counting this frame: bucket wrappers time their calls.</summary>
        public static bool Counting;
        private static bool countingFrame;

        /// <summary>The measuring pass's sums (booked for frames that were counted from start to end), or null.</summary>
        public static Acc ScanAcc;

        /// <summary>Cost of one wrapped bucket call and the part of it inside the measured span (Stopwatch ticks).</summary>
        public static double WrapPairTicks, WrapInnerTicks;

        private static int waitFrameA = -1, waitFrameB = -1;
        private static long waitA, waitB;
        private static int liveSinceFrame = int.MaxValue;

        private static long calIncl;
        private static int calCount;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int Push()
        {
            if (!Live || Environment.CurrentManagedThreadId != mainThread)
            {
                return 0;
            }
            int d = depth;
            if (d >= MaxDepth)
            {
                return 0;
            }
            stackChild[d] = 0;
            stackOut[d] = 0;
            stackCredit[d] = 0;
            depth = d + 1;
            stackStart[d] = Stopwatch.GetTimestamp();
            return d + 1;
        }

        /// <summary>Closes a scope: its exclusive time (children and the timers' own cost taken out). Returns the depth
        /// index of the closed scope, or -1 when nothing was closed.</summary>
        private static int Close(int state, double pair, double inner, out double self, out double credit)
        {
            long now = Stopwatch.GetTimestamp();
            self = credit = 0;
            if (state != depth)
            {
                // A scope inside did not close (an exception skipped its postfix): drop it.
                if (state > depth)
                {
                    return -1;
                }
                depth = state;
            }
            int d = state - 1;
            depth = d;
            long incl = now - stackStart[d];
            if (d > 0)
            {
                stackChild[d - 1] += incl;
                stackOut[d - 1] += pair - inner;
            }
            self = incl - stackChild[d] - inner - stackOut[d];
            credit = stackCredit[d];
            fOver += pair;
            return d;
        }

        private static void Pop(int state, int slot)
        {
            if (state <= 0)
            {
                return;
            }
            if (slot < 0)
            {
                // Calibration: only the inclusive time of an empty patched method.
                long now = Stopwatch.GetTimestamp();
                if (state == depth)
                {
                    depth = state - 1;
                    calIncl += now - stackStart[state - 1];
                    calCount++;
                }
                return;
            }
            int d = Close(state, PairTicks, InnerTicks, out double self, out double credit);
            if (d < 0)
            {
                return;
            }
            fSelf[slot] += self;
            fCalls[slot]++;
            if (slot < TabSlots)
            {
                fTab[slot] += self + credit;
            }
            else if (d > 0)
            {
                stackCredit[d - 1] += self + credit;
            }
            if (slot == SWait)
            {
                int f = Time.frameCount;
                if (f == waitFrameA)
                {
                    waitA += (long)self;
                }
                else
                {
                    waitFrameB = waitFrameA;
                    waitB = waitA;
                    waitFrameA = f;
                    waitA = (long)self;
                }
            }
        }

        private static void PreUpdate(out int __state) { __state = Push(); }
        private static void PostUpdate(int __state) { Pop(__state, SUpdate); }
        private static void PreGroup(out int __state) { __state = Push(); }
        private static void PostGroup(int __state, StateMachineUpdater.BucketGroup __instance)
        {
            if (__state > 0)
            {
                Pop(__state, RateSlot(__instance.updateRate));
            }
        }
        private static void PreWait(out int __state) { __state = Push(); }
        private static void PostWait(int __state) { Pop(__state, SWait); }
        private static void PreLate(out int __state) { __state = Push(); }
        private static void PostLate(int __state) { Pop(__state, SLate); }
        private static void PreAnim(out int __state) { __state = Push(); }
        private static void PostAnim(int __state) { Pop(__state, SAnim); }
        private static void PreWorld(out int __state) { __state = Push(); }
        private static void PostWorld(int __state) { Pop(__state, SWorld); }
        private static void PreCal(out int __state) { __state = Push(); }
        private static void PostCal(int __state) { Pop(__state, -1); }

        // The finer parts (one prefix for all; the postfix names the slot).
        private static void PrePart(out int __state) { __state = Push(); }
        private static void PostPipeFlow(int __state) { Pop(__state, SPipeFlow); }
        private static void PostPipeHeat(int __state) { Pop(__state, SPipeHeat); }
        private static void PostPipeGerms(int __state) { Pop(__state, SPipeGerms); if (GapPipes) OpenGap(SPipeFlow); }
        private static void PostPipeDraw(int __state) { Pop(__state, SPipeDraw); }
        private static void PostRailFlow(int __state) { Pop(__state, SRailFlow); }
        private static void PostRailDraw(int __state) { Pop(__state, SRailDraw); }
        private static void PostPowerSim(int __state) { Pop(__state, SPowerSim); }
        private static void PostPowerFrame(int __state) { Pop(__state, SPowerFrame); if (GapLogic) OpenGap(SLogic); }
        private static void PreAccum(out int __state) { CloseGap(SPipeFlow); __state = Push(); }
        private static void PreRailTick(out int __state) { CloseGap(SLogic); __state = Push(); }

        // ---- Gaps: where a method cannot be patched under Moono (a tweak relies on it), the time between the timed calls
        // just before and just after it in the same caller, when nothing else runs there (Game.UnsafeSim200ms: the germs in
        // pipes, then the gas, liquid and rail flows, then the flow meters; Game.Update: circuits, then automation, then rails).

        /// <summary>Gas, liquid and rail flow measured as one gap (their own methods not timed).</summary>
        public static bool GapPipes;
        /// <summary>Automation measured as the gap between circuits and rails in Game.Update.</summary>
        public static bool GapLogic;
        private static long gapStart;
        private static int gapDepth = -1, gapSlot, gapFrame;

        private static void OpenGap(int slot)
        {
            if (!Live || Environment.CurrentManagedThreadId != mainThread)
            {
                return;
            }
            gapDepth = depth;
            gapSlot = slot;
            gapFrame = Time.frameCount;
            gapStart = Stopwatch.GetTimestamp();
        }

        private static void CloseGap(int slot)
        {
            long now = Stopwatch.GetTimestamp();
            int d = gapDepth;
            gapDepth = -1;
            if (d < 1 || gapSlot != slot || depth != d || !Live || Time.frameCount != gapFrame || Environment.CurrentManagedThreadId != mainThread)
            {
                return;
            }
            double t = now - gapStart;
            fSelf[slot] += t;
            fCalls[slot]++;
            // The caller's own time does not include it; on the Frame tab it stays with the caller.
            stackChild[d - 1] += (long)t;
            stackCredit[d - 1] += t;
        }
        private static void PostLogic(int __state) { Pop(__state, SLogic); }
        private static void PostNavGrid(int __state) { Pop(__state, SNavGrid); }
        private static void PostPathFrame(int __state) { Pop(__state, SPathFrame); }
        private static void PostPathProbe(int __state) { Pop(__state, SPathProbe); }
        private static void PostMoveTrack(int __state) { Pop(__state, SMoveTrack); }
        private static void PostSimApply(int __state) { Pop(__state, SSimApply); }
        private static void PostPlantAbsorb(int __state) { Pop(__state, SPlantAbsorb); }
        private static void PostFetch(int __state) { Pop(__state, SFetch); }
        private static void PostAccum(int __state) { Pop(__state, SAccum); }
        private static void PostBrain(int __state, object __instance)
        {
            if (__state > 0)
            {
                Pop(__state, IsCritterBrains(__instance) ? SBrainCritter : SBrainDupe);
            }
        }

        private static Type critterBrainsType, dupeBrainsType;

        /// <summary>BrainScheduler's groups: one for Duplicants, one for critters (their class names say which).</summary>
        private static bool IsCritterBrains(object group)
        {
            Type t = group?.GetType();
            if (t == null || t == dupeBrainsType)
            {
                return false;
            }
            if (t == critterBrainsType)
            {
                return true;
            }
            bool critter = t.Name.IndexOf("Creature", StringComparison.Ordinal) >= 0 || t.Name.IndexOf("Critter", StringComparison.Ordinal) >= 0;
            if (critter)
            {
                critterBrainsType = t;
            }
            else
            {
                dupeBrainsType = t;
            }
            return critter;
        }

        // ---- Bucket wrappers (PerfBuckets) ----

        /// <summary>Opens a wrapper's scope (0: not timed).</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static int PushWrap() => Counting ? Push() : 0;

        /// <summary>Closes a wrapper's scope and books its exclusive time into the wrapper.</summary>
        internal static void PopWrap(int state, PerfTimedBucket w)
        {
            if (state <= 0)
            {
                return;
            }
            if (w.Calibration)
            {
                long now = Stopwatch.GetTimestamp();
                if (state == depth)
                {
                    depth = state - 1;
                    calIncl += now - stackStart[state - 1];
                    calCount++;
                }
                return;
            }
            int d = Close(state, WrapPairTicks, WrapInnerTicks, out double self, out double credit);
            if (d < 0)
            {
                return;
            }
            w.Ticks += self;
            w.Calls++;
            fWrapCalls++;
            if (d > 0)
            {
                stackCredit[d - 1] += self + credit;
            }
        }

        /// <summary>
        /// Measures one wrapped bucket call as <see cref="Calibrate"/> does for a timed method: N calls of an empty bucket
        /// against N of the same empty bucket wrapped, five rounds, the fastest of each.
        /// </summary>
        internal static bool CalibrateWrap()
        {
            var bare = new PerfNullBucket();
            var wrapped = new PerfTimedBucket(new PerfNullBucket(), null, 0) { Calibration = true };
            StateMachineUpdater.BaseUpdateBucket a = bare, b = wrapped;
            bool keepCounting = Counting, keepLive = Live;
            long bestBare = long.MaxValue, bestWrapped = long.MaxValue;
            double bestInner = double.MaxValue;
            try
            {
                Counting = true;
                Live = true;
                for (int rep = 0; rep < 5; rep++)
                {
                    long t0 = Stopwatch.GetTimestamp();
                    for (int i = 0; i < CalCalls; i++)
                    {
                        a.Update(0f);
                    }
                    long tb = Stopwatch.GetTimestamp() - t0;
                    calIncl = 0;
                    calCount = 0;
                    t0 = Stopwatch.GetTimestamp();
                    for (int i = 0; i < CalCalls; i++)
                    {
                        b.Update(0f);
                    }
                    long tw = Stopwatch.GetTimestamp() - t0;
                    bestBare = Math.Min(bestBare, tb);
                    bestWrapped = Math.Min(bestWrapped, tw);
                    if (calCount > 0)
                    {
                        bestInner = Math.Min(bestInner, calIncl / (double)calCount);
                    }
                }
            }
            finally
            {
                Counting = keepCounting;
                Live = keepLive;
                depth = 0;
            }
            double pair = (bestWrapped - bestBare) / (double)CalCalls;
            if (pair <= 0 || bestInner == double.MaxValue)
            {
                return false;
            }
            WrapPairTicks = pair;
            WrapInnerTicks = Math.Max(0, Math.Min(bestInner, pair));
            Log.Info(string.Format(System.Globalization.CultureInfo.InvariantCulture, "PerfMonitor: one wrapped bucket call costs {0:F0} ns ({1:F0} ns inside the measured time)",
                WrapPairTicks / TicksPerMs * 1e6, WrapInnerTicks / TicksPerMs * 1e6));
            return true;
        }

        /// <summary>The slot an update rate's buckets book into.</summary>
        internal static int RateSlot(UpdateRate rate)
        {
            switch (rate)
            {
                case UpdateRate.SIM_EVERY_TICK: return SSim0;
                case UpdateRate.SIM_33ms: return SSim0 + 1;
                case UpdateRate.SIM_200ms: return SSim0 + 2;
                case UpdateRate.SIM_1000ms: return SSim0 + 3;
                case UpdateRate.SIM_4000ms: return SSim0 + 4;
                case UpdateRate.RENDER_200ms: return SRender0 + 1;
                case UpdateRate.RENDER_1000ms: return SRender0 + 2;
                default: return SRender0;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void CalTarget()
        {
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void CalBare()
        {
        }

        // ---- Targets ----

        private sealed class Target
        {
            public string Name;
            public Func<MethodBase> Find;
            public string Pre, Post;
            public MethodBase Method;
            public bool Applied;
            public string Skip;
            /// <summary>The reason to skip can change (another mod's patch may come or go); false once the method was not
            /// found or could not be patched.</summary>
            public bool SkipMayChange;
        }

        private static Target[] targets;
        private static Harmony harmony;

        private static Target[] BuildTargets()
        {
            return new[]
            {
                new Target { Name = "Game.Update", Find = () => AccessTools.Method(typeof(Game), nameof(Game.Update), Type.EmptyTypes), Pre = nameof(PreUpdate), Post = nameof(PostUpdate) },
                new Target { Name = "BucketGroup.AdvanceOneSubTick", Find = () => AccessTools.Method(typeof(StateMachineUpdater.BucketGroup), nameof(StateMachineUpdater.BucketGroup.AdvanceOneSubTick), new[] { typeof(float) }), Pre = nameof(PreGroup), Post = nameof(PostGroup) },
                new Target { Name = "Sim.HandleMessage", Find = () => AccessTools.Method(typeof(Sim), nameof(Sim.HandleMessage), new[] { typeof(SimMessageHashes), typeof(int), typeof(byte[]) }), Pre = nameof(PreWait), Post = nameof(PostWait) },
                new Target { Name = "Game.LateUpdate", Find = () => AccessTools.Method(typeof(Game), nameof(Game.LateUpdate), Type.EmptyTypes), Pre = nameof(PreLate), Post = nameof(PostLate) },
                new Target { Name = "Global.Update", Find = () => AccessTools.Method(typeof(Global), nameof(Global.Update), Type.EmptyTypes), Pre = nameof(PreAnim), Post = nameof(PostAnim) },
                new Target { Name = "Global.LateUpdate", Find = () => AccessTools.Method(typeof(Global), nameof(Global.LateUpdate), Type.EmptyTypes), Pre = nameof(PreAnim), Post = nameof(PostAnim) },
                new Target { Name = "World.LateUpdate", Find = () => AccessTools.Method(typeof(World), nameof(World.LateUpdate), Type.EmptyTypes), Pre = nameof(PreWorld), Post = nameof(PostWorld) },
                new Target { Name = "PropertyTextures.LateUpdate", Find = () => AccessTools.Method(typeof(PropertyTextures), nameof(PropertyTextures.LateUpdate), Type.EmptyTypes), Pre = nameof(PreWorld), Post = nameof(PostWorld) },
                new Target { Name = "(calibration)", Find = () => AccessTools.Method(typeof(PerfFrame), nameof(CalTarget)), Pre = nameof(PreCal), Post = nameof(PostCal) },
                // Finer parts for the Colony tab (index 9 on). Each runs a few times a frame at most.
                Part("ConduitFlow.Sim200ms", typeof(ConduitFlow), nameof(ConduitFlow.Sim200ms), OneFloat, nameof(PostPipeFlow)),
                Part("ConduitTemperatureManager.Sim200ms", typeof(ConduitTemperatureManager), nameof(ConduitTemperatureManager.Sim200ms), OneFloat, nameof(PostPipeHeat)),
                Part("ConduitDiseaseManager.Sim200ms", typeof(ConduitDiseaseManager), nameof(ConduitDiseaseManager.Sim200ms), OneFloat, nameof(PostPipeGerms)),
                Part("ConduitFlowVisualizer.Render", typeof(ConduitFlowVisualizer), nameof(ConduitFlowVisualizer.Render), new[] { typeof(float), typeof(int), typeof(float), typeof(bool) }, nameof(PostPipeDraw)),
                Part("SolidConduitFlowVisualizer.Render", typeof(SolidConduitFlowVisualizer), nameof(SolidConduitFlowVisualizer.Render), new[] { typeof(float), typeof(int), typeof(float), typeof(bool) }, nameof(PostRailDraw)),
                Part("SolidConduitFlow.Sim200ms", typeof(SolidConduitFlow), nameof(SolidConduitFlow.Sim200ms), OneFloat, nameof(PostRailFlow)),
                Part("SolidConduitFlow.RenderEveryTick", typeof(SolidConduitFlow), nameof(SolidConduitFlow.RenderEveryTick), OneFloat, nameof(PostRailDraw), nameof(PreRailTick)),
                Part("CircuitManager.Sim200msFirst", typeof(CircuitManager), nameof(CircuitManager.Sim200msFirst), OneFloat, nameof(PostPowerSim)),
                Part("EnergySim.EnergySim200ms", typeof(EnergySim), nameof(EnergySim.EnergySim200ms), OneFloat, nameof(PostPowerSim)),
                Part("CircuitManager.Sim200msLast", typeof(CircuitManager), nameof(CircuitManager.Sim200msLast), OneFloat, nameof(PostPowerSim)),
                Part("CircuitManager.RenderEveryTick", typeof(CircuitManager), nameof(CircuitManager.RenderEveryTick), OneFloat, nameof(PostPowerFrame)),
                Part("LogicCircuitManager.RenderEveryTick", typeof(LogicCircuitManager), nameof(LogicCircuitManager.RenderEveryTick), OneFloat, nameof(PostLogic)),
                Part("Pathfinding.UpdateNavGrids", typeof(Pathfinding), nameof(Pathfinding.UpdateNavGrids), new[] { typeof(bool) }, nameof(PostNavGrid)),
                Part("Pathfinding.RenderEveryTick", typeof(Pathfinding), nameof(Pathfinding.RenderEveryTick), Type.EmptyTypes, nameof(PostPathFrame)),
                Part("AsyncPathProber.Manager.TickFrame", typeof(AsyncPathProber.Manager), nameof(AsyncPathProber.Manager.TickFrame), Type.EmptyTypes, nameof(PostPathProbe)),
                Part("CellChangeMonitor.RenderEveryTick", typeof(CellChangeMonitor), nameof(CellChangeMonitor.RenderEveryTick), Type.EmptyTypes, nameof(PostMoveTrack)),
                Part("World.UpdateCellInfo", typeof(World), nameof(World.UpdateCellInfo), null, nameof(PostSimApply)),
                Part("BrainScheduler.BrainGroup.RenderEveryTick", typeof(BrainScheduler.BrainGroup), nameof(BrainScheduler.BrainGroup.RenderEveryTick), OneFloat, nameof(PostBrain)),
                Part("PlantElementAbsorbers.Sim200ms", typeof(PlantElementAbsorbers), nameof(PlantElementAbsorbers.Sim200ms), OneFloat, nameof(PostPlantAbsorb)),
                Part("FetchManager.UpdatePickups", typeof(FetchManager), nameof(FetchManager.UpdatePickups), new[] { typeof(Navigator), typeof(WorkerBase) }, nameof(PostFetch)),
                Part("Accumulators.Sim200ms", typeof(Accumulators), nameof(Accumulators.Sim200ms), OneFloat, nameof(PostAccum), nameof(PreAccum)),
            };
        }

        private static readonly Type[] OneFloat = { typeof(float) };

        private static Target Part(string name, Type type, string method, Type[] args, string post, string pre = nameof(PrePart))
        {
            return new Target { Name = name, Find = () => AccessTools.Method(type, method, args), Pre = pre, Post = post };
        }

        /// <summary>The first target index of the finer parts.</summary>
        public const int FirstPart = 9;

        /// <summary>Why a target is left alone, or null to time it.</summary>
        private static string SkipReason(MethodBase m, HashSet<long> moonoGuarded, string name)
        {
            if (m == null)
            {
                return "not found in this game version";
            }
            if (m.DeclaringType == typeof(PerfFrame))
            {
                return null;
            }
            if ((moonoGuarded != null && moonoGuarded.Contains(Key(m))) || (PerfEnvironment.OnMoono && Array.IndexOf(MoonoNever, name) >= 0))
            {
                return "a Moono tweak relies on it";
            }
            Patches info = Harmony.GetPatchInfo(m);
            if (info != null)
            {
                foreach (string owner in info.Owners)
                {
                    if (owner == null || owner.StartsWith("GravitasToolkit", StringComparison.Ordinal) || owner.StartsWith("OniMoono.", StringComparison.Ordinal))
                    {
                        continue;
                    }
                    return "another mod patches it (" + owner + ")";
                }
            }
            return null;
        }

        private static Type[] SafeTypes(Assembly a)
        {
            try
            {
                return a.GetTypes();
            }
            catch (ReflectionTypeLoadException e)
            {
                var list = new List<Type>();
                foreach (Type t in e.Types)
                {
                    if (t != null) list.Add(t);
                }
                return list.ToArray();
            }
        }

        /// <summary>Methods never timed under Moono: a Moono tweak stands down for the session when another owner patches
        /// them (seen: fast-conduit-sorts and direct-rail-bridges with ConduitFlow/SolidConduitFlow.Sim200ms). Kept as a fixed
        /// list as well, in case Moono's own lists cannot be read.</summary>
        private static readonly string[] MoonoNever = { "ConduitFlow.Sim200ms", "SolidConduitFlow.Sim200ms", "LogicCircuitManager.RenderEveryTick" };

        private static long Key(MethodBase m)
        {
            return ((long)m.Module.GetHashCode() << 32) ^ (uint)m.MetadataToken;
        }

        /// <summary>
        /// The methods whose patching would make one of Moono's game tweaks step aside, read from Moono itself
        /// (OniMoono.GameTweaks.ModOverlaps.Guards, the list its overlap check uses), or null where that cannot be read
        /// (the original player, another Moono version).
        /// </summary>
        private static HashSet<long> MoonoGuarded(out string note)
        {
            note = "not on Moono";
            if (!PerfEnvironment.OnMoono)
            {
                return null;
            }
            try
            {
                foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (a.GetName().Name != "OniMoono.GameTweaks")
                    {
                        continue;
                    }
                    Type t = a.GetType("OniMoono.GameTweaks.ModOverlaps", false);
                    MethodInfo g = t?.GetMethod("Guards", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public, null, Type.EmptyTypes, null);
                    if (g == null)
                    {
                        note = "Moono's guard list not found";
                        return null;
                    }
                    var set = new HashSet<long>();
                    if (g.Invoke(null, null) is IDictionary dict)
                    {
                        foreach (object k in dict.Keys)
                        {
                            Type kt = k.GetType();
                            var module = kt.GetField("Item1")?.GetValue(k) as Module;
                            object token = kt.GetField("Item2")?.GetValue(k);
                            if (module != null && token is int tok)
                            {
                                set.Add(((long)module.GetHashCode() << 32) ^ (uint)tok);
                            }
                        }
                    }
                    // That list holds only the tweaks Moono's Tweaks menu reported as on (none when the menu is off), so the
                    // tweaks' own lists are read too, whatever is on: each tweak's static Guarded() (and the animation tweaks'
                    // WritePath()/KeptCalls()), the methods whose patching by another owner makes it stand down.
                    int own = set.Count;
                    foreach (Type tt in SafeTypes(a))
                    {
                        foreach (string mn in new[] { "Guarded", "WritePath", "KeptCalls" })
                        {
                            MethodInfo gm = tt.GetMethod(mn, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public, null, Type.EmptyTypes, null);
                            if (gm == null)
                            {
                                continue;
                            }
                            try
                            {
                                object got = gm.Invoke(null, null);
                                if (got is MethodBase one)
                                {
                                    set.Add(Key(one));
                                }
                                else if (got is IEnumerable many)
                                {
                                    foreach (object o in many)
                                    {
                                        if (o is MethodBase mb)
                                        {
                                            set.Add(Key(mb));
                                        }
                                    }
                                }
                            }
                            catch (Exception)
                            {
                                // A list that cannot be read before its tweak installs: the fixed list below still applies.
                            }
                        }
                    }
                    note = "Moono guards " + set.Count + " methods (" + own + " from its overlap list)";
                    return set;
                }
                note = "OniMoono.GameTweaks not loaded";
            }
            catch (Exception e)
            {
                note = "Moono's guard list not read: " + e.GetType().Name;
            }
            return null;
        }

        // ---- State ----

        private enum Stage { Off, Patching, Calibrate, Ready, Unpatching, Disabled }

        private static Stage stage;
        private static int next;
        private static float unneeded;
        private static bool frameLive;
        private static long lastTs;
        private static long lastUi;
        public static string DisabledReason;
        public static string GuardNote = "";

        /// <summary>Cost of one timed call (prefix + postfix) and the part of it inside the measured span, in Stopwatch ticks.</summary>
        public static double PairTicks, InnerTicks;

        public static bool Ready => stage == Stage.Ready;

        public static bool Starting => stage == Stage.Patching || stage == Stage.Calibrate;

        /// <summary>Installs and frees per frame (tests): the worst frame time of an install or removal step, ms.</summary>
        public static double WorstStepMs;

        // ---- Accumulation: half-second buckets over the last 10 s, and the recording ----

        internal sealed class Acc
        {
            public double Frames, FrameTicks, Overhead, Ui, Calls;
            public float LongestMs;
            public readonly double[] Self = new double[Slots];
            public readonly double[] SlotCalls = new double[Slots];

            public void Clear()
            {
                Frames = FrameTicks = Overhead = Ui = Calls = 0;
                LongestMs = 0f;
                Array.Clear(Self, 0, Slots);
                Array.Clear(SlotCalls, 0, Slots);
            }

            public void Add(Acc o)
            {
                Frames += o.Frames;
                FrameTicks += o.FrameTicks;
                Overhead += o.Overhead;
                Ui += o.Ui;
                Calls += o.Calls;
                if (o.LongestMs > LongestMs)
                {
                    LongestMs = o.LongestMs;
                }
                for (int i = 0; i < Slots; i++)
                {
                    Self[i] += o.Self[i];
                    SlotCalls[i] += o.SlotCalls[i];
                }
            }
        }

        private static readonly Acc[] ring = MakeRing();
        private static int ringHead;
        private static readonly Acc cur = new Acc();
        private static float curAge;
        private static readonly Acc view = new Acc();
        private static readonly double[] frameSelf = new double[Slots];

        private static Acc[] MakeRing()
        {
            var r = new Acc[BucketCount];
            for (int i = 0; i < BucketCount; i++)
            {
                r[i] = new Acc();
            }
            return r;
        }

        /// <summary>Clears the 10 s window (a load began).</summary>
        public static void ClearWindow()
        {
            foreach (Acc a in ring)
            {
                a.Clear();
            }
            cur.Clear();
            curAge = 0f;
        }

        /// <summary>
        /// Once a frame from the feature's callback, first thing: closes the frame that ended (books it when the timers ran
        /// through all of it), then installs, calibrates or removes timers one step at a time. <paramref name="needed"/>: the
        /// window shows the Frame or Hitches tab in a colony, or a recording runs.
        /// </summary>
        public static void Tick(bool needed, float dt, long uiCostTotal)
        {
            long now = Stopwatch.GetTimestamp();
            if (mainThread < 0)
            {
                mainThread = Environment.CurrentManagedThreadId;
            }
            if (frameLive && lastTs != 0)
            {
                Fold(now - lastTs, uiCostTotal - lastUi);
            }
            if (stage != Stage.Off || frameLive)
            {
                Array.Clear(fSelf, 0, Slots);
                Array.Clear(fTab, 0, Slots);
                Array.Clear(fCalls, 0, Slots);
                fOver = 0;
                fWrapCalls = 0;
            }
            depth = 0;
            lastTs = now;
            lastUi = uiCostTotal;
            if (stage != Stage.Off || needed)
            {
                Manage(needed, dt);
            }
            bool live = needed && stage == Stage.Ready && PerfTrack.InColony;
            if (live && !Live)
            {
                liveSinceFrame = Time.frameCount + 1;
                // What was booked before the timers stopped is not "the last 10 s" any more.
                ClearWindow();
            }
            else if (!live)
            {
                liveSinceFrame = int.MaxValue;
            }
            Live = live;
            frameLive = live;
            Counting = live && PerfScan.WantsCounting;
            countingFrame = Counting;
            if (live)
            {
                curAge += dt;
                if (curAge >= BucketSeconds)
                {
                    curAge = 0f;
                    ringHead = (ringHead + 1) % BucketCount;
                    ring[ringHead].Clear();
                    ring[ringHead].Add(cur);
                    cur.Clear();
                }
            }
            PerfRecord.Frame(dt);
        }

        private static void Fold(long frameTicks, long ui)
        {
            double calls = fWrapCalls;
            for (int s = 0; s < Slots; s++)
            {
                frameSelf[s] = s < TabSlots ? fTab[s] : 0;
                calls += fCalls[s];
            }
            if (ui < 0)
            {
                ui = 0;
            }
            Book(cur, frameTicks, calls, ui, frameSelf);
            if (PerfRecord.Acc != null)
            {
                Book(PerfRecord.Acc, frameTicks, calls, ui, frameSelf);
            }
            if (countingFrame && ScanAcc != null)
            {
                // The measuring pass: every slot's own time (finer parts not given back).
                Book(ScanAcc, frameTicks, calls, ui, fSelf);
            }
        }

        private static void Book(Acc a, long frameTicks, double calls, long ui, double[] self)
        {
            a.Frames++;
            a.FrameTicks += frameTicks;
            a.Calls += calls;
            a.Overhead += fOver;
            a.Ui += ui;
            float ms = (float)(frameTicks / TicksPerMs);
            if (ms > a.LongestMs)
            {
                a.LongestMs = ms;
            }
            for (int s = 0; s < Slots; s++)
            {
                a.Self[s] += self[s];
                a.SlotCalls[s] += fCalls[s];
            }
        }

        private static void Manage(bool needed, float dt)
        {
            if (stage == Stage.Disabled)
            {
                return;
            }
            unneeded = needed ? 0f : unneeded + dt;
            long t0 = Stopwatch.GetTimestamp();
            try
            {
                switch (stage)
                {
                    case Stage.Off:
                        if (needed && PerfTrack.InColony)
                        {
                            if (McCoreLoaded())
                            {
                                stage = Stage.Disabled;
                                DisabledReason = "mccore";
                                Log.Info("PerfMonitor: McCore is loaded; the Frame tab's timers stay off (McCore has its own monitor)");
                                return;
                            }
                            // Checked every time the timers go in, not only the first time: a mod (or a Moono tweak) may
                            // have patched a target since. A target that could not be found or patched stays out.
                            bool first = targets == null;
                            if (first)
                            {
                                targets = BuildTargets();
                            }
                            HashSet<long> guarded = MoonoGuarded(out GuardNote);
                            foreach (Target t in targets)
                            {
                                if (t.Applied || (!first && t.Skip != null && !t.SkipMayChange))
                                {
                                    continue;
                                }
                                string before = t.Skip;
                                try
                                {
                                    if (first)
                                    {
                                        t.Method = t.Find();
                                    }
                                    t.Skip = SkipReason(t.Method, guarded, t.Name);
                                    t.SkipMayChange = t.Method != null;
                                }
                                catch (Exception e)
                                {
                                    t.Skip = "not read: " + e.GetType().Name;
                                    t.SkipMayChange = false;
                                }
                                if (t.Skip != null && t.Skip != before)
                                {
                                    Log.Info("PerfMonitor: not timing " + t.Name + ": " + t.Skip);
                                }
                                else if (t.Skip == null && before != null && !first)
                                {
                                    Log.Info("PerfMonitor: timing " + t.Name + " again (no other mod patches it now)");
                                }
                            }
                            if (first)
                            {
                                Log.Info("PerfMonitor: timing targets checked (" + GuardNote + ")");
                            }
                            harmony = harmony ?? new Harmony(HarmonyId);
                            stage = Stage.Patching;
                            next = 0;
                        }
                        break;
                    case Stage.Patching:
                        if (!needed && unneeded >= UnpatchAfter)
                        {
                            stage = Stage.Unpatching;
                            next = 0;
                            break;
                        }
                        StepPatch();
                        break;
                    case Stage.Calibrate:
                        if (Calibrate())
                        {
                            calTries = 0;
                            stage = Stage.Ready;
                        }
                        break;
                    case Stage.Ready:
                        if (!needed && unneeded >= UnpatchAfter)
                        {
                            stage = Stage.Unpatching;
                            next = 0;
                        }
                        break;
                    case Stage.Unpatching:
                        if (needed)
                        {
                            stage = Stage.Patching;
                            next = 0;
                            break;
                        }
                        StepUnpatch();
                        break;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PerfMonitor.Timers", e);
            }
            double ms = (Stopwatch.GetTimestamp() - t0) / TicksPerMs;
            if (ms > WorstStepMs)
            {
                WorstStepMs = ms;
            }
        }

        /// <summary>The option was switched off: timing stops and every timer comes out now.</summary>
        public static void Shutdown()
        {
            Live = false;
            frameLive = false;
            depth = 0;
            if (targets != null && harmony != null)
            {
                foreach (Target t in targets)
                {
                    if (!t.Applied)
                    {
                        continue;
                    }
                    try
                    {
                        harmony.Unpatch(t.Method, HarmonyPatchType.All, HarmonyId);
                    }
                    catch (Exception e)
                    {
                        Log.WarnOnce("PerfMonitor.Unpatch", e);
                    }
                    t.Applied = false;
                }
            }
            if (stage != Stage.Disabled)
            {
                stage = Stage.Off;
            }
            ClearWindow();
        }

        private static void StepPatch()
        {
            while (next < targets.Length)
            {
                Target t = targets[next++];
                if (t.Applied || t.Skip != null)
                {
                    continue;
                }
                try
                {
                    harmony.Patch(t.Method,
                        prefix: new HarmonyMethod(AccessTools.Method(typeof(PerfFrame), t.Pre)) { priority = Priority.First },
                        postfix: new HarmonyMethod(AccessTools.Method(typeof(PerfFrame), t.Post)) { priority = Priority.Last });
                    t.Applied = true;
                }
                catch (Exception e)
                {
                    t.Skip = "could not be patched: " + e.GetType().Name;
                    t.SkipMayChange = false;
                    Log.Warn("PerfMonitor: " + t.Name + " " + t.Skip + " (" + e.Message + ")");
                }
                return;
            }
            stage = Stage.Calibrate;
            GapPipes = !TimedName("ConduitFlow.Sim200ms") && !TimedName("SolidConduitFlow.Sim200ms") && TimedName("ConduitDiseaseManager.Sim200ms") && TimedName("Accumulators.Sim200ms");
            GapLogic = !TimedName("LogicCircuitManager.RenderEveryTick") && TimedName("CircuitManager.RenderEveryTick") && TimedName("SolidConduitFlow.RenderEveryTick");
            Log.Info("PerfMonitor: timers in: " + Describe() + (GapPipes ? " [gas, liquid and rail flow timed as one gap]" : "") + (GapLogic ? " [automation timed as a gap]" : ""));
        }

        private static void StepUnpatch()
        {
            Live = false;
            while (next < targets.Length)
            {
                Target t = targets[next++];
                if (!t.Applied)
                {
                    continue;
                }
                try
                {
                    harmony.Unpatch(t.Method, HarmonyPatchType.All, HarmonyId);
                }
                catch (Exception e)
                {
                    Log.WarnOnce("PerfMonitor.Unpatch", e);
                }
                t.Applied = false;
                return;
            }
            stage = Stage.Off;
            GapPipes = GapLogic = false;
            Log.Info("PerfMonitor: timers out");
        }

        private static int calTries;

        /// <summary>
        /// Measures one timed call: N calls of an empty patched method against N of an unpatched one, five rounds taken
        /// in turn, the fastest of each kind (a round slowed by something else is ignored). False when the result cannot be
        /// right (the patched calls not slower, or not reached): try again next frame.
        /// </summary>
        private static bool Calibrate()
        {
            bool keep = Live;
            Live = true;
            long bestBare = long.MaxValue, bestPatched = long.MaxValue;
            double bestInner = double.MaxValue;
            int reached = 0;
            try
            {
                for (int rep = 0; rep < 5; rep++)
                {
                    long t0 = Stopwatch.GetTimestamp();
                    for (int i = 0; i < CalCalls; i++)
                    {
                        CalBare();
                    }
                    long bare = Stopwatch.GetTimestamp() - t0;
                    calIncl = 0;
                    calCount = 0;
                    t0 = Stopwatch.GetTimestamp();
                    for (int i = 0; i < CalCalls; i++)
                    {
                        CalTarget();
                    }
                    long patched = Stopwatch.GetTimestamp() - t0;
                    bestBare = Math.Min(bestBare, bare);
                    bestPatched = Math.Min(bestPatched, patched);
                    if (calCount > 0)
                    {
                        reached = calCount;
                        bestInner = Math.Min(bestInner, calIncl / (double)calCount);
                    }
                }
            }
            finally
            {
                Live = keep;
                depth = 0;
            }
            double pair = (bestPatched - bestBare) / (double)CalCalls;
            if (reached == 0 || pair <= 0)
            {
                Log.Info(string.Format(System.Globalization.CultureInfo.InvariantCulture, "PerfMonitor: timer calibration not usable (reached {0}, {1:F1} ns); {2}",
                    reached, pair / TicksPerMs * 1e6, ++calTries < 5 ? "trying again" : "keeping the last numbers"));
                return calTries >= 5;
            }
            calTries = 0;
            PairTicks = pair;
            InnerTicks = Math.Max(0, Math.Min(bestInner, PairTicks));
            Log.Info(string.Format(System.Globalization.CultureInfo.InvariantCulture, "PerfMonitor: one timed call costs {0:F0} ns ({1:F0} ns inside the measured time)",
                PairTicks / TicksPerMs * 1e6, InnerTicks / TicksPerMs * 1e6));
            return true;
        }

        /// <summary>McCore patches under its staticID, "&lt;author&gt;.McCore".</summary>
        private static bool HasMcCoreOwner(System.Collections.ObjectModel.ReadOnlyCollection<string> owners)
        {
            foreach (string owner in owners)
            {
                if (owner != null && owner.EndsWith(".McCore", StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool McCoreLoaded()
        {
            try
            {
                foreach (MethodBase m in Harmony.GetAllPatchedMethods())
                {
                    Patches p = Harmony.GetPatchInfo(m);
                    if (p != null && HasMcCoreOwner(p.Owners))
                    {
                        return true;
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PerfMonitor.McCore", e);
            }
            return false;
        }

        // ---- Reads ----

        /// <summary>Whether a timed method exists and is timed (false: missing, skipped, or not installed yet).</summary>
        public static bool Timed(int target) => targets != null && target < targets.Length && targets[target].Applied;

        public static int TargetCount => targets != null ? targets.Length : 0;

        private static bool TimedName(string name)
        {
            if (targets == null) return false;
            foreach (Target t in targets) if (t.Name == name) return t.Applied;
            return false;
        }

        public static string TargetName(int target) => targets != null && target < targets.Length ? targets[target].Name : "";

        /// <summary>The wait for the simulation in the frame that just ended or the one before it (the original Unity player's
        /// frame time arrives one frame late), when the timers ran through all of it. A wait that named a hitch
        /// (<see cref="SpendWait"/>) is not offered again.</summary>
        public static bool WaitForLastFrame(out float ms)
        {
            ms = 0f;
            lastWaitFrame = -1;
            int want = Time.frameCount - 1;
            if (!Live || want < liveSinceFrame || !Timed(2))
            {
                return false;
            }
            long best = 0;
            for (int f = want; f >= want - 1 && f >= liveSinceFrame; f--)
            {
                if (f == waitSpentFrame)
                {
                    continue;
                }
                long t = f == waitFrameA ? waitA : f == waitFrameB ? waitB : 0;
                if (t > best)
                {
                    best = t;
                    lastWaitFrame = f;
                }
            }
            ms = (float)(best / TicksPerMs);
            return true;
        }

        private static int lastWaitFrame = -1, waitSpentFrame = -1;

        /// <summary>The wait last offered by <see cref="WaitForLastFrame"/> named a hitch: it names no other.</summary>
        public static void SpendWait()
        {
            waitSpentFrame = lastWaitFrame;
        }

        /// <summary>
        /// The rows over the last 10 s of timed frames: ms per frame each, the sub-rows of "Game update", the average frame,
        /// the seconds covered, timed calls per frame and the longest frame. Rows add up to the frame (negative leftovers of
        /// rounding are shown as 0).
        /// </summary>
        public static void Read(double[] rows, double[] subs, out double frameMs, out double seconds, out double callsPerFrame, out float longestMs)
        {
            view.Clear();
            foreach (Acc a in ring)
            {
                view.Add(a);
            }
            view.Add(cur);
            Rows(view, rows, subs, out frameMs, out seconds, out callsPerFrame);
            longestMs = view.LongestMs;
        }

        internal static void Rows(Acc a, double[] rows, double[] subs, out double frameMs, out double seconds, out double callsPerFrame)
        {
            Array.Clear(rows, 0, RowCount);
            Array.Clear(subs, 0, SubCount);
            seconds = a.FrameTicks / Stopwatch.Frequency;
            if (a.Frames <= 0)
            {
                frameMs = 0;
                callsPerFrame = 0;
                return;
            }
            double k = 1.0 / (a.Frames * TicksPerMs);
            frameMs = a.FrameTicks * k;
            callsPerFrame = a.Calls / a.Frames;
            double S(int s) => Math.Max(0, a.Self[s] * k);
            for (int i = 0; i < 5; i++)
            {
                subs[i] = S(SSim0 + i);
            }
            subs[5] = S(SUpdate);
            rows[RowGame] = subs[0] + subs[1] + subs[2] + subs[3] + subs[4] + subs[5];
            rows[RowWait] = S(SWait);
            rows[RowLate] = S(SLate) + S(SRender0) + S(SRender0 + 1) + S(SRender0 + 2);
            rows[RowAnim] = S(SAnim);
            rows[RowWorld] = S(SWorld);
            rows[RowSelf] = (a.Overhead + a.Ui) * k;
            double known = rows[RowGame] + rows[RowWait] + rows[RowLate] + rows[RowAnim] + rows[RowWorld] + rows[RowSelf];
            rows[RowRest] = Math.Max(0, frameMs - known);
        }

        /// <summary>Calls per frame of each slot over the window (tests).</summary>
        public static string SlotCalls()
        {
            view.Clear();
            foreach (Acc a in ring)
            {
                view.Add(a);
            }
            view.Add(cur);
            var sb = new System.Text.StringBuilder();
            for (int s = 0; s < Slots; s++)
            {
                sb.Append(s).Append(':').Append((view.Frames > 0 ? view.SlotCalls[s] / view.Frames : 0).ToString("F2", System.Globalization.CultureInfo.InvariantCulture)).Append(' ');
            }
            return sb.ToString();
        }

        /// <summary>Tests and the report: which methods are timed.</summary>
        public static string Describe()
        {
            if (targets == null)
            {
                return "not set up";
            }
            var sb = new System.Text.StringBuilder();
            foreach (Target t in targets)
            {
                if (t.Method != null && t.Method.DeclaringType == typeof(PerfFrame))
                {
                    continue;
                }
                sb.Append(t.Name).Append(t.Applied ? " (timed)" : t.Skip != null ? " (not timed: " + t.Skip + ")" : " (waiting)").Append("; ");
            }
            return sb.ToString();
        }

        /// <summary>Tests: the stage and the calibration.</summary>
        public static string StateLine()
        {
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "stage={0} live={1} pairNs={2:F1} innerNs={3:F1} worstStepMs={4:F2} guard=[{5}] disabled={6}",
                stage, Live, PairTicks / TicksPerMs * 1e6, InnerTicks / TicksPerMs * 1e6, WorstStepMs, GuardNote, DisabledReason ?? "no");
        }

        /// <summary>Tests: Moono's guard list read now, and whether any timing target is on it.</summary>
        public static string GuardReport()
        {
            HashSet<long> guarded = MoonoGuarded(out string note);
            var sb = new System.Text.StringBuilder(note).Append(": ");
            int hits = 0;
            foreach (Target t in targets ?? BuildTargets())
            {
                MethodBase m = t.Method ?? t.Find();
                bool g = m != null && guarded != null && guarded.Contains(Key(m));
                if (g)
                {
                    hits++;
                }
                sb.Append(t.Name).Append(g ? (t.Applied ? "=GUARDED(timed!) " : "=GUARDED(not timed) ") : "=free ");
            }
            sb.Append("hits=").Append(hits);
            return sb.ToString();
        }

        /// <summary>Tests: the Harmony owners of every timed method (to show no Moono tweak shares one with a guard).</summary>
        public static string Owners()
        {
            if (targets == null)
            {
                return "not set up";
            }
            var sb = new System.Text.StringBuilder();
            foreach (Target t in targets)
            {
                if (t.Method == null)
                {
                    continue;
                }
                Patches p = Harmony.GetPatchInfo(t.Method);
                sb.Append(t.Name).Append('=');
                if (p != null)
                {
                    sb.Append(string.Join(",", new List<string>(p.Owners).ToArray()));
                }
                sb.Append("; ");
            }
            return sb.ToString();
        }
    }
}
