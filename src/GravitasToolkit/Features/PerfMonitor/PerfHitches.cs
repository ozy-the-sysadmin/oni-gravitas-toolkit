using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.PerfMonitor
{
    /// <summary>What a hitch is put down to. Only causes the game itself shows are named; the rest is Unknown.</summary>
    internal enum HitchCause
    {
        Loading = 0,
        FirstFrames = 1,
        Switching = 2,
        Saving = 3,
        Memory = 4,
        Waiting = 5,
        Settling = 6,
        Unknown = 7,
    }

    /// <summary>One freeze (a frame of 0.1 s or more) for the window's list.</summary>
    internal struct HitchEvent
    {
        public float At;
        public float Ms;
        public HitchCause Cause;
        public bool Autosave;
        public bool Paused;
    }

    /// <summary>
    /// The Hitches tab's history, fed once a frame by <see cref="PerfTrack.Tick"/> (a few array writes; no allocation).
    /// Everything here starts again when a load begins (a colony's numbers never carry over to the next one), except the
    /// game's start-up time.
    ///
    /// A hitch is a stutter (<see cref="PerfTrack"/>'s one definition) or a freeze: any frame of 0.1 s or more while a
    /// colony is loading or loaded, paused or not (not on the main menu). Its cause, first match wins:
    /// Loading (a scene load in progress, the colony not yet shown, one of the first two frames after it is shown, or
    /// a frame in the first 5 s after it is shown before the game has run at all);
    /// First frames after loading (the frames of play until the game clock has moved 0.2 game seconds after the load);
    /// Saving (the game's save call, timed by a pass-through prefix and postfix, covers at least half of the frame's
    /// excess over the typical frame);
    /// Switching asteroid (the active world changed in this frame or the one before);
    /// Memory clean-up (the runtime's collection count changed during the frame; where the runtime reports its total
    /// pause time, as on Moono's .NET, the pause must instead cover at least half of the excess);
    /// Waiting for simulation (only while the Frame tab's timers run: the game's wait for the simulation step in that frame,
    /// timed around Sim.HandleMessage, covers at least half of the excess);
    /// Settling after load (the first 10 s of play after a load, nothing else seen); else Unknown.
    ///
    /// "Loading this colony" is the sum of the load's own frames (from the first loading frame to the colony shown, plus the
    /// two frames after it and any freeze before the game first runs): the same frames the Loading cause counts, so its
    /// longest frame can never be longer than the load.
    /// </summary>
    internal static class PerfHitches
    {
        public const float FreezeMs = 100f;
        public const int CauseCount = 8;
        public const float FineSpan = 0.25f;
        private const int FineCount = 2400;
        private const int SecCount = 600;
        internal const int Bins = 96;
        private const int CoarseMax = 7200;
        private const int EventCount = 5;
        public const float ReadySeconds = 20f;

        public const byte FlagPlay = 1;
        public const byte FlagStutter = 2;
        public const byte FlagFreeze = 4;
        public const byte FlagOther = 8;

        // ---- Session ----
        public static bool Started;
        public static float Clock;
        public static bool Arrived;
        public static float ArrivedAt;
        public static float LoadSeconds = -1f;
        public static float FirstFramesSeconds = -1f;
        public static float FirstSaveSeconds = -1f;
        public static float GameStartToMenu = -1f;
        public static bool StartupMeasurable;

        public static readonly int[] CauseTimes = new int[CauseCount];
        public static readonly float[] CauseWorst = new float[CauseCount];
        public static readonly float[] CauseTotal = new float[CauseCount];
        public static float FreezeLostMs;
        public static float StutterLostMs;
        public static int Freezes;
        /// <summary>Autosaves since loading that froze the game (a hitch put down to Saving), their total and longest.</summary>
        public static int Autosaves;
        public static float AutosaveTotalMs, AutosaveWorstMs;

        private static readonly HitchEvent[] events = new HitchEvent[EventCount];
        private static int eventCount;
        private static int eventHead;

        // Graph: quarter-second buckets over 10 minutes, and the session in buckets that double when full.
        private static readonly float[] fineMax = new float[FineCount];
        private static readonly byte[] fineFlags = new byte[FineCount];
        private static long fineIndex = -1;
        private static readonly List<float> coarseMax = new List<float>();
        private static readonly List<byte> coarseFlags = new List<byte>();
        private static float coarseSpan = 1f;
        private static long coarseIndex;
        private static float coarseCurMax;
        private static byte coarseCurFlags;

        // Headline numbers: per-second play time, frames, worst frame and frame-time histogram over 10 minutes, and the
        // same for the whole session.
        private static readonly float[] secPlay = new float[SecCount];
        private static readonly int[] secFrames = new int[SecCount];
        private static readonly float[] secWorst = new float[SecCount];
        private static readonly float[] secGcMax = new float[SecCount];
        private static readonly int[] secHist = new int[SecCount * Bins];
        private static long secIndex = -1;
        private static float sesPlay;
        private static int sesFrames;
        private static float sesWorst;
        private static readonly int[] sesHist = new int[Bins];
        private static readonly int[] sumHist = new int[Bins];

        // Per-frame state.
        private static bool wasLoading;
        private static bool menuSeen;
        private static long lastTs;
        private static int arrivalFrames;
        private static bool playedSinceArrival;
        private static float arrivalEnd;
        private static bool ffActive;
        private static bool ffDone;
        private static double ffStartGame;
        private static float ffMs;
        private static int ffFrames;
        private static int lastWorld = int.MinValue;
        private static int switchFrames;
        private static int lastGcCount = -1;
        private static double lastGcPauseMs = -1.0;
        private static long seenSaveEnd;

        // The game's save, from the feature's prefix and postfix on SaveLoader.Save (Stopwatch ticks).
        public static bool Listening;
        private static long saveStart;
        private static long saveEnd;
        private static double prevSaveMs;
        private static bool prevGcRan;
        private static double prevGcPauseMs;
        private static bool saveAuto;

        private static bool pauseChecked;
        private static Func<TimeSpan> pauseFn;

        /// <summary>Whether the runtime reports its total pause time (Moono's .NET does, Unity's Mono does not).</summary>
        public static bool GcPauseKnown
        {
            get
            {
                CheckPauseFn();
                return pauseFn != null;
            }
        }

        public static void ResetAll()
        {
            Started = false;
            wasLoading = false;
            lastTs = 0;
            ClearSession();
        }

        private static void ClearSession()
        {
            Clock = 0f;
            Arrived = false;
            ArrivedAt = 0f;
            LoadSeconds = -1f;
            FirstFramesSeconds = -1f;
            FirstSaveSeconds = -1f;
            Array.Clear(CauseTimes, 0, CauseCount);
            Array.Clear(CauseWorst, 0, CauseCount);
            Array.Clear(CauseTotal, 0, CauseCount);
            FreezeLostMs = StutterLostMs = 0f;
            Freezes = 0;
            Autosaves = 0;
            AutosaveTotalMs = AutosaveWorstMs = 0f;
            PerfScan.OnLoadBegan();
            eventCount = eventHead = 0;
            Array.Clear(fineMax, 0, FineCount);
            Array.Clear(fineFlags, 0, FineCount);
            fineIndex = -1;
            coarseMax.Clear();
            coarseFlags.Clear();
            coarseSpan = 1f;
            coarseIndex = 0;
            coarseCurMax = 0f;
            coarseCurFlags = 0;
            Array.Clear(secPlay, 0, SecCount);
            Array.Clear(secFrames, 0, SecCount);
            Array.Clear(secWorst, 0, SecCount);
            Array.Clear(secGcMax, 0, SecCount);
            Array.Clear(secHist, 0, secHist.Length);
            secIndex = -1;
            loadAccumMs = 0f;
            loadCounting = false;
            WaitingNamed = 0;
            sesPlay = 0f;
            sesFrames = 0;
            sesWorst = 0f;
            Array.Clear(sesHist, 0, Bins);
            arrivalFrames = 0;
            playedSinceArrival = false;
            ffActive = ffDone = false;
            ffMs = 0f;
            ffFrames = 0;
            lastWorld = int.MinValue;
            switchFrames = 0;
            seenSaveEnd = saveEnd;
            prevSaveMs = 0.0;
            prevGcRan = false;
            prevGcPauseMs = 0.0;
        }

        // ---- The game's save (called from the feature's Harmony prefix and postfix) ----

        public static void OnSaveStart(bool autosave)
        {
            if (!Listening)
            {
                return;
            }
            saveStart = Stopwatch.GetTimestamp();
            saveEnd = 0;
            saveAuto = autosave;
        }

        public static void OnSaveEnd()
        {
            if (!Listening || saveStart == 0)
            {
                return;
            }
            saveEnd = Stopwatch.GetTimestamp();
        }

        // ---- Every frame ----

        /// <param name="frameMs">This frame's time.</param>
        /// <param name="play">Unpaused colony play (the stutter definition's frames).</param>
        /// <param name="unpaused">In a colony and not paused (frames of 1 s and more included).</param>
        /// <param name="stutter">This frame is a stutter (PerfTrack's definition).</param>
        /// <param name="colonyShown">The colony is loaded and shown (PerfTrack.InColony).</param>
        /// <param name="gameTime">Game seconds (valid when <paramref name="play"/>).</param>
        public static void Frame(float dt, float frameMs, bool play, bool unpaused, bool stutter, bool colonyShown, double gameTime)
        {
            long now = Stopwatch.GetTimestamp();
            float realtime = Time.realtimeSinceStartup;
            Game game = Game.Instance;
            bool loadingScene = App.isLoading || KMonoBehaviour.isLoadingScene;
            bool inGameObject = game != null;
            bool loadingColony = inGameObject && !colonyShown;
            bool loading = loadingScene || loadingColony;

            TrackLoadStart(game, loading, realtime);
            NoticeMainMenu(game, loading, realtime);
            Clock += dt;
            bool arrivalPhase = TrackArrival(dt, frameMs, play, colonyShown, out bool arrivalFrame);
            bool loadingPhase = loading || arrivalPhase;
            CountLoadFrame(frameMs, loading, arrivalFrame, arrivalPhase);
            bool firstFrames = TrackFirstFrames(frameMs, play, loadingPhase, gameTime);
            bool switching = TrackSwitch(colonyShown);
            double gcPauseMs = MeasureGc(out bool gcRan);
            bool autosave = saveAuto;
            double saveMs = MeasureSave(now);

            // The engine's frame time can reach us one frame after the work that made the frame long: the original Unity
            // player measures it between frames shown, so a save or clean-up in one callback interval shows up as a long
            // frame in the next one.
            // So the save and the clean-up count for this interval and the one before; once a hitch takes them, they are
            // spent.
            double saveMsHere = saveMs;
            bool gcRanHere = gcRan;
            double gcPauseHere = gcPauseMs;
            saveMs = Math.Max(saveMs, prevSaveMs);
            gcRan = gcRan || prevGcRan;
            if (gcPauseMs >= 0.0 && prevGcPauseMs > gcPauseMs)
            {
                gcPauseMs = prevGcPauseMs;
            }

            bool freeze = frameMs >= FreezeMs && (inGameObject || loadingScene);
            if (stutter || freeze)
            {
                HitchCause cause = HitchCauseOf(frameMs, loadingPhase, firstFrames, saveMs, switching, gcPauseMs, gcRan, colonyShown);
                CountHitch(cause, frameMs, freeze, unpaused, autosave);
                if (cause == HitchCause.Saving)
                {
                    saveMsHere = 0.0;
                }
                else if (cause == HitchCause.Memory)
                {
                    gcRanHere = false;
                    gcPauseHere = 0.0;
                }
            }
            prevSaveMs = saveMsHere;
            prevGcRan = gcRanHere;
            prevGcPauseMs = gcPauseHere;

            byte flags = freeze ? FlagFreeze : stutter ? FlagStutter : play ? FlagPlay : FlagOther;
            AddFine(frameMs, flags);
            AddCoarse(frameMs, flags);
            AdvanceSeconds();
            AddSecond(dt, frameMs, unpaused, loadingPhase, gcPauseHere);
        }

        /// <summary>Starts the session again when a load begins (or a new colony appears without a loading frame seen).</summary>
        private static void TrackLoadStart(Game game, bool loading, float realtime)
        {
            bool inGameObject = game != null;
            if (!Started)
            {
                Started = true;
                ClearSession();
                lastGame = game;
                if (loading)
                {
                    wasLoading = true;
                }
            }
            else if ((loading && !wasLoading) || (inGameObject && !ReferenceEquals(game, lastGame) && !loadStartKnown))
            {
                // A load begins (or a new colony appeared without a loading frame seen): everything starts again from
                // here. It began at the last frame that was not loading.
                ClearSession();
                PerfFrame.ClearWindow();
                loadStartKnown = lastIdleRealtime > 0f;
                loadCounting = loadStartKnown;
                Log.Info("PerfMonitor: a load began" + (loadStartKnown ? "" : " (start not seen)"));
            }
            if (inGameObject)
            {
                lastGame = game;
            }
            wasLoading = loading;
            if (!loading)
            {
                lastIdleRealtime = realtime;
            }
        }

        /// <summary>The game's start-up time, once, when the main menu first shows.</summary>
        private static void NoticeMainMenu(Game game, bool loading, float realtime)
        {
            if (menuSeen || loading || game != null)
            {
                return;
            }
            MainMenu menu = MainMenu.Instance;
            if (menu != null && menu.isActiveAndEnabled)
            {
                menuSeen = true;
                if (StartupMeasurable)
                {
                    GameStartToMenu = realtime;
                }
            }
        }

        /// <summary>
        /// Arrival in the colony. True while the frame still belongs to the load: the first two frames after the colony
        /// is shown (<paramref name="arrivalFrame"/>), then until the game first runs, for at most 5 s.
        /// </summary>
        private static bool TrackArrival(float dt, float frameMs, bool play, bool colonyShown, out bool arrivalFrame)
        {
            bool arrivalPhase = false;
            arrivalFrame = false;
            if (colonyShown && !Arrived)
            {
                Arrived = true;
                ArrivedAt = Clock;
                loadStartKnown = false;
                arrivalFrames = 0;
                Log.Info(string.Format(System.Globalization.CultureInfo.InvariantCulture, "PerfMonitor: colony shown; loading took {0:F1} s so far", loadCounting ? (loadAccumMs + frameMs) / 1000f : -1f));
            }
            if (colonyShown && arrivalFrames < 2)
            {
                arrivalFrames++;
                arrivalPhase = true;
                arrivalFrame = true;
                arrivalEnd = Clock;
            }
            else if (colonyShown && !playedSinceArrival && Clock - dt - arrivalEnd < 5f)
            {
                // The colony is shown but has not run yet: the game's first pass over the freshly loaded colony (seen
                // as one frame of several seconds on a large colony) still belongs to the load.
                arrivalPhase = true;
            }
            if (play)
            {
                playedSinceArrival = true;
            }
            return arrivalPhase;
        }

        /// <summary>
        /// The load's own frames: every loading frame, the two frames after the colony appears, and any freeze before the
        /// game first runs (the first pass over a large colony). Ends at the first frame that is not part of the load.
        /// </summary>
        private static void CountLoadFrame(float frameMs, bool loading, bool arrivalFrame, bool arrivalPhase)
        {
            if (!loadCounting)
            {
                return;
            }
            bool loadFrame = loading || arrivalFrame || (arrivalPhase && frameMs >= FreezeMs);
            if (loadFrame)
            {
                loadAccumMs += frameMs;
                if (Arrived)
                {
                    LoadSeconds = loadAccumMs / 1000f;
                }
            }
            else if (Arrived && !arrivalPhase)
            {
                loadCounting = false;
                LoadSeconds = loadAccumMs / 1000f;
                Log.Info(string.Format(System.Globalization.CultureInfo.InvariantCulture, "PerfMonitor: loading this colony took {0:F2} s (its frames)", LoadSeconds));
            }
        }

        /// <summary>First frames of play after loading: true until the game clock has moved 0.2 game seconds.</summary>
        private static bool TrackFirstFrames(float frameMs, bool play, bool loadingPhase, double gameTime)
        {
            if (!Arrived || !play || ffDone || loadingPhase)
            {
                return false;
            }
            if (!ffActive)
            {
                ffActive = true;
                ffStartGame = gameTime;
                ffMs = 0f;
                ffFrames = 0;
            }
            ffMs += frameMs;
            ffFrames++;
            if (gameTime - ffStartGame >= 0.2 || ffFrames >= 240)
            {
                ffDone = true;
                ffActive = false;
                FirstFramesSeconds = ffMs / 1000f;
            }
            return true;
        }

        /// <summary>Asteroid switch: true in the frame the active world changed and the next.</summary>
        private static bool TrackSwitch(bool colonyShown)
        {
            if (colonyShown)
            {
                int world = ActiveWorld();
                if (lastWorld != int.MinValue && world != lastWorld)
                {
                    switchFrames = 2;
                }
                lastWorld = world;
            }
            bool switching = switchFrames > 0;
            if (switchFrames > 0)
            {
                switchFrames--;
            }
            return switching;
        }

        /// <summary>The runtime's memory clean-up during this frame: whether a collection ran, and its pause in ms (-1 when
        /// the runtime does not report it).</summary>
        private static double MeasureGc(out bool gcRan)
        {
            int gcCount = GC.CollectionCount(0);
            gcRan = lastGcCount >= 0 && gcCount != lastGcCount;
            lastGcCount = gcCount;
            double gcPauseMs = -1.0;
            CheckPauseFn();
            if (pauseFn != null)
            {
                try
                {
                    double total = pauseFn().TotalMilliseconds;
                    gcPauseMs = lastGcPauseMs >= 0.0 ? total - lastGcPauseMs : 0.0;
                    lastGcPauseMs = total;
                }
                catch (Exception e)
                {
                    Log.WarnOnce("PerfMonitor.GcPause", e);
                    pauseFn = null;
                }
            }
            return gcPauseMs;
        }

        /// <summary>The ms of the game's save that fell in this frame (since the last call).</summary>
        private static double MeasureSave(long now)
        {
            double saveMs = 0.0;
            if (saveEnd > saveStart && saveStart > 0 && lastTs > 0)
            {
                long a = Math.Max(saveStart, lastTs);
                long b = Math.Min(saveEnd, now);
                if (b > a)
                {
                    saveMs = (b - a) * 1000.0 / Stopwatch.Frequency;
                }
                if (saveEnd != seenSaveEnd)
                {
                    seenSaveEnd = saveEnd;
                    if (Arrived && FirstSaveSeconds < 0f)
                    {
                        FirstSaveSeconds = (float)((saveEnd - saveStart) / (double)Stopwatch.Frequency);
                    }
                }
            }
            lastTs = now;
            return saveMs;
        }

        /// <summary>What a hitch is put down to, first match wins (see the class summary).</summary>
        private static HitchCause HitchCauseOf(float frameMs, bool loadingPhase, bool firstFrames, double saveMs, bool switching,
            double gcPauseMs, bool gcRan, bool colonyShown)
        {
            float median = PerfTrack.MedianMs > 0f ? PerfTrack.MedianMs : 16.7f;
            float excess = Math.Max(1f, frameMs - median);
            if (loadingPhase)
            {
                return HitchCause.Loading;
            }
            if (firstFrames)
            {
                return HitchCause.FirstFrames;
            }
            if (saveMs >= 0.5 * excess)
            {
                // Before Switching: the game's autosave switches to the first asteroid for its picture.
                return HitchCause.Saving;
            }
            if (switching)
            {
                return HitchCause.Switching;
            }
            if (gcPauseMs >= 0.0 ? gcPauseMs >= 0.5 * excess : gcRan)
            {
                return HitchCause.Memory;
            }
            if (PerfFrame.WaitForLastFrame(out float waitMs) && waitMs >= 0.5f * excess)
            {
                PerfFrame.SpendWait();
                WaitingNamed++;
                return HitchCause.Waiting;
            }
            if (Arrived && colonyShown && PerfTrack.PlaySinceLoad < 10f)
            {
                return HitchCause.Settling;
            }
            return HitchCause.Unknown;
        }

        /// <summary>Adds the hitch to its cause's numbers, the time lost, the freeze list and the autosave totals.</summary>
        private static void CountHitch(HitchCause cause, float frameMs, bool freeze, bool unpaused, bool autosave)
        {
            int c = (int)cause;
            CauseTimes[c]++;
            CauseTotal[c] += frameMs;
            if (frameMs > CauseWorst[c])
            {
                CauseWorst[c] = frameMs;
            }
            if (cause != HitchCause.Loading)
            {
                if (freeze)
                {
                    FreezeLostMs += frameMs;
                }
                else if (PerfTrack.PlaySinceLoad >= PerfTrack.SettleSeconds)
                {
                    // The same stutters the "a minute" count takes (the settling after a load left out).
                    StutterLostMs += frameMs;
                }
            }
            if (freeze)
            {
                Freezes++;
                eventHead = (eventHead + 1) % EventCount;
                events[eventHead] = new HitchEvent { At = Clock, Ms = frameMs, Cause = cause, Autosave = cause == HitchCause.Saving && autosave, Paused = !unpaused };
                if (eventCount < EventCount)
                {
                    eventCount++;
                }
            }
            if (cause == HitchCause.Saving && autosave)
            {
                Autosaves++;
                AutosaveTotalMs += frameMs;
                if (frameMs > AutosaveWorstMs)
                {
                    AutosaveWorstMs = frameMs;
                }
            }
        }

        /// <summary>The current second's headline numbers and the session's: clean-up pause, play time, frames, worst
        /// frame, histogram (unpaused play only, load left out).</summary>
        private static void AddSecond(float dt, float frameMs, bool unpaused, bool loadingPhase, double gcPauseHere)
        {
            if (loadingPhase)
            {
                return;
            }
            if (gcPauseHere > 0.0)
            {
                int g = (int)(secIndex % SecCount);
                if (gcPauseHere > secGcMax[g])
                {
                    secGcMax[g] = (float)gcPauseHere;
                }
            }
            if (!unpaused)
            {
                return;
            }
            int bin = Bin(frameMs);
            int s = (int)(secIndex % SecCount);
            secPlay[s] += dt;
            secFrames[s]++;
            secHist[s * Bins + bin]++;
            if (frameMs > secWorst[s])
            {
                secWorst[s] = frameMs;
            }
            sesPlay += dt;
            sesFrames++;
            sesHist[bin]++;
            if (frameMs > sesWorst)
            {
                sesWorst = frameMs;
            }
        }

        private static bool loadStartKnown;
        private static bool loadCounting;
        private static float loadAccumMs;

        /// <summary>Stutters and freezes put down to Waiting for simulation since loading (tests).</summary>
        public static int WaitingNamed;
        private static float lastIdleRealtime;
        private static object lastGame;

        private static int ActiveWorld()
        {
            ClusterManager cm = ClusterManager.Instance;
            return cm != null ? cm.activeWorldId : -1;
        }

        private static void CheckPauseFn()
        {
            if (pauseChecked)
            {
                return;
            }
            pauseChecked = true;
            try
            {
                MethodInfo m = typeof(GC).GetMethod("GetTotalPauseDuration", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
                if (m != null && m.ReturnType == typeof(TimeSpan))
                {
                    pauseFn = (Func<TimeSpan>)Delegate.CreateDelegate(typeof(Func<TimeSpan>), m);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PerfMonitor.GcPauseCheck", e);
                pauseFn = null;
            }
        }

        internal static int Bin(float ms)
        {
            if (ms <= 1f)
            {
                return 0;
            }
            int b = (int)(Math.Log(ms, 2.0) * 8.0);
            return b < 0 ? 0 : b >= Bins ? Bins - 1 : b;
        }

        internal static float BinMs(int bin)
        {
            return (float)Math.Pow(2.0, (bin + 0.5) / 8.0);
        }

        private static void AddFine(float ms, byte flags)
        {
            long idx = (long)(Clock / FineSpan);
            if (fineIndex < 0)
            {
                fineIndex = idx;
            }
            if (idx > fineIndex)
            {
                long gap = Math.Min(idx - fineIndex, FineCount);
                for (long i = 1; i <= gap; i++)
                {
                    int k = (int)((fineIndex + i) % FineCount);
                    fineMax[k] = 0f;
                    fineFlags[k] = 0;
                }
                fineIndex = idx;
            }
            int j = (int)(fineIndex % FineCount);
            if (ms > fineMax[j])
            {
                fineMax[j] = ms;
            }
            fineFlags[j] |= flags;
        }

        private static void AddCoarse(float ms, byte flags)
        {
            long idx = (long)(Clock / coarseSpan);
            while (idx > coarseIndex)
            {
                coarseMax.Add(coarseCurMax);
                coarseFlags.Add(coarseCurFlags);
                coarseCurMax = 0f;
                coarseCurFlags = 0;
                coarseIndex++;
                if (coarseMax.Count >= CoarseMax)
                {
                    // Twice the span: merge pairs.
                    int n = coarseMax.Count / 2;
                    for (int i = 0; i < n; i++)
                    {
                        coarseMax[i] = Math.Max(coarseMax[2 * i], coarseMax[2 * i + 1]);
                        coarseFlags[i] = (byte)(coarseFlags[2 * i] | coarseFlags[2 * i + 1]);
                    }
                    bool odd = coarseMax.Count % 2 == 1;
                    float lastMax = odd ? coarseMax[coarseMax.Count - 1] : 0f;
                    byte lastFlags = odd ? coarseFlags[coarseFlags.Count - 1] : (byte)0;
                    coarseMax.RemoveRange(n, coarseMax.Count - n);
                    coarseFlags.RemoveRange(n, coarseFlags.Count - n);
                    coarseSpan *= 2f;
                    coarseIndex = coarseMax.Count;
                    if (odd)
                    {
                        coarseCurMax = Math.Max(coarseCurMax, lastMax);
                        coarseCurFlags |= lastFlags;
                    }
                    idx = (long)(Clock / coarseSpan);
                }
            }
            if (ms > coarseCurMax)
            {
                coarseCurMax = ms;
            }
            coarseCurFlags |= flags;
        }

        private static void AdvanceSeconds()
        {
            long idx = (long)Clock;
            if (secIndex < 0)
            {
                secIndex = idx;
            }
            if (idx > secIndex)
            {
                long gap = Math.Min(idx - secIndex, SecCount);
                for (long i = 1; i <= gap; i++)
                {
                    int k = (int)((secIndex + i) % SecCount);
                    secPlay[k] = 0f;
                    secFrames[k] = 0;
                    secWorst[k] = 0f;
                    secGcMax[k] = 0f;
                    Array.Clear(secHist, k * Bins, Bins);
                }
                secIndex = idx;
            }
        }

        // ---- Reads for the window (only while it shows the tab) ----

        public static float RangeSeconds(int range)
        {
            return range == 0 ? 120f : range == 1 ? 600f : Math.Max(Clock, 1f);
        }

        /// <summary>Play in the range: seconds, frames, worst frame and the 99th-percentile frame time (ms).</summary>
        public static void Stats(int range, out float play, out int frames, out float worstMs, out float p99Ms)
        {
            int[] hist;
            if (range >= 2)
            {
                play = sesPlay;
                frames = sesFrames;
                worstMs = sesWorst;
                hist = sesHist;
            }
            else
            {
                int n = range == 0 ? 120 : 600;
                play = 0f;
                frames = 0;
                worstMs = 0f;
                Array.Clear(sumHist, 0, Bins);
                if (secIndex >= 0)
                {
                    for (int i = 0; i < n && i <= secIndex; i++)
                    {
                        int k = (int)((secIndex - i) % SecCount);
                        if (secFrames[k] == 0)
                        {
                            continue;
                        }
                        play += secPlay[k];
                        frames += secFrames[k];
                        if (secWorst[k] > worstMs)
                        {
                            worstMs = secWorst[k];
                        }
                        int o = k * Bins;
                        for (int b = 0; b < Bins; b++)
                        {
                            sumHist[b] += secHist[o + b];
                        }
                    }
                }
                hist = sumHist;
            }
            p99Ms = 0f;
            if (frames > 0)
            {
                int target = Math.Max(1, (int)Math.Ceiling(frames * 0.01));
                int seen = 0;
                for (int b = Bins - 1; b >= 0; b--)
                {
                    seen += hist[b];
                    if (seen >= target)
                    {
                        p99Ms = Math.Min(BinMs(b), worstMs);
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// Frame-time spread of play in the range (the same histogram as <see cref="Stats"/>, so the 99-in-100 figure is the
        /// Hitches tab's "slowest 1 frame in 100"): median, 9 in 10 and 99 in 100 (ms, bin centres, ~9 % steps).
        /// </summary>
        public static void Spread(int range, out float play, out int frames, out float worstMs, out float medianMs, out float p90Ms, out float p99Ms)
        {
            Stats(range, out play, out frames, out worstMs, out p99Ms);
            int[] hist = range >= 2 ? sesHist : sumHist;
            medianMs = Below(hist, frames, 0.5, worstMs);
            p90Ms = Below(hist, frames, 0.9, worstMs);
        }

        /// <summary>The bin under which the share q of the frames fall.</summary>
        private static float Below(int[] hist, int frames, double q, float worstMs)
        {
            if (frames <= 0)
            {
                return 0f;
            }
            int target = Math.Max(1, (int)Math.Ceiling(frames * q));
            int seen = 0;
            for (int b = 0; b < Bins; b++)
            {
                seen += hist[b];
                if (seen >= target)
                {
                    return Math.Min(BinMs(b), worstMs);
                }
            }
            return worstMs;
        }

        /// <summary>The longest memory clean-up pause in the last <paramref name="seconds"/> (ms; -1 where the runtime does not
        /// report its pauses, as on the original player's Mono).</summary>
        public static float LongestGcPause(int seconds)
        {
            if (!GcPauseKnown)
            {
                return -1f;
            }
            float m = 0f;
            if (secIndex < 0)
            {
                return 0f;
            }
            for (int i = 0; i < seconds && i < SecCount && i <= secIndex; i++)
            {
                int k = (int)((secIndex - i) % SecCount);
                if (secGcMax[k] > m)
                {
                    m = secGcMax[k];
                }
            }
            return m;
        }

        /// <summary>The graph's columns over the range: the longest frame in each and what kinds of frame it held.</summary>
        public static void Columns(int range, float[] max, byte[] flags)
        {
            int cols = max.Length;
            Array.Clear(max, 0, cols);
            Array.Clear(flags, 0, cols);
            float span = RangeSeconds(range);
            float from = Clock - span;
            if (range >= 2)
            {
                int n = coarseMax.Count;
                for (int i = 0; i <= n; i++)
                {
                    float t = (i + 0.5f) * coarseSpan;
                    float m = i < n ? coarseMax[i] : coarseCurMax;
                    byte f = i < n ? coarseFlags[i] : coarseCurFlags;
                    if (f == 0)
                    {
                        continue;
                    }
                    int c = Mathf.Clamp((int)((t - from) / span * cols), 0, cols - 1);
                    Put(max, flags, c, m, f);
                }
                return;
            }
            if (fineIndex < 0)
            {
                return;
            }
            int buckets = (int)(span / FineSpan);
            for (int i = 0; i < buckets && i <= fineIndex; i++)
            {
                long idx = fineIndex - i;
                int k = (int)(idx % FineCount);
                if (fineFlags[k] == 0)
                {
                    continue;
                }
                float t = (idx + 0.5f) * FineSpan;
                int c = (int)((t - from) / span * cols);
                if (c < 0)
                {
                    continue;
                }
                if (c >= cols)
                {
                    c = cols - 1;
                }
                Put(max, flags, c, fineMax[k], fineFlags[k]);
            }
        }

        private static void Put(float[] max, byte[] flags, int c, float m, byte f)
        {
            if (m > max[c])
            {
                max[c] = m;
            }
            flags[c] |= f;
        }

        /// <summary>The newest freezes, newest first.</summary>
        public static int Events(HitchEvent[] into)
        {
            int n = Math.Min(eventCount, into.Length);
            for (int i = 0; i < n; i++)
            {
                into[i] = events[(eventHead - i + EventCount) % EventCount];
            }
            return n;
        }

        /// <summary>Seconds in the colony since it was shown (0 before).</summary>
        public static float ColonySeconds => Arrived ? Clock - ArrivedAt : 0f;

        /// <summary>Tests: a one-line summary.</summary>
        public static string Summary()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, "clock={0:F1} arrived={1} load={2:F2} first={3:F3} firstSave={4:F3} start={5:F1} freezes={6} lostF={7:F0} lostS={8:F0} gcPause={9} causes=",
                Clock, Arrived, LoadSeconds, FirstFramesSeconds, FirstSaveSeconds, GameStartToMenu, Freezes, FreezeLostMs, StutterLostMs, GcPauseKnown);
            for (int i = 0; i < CauseCount; i++)
            {
                sb.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, "{0}:{1}/{2:F0}/{3:F0} ", (HitchCause)i, CauseTimes[i], CauseWorst[i], CauseTotal[i]);
            }
            return sb.ToString();
        }
    }
}
