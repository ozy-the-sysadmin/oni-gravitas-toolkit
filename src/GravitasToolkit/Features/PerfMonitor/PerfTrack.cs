using System;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace GravitasToolkit.Features.PerfMonitor
{
    /// <summary>What limits the frame rate, as the window says it.</summary>
    internal enum PerfHeld
    {
        None,
        Screen,
        Limit,
        Work,
    }

    /// <summary>
    /// The measurements behind the meter and the window, from one per-frame call (<see cref="Tick"/>): frame rate, the
    /// one stutter definition, whether the game keeps up with the chosen speed, the status light and what holds the frame
    /// rate back. Reads only (frame time, pause, speed, the game clock); changes nothing in the game.
    ///
    /// Stutter: a frame of unpaused colony play (not loading) of at least 20 ms and at least twice the median frame,
    /// right after a frame that was not slow. Under vsync with frames at the screen's rate the line is 1.75 screen
    /// refreshes instead of twice the median, so a picture shown twice always counts and a normal one never does.
    ///
    /// Light, checked every 0.5 s: red when over the last 5 s of play (3 s needed, frames over 1 s left out) the game
    /// advanced less than 95 % of the game time the chosen speed asks for (on after 2 checks, off after 2 checks above
    /// 97 %); yellow at 6 or more stutters in the last 10 s (on after 2 checks, off after 4 checks with 3 or fewer);
    /// green otherwise, at once when paused or outside a colony, and for the first 20 s of play after a load.
    /// </summary>
    internal static class PerfTrack
    {
        public const float MeasureSeconds = 20f;
        public const float SettleSeconds = 10f;
        private const float MinuteReadySeconds = 20f;
        private const int Ring = 8192;
        private const int MedianFrames = 256;
        private const float Check = 0.5f;
        private const int KeepUpBuckets = 10;
        private const int MinuteBuckets = 120;

        // ---- Results (read by the meter and the window) ----
        public static float Fps;
        public static int Light;
        public static float KeepUp = -1f;
        public static int Stutters10s;
        public static float MedianMs;
        public static bool InColony;
        public static bool Paused;
        public static int Speed = 1;
        public static float PlaySinceLoad;
        /// <summary>Seconds of play since loading in which stutters are counted (after the first 10 s of settling).</summary>
        public static float CountedPlay;
        public static float RefreshHz;
        /// <summary>The screen's rate to the nearest Hz, as the window shows it (see <see cref="ShownRate"/>).</summary>
        public static int ShownHz;
        public static bool VsyncAtScreen;
        /// <summary>Refreshes per picture in effect (Moono's override or the game's setting), read every 0.5 s.</summary>
        public static int VsyncCount;
        public static PerfHeld Held;
        public static int TargetFps;
        public static long Frames;
        /// <summary>Stutters since start (never reset; recordings take differences).</summary>
        public static long TotalStutters;

        /// <summary>Goes up each time <see cref="Fps"/> is taken (twice a second): the meter and the window refresh together on it.</summary>
        public static int Version;

        public static bool Measuring => InColony && PlaySinceLoad < MeasureSeconds;

        // ---- Frame ring ----
        private static readonly float[] ms = new float[Ring];
        private static readonly float[] at = new float[Ring];
        private static readonly bool[] stutter = new bool[Ring];
        private static int head;
        private static int count;
        private static readonly float[] medianBuf = new float[MedianFrames];

        private static float clock;
        private static bool prevNormal = true;
        private static float fpsTime;
        private static int fpsFrames;
        private static float checkTime;
        private static object lastGame;
        private static bool lastPlay;
        private static double lastGameTime;

        // Keep-up: half-second buckets of play.
        private static float bReal, bGame, bExpected;
        private static readonly float[] kuReal = new float[KeepUpBuckets];
        private static readonly float[] kuGame = new float[KeepUpBuckets];
        private static readonly float[] kuExpected = new float[KeepUpBuckets];
        private static int kuHead;

        // The last minute: half-second buckets of (seconds of play, stutters), settling after a load left out.
        private static float mPlay;
        private static int mStut;
        private static readonly float[] minPlay = new float[MinuteBuckets];
        private static readonly int[] minStut = new int[MinuteBuckets];
        private static int minHead;

        // Light hysteresis.
        private static bool red, yellow;
        private static int redOn, redOff, yellowOn, yellowOff;

        // Held-back hysteresis (3 s = 6 checks).
        private static PerfHeld heldCandidate;
        private static int heldChecks;

        /// <summary>Per-frame cost of <see cref="Tick"/> in Stopwatch ticks (summed; tests read and clear it).</summary>
        public static long CostTicks;

        public static void ResetAll()
        {
            Array.Clear(ms, 0, Ring);
            head = count = 0;
            Fps = 0f;
            fpsTime = 0f;
            fpsFrames = 0;
            Version++;
            lastGame = null;
            ResetColony();
            PerfHitches.ResetAll();
        }

        private static void ResetColony()
        {
            PlaySinceLoad = 0f;
            CountedPlay = 0f;
            red = yellow = false;
            redOn = redOff = yellowOn = yellowOff = 0;
            Light = 0;
            KeepUp = -1f;
            Stutters10s = 0;
            bReal = bGame = bExpected = 0f;
            Array.Clear(kuReal, 0, KeepUpBuckets);
            Array.Clear(kuGame, 0, KeepUpBuckets);
            Array.Clear(kuExpected, 0, KeepUpBuckets);
            Array.Clear(stutter, 0, Ring);
            RestartMinute();
            lastPlay = false;
            prevNormal = true;
            Held = PerfHeld.None;
            heldCandidate = PerfHeld.None;
            heldChecks = 0;
        }

        /// <summary>"Scan again": stutters a minute are counted again from now.</summary>
        public static void RestartMinute()
        {
            mPlay = 0f;
            mStut = 0;
            Array.Clear(minPlay, 0, MinuteBuckets);
            Array.Clear(minStut, 0, MinuteBuckets);
        }

        /// <summary>Stutters a minute over the last 60 s, per second of play; -1 until 20 s of play are counted.</summary>
        public static int StuttersPerMinute()
        {
            float play = mPlay;
            int n = mStut;
            for (int i = 0; i < MinuteBuckets; i++)
            {
                play += minPlay[i];
                n += minStut[i];
            }
            if (play < MinuteReadySeconds)
            {
                return -1;
            }
            return (int)Math.Round(n * 60.0 / play);
        }

        public static void Tick()
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f)
            {
                return;
            }
            Frames++;
            clock += dt;
            Game game = Game.Instance;
            if (!ReferenceEquals(game, lastGame))
            {
                lastGame = game;
                ResetColony();
            }
            InColony = game != null && !App.isLoading && !KMonoBehaviour.isLoadingScene && !App.IsExiting && game.GameStarted() && !game.IsLoading();
            SpeedControlScreen speed = SpeedControlScreen.Instance;
            Paused = !InColony || speed == null || speed.IsPaused || Time.timeScale <= 0f;
            if (speed != null)
            {
                Speed = speed.GetSpeed() + 1;
            }
            bool play = InColony && !Paused && dt < 1f;

            fpsTime += dt;
            fpsFrames++;
            if (fpsTime >= 0.5f)
            {
                Fps = fpsFrames / fpsTime;
                fpsTime = 0f;
                fpsFrames = 0;
                Version++;
            }

            float frameMs = dt * 1000f;
            float line = StutterLine();
            bool isStutter = play && frameMs >= line && prevNormal;
            prevNormal = frameMs < line;
            head = (head + 1) & (Ring - 1);
            ms[head] = frameMs;
            at[head] = clock;
            stutter[head] = isStutter;
            if (isStutter)
            {
                TotalStutters++;
            }
            if (count < Ring)
            {
                count++;
            }

            double gameTime = play ? GameSeconds() : 0.0;
            if (play)
            {
                PlaySinceLoad += dt;
                if (lastPlay)
                {
                    bReal += dt;
                    bGame += (float)(gameTime - lastGameTime);
                    bExpected += dt * Time.timeScale;
                }
                if (PlaySinceLoad >= SettleSeconds)
                {
                    CountedPlay += dt;
                    mPlay += dt;
                    if (isStutter)
                    {
                        mStut++;
                    }
                }
            }
            lastPlay = play;
            lastGameTime = gameTime;

            checkTime += dt;
            if (checkTime >= Check)
            {
                checkTime = 0f;
                CheckNow();
            }
            PerfHitches.Frame(dt, frameMs, play, InColony && !Paused, isStutter, InColony, gameTime);
            CostTicks += System.Diagnostics.Stopwatch.GetTimestamp() - t0;
        }

        /// <summary>Game seconds as a double: whole cycles plus the time in this one (the clock's float total loses
        /// precision on old colonies).</summary>
        private static double GameSeconds()
        {
            GameClock c = GameClock.Instance;
            if (c == null)
            {
                return 0.0;
            }
            return c.GetCycle() * 600.0 + c.GetTimeSinceStartOfCycle();
        }

        private static float StutterLine()
        {
            float median = MedianMs > 0f ? MedianMs : 16.7f;
            if (VsyncAtScreen && RefreshHz > 0f)
            {
                return Math.Max(20f, 1.75f * 1000f / RefreshHz);
            }
            return Math.Max(20f, 2f * median);
        }

        private static void CheckNow()
        {
            // Median of the recent frames.
            int n = Math.Min(count, MedianFrames);
            if (n > 0)
            {
                int k = 0;
                for (int i = 0; i < n; i++)
                {
                    int j = (head - i) & (Ring - 1);
                    if (k >= 8 && at[j] < clock - 2f)
                    {
                        // The last 2 s, or at least 8 frames: a slow phase shows within a check or two.
                        break;
                    }
                    float v = ms[j];
                    if (v < 1000f)
                    {
                        medianBuf[k++] = v;
                    }
                }
                if (k > 0)
                {
                    MedianMs = Select(medianBuf, k, k / 2);
                }
            }
            RefreshHz = ReadRefresh();
            TargetFps = Application.targetFrameRate;
            float period = RefreshHz > 0f ? 1000f / RefreshHz : 0f;
            VsyncCount = PerfEnvironment.EffectiveVsync();
            VsyncAtScreen = VsyncCount > 0 && period > 0f && Math.Abs(MedianMs - period * VsyncCount) <= 0.04f * period * VsyncCount;
            ShownHz = ShownRate();

            // Keep-up over the last 5 s of play.
            kuHead = (kuHead + 1) % KeepUpBuckets;
            kuReal[kuHead] = bReal;
            kuGame[kuHead] = bGame;
            kuExpected[kuHead] = bExpected;
            bReal = bGame = bExpected = 0f;
            float sr = 0f, sg = 0f, se = 0f;
            for (int i = 0; i < KeepUpBuckets; i++)
            {
                sr += kuReal[i];
                sg += kuGame[i];
                se += kuExpected[i];
            }
            KeepUp = sr >= 3f && se > 0f ? Math.Min(1f, sg / se) : -1f;

            // Stutters in the last 10 s.
            int s = 0;
            float from = clock - 10f;
            for (int i = 0; i < count; i++)
            {
                int j = (head - i) & (Ring - 1);
                if (at[j] < from)
                {
                    break;
                }
                if (stutter[j])
                {
                    s++;
                }
            }
            Stutters10s = s;

            minHead = (minHead + 1) % MinuteBuckets;
            minPlay[minHead] = mPlay;
            minStut[minHead] = mStut;
            mPlay = 0f;
            mStut = 0;

            UpdateLight();
            UpdateHeld();
        }

        private static void UpdateLight()
        {
            if (Paused || Measuring)
            {
                red = yellow = false;
                redOn = redOff = yellowOn = yellowOff = 0;
                Light = 0;
                return;
            }
            if (KeepUp >= 0f)
            {
                if (!red)
                {
                    redOn = KeepUp < 0.95f ? redOn + 1 : 0;
                    if (redOn >= 2)
                    {
                        red = true;
                        redOff = 0;
                    }
                }
                else
                {
                    redOff = KeepUp > 0.97f ? redOff + 1 : 0;
                    if (redOff >= 2)
                    {
                        red = false;
                        redOn = 0;
                    }
                }
            }
            if (!yellow)
            {
                yellowOn = Stutters10s >= 6 ? yellowOn + 1 : 0;
                if (yellowOn >= 2)
                {
                    yellow = true;
                    yellowOff = 0;
                }
            }
            else
            {
                yellowOff = Stutters10s <= 3 ? yellowOff + 1 : 0;
                if (yellowOff >= 4)
                {
                    yellow = false;
                    yellowOn = 0;
                }
            }
            Light = red ? 2 : yellow ? 1 : 0;
        }

        private static void UpdateHeld()
        {
            PerfHeld now;
            if (!InColony || Paused || Measuring)
            {
                now = PerfHeld.None;
            }
            else if (VsyncAtScreen && ReachesScreen(Fps))
            {
                // The typical frame waits for the screen and the rate is close to what the screen allows. When many frames
                // miss a refresh (34 fps on a 60 Hz screen), the game's own work is what holds it back, not the screen.
                now = PerfHeld.Screen;
            }
            else if (TargetFps > 0 && Fps >= 0.96f * TargetFps)
            {
                now = PerfHeld.Limit;
            }
            else
            {
                now = PerfHeld.Work;
            }
            if (now == PerfHeld.None || Held == PerfHeld.None)
            {
                Held = now;
                heldCandidate = now;
                heldChecks = 0;
                return;
            }
            if (now == Held)
            {
                heldChecks = 0;
                return;
            }
            if (now != heldCandidate)
            {
                heldCandidate = now;
                heldChecks = 0;
            }
            heldChecks++;
            if (heldChecks >= 6)
            {
                Held = now;
                heldChecks = 0;
            }
        }

        /// <summary>The frame rate is at least 90 % of what vertical sync allows on this screen (refresh rate / vsync count).</summary>
        public static bool ReachesScreen(float fps)
        {
            float hz = ShownHz > 0 ? ShownHz : RefreshHz;
            return hz > 0f && fps >= 0.9f * hz / Math.Max(1, VsyncCount);
        }

        /// <summary>The screen's refresh rate as the engine reports it; 0 when it does not say.</summary>
        private static float ReadRefresh()
        {
            try
            {
                return ReadRefreshRatio();
            }
            catch (Exception)
            {
                return 0f;
            }
        }

        /// <summary>
        /// The screen's rate as the window shows it, to the nearest Hz. Windows gives programs a whole number for screens
        /// that run at a fraction (59 for a 59.95 Hz screen, measured on the owner's PC: frames 16.68 ms apart under vsync),
        /// so while frames are held to the screen the rate is taken from the frames themselves (the median of the last 2 s)
        /// when it is within 1.5 Hz of the reported one; otherwise the reported rate is rounded.
        /// </summary>
        private static int ShownRate()
        {
            if (VsyncAtScreen && MedianMs > 0f)
            {
                float measured = 1000f * VsyncCount / MedianMs;
                if (Math.Abs(measured - RefreshHz) <= 1.5f)
                {
                    measuredHz = Mathf.RoundToInt(measured);
                    measuredFor = RefreshHz;
                }
            }
            if (measuredHz > 0 && measuredFor == RefreshHz)
            {
                // Kept while the screen reports the same rate, so a moment off the screen's pace does not change it.
                return measuredHz;
            }
            return Mathf.RoundToInt(RefreshHz);
        }

        private static int measuredHz;
        private static float measuredFor;

        /// <summary>Tests: the engine's value and the one shown.</summary>
        public static string RefreshSources()
        {
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "engine={0:F3} median={1:F3} vsyncAtScreen={2} shown={3}", RefreshHz, MedianMs, VsyncAtScreen, ShownHz);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static float ReadRefreshRatio()
        {
            double hz = Screen.currentResolution.refreshRateRatio.value;
            return hz > 1.0 && hz < 1000.0 ? (float)hz : 0f;
        }

        /// <summary>k-th smallest of the first n values (partial quickselect, reorders the buffer).</summary>
        private static float Select(float[] a, int n, int k)
        {
            int lo = 0, hi = n - 1;
            while (lo < hi)
            {
                float pivot = a[(lo + hi) >> 1];
                int i = lo, j = hi;
                while (i <= j)
                {
                    while (a[i] < pivot) i++;
                    while (a[j] > pivot) j--;
                    if (i <= j)
                    {
                        float t = a[i];
                        a[i] = a[j];
                        a[j] = t;
                        i++;
                        j--;
                    }
                }
                if (k <= j) hi = j;
                else if (k >= i) lo = i;
                else break;
            }
            return a[k];
        }
    }
}
