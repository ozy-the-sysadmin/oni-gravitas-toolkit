using System;
using System.Collections.Generic;
using OniKit.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The curve of a report's value over the cycles, one or two lines in one mesh. The mouse over it reads a cycle; a click
    /// picks it. A cycle without a report is a gap, and today, which is not over, a point of its own.
    /// </summary>
    internal sealed class PcReportsChart : MaskableGraphic, IPointerEnterHandler, IPointerMoveHandler, IPointerExitHandler, IPointerClickHandler
    {
        private const float Foot = 26f;
        private const float Head = 8f;
        private const int LeastCycles = 30;
        private const float TextSize = 14f;

        /// <summary>More cycles than this are drawn as the lowest and highest of a few at a time.</summary>
        private const int MostPoints = 1200;

        public sealed class Series
        {
            public string Name;
            public Color Colour;
            public float[] Values;
        }

        public PcReportValue Value;
        public readonly List<Series> Lines = new List<Series>();
        public int First, Today, Chosen;
        /// <summary>Cycles shown; 0 for all.</summary>
        public int Range;
        public Action<int> Picked;

        private readonly List<Vector2> points = new List<Vector2>();
        private readonly List<Vector2> stretch = new List<Vector2>();
        private int from, to;
        private float left, right, bottom, low, high, step;
        private RectTransform mark, card;
        private readonly List<RectTransform> dots = new List<RectTransform>();
        private readonly List<LocText> amounts = new List<LocText>();
        private LocText heading;
        private int over = -1;

        private static PcTheme T => PcTheme.Current;

        private Vector2 Size => rectTransform.sizeDelta;

        public static PcReportsChart Add(Transform parent, float x, float y, float w, float h)
        {
            RectTransform rt = PcKit.Rect(parent, "Chart", x, y, w, h);
            rt.gameObject.AddComponent<CanvasRenderer>();
            return rt.gameObject.AddComponent<PcReportsChart>();
        }

        public void Draw()
        {
            int cycles = Range > 0 ? Range : Today - First + 1;
            from = Mathf.Max(First, Mathf.Min(Chosen, Today - cycles + 1));
            to = Mathf.Max(from + LeastCycles - 1, Mathf.Min(from + cycles - 1, Today));
            float lowest = 0f, highest = 0f;
            foreach (Series series in Lines)
            {
                for (int day = from; day <= Mathf.Min(to, Today); day++)
                {
                    float v = series.Values[day - First];
                    if (!float.IsNaN(v))
                    {
                        lowest = Mathf.Min(lowest, v);
                        highest = Mathf.Max(highest, v);
                    }
                }
            }
            // A time is kept in seconds and shown in percent of a cycle; food is kept in calories and shown in kcal.
            float unit = Value.Kind == PcReportKind.Time ? Constants.SECONDS_PER_CYCLE / 100f : Value.Type == ReportManager.ReportType.CaloriesCreated ? 1000f : 1f;
            step = Nice(Mathf.Max(highest - lowest, unit) / 4f / unit) * unit;
            if (Value.Kind != PcReportKind.Flow && Value.Kind != PcReportKind.Lost)
            {
                step = Mathf.Max(step, unit);
            }
            high = Mathf.Ceil(highest / step - 0.001f) * step;
            low = Mathf.Floor(lowest / step + 0.001f) * step;
            high = high > low ? high : low + step;

            bottom = Size.y - Foot;
            int rows = Mathf.RoundToInt((high - low) / step);
            string[] names = new string[rows + 1];
            TextStyleSetting style = UiText.Body(Mathf.RoundToInt(TextSize), T.T2);
            for (int i = 0; i <= rows; i++)
            {
                float v = low + i * step;
                names[i] = Mathf.Abs(v) < step / 2f ? "0" : Value.Text(v);
                left = Mathf.Max(left, UiText.Width(names[i], style) + 12f);
            }
            right = Size.x - 14f;
            if (Lines.Count > 1)
            {
                foreach (Series series in Lines)
                {
                    right = Mathf.Min(right, Size.x - UiText.Width(series.Name, UiText.Body(Mathf.RoundToInt(TextSize), T.T1, true)) - 16f);
                }
            }
            for (int i = 0; i <= rows; i++)
            {
                PcKit.Label(transform, "Amount", names[i], 0f, Y(low + i * step) - 10f, left - 8f, 20f, TextSize, T.T2, false, false, TextAlignmentOptions.Right);
            }
            int every = Mathf.Max(1, Mathf.RoundToInt(Nice((to - from) / 6f)));
            for (int day = Mathf.CeilToInt(from / (float)every) * every; day <= to; day += every)
            {
                PcKit.Label(transform, "Cycle", day.ToString(), X(day) - 40f, Size.y - 20f, 80f, 20f, TextSize, T.T2, false, false, TextAlignmentOptions.Center);
            }
            NameLines();
            foreach (Series series in Lines)
            {
                float v = series.Values[Today - First];
                if (to >= Today && !float.IsNaN(v))
                {
                    PcKit.Icon(transform, "Today", PcGlyphs.Dot, X(Today) - 4f, Y(v) - 4f, 8f, 8f, series.Colour);
                }
            }
            Mark(PcKit.Rect(transform, "Chosen", 0f, 0f, 2f, bottom), 0.55f, Chosen, null);
            mark = PcKit.Rect(transform, "Pointed", 0f, 0f, 2f, bottom);
            Mark(mark, 0.25f, Chosen, dots);
            BuildCard();
            Point();
            SetVerticesDirty();
        }

        /// <summary>The names of two lines beside their ends, apart from each other.</summary>
        private void NameLines()
        {
            if (Lines.Count < 2)
            {
                return;
            }
            float[] ends = new float[Lines.Count];
            for (int i = 0; i < ends.Length; i++)
            {
                ends[i] = bottom;
                for (int day = Mathf.Min(to, Today - 1); day >= from; day--)
                {
                    float v = Lines[i].Values[day - First];
                    if (!float.IsNaN(v))
                    {
                        ends[i] = Y(v);
                        break;
                    }
                }
            }
            if (Mathf.Abs(ends[0] - ends[1]) < 18f)
            {
                float middle = Mathf.Min((ends[0] + ends[1]) / 2f, bottom - 9f), half = ends[0] <= ends[1] ? -9f : 9f;
                ends[0] = middle + half;
                ends[1] = middle - half;
            }
            for (int i = 0; i < ends.Length; i++)
            {
                PcKit.Label(transform, "LineName", Lines[i].Name, right + 12f, ends[i] - 10f, Size.x - right - 8f, 20f, TextSize, T.T1, true).overflowMode = TextOverflowModes.Overflow;
            }
        }

        /// <summary>A line across the chart at a cycle, with a dot on each curve.</summary>
        private void Mark(RectTransform line, float strength, int day, List<RectTransform> kept)
        {
            UiKit.Image(line, PcTheme.A(T.Ink, strength));
            foreach (Series series in Lines)
            {
                RectTransform dot = PcKit.Rect(line, "Dot", -6f, 0f, 14f, 14f);
                PcKit.Icon(dot, "Edge", PcGlyphs.Dot, 0f, 0f, 14f, 14f, PcTheme.A(T.PanelBase, 1f));
                PcKit.Icon(dot, "Fill", PcGlyphs.Dot, 2f, 2f, 10f, 10f, series.Colour);
                kept?.Add(dot);
                Dot(dot, series, day);
            }
            line.anchoredPosition = new Vector2(X(day) - 1f, 0f);
        }

        private void Dot(RectTransform dot, Series series, int day)
        {
            float v = series.Values[day - First];
            dot.gameObject.SetActive(!float.IsNaN(v));
            if (!float.IsNaN(v))
            {
                dot.anchoredPosition = new Vector2(-6f, 7f - Y(v));
            }
        }

        private void BuildCard()
        {
            card = PcKit.Panel(transform, "Reading", 0f, 10f, 100f, 100f, PcPanelKind.Solid, out Image fill);
            fill.color = PcTheme.A(T.PanelBase, 1f);
            fill.raycastTarget = false;
            heading = PcKit.Label(card, "Cycle", string.Empty, 14f, 9f, 300f, 20f, 15f, T.T2);
            for (int i = 0; i < Lines.Count; i++)
            {
                float y = 33f + 24f * i;
                if (Lines.Count > 1)
                {
                    UiKit.Image(PcKit.Rect(card, "Key", 14f, y + 9f, 12f, 3f), Lines[i].Colour, PcShapes.Fill(1.5f, 0f));
                }
                amounts.Add(PcKit.Label(card, "Amount", string.Empty, Lines.Count > 1 ? 34f : 14f, y, 400f, 22f, 15.5f, T.T0, true));
            }
        }

        private void Point()
        {
            bool shown = over >= 0;
            mark.gameObject.SetActive(shown);
            card.gameObject.SetActive(shown);
            if (!shown)
            {
                return;
            }
            mark.anchoredPosition = new Vector2(X(over) - 1f, 0f);
            string cycle = string.Format(STRINGS.UI.ENDOFDAYREPORT.DAY_TITLE, over);
            UiKit.SetText(heading, over == Today ? cycle + "  " + PcScreensText.SoFar : cycle);
            float w = PcKit.Width(heading, heading.text);
            for (int i = 0; i < Lines.Count; i++)
            {
                Dot(dots[i], Lines[i], over);
                float v = Lines[i].Values[over - First];
                string text = float.IsNaN(v) ? PcScreensText.NoReport : Lines.Count > 1 ? Lines[i].Name + "  " + Value.Text(v) : Value.Total(v);
                UiKit.SetText(amounts[i], text);
                w = Mathf.Max(w, PcKit.Width(amounts[i], text) + (Lines.Count > 1 ? 20f : 0f));
            }
            w += 30f;
            float x = X(over) + 16f;
            UiKit.Place(card, x + w > Size.x ? X(over) - w - 14f : x, 10f, w, 42f + 24f * Lines.Count);
        }

        private float X(int day) => left + (day - from) / (float)(to - from) * (right - left);

        private float Y(float value) => Head + (high - value) / (high - low) * (bottom - Head);

        /// <summary>The round number at or above a positive one.</summary>
        private static float Nice(float v)
        {
            float power = Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(v)));
            float q = v / power;
            return (q <= 1.001f ? 1f : q <= 2.001f ? 2f : q <= 5.001f ? 5f : 10f) * power;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (step <= 0f)
            {
                return;
            }
            for (float v = low; v <= high + step / 2f; v += step)
            {
                points.Clear();
                points.Add(new Vector2(left, Y(v)));
                points.Add(new Vector2(right, Y(v)));
                PcLines.Stroke(vh, points, 1f, PcTheme.A(T.Ink, Mathf.Abs(v) < step / 2f ? 0.24f : 0.08f));
            }
            int last = Mathf.Min(to, Today - 1);
            int bunch = Mathf.CeilToInt((last - from + 1) * 2f / MostPoints);
            foreach (Series series in Lines)
            {
                points.Clear();
                for (int day = from; day <= last; day += Mathf.Max(1, bunch))
                {
                    if (bunch > 1)
                    {
                        Bunch(vh, series, day, Mathf.Min(last, day + bunch - 1));
                    }
                    else
                    {
                        AddPoint(vh, series, day);
                    }
                }
                Flush(vh, series);
            }
        }

        private void AddPoint(VertexHelper vh, Series series, int day)
        {
            float v = series.Values[day - First];
            if (float.IsNaN(v))
            {
                Flush(vh, series);
            }
            else
            {
                points.Add(new Vector2(X(day), Y(v)));
            }
        }

        private void Bunch(VertexHelper vh, Series series, int start, int end)
        {
            int lowest = -1, highest = -1;
            for (int day = start; day <= end; day++)
            {
                float v = series.Values[day - First];
                if (float.IsNaN(v))
                {
                    continue;
                }
                lowest = lowest < 0 || v < series.Values[lowest - First] ? day : lowest;
                highest = highest < 0 || v > series.Values[highest - First] ? day : highest;
            }
            if (lowest < 0)
            {
                Flush(vh, series);
                return;
            }
            AddPoint(vh, series, Mathf.Min(lowest, highest));
            if (lowest != highest)
            {
                AddPoint(vh, series, Mathf.Max(lowest, highest));
            }
        }

        private void Flush(VertexHelper vh, Series series)
        {
            // A cycle alone between two gaps.
            if (points.Count == 1)
            {
                points[0] -= new Vector2(1.5f, 0f);
                points.Add(points[0] + new Vector2(3f, 0f));
            }
            // Each stretch by itself: a line through a sharp peak would thin out towards it.
            for (int i = 1; i < points.Count; i++)
            {
                stretch.Clear();
                stretch.Add(points[i - 1]);
                stretch.Add(points[i]);
                PcLines.Stroke(vh, stretch, 2f, series.Colour);
            }
            points.Clear();
        }

        // ---- The mouse ----

        private int DayAt(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, e.position, e.pressEventCamera ?? e.enterEventCamera, out Vector2 at);
            float x = at.x - rectTransform.rect.xMin;
            return Mathf.Clamp(Mathf.RoundToInt(from + (x - left) / (right - left) * (to - from)), from, Mathf.Min(to, Today));
        }

        public void OnPointerEnter(PointerEventData e) => OnPointerMove(e);

        public void OnPointerMove(PointerEventData e)
        {
            int day = DayAt(e);
            if (day != over)
            {
                over = day;
                Point();
            }
        }

        public void OnPointerExit(PointerEventData e)
        {
            over = -1;
            Point();
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left)
            {
                Picked(DayAt(e));
            }
        }
    }
}
