using System;
using System.Collections.Generic;
using System.Linq;
using OniKit.Ui;
using STRINGS;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ReportType = ReportManager.ReportType;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Reports. On the left every value of the chosen cycle's report; on the right the picked one: its curve over the last
    /// cycles, then what made and used it, or the Duplicants it is about. It opens on the last finished cycle. Nothing is
    /// changed here; the numbers and their format are the game's (<see cref="PcReportsData"/>).
    /// </summary>
    internal sealed class PcReportsWindow : PcWindow
    {
        private static readonly Color MadeColour = new Color32(0x39, 0x87, 0xe5, 0xff);
        private static readonly Color UsedColour = new Color32(0xd9, 0x59, 0x26, 0xff);
        private static readonly int[] Ranges = { 30, 100, 0 };

        /// <summary>The cycle asked for by the game while the window was not open yet.</summary>
        private int asked;
        private int day;
        private ReportType picked = ReportType.CaloriesCreated;
        private int range;
        private bool small;

        public override KScreen GameScreen => ManagementMenu.Instance != null ? ManagementMenu.Instance.reportsScreen : null;

        protected override string Title => PcScreensText.Reports;

        protected override float Width => 2000f;

        protected override float MaxHeight => 1000f;

        protected override void Opened()
        {
            day = PcReportsData.Nearest(asked > 0 ? asked : Mathf.Max(1, PcReportsData.Today - 1));
            asked = 0;
        }

        /// <summary>Shows the report of a cycle, now or once the window opens.</summary>
        public void Go(int cycle)
        {
            if (IsOpen)
            {
                Pick(cycle);
            }
            else
            {
                asked = cycle;
            }
        }

        public override void Forget()
        {
            base.Forget();
            asked = 0;
            picked = ReportType.CaloriesCreated;
            range = 0;
            PcReportsData.Forget();
        }

        /// <summary>Today's numbers move; those of a finished cycle do not.</summary>
        protected override int State()
        {
            int n = PcReportsData.Today;
            if (day == n)
            {
                foreach (ReportManager.ReportEntry entry in PcReportsData.Report(day).reportEntries)
                {
                    n = n * 31 + entry.accPositive.GetHashCode() + entry.accNegative.GetHashCode() * 7;
                }
            }
            return n;
        }

        protected override Func<System.Action> Before() => () => null;

        internal override void Keys()
        {
            int way = Input.GetKeyDown(KeyCode.LeftArrow) ? -1 : Input.GetKeyDown(KeyCode.RightArrow) ? 1 : 0;
            if (way != 0 && !KeyInput.TextFieldFocused())
            {
                Step(way);
            }
        }

        private void Step(int way)
        {
            int to = PcReportsData.Step(day, way);
            if (to > 0)
            {
                Show(() => day = to);
            }
        }

        private void Pick(int cycle) => Show(() => day = PcReportsData.Nearest(cycle));

        // ---- The title bar ----

        protected override void DrawHead(RectTransform head, float left, float right)
        {
            Root.GetComponent<Image>().color = PcTheme.A(PcTheme.Of(PcSurface.Page).PanelBase, 1f);
            const float middle = 230f;
            Arrow(head, left, -1, PcGlyphs.Left);
            string cycle = string.Format(UI.ENDOFDAYREPORT.DAY_TITLE, day);
            string when = day == PcReportsData.Today ? PcScreensText.SoFar : day == PcReportsData.Today - 1 ? (string)PcScreensText.Yesterday : null;
            float cycleW = UiText.Width(cycle, UiText.Body(17, T.T0, true)) + 2f;
            float whenW = when != null ? UiText.Width(when, UiText.Body(15, T.T2)) + 2f : 0f;
            float x = left + 38f + (middle - cycleW - (when != null ? whenW + 7f : 0f)) / 2f;
            PcKit.Label(head, "Cycle", cycle, x, 19f, cycleW, 38f, 17f, T.T0, true).overflowMode = TextOverflowModes.Overflow;
            if (when != null)
            {
                PcKit.Label(head, "When", when, x + cycleW + 7f, 19f, whenW, 38f, 15f, T.T2).overflowMode = TextOverflowModes.Overflow;
            }
            Arrow(head, left + 38f + middle, 1, PcGlyphs.Right);
            TextButton(head, PcScreensText.ColonySummary, null, right, 20f, true, () => ReportScreen.Instance.summaryButton.SignalClick(KKeyCode.Mouse0), out _);
        }

        private void Arrow(RectTransform head, float x, int way, Sprite glyph)
        {
            bool can = PcReportsData.Step(day, way) > 0;
            RectTransform rt = PcKit.Rect(head, way < 0 ? "Previous" : "Next", x, 19f, 38f, 38f);
            if (can)
            {
                Clickable(rt, T.Button, T.Band.a > 0f || T.FullBoxes ? T.ButtonOver : PcTheme.A(T.Ink, 0.18f), 9f, () => Step(way));
                PcKit.Tip(rt.gameObject, string.Format(UI.ENDOFDAYREPORT.DAY_TITLE, PcReportsData.Step(day, way)));
            }
            else
            {
                UiKit.Image(rt, PcTheme.A(T.Ink, 0.03f), PcShapes.Fill(9f, 0f));
            }
            PcKit.Icon(rt, "Icon", glyph, 10f, 10f, 18f, 18f, can ? T.T1 : PcTheme.A(T.T1, 0.25f));
        }

        // ---- The values ----

        protected override void DrawBody(RectTransform body, float w, float h)
        {
            small = PcLayout.Tight || h < 860f;
            float rail = PcLayout.Tight ? 300f : 400f, gap = PcLayout.Tight ? 22f : 34f;
            ReportManager.DailyReport report = PcReportsData.Report(day);
            PcReportValue shown = null;
            UiScroll list = Scroll(body, "Values", 0f, 0f, rail - RailGap, h);
            float row = small ? 32f : 42f, y = 0f, rowW = rail - RailGap - UiScroll.BarWidth - 4f;
            foreach (KeyValuePair<string, List<PcReportValue>> part in PcReportsData.Values())
            {
                y += y > 0f ? small ? 11f : 20f : 2f;
                Caption(list.Content, part.Key, 10f, y, rowW - 10f);
                y += small ? 22f : 25f;
                foreach (PcReportValue value in part.Value)
                {
                    ReportManager.ReportEntry entry = PcReportsData.Entry(report, value.Type);
                    bool on = value.Type == picked;
                    shown = on ? value : shown;
                    // The game's rule for its own lines; the picked one stays, or its curve would be gone.
                    if (value.Group.reportIfZero || on || entry != null && entry.accumulate != 0f)
                    {
                        DrawValue(list.Content, value, PcReportsData.Main(value, entry), on, y, rowW, row);
                        y += row + (small ? 0f : 2f);
                    }
                }
            }
            list.ContentHeight = y;
            Restore("Values");
            PcKit.Rule(body, "Border", rail, 0f, 1f, h);
            DrawPage(PcKit.Rect(body, "Page", rail + gap, 0f, w - rail - gap, h), shown, PcReportsData.Entry(report, shown.Type), w - rail - gap, h);
        }

        private void DrawValue(Transform parent, PcReportValue value, float amount, bool on, float y, float w, float h)
        {
            RectTransform rt = PcKit.Rect(parent, "Value " + value.Type, 0f, y, w, h);
            Color rest = PcTheme.A(T.Ink, on ? 0.16f : 0f);
            Clickable(rt, rest, on ? rest : PcTheme.A(T.Ink, 0.07f), 10f, () => Show(() => picked = value.Type));
            if (on)
            {
                UiKit.Image(UiKit.Fill(rt, "Ring"), T.T3, PcShapes.Outline(10f, 0f, 1f));
            }
            float icon = small ? 23f : 27f;
            PcKit.Icon(rt, "Icon", value.Icon, 11f + (30f - icon) / 2f, (h - icon) / 2f, icon, icon, value.Shape ? T.T1 : Color.white);
            float size = small ? 15.5f : 16.5f;
            string text = value.Total(amount);
            LocText number = PcKit.Label(rt, "Amount", text, w - 11f - 150f, 0f, 150f, h, size,
                value.WrongWay(amount) ? T.Att : amount == 0f && value.Group.groupFormatfn == null ? T.T3 : T.T0, true, false, TextAlignmentOptions.Right);
            number.overflowMode = TextOverflowModes.Overflow;
            PcKit.SetLines(PcKit.Label(rt, "Name", string.Empty, 52f, 0f, w - 52f - 21f - PcKit.Width(number, text), h, size, T.T1, true), value.Name, false);
        }

        // ---- The picked value ----

        private void DrawPage(RectTransform page, PcReportValue value, ReportManager.ReportEntry entry, float w, float h)
        {
            float y = small ? 30f : 36f;
            PcKit.Label(page, "Heading", value.Name, 0f, 0f, w, y, small ? 25f : 30f, T.T0, false, true);
            y += small ? 8f : 12f;
            float figure = small ? 44f : 52f;
            float x = 0f;
            float positive = entry != null ? entry.Positive : 0f, negative = entry != null ? 0f - entry.Negative : 0f;
            float main = PcReportsData.Main(value, entry);
            bool flow = value.Kind == PcReportKind.Flow;
            switch (value.Kind)
            {
                case PcReportKind.Flow:
                    x = Figure(page, x, y, PcScreensText.Made, value.Text(positive), MadeColour);
                    x = Figure(page, x, y, PcScreensText.Used, value.Text(negative), UsedColour);
                    Figure(page, x, y, PcScreensText.Difference, value.Total(main), null, value.WrongWay(main));
                    break;
                case PcReportKind.Lost:
                    Figure(page, x, y, PcScreensText.Lost, value.Text(main));
                    break;
                case PcReportKind.Done:
                    x = Figure(page, x, y, PcScreensText.Completed, value.Text(main));
                    Figure(page, x, y, PcScreensText.Added, value.Text(positive));
                    break;
                case PcReportKind.Caught:
                    x = Figure(page, x, y, PcScreensText.Caught, value.Text(positive));
                    Figure(page, x, y, PcScreensText.Cured, value.Text(negative));
                    break;
                case PcReportKind.Change:
                    Figure(page, x, y, PcScreensText.TotalChange, value.Total(main), null, value.WrongWay(main), PcReportsData.Reasons(value, entry));
                    break;
                case PcReportKind.Time:
                    Figure(page, x, y, PcScreensText.Average, value.Text(main), null, false, PcReportsData.Reasons(value, entry));
                    break;
                default:
                    Figure(page, x, y, PcScreensText.Total, value.Text(main));
                    break;
            }
            RectTransform ranges = PcKit.Rect(page, "Ranges", 0f, y + figure - 57f, w, 57f);
            Segments(ranges, 0f, new List<string> { string.Format(PcScreensText.Cycles, Ranges[0]), Ranges[1].ToString(), PcScreensText.All }, range, i => Show(() => range = i));
            RectTransform segments = (RectTransform)ranges.Find("Segments");
            segments.anchoredPosition = new Vector2(w - segments.sizeDelta.x, segments.anchoredPosition.y);
            y += figure + (small ? 10f : 14f);

            float chartH = small ? Mathf.Clamp(h * 0.36f, 190f, 330f) : 330f;
            PcReportsChart chart = PcReportsChart.Add(page, 0f, y, w, chartH);
            chart.Value = value;
            chart.First = PcReportsData.First;
            chart.Today = PcReportsData.Today;
            chart.Chosen = day;
            chart.Range = Ranges[range];
            chart.Picked = Pick;
            chart.Lines.Add(new PcReportsChart.Series { Name = PcScreensText.Made, Colour = MadeColour, Values = PcReportsData.Curve(value, false) });
            if (flow)
            {
                chart.Lines.Add(new PcReportsChart.Series { Name = PcScreensText.Used, Colour = UsedColour, Values = PcReportsData.Curve(value, true) });
            }
            chart.Draw();
            y += chartH + (small ? 12f : 20f);
            DrawSources(page, value, entry, y, w, h - y);
        }

        /// <summary>A number under its name; returns where the next goes.</summary>
        private float Figure(Transform page, float x, float y, string name, string amount, Color? key = null, bool wrong = false, string tip = null)
        {
            float size = small ? 21f : 26f, at = 0f;
            RectTransform rt = PcKit.Rect(page, "Figure " + name, x, y, 10f, small ? 44f : 52f);
            if (key != null)
            {
                UiKit.Image(PcKit.Rect(rt, "Key", 0f, 9f, 14f, 3f), key.Value, PcShapes.Fill(1.5f, 0f));
                at = 22f;
            }
            LocText caption = PcKit.Label(rt, "Name", name, at, 0f, 300f, 20f, 15f, T.T2, true);
            LocText number = PcKit.Label(rt, "Amount", amount, 0f, small ? 21f : 24f, 400f, small ? 24f : 28f, size, wrong ? T.Att : T.T0, true);
            float w = Mathf.Max(at + PcKit.Width(caption, name), PcKit.Width(number, amount)) + 2f;
            rt.sizeDelta = new Vector2(w, rt.sizeDelta.y);
            if (tip != null)
            {
                UiKit.Image(rt, Color.clear, null, true);
                PcKit.Tip(rt.gameObject, tip);
            }
            return x + w + 38f;
        }

        // ---- Where it comes from ----

        private void DrawSources(RectTransform page, PcReportValue value, ReportManager.ReportEntry entry, float y, float w, float h)
        {
            const float gap = 44f;
            float half = (w - gap) / 2f;
            switch (value.Kind)
            {
                case PcReportKind.Flow:
                    DrawParts(page, "Made", PcScreensText.MadeBy, value, PcReportsData.Notes(value, entry, false), 0f, y, half, h, half, PcScreensText.Nothing);
                    DrawParts(page, "Used", PcScreensText.UsedBy, value, PcReportsData.Notes(value, entry, true), half + gap, y, half, h, half, PcScreensText.Nothing);
                    break;
                case PcReportKind.Lost:
                    DrawParts(page, "Lost", PcScreensText.LostBy, value, PcReportsData.Notes(value, entry, true), 0f, y, w, h, half, PcScreensText.Nothing);
                    break;
                case PcReportKind.Done:
                    DrawParts(page, "Done", PcScreensText.Completed, value, PcReportsData.Notes(value, entry, true), 0f, y, w, h, 300f, PcScreensText.Nothing);
                    break;
                case PcReportKind.Caught:
                    DrawParts(page, "Caught", PcScreensText.Caught, value, PcReportsData.Contexts(value, entry), 0f, y, half, h, 210f, PcScreensText.Nobody);
                    DrawParts(page, "Cured", PcScreensText.Cured, value, PcReportsData.Contexts(value, entry, true), half + gap, y, half, h, 210f, PcScreensText.Nobody);
                    break;
                default:
                    bool people = value.Kind != PcReportKind.Count || value.Type == ReportType.LevelUp || value.Type == ReportType.ToiletIncident || value.Type == ReportType.DiseaseStatus;
                    DrawParts(page, "Who", people ? PcScreensText.Duplicants : value.Name, value, PcReportsData.Contexts(value, entry), 0f, y, w, h,
                        people ? 230f : 270f, people ? PcScreensText.Nobody : PcScreensText.Nothing);
                    break;
            }
        }

        /// <summary>A titled list in as many columns of at least <paramref name="least"/> as fit.</summary>
        private void DrawParts(RectTransform page, string name, string caption, PcReportValue value, List<PcReportPart> parts, float x, float y, float w, float h, float least, string none)
        {
            const float gap = 34f;
            Caption(page, caption, x, y + 2f, w);
            float row = small ? 36f : 42f, icon = small ? 27f : 32f, size = small ? 15f : 16f;
            UiScroll list = Scroll(page, name, x, y + 28f, w, h - 28f);
            float inner = w - UiScroll.BarWidth - 4f;
            if (parts.Count == 0)
            {
                PcKit.Label(list.Content, "None", none, 0f, 0f, inner, row, size, T.T2);
            }
            int columns = Mathf.Max(1, Mathf.FloorToInt((inner + gap) / (least + gap)));
            float cell = (inner - gap * (columns - 1)) / columns;
            bool pictures = parts.Any(part => part.Icon != null);
            for (int i = 0; i < parts.Count; i++)
            {
                PcReportPart part = parts[i];
                RectTransform rt = PcKit.Rect(list.Content, "Part", i % columns * (cell + gap), i / columns * row, cell, row);
                PcKit.Plate(rt, "Line", 0f, 0f, cell, 1f, PcTheme.A(T.Ink, 0.06f));
                float at = 0f;
                if (pictures)
                {
                    PcKit.Icon(rt, "Icon", part.Icon, 1f, (row - icon) / 2f, icon, icon, part.Icon == PcGlyphs.People ? T.T1 : Color.white);
                    at = icon + 13f;
                }
                string text = value.Kind == PcReportKind.Change ? value.Total(part.Amount) : value.Text(part.Amount);
                LocText number = PcKit.Label(rt, "Amount", text, cell - 200f, 0f, 200f, row, size,
                    value.Kind == PcReportKind.Change && value.WrongWay(part.Amount) ? T.Att : T.T0, true, false, TextAlignmentOptions.Right);
                number.overflowMode = TextOverflowModes.Overflow;
                PcKit.SetLines(PcKit.Label(rt, "Name", string.Empty, at, 0f, cell - at - 10f - PcKit.Width(number, text), row, size, T.T1, true), part.Name, part.Tip == null);
                if (part.Tip != null)
                {
                    UiKit.Image(rt, Color.clear, null, true);
                    PcKit.Tip(rt.gameObject, part.Tip);
                }
            }
            list.ContentHeight = Mathf.Ceil(parts.Count / (float)columns) * row;
            Restore(name);
        }
    }
}
