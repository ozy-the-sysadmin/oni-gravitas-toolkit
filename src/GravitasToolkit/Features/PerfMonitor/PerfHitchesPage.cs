using System;
using System.Globalization;
using GravitasToolkit.Core.Ui;
using GravitasToolkit.Features.Blueprints.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PerfMonitor
{
    /// <summary>
    /// The Hitches tab: four headline boxes (play only, loading left out), the frame-time graph over 2 minutes, 10 minutes
    /// or since loading, the newest freezes, the table by cause, time lost and loading times. Fixed layout (every text has
    /// its own box). Reads <see cref="PerfHitches"/> and <see cref="PerfTrack"/> only while the tab shows: texts on each
    /// refresh (twice a second), the graph's picture at most once a second.
    /// </summary>
    internal sealed class PerfHitchesPage
    {
        private const float Pad = 14f;
        private const float GraphW = 420f;
        private const float GraphH = 140f;
        private const float LeftX = Pad;
        private const float RightX = 446f;
        private const float RightW = 296f;
        private const float Row = 18f;

        internal static readonly Color GraphBack = UiPalette.Hex(0x2a2e3d);
        internal static readonly Color GridLine = UiPalette.Hex(0x4a5068);
        internal static readonly Color BarPlay = UiPalette.Hex(0x4f9fbe);
        internal static readonly Color BarOther = UiPalette.Hex(0x666b80);

        private readonly LocText[] boxValue = new LocText[4];
        private readonly UiButton[] ranges = new UiButton[3];
        private readonly LocText[] eventTime = new LocText[5];
        private readonly LocText[] eventCause = new LocText[5];
        private readonly LocText[] eventLength = new LocText[5];
        private readonly LocText[] causeTimes = new LocText[PerfHitches.CauseCount];
        private readonly LocText[] causeWorst = new LocText[PerfHitches.CauseCount];
        private readonly LocText[] causeTotal = new LocText[PerfHitches.CauseCount];
        private readonly LocText[] lostValue = new LocText[2];
        private readonly LocText[] loadValue = new LocText[4];
        private LocText eventsEmpty;
        private LocText footNote;
        private readonly Image[] eventRule = new Image[5];
        private LocText causeHeading;
        private LocText axisLeft;
        private RectTransform line60;
        private RectTransform line100;

        private PerfHitchGraph graph;
        private readonly float[] colMax = new float[(int)GraphW];
        private readonly byte[] colFlags = new byte[(int)GraphW];
        private readonly HitchEvent[] eventBuf = new HitchEvent[5];
        private float graphAge = 99f;

        public int Range { get; private set; }

        /// <summary>Times the graph was drawn (tests).</summary>
        public static int Draws;

        /// <summary>Time of the last graph drawing in ms (tests).</summary>
        public static double DrawMs;

        public PerfHitchesPage(RectTransform page, float pageH)
        {
            float w = PerfWindow.WinW - 4f - 2f * Pad;

            // Headline boxes, full width.
            string[] names = { PerfText.HitchAverage, PerfText.HitchSlowest, PerfText.HitchWorst, PerfText.SmallStutters };
            float bw = (w - 3f * 8f) / 4f;
            for (int i = 0; i < 4; i++)
            {
                RectTransform box = UiKit.Rect(page, "Box" + i);
                UiKit.Place(box, Pad + i * (bw + 8f), 10f, bw, 50f);
                UiKit.Image(box, PerfWindow.Panel2, UiGlyphs.Rounded);
                PerfWindow.FitLabel(PerfWindow.Text(box, names[i], 13, PerfOverlay.Muted, 10f, 3f, bw - 20f, 20f), 13);
                boxValue[i] = PerfWindow.Text(box, PerfText.Dash, 18, Color.white, 10f, 21f, bw - 20f, 28f, true);
            }

            // Graph: a mesh of one bar per column, rebuilt at most once a second (no texture upload).
            RectTransform graphRect = UiKit.Rect(page, "Graph");
            UiKit.Place(graphRect, LeftX, 70f, GraphW, GraphH);
            graphRect.gameObject.AddComponent<CanvasRenderer>();
            graph = graphRect.gameObject.AddComponent<PerfHitchGraph>();
            graph.raycastTarget = false;
            graph.Max = colMax;
            graph.Flags = colFlags;
            RectTransform graph0 = graphRect;
            line60 = GridLabel(graph0, PerfText.Graph60, 1000f / 60f);
            line100 = GridLabel(graph0, PerfText.Graph100, 100f);

            // Under the graph: time axis and legend.
            axisLeft = PerfWindow.Text(page, PerfText.Ago2Min, 12, PerfOverlay.Muted, LeftX, 211f, 84f, 19f);
            PerfWindow.FitLabel(PerfWindow.Text(page, PerfText.Now, 12, PerfOverlay.Muted, LeftX + GraphW - 40f, 211f, 40f, 19f, false, TextAlignmentOptions.MidlineRight), 12);
            Legend(page, LeftX + 92f, PerfOverlay.Warn, PerfText.LegendStutter, 64f);
            Legend(page, LeftX + 160f, PerfOverlay.Bad, PerfText.LegendFreeze, 64f);
            Legend(page, LeftX + 228f, BarOther, PerfText.LegendOther, 140f);

            // Range buttons.
            string[] rangeNames = { PerfText.Range2Min, PerfText.Range10Min, PerfText.RangeSession };
            float[] rangeW = { 72f, 72f, 130f };
            float rx = LeftX;
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                UiButton b = UiButton.Create(page, "Range" + i, rangeNames[i], null, rx, 234f, rangeW[i], 26f, () => ClickRange(index), null, UiButtonKind.Blue, 13);
                b.OnColour = UiPalette.Hex(0x3f7f99);
                ranges[i] = b;
                rx += rangeW[i] + 6f;
            }

            // Newest freezes.
            PerfWindow.Text(page, PerfText.RecentFreezes, 16, Color.white, LeftX, 268f, GraphW, 22f, true, TextAlignmentOptions.MidlineLeft, false, true);
            for (int i = 0; i < 5; i++)
            {
                float y = 292f + i * 22f;
                eventTime[i] = PerfWindow.Text(page, "", 13, PerfOverlay.Muted, LeftX, y, 86f, 22f);
                eventCause[i] = PerfWindow.Text(page, "", 13, Color.white, LeftX + 90f, y, 250f, 22f);
                eventLength[i] = PerfWindow.Text(page, "", 13, Color.white, LeftX + GraphW - 80f, y, 80f, 22f, false, TextAlignmentOptions.MidlineRight);
                eventRule[i] = UiKit.Rule(page, "R", LeftX, y + 21f, GraphW, 1f, UiPalette.WithAlpha(Color.white, 0.06f));
            }
            eventsEmpty = PerfWindow.Text(page, PerfText.NoFreezes, 13, PerfOverlay.Muted, LeftX, 292f, GraphW, 22f);

            // By cause.
            causeHeading = PerfWindow.Text(page, PerfText.ByCause, 15, Color.white, RightX, 70f, RightW, 22f, true, TextAlignmentOptions.MidlineLeft, false, true);
            PerfWindow.FitLabel(PerfWindow.Text(page, PerfText.CauseHead, 12, PerfOverlay.Muted, RightX, 94f, 162f, Row), 12);
            PerfWindow.FitLabel(PerfWindow.Text(page, PerfText.TimesHead, 12, PerfOverlay.Muted, RightX + 160f, 94f, 38f, Row, false, TextAlignmentOptions.MidlineRight), 12);
            PerfWindow.FitLabel(PerfWindow.Text(page, PerfText.WorstHead, 12, PerfOverlay.Muted, RightX + 198f, 94f, 49f, Row, false, TextAlignmentOptions.MidlineRight), 12);
            PerfWindow.FitLabel(PerfWindow.Text(page, PerfText.TotalHead, 12, PerfOverlay.Muted, RightX + 247f, 94f, 49f, Row, false, TextAlignmentOptions.MidlineRight), 12);
            for (int i = 0; i < PerfHitches.CauseCount; i++)
            {
                float y = 113f + i * Row;
                PerfWindow.FitLabel(PerfWindow.Text(page, PerfText.CauseName(i), 13, PerfOverlay.Muted, RightX, y, 162f, Row), 13);
                causeTimes[i] = PerfWindow.Text(page, PerfText.Dash, 13, Color.white, RightX + 160f, y, 38f, Row, false, TextAlignmentOptions.MidlineRight);
                causeWorst[i] = PerfWindow.Text(page, PerfText.Dash, 13, Color.white, RightX + 198f, y, 49f, Row, false, TextAlignmentOptions.MidlineRight);
                causeTotal[i] = PerfWindow.Text(page, PerfText.Dash, 13, Color.white, RightX + 247f, y, 49f, Row, false, TextAlignmentOptions.MidlineRight);
                UiKit.Rule(page, "R", RightX, y + Row - 1f, RightW, 1f, UiPalette.WithAlpha(Color.white, 0.06f));
            }

            // Time lost.
            PerfWindow.Text(page, PerfText.TimeLost, 15, Color.white, RightX, 260f, RightW, 22f, true, TextAlignmentOptions.MidlineLeft, false, true);
            string[] lostNames = { PerfText.LostFreezes, PerfText.LostStutters };
            for (int i = 0; i < 2; i++)
            {
                float y = 283f + i * Row;
                PerfWindow.FitLabel(PerfWindow.Text(page, lostNames[i], 13, PerfOverlay.Muted, RightX, y, 150f, Row), 13);
                lostValue[i] = PerfWindow.Text(page, PerfText.Dash, 13, Color.white, RightX + 150f, y, RightW - 150f, Row, false, TextAlignmentOptions.MidlineRight);
            }

            // Loading.
            PerfWindow.Text(page, PerfText.LoadingHead, 15, Color.white, RightX, 325f, RightW, 22f, true, TextAlignmentOptions.MidlineLeft, false, true);
            string[] loadNames = { PerfText.StartToMenu, PerfText.LoadingColony, PerfText.FirstFrames, PerfText.FirstSave };
            for (int i = 0; i < 4; i++)
            {
                float y = 349f + i * Row;
                PerfWindow.FitLabel(PerfWindow.Text(page, loadNames[i], 13, PerfOverlay.Muted, RightX, y, 190f, Row), 13);
                loadValue[i] = PerfWindow.Text(page, PerfText.Dash, 13, Color.white, RightX + 190f, y, RightW - 190f, Row, false, TextAlignmentOptions.MidlineRight);
            }

            float footY = pageH - 34f;
            foot = new PerfFoot(pageH);
            foot.Add(UiKit.Rule(page, "FootRule", Pad, footY, w, 1f, UiPalette.WithAlpha(Color.white, 0.08f)));
            footNote = PerfWindow.Text(page, PerfText.HitchNote, 13, PerfOverlay.Muted, Pad, footY + 4f, w, 26f);
            foot.Add(footNote);
            SetRange(0);
        }

        private readonly PerfFoot foot;

        /// <summary>The page's height changed (the window takes the screen's free height): the footer stays at the bottom.</summary>
        public void Resize(float pageH) => foot.Resize(pageH);

        private RectTransform GridLabel(RectTransform graph, string text, float ms)
        {
            float y = GraphH * (1f - Frac(ms));
            RectTransform back = UiKit.Rect(graph, "Grid");
            UiKit.Place(back, 3f, y - 17f, 46f, 16f);
            UiKit.Image(back, UiPalette.Hex(0x2a2e3d, 0.85f), null);
            PerfWindow.FitLabel(PerfWindow.Text(back, text, 11, PerfOverlay.Muted, 3f, -1f, 42f, 18f), 11);
            return back;
        }

        private static void Legend(RectTransform page, float x, Color colour, string text, float w)
        {
            UiKit.Rule(page, "Swatch", x, 216f, 9f, 9f, colour);
            PerfWindow.FitLabel(PerfWindow.Text(page, text, 12, PerfOverlay.Muted, x + 13f, 211f, w - 14f, 19f), 12);
        }

        /// <summary>The graph is drawn again at the next refresh (tab shown, window opened).</summary>
        public void ForceGraph()
        {
            graphAge = 99f;
        }

        private void ClickRange(int index)
        {
            SetRange(index);
            graphAge = 99f;
            Refresh(0f);
        }

        private void SetRange(int index)
        {
            Range = index;
            for (int i = 0; i < 3; i++)
            {
                ranges[i].On = i == index;
            }
        }

        private static string Ms(float ms)
        {
            return ms < 1000f ? F(PerfText.Ms0, ms) : F(PerfText.Seconds2, ms / 1000f);
        }

        private static string Seconds(float s)
        {
            return s < 10f ? F(PerfText.Seconds2, s) : s < 600f ? F(PerfText.Seconds1, s) : F(PerfText.Seconds0, s);
        }

        /// <summary>Time lost to small stutters over the play counted: "0.42 s in 95 s of play".</summary>
        private static string LostInPlay(float lostSeconds, float play)
        {
            string lost = Seconds(lostSeconds);
            return play < 120f ? F(PerfText.LostInSecondsPlay, lost, Mathf.FloorToInt(play)) : F(PerfText.LostInMinutesPlay, lost, Mathf.FloorToInt(play / 60f));
        }

        private static string F(string format, params object[] args)
        {
            return string.Format(CultureInfo.InvariantCulture, format, args);
        }

        /// <summary>Texts now; the graph's picture when a second has passed (or at once after a range click).</summary>
        public void Refresh(float sinceLast)
        {
            bool colony = PerfTrack.InColony;
            PerfHitches.Stats(Range, out float play, out int frames, out float worst, out float p99);
            bool ready = colony && play >= PerfHitches.ReadySeconds && frames >= 100;
            if (!colony)
            {
                UiKit.SetText(boxValue[0], PerfText.Dash);
                UiKit.SetText(boxValue[1], PerfText.Dash);
                UiKit.SetText(boxValue[2], PerfText.Dash);
            }
            else if (!ready)
            {
                UiKit.SetText(boxValue[0], PerfText.MeasuringShort);
                UiKit.SetText(boxValue[1], PerfText.MeasuringShort);
                UiKit.SetText(boxValue[2], frames > 0 ? Ms(worst) : (string)PerfText.MeasuringShort);
            }
            else
            {
                UiKit.SetText(boxValue[0], F(PerfText.Fps2, Mathf.RoundToInt(frames / play)));
                UiKit.SetText(boxValue[1], F(PerfText.Fps2, p99 > 0f ? Mathf.RoundToInt(1000f / p99) : 0));
                UiKit.SetText(boxValue[2], Ms(worst));
            }
            UiKit.SetText(boxValue[3], PerfWindow.StuttersText(out bool warn));
            boxValue[3].color = warn ? PerfOverlay.Warn : Color.white;

            UiKit.SetText(axisLeft, Range == 0 ? PerfText.Ago2Min : Range == 1 ? PerfText.Ago10Min : PerfText.AgoLoaded);

            int n = colony ? PerfHitches.Events(eventBuf) : 0;
            for (int i = 0; i < 5; i++)
            {
                if (i < n)
                {
                    HitchEvent e = eventBuf[i];
                    float ago = PerfHitches.Clock - e.At;
                    UiKit.SetText(eventTime[i], ago < 60f ? F(PerfText.SecondsAgo, Mathf.FloorToInt(ago)) : F(PerfText.MinutesAgo, Mathf.FloorToInt(ago / 60f)));
                    string cause = e.Autosave ? (string)PerfText.Autosave : PerfText.CauseName((int)e.Cause);
                    UiKit.SetText(eventCause[i], e.Paused && e.Cause != HitchCause.Loading ? F(PerfText.WhilePaused, cause) : cause);
                    UiKit.SetText(eventLength[i], Ms(e.Ms));
                }
                else
                {
                    UiKit.SetText(eventTime[i], "");
                    UiKit.SetText(eventCause[i], "");
                    UiKit.SetText(eventLength[i], "");
                }
            }
            eventsEmpty.gameObject.SetActive(n == 0);
            UiKit.SetText(eventsEmpty, colony ? PerfText.NoFreezes : PerfText.NoColonyFreezes);
            for (int i = 0; i < 5; i++)
            {
                eventRule[i].enabled = colony;
            }
            UiKit.SetText(footNote, colony ? PerfText.HitchNoteTimed : PerfText.HitchNoteMenu);

            float since = PerfHitches.ColonySeconds;
            UiKit.SetText(causeHeading, colony && since >= 60f ? F(PerfText.ByCauseFor, Mathf.FloorToInt(since / 60f)) : (string)PerfText.ByCause);
            for (int i = 0; i < PerfHitches.CauseCount; i++)
            {
                int times = PerfHitches.CauseTimes[i];
                UiKit.SetText(causeTimes[i], times > 0 ? times.ToString("N0", CultureInfo.InvariantCulture) : PerfText.Dash);
                UiKit.SetText(causeWorst[i], times > 0 ? Ms(PerfHitches.CauseWorst[i]) : PerfText.Dash);
                UiKit.SetText(causeTotal[i], times > 0 ? Seconds(PerfHitches.CauseTotal[i] / 1000f) : PerfText.Dash);
            }

            if (colony && PerfHitches.Arrived)
            {
                UiKit.SetText(lostValue[0], F(PerfText.LostSinceLoading, Seconds(PerfHitches.FreezeLostMs / 1000f)));
                // Same start and the same "Measuring…" as the Small stutters box (the a-minute count).
                UiKit.SetText(lostValue[1], PerfTrack.StuttersPerMinute() < 0 ? (string)PerfText.MeasuringShort
                    : LostInPlay(PerfHitches.StutterLostMs / 1000f, PerfTrack.CountedPlay));
            }
            else
            {
                UiKit.SetText(lostValue[0], PerfText.Dash);
                UiKit.SetText(lostValue[1], PerfText.Dash);
            }

            UiKit.SetText(loadValue[0], PerfHitches.GameStartToMenu >= 0f ? Seconds(PerfHitches.GameStartToMenu) : (string)PerfText.NotMeasured);
            if (colony)
            {
                UiKit.SetText(loadValue[1], PerfHitches.LoadSeconds >= 0f ? Seconds(PerfHitches.LoadSeconds) : (string)PerfText.NotMeasured);
                UiKit.SetText(loadValue[2], PerfHitches.FirstFramesSeconds >= 0f ? Seconds(PerfHitches.FirstFramesSeconds) : (string)PerfText.MeasuringShort);
                UiKit.SetText(loadValue[3], PerfHitches.FirstSaveSeconds >= 0f ? Seconds(PerfHitches.FirstSaveSeconds) : (string)PerfText.NoneYet);
            }
            else
            {
                UiKit.SetText(loadValue[1], PerfText.Dash);
                UiKit.SetText(loadValue[2], PerfText.Dash);
                UiKit.SetText(loadValue[3], PerfText.Dash);
            }

            graphAge += sinceLast;
            if (graphAge >= 1f)
            {
                graphAge = 0f;
                DrawGraph(colony);
            }
        }

        private void DrawGraph(bool colony)
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            if (colony)
            {
                PerfHitches.Columns(Range, colMax, colFlags);
            }
            else
            {
                Array.Clear(colMax, 0, colMax.Length);
                Array.Clear(colFlags, 0, colFlags.Length);
            }
            graph.SetVerticesDirty();
            Draws++;
            DrawMs = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        }

        public void Destroy()
        {
        }

        /// <summary>Height of a frame time in the graph (0..1): logarithmic from 2 ms (bottom) to 2 s (top).</summary>
        internal static float Frac(float ms)
        {
            if (ms <= 2f)
            {
                return 0f;
            }
            float f = (float)(Math.Log(ms / 2.0) / Math.Log(1000.0));
            return f > 1f ? 1f : f;
        }

        /// <summary>Tests: what the tab shows.</summary>
        public string State()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("range=").Append(Range).Append(" boxes=[");
            for (int i = 0; i < 4; i++) sb.Append(boxValue[i].text).Append(i < 3 ? " | " : "]");
            sb.Append(" events=[");
            for (int i = 0; i < 5; i++) if (eventCause[i].text.Length > 0) sb.Append(eventTime[i].text).Append(' ').Append(eventCause[i].text).Append(' ').Append(eventLength[i].text).Append("; ");
            sb.Append("] causes=[");
            for (int i = 0; i < PerfHitches.CauseCount; i++) sb.Append(PerfText.CauseName(i)).Append(':').Append(causeTimes[i].text).Append('/').Append(causeWorst[i].text).Append('/').Append(causeTotal[i].text).Append("; ");
            sb.Append("] lost=[").Append(lostValue[0].text).Append(" | ").Append(lostValue[1].text).Append("] loading=[");
            for (int i = 0; i < 4; i++) sb.Append(loadValue[i].text).Append(i < 3 ? " | " : "]");
            sb.Append(" draws=").Append(Draws).Append(" drawMs=").Append(DrawMs.ToString("F2", CultureInfo.InvariantCulture));
            return sb.ToString();
        }
    }
}
