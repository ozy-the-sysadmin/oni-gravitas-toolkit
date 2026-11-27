using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using GravitasToolkit.Core.Ui;
using GravitasToolkit.Features.Blueprints.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PerfMonitor
{
    /// <summary>
    /// The Colony tab: the verdict, Right now, then a list that scrolls inside the window (the wheel scrolls it, never the
    /// camera): what this colony's measurements show (findings, then the short Moono entry when not on Moono), and what costs
    /// the most in this colony (the measuring pass's groups, each opening to its largest parts). The footer has the
    /// measuring state and the Measure button. Every text has its own box; the list's layout changes only when its content
    /// changes (a finding appears, a measurement ends, a group is opened), never with the numbers.
    /// </summary>
    internal sealed class PerfColonyPage
    {
        private const float Pad = 14f;
        private const float RowH = 22f;
        private const float PartH = 20f;
        private const int MaxFindings = 12;
        private const int MaxParts = 8;
        private const float ScrollBar = 12f;

        private static readonly Color Ink = UiPalette.Hex(0xe9ebf2);
        private static readonly Color Bar = UiPalette.Hex(0x62c8e8);
        private static readonly Color BarRest = UiPalette.Hex(0x6d7183);

        private readonly float w;
        private readonly float cw;
        private Image verdictDot;
        private LocText verdictTitle, verdictLine, verdictAdvice;
        private readonly LocText[] nowLabel = new LocText[4];
        private readonly LocText[] nowValue = new LocText[4];
        private BpScroll scroll;
        private LocText findingsHead;
        private LocText findingsEmpty;
        private readonly RectTransform[] fBox = new RectTransform[MaxFindings];
        private readonly LocText[] fTitle = new LocText[MaxFindings];
        private readonly LocText[] fBody = new LocText[MaxFindings];
        private RectTransform moono;
        private LocText moonoText;
        private RectTransform moonoButton, moonoAccent;
        private LocText costHead, costSub, costStatus, costNote, costMissing;
        private RectTransform colHead;
        private readonly RectTransform[] gRow = new RectTransform[PerfGroups.Count];
        private readonly LocText[] gArrow = new LocText[PerfGroups.Count];
        private readonly LocText[] gName = new LocText[PerfGroups.Count];
        private readonly LocText[] gCount = new LocText[PerfGroups.Count];
        private readonly LocText[] gMs = new LocText[PerfGroups.Count];
        private readonly LocText[] gShare = new LocText[PerfGroups.Count];
        private readonly Image[] gBar = new Image[PerfGroups.Count];
        private readonly LocText[] gEach = new LocText[PerfGroups.Count];
        private readonly LocText[] gGain = new LocText[PerfGroups.Count];
        private readonly RectTransform[] pRow = new RectTransform[MaxParts];
        private readonly LocText[] pName = new LocText[MaxParts];
        private readonly LocText[] pMs = new LocText[MaxParts];
        private readonly LocText[] pShare = new LocText[MaxParts];
        private RectTransform totalRow;
        private LocText totalMs;
        private LocText status;
        private UiButton measure;

        private readonly List<PerfFinding> findings = new List<PerfFinding>();
        private int expanded = -1;
        private string layoutKey = "";
        private readonly int[] order = new int[PerfGroups.Count];

        /// <summary>Tests: the group rows' rectangles are clickable by their names "Group<i>".</summary>
        public int Expanded => expanded;

        public PerfColonyPage(RectTransform page, float pageW, float pageH)
        {
            w = pageW - 2f * Pad;
            cw = w - ScrollBar;
            BuildTop(page);
            float top = ListTop;
            float footY = pageH - 44f;
            view = UiKit.Rect(page, "List");
            UiKit.Place(view, Pad, top, w, footY - top - 6f);
            scroll = BpScroll.Create(view, "Scroll");
            BuildList(scroll.Content);
            foot = new PerfFoot(pageH);
            foot.Add(UiKit.Rule(page, "FootRule", Pad, footY, w, 1f, UiPalette.WithAlpha(Color.white, 0.08f)));
            status = PerfWindow.Text(page, PerfText.ScanNever, 13, PerfOverlay.Muted, Pad, footY + 8f, w - 190f, 28f);
            measure = UiButton.Create(page, "Measure", PerfText.Measure, null, Pad + w - 180f, footY + 8f, 180f, 28f, ClickMeasure, null, UiButtonKind.Blue, 14);
            foot.Add(status);
            foot.Add(measure);
        }

        private const float ListTop = 118f;
        private readonly RectTransform view;
        private readonly PerfFoot foot;

        /// <summary>The page's height changed (the window takes the screen's free height): the list takes the new room and
        /// the footer stays at the bottom.</summary>
        public void Resize(float pageH)
        {
            foot.Resize(pageH);
            view.sizeDelta = new Vector2(view.sizeDelta.x, pageH - 44f - ListTop - 6f);
            scroll.SetOffset(scroll.Offset);
        }

        private void BuildTop(RectTransform page)
        {
            RectTransform box = UiKit.Rect(page, "Verdict");
            UiKit.Place(box, Pad, 10f, w, 62f);
            UiKit.Image(box, PerfWindow.Panel2, UiGlyphs.Rounded);
            verdictDot = UiKit.Icon(box, "Dot", UiGlyphs.Dot, PerfOverlay.Good, 12f, 9f, 12f);
            verdictTitle = PerfWindow.Text(box, "", 17, Color.white, 32f, 0f, w - 44f, 28f, true, TextAlignmentOptions.MidlineLeft, false, true);
            verdictLine = PerfWindow.Text(box, "", 13, Ink, 32f, 24f, w - 44f, 18f);
            verdictAdvice = PerfWindow.Text(box, "", 13, PerfOverlay.Muted, 32f, 41f, w - 44f, 18f);

            string[] names = { PerfText.FrameRate, PerfText.KeepsUp, PerfText.SmallStutters, PerfText.HeldBackBy };
            float cell = w / 4f;
            for (int i = 0; i < 4; i++)
            {
                float x = Pad + i * cell;
                nowLabel[i] = PerfWindow.Text(page, names[i], 12, PerfOverlay.Muted, x + 2f, 74f, cell - 8f, 20f);
                nowValue[i] = PerfWindow.Text(page, PerfText.Dash, 14, Color.white, x + 2f, 94f, cell - 8f, 20f, true);
            }
        }

        private void BuildList(RectTransform c)
        {
            findingsHead = PerfWindow.Text(c, PerfText.FindingsHeading, 15, Color.white, 0f, 0f, cw, 22f, true, TextAlignmentOptions.MidlineLeft, false, true);
            findingsEmpty = PerfWindow.Text(c, PerfText.FindingsNoneYet, 13, PerfOverlay.Muted, 0f, 0f, cw, 20f);
            for (int i = 0; i < MaxFindings; i++)
            {
                RectTransform b = UiKit.Rect(c, "Finding" + i);
                UiKit.Place(b, 0f, 0f, cw, 40f);
                UiKit.Rule(b, "Mark", 0f, 3f, 3f, 14f, PerfWindow.Accent);
                fTitle[i] = PerfWindow.Text(b, "", 13, Color.white, 10f, 0f, cw - 10f, 20f, true);
                fBody[i] = PerfWindow.Text(b, "", 13, PerfOverlay.Muted, 10f, 20f, cw - 10f, 20f, false, TextAlignmentOptions.TopLeft, true);
                fBox[i] = b;
                b.gameObject.SetActive(false);
            }
            if (!PerfEnvironment.OnMoono)
            {
                moono = UiKit.Rect(c, "Moono");
                UiKit.Place(moono, 0f, 0f, cw, 70f);
                UiKit.Image(moono, PerfWindow.Panel2, UiGlyphs.Rounded);
                moonoAccent = UiKit.Rule(moono, "Accent", 0f, 0f, 3f, 70f, PerfWindow.Accent).rectTransform;
                moonoText = PerfWindow.Text(moono, PerfText.MoonoShort, 13, Ink, 12f, 6f, cw - 20f, 34f, false, TextAlignmentOptions.TopLeft, true);
                moonoButton = (RectTransform)UiButton.Create(moono, "Open", PerfText.MoonoButton, UiGlyphs.External, 12f, 40f, 230f, 24f, () =>
                {
                    PerfWindow.MoonoClicks++;
                    PerfWindow.OpenUrl(PerfText.MoonoUrl);
                }, PerfText.MoonoUrl, UiButtonKind.Pink, 12).transform;
            }

            costHead = PerfWindow.Text(c, PerfText.CostHeading, 15, Color.white, 0f, 0f, cw * 0.5f, 22f, true, TextAlignmentOptions.MidlineLeft, false, true);
            costSub = PerfWindow.Text(c, "", 12, PerfOverlay.Muted, cw * 0.5f, 0f, cw * 0.5f, 22f, false, TextAlignmentOptions.MidlineRight);
            costStatus = PerfWindow.Text(c, PerfText.CostNever, 13, PerfOverlay.Muted, 0f, 0f, cw, 36f, false, TextAlignmentOptions.TopLeft, true);

            colHead = UiKit.Rect(c, "Columns");
            UiKit.Place(colHead, 0f, 0f, cw, 18f);
            PerfWindow.FitLabel(Cell(colHead, PerfText.ColGroup, ColName, 12, PerfOverlay.Muted, TextAlignmentOptions.MidlineLeft, 18f), 12);
            PerfWindow.FitLabel(Cell(colHead, PerfText.ColCount, ColCount, 12, PerfOverlay.Muted, TextAlignmentOptions.MidlineRight, 18f), 12);
            PerfWindow.FitLabel(Cell(colHead, PerfText.ColMsFrame, ColMs, 12, PerfOverlay.Muted, TextAlignmentOptions.MidlineRight, 18f), 12);
            PerfWindow.FitLabel(Cell(colHead, PerfText.ColShareWord, ColShare, 12, PerfOverlay.Muted, TextAlignmentOptions.MidlineRight, 18f), 12);
            PerfWindow.FitLabel(Cell(colHead, PerfText.ColEach, ColEach, 12, PerfOverlay.Muted, TextAlignmentOptions.MidlineRight, 18f), 12);
            PerfWindow.FitLabel(Cell(colHead, PerfText.ColGain, ColGain, 12, PerfOverlay.Muted, TextAlignmentOptions.MidlineRight, 18f), 12);
            UiKit.Rule(colHead, "Rule", 0f, 17f, cw, 1f, UiPalette.WithAlpha(Color.white, 0.12f));

            for (int g = 0; g < PerfGroups.Count; g++)
            {
                int id = g;
                RectTransform row = UiKit.Rect(c, "Group" + g);
                UiKit.Place(row, 0f, 0f, cw, RowH);
                Image back = UiKit.Image(row, UiPalette.WithAlpha(Color.white, 0f), null, true);
                UiPointer p = row.gameObject.AddComponent<UiPointer>();
                p.Click = e =>
                {
                    if (e.button == UnityEngine.EventSystems.PointerEventData.InputButton.Left)
                    {
                        ToggleGroup(id);
                    }
                };
                p.Enter = e => back.color = UiPalette.WithAlpha(Color.white, 0.05f);
                p.Exit = e => back.color = UiPalette.WithAlpha(Color.white, 0f);
                gArrow[g] = PerfWindow.Text(row, PerfText.Expand, 12, PerfOverlay.Muted, 0f, 0f, 14f, RowH);
                gName[g] = PerfWindow.FitLabel(Cell(row, PerfText.GroupName(g), ColName, 13, PerfGroups.Remainder(g) ? PerfOverlay.Muted : Color.white, TextAlignmentOptions.MidlineLeft, RowH), 13);
                gCount[g] = Cell(row, "", ColCount, 13, Ink, TextAlignmentOptions.MidlineRight, RowH);
                gMs[g] = Cell(row, "", ColMs, 13, Color.white, TextAlignmentOptions.MidlineRight, RowH);
                gShare[g] = Cell(row, "", ColShare, 13, Ink, TextAlignmentOptions.MidlineRight, RowH);
                gBar[g] = UiKit.Rule(row, "Bar", ColBar.x, 8f, 1f, 6f, PerfGroups.Remainder(g) ? BarRest : Bar);
                gEach[g] = Cell(row, "", ColEach, 13, Ink, TextAlignmentOptions.MidlineRight, RowH);
                gGain[g] = Cell(row, "", ColGain, 13, PerfOverlay.Good, TextAlignmentOptions.MidlineRight, RowH);
                UiKit.Rule(row, "Rule", 0f, RowH - 1f, cw, 1f, UiPalette.WithAlpha(Color.white, 0.05f));
                gRow[g] = row;
            }
            for (int i = 0; i < MaxParts; i++)
            {
                RectTransform row = UiKit.Rect(c, "Part" + i);
                UiKit.Place(row, 0f, 0f, cw, PartH);
                pName[i] = PerfWindow.FitLabel(PerfWindow.Text(row, "", 12, PerfOverlay.Muted, ColName.x + 14f, 0f, ColMs.x - ColName.x - 18f, PartH), 12);
                pMs[i] = Cell(row, "", ColMs, 12, PerfOverlay.Muted, TextAlignmentOptions.MidlineRight, PartH);
                pShare[i] = Cell(row, "", ColShare, 12, PerfOverlay.Muted, TextAlignmentOptions.MidlineRight, PartH);
                pRow[i] = row;
            }
            totalRow = UiKit.Rect(c, "Total");
            UiKit.Place(totalRow, 0f, 0f, cw, RowH);
            Cell(totalRow, PerfText.TotalRow, ColName, 13, Color.white, TextAlignmentOptions.MidlineLeft, RowH, true);
            totalMs = Cell(totalRow, "", ColMs, 13, Color.white, TextAlignmentOptions.MidlineRight, RowH, true);
            Cell(totalRow, F(PerfText.Percent, 100), ColShare, 13, Color.white, TextAlignmentOptions.MidlineRight, RowH, true);
            costNote = PerfWindow.Text(c, PerfText.CostNote, 12, PerfOverlay.Muted, 0f, 0f, cw, 40f, false, TextAlignmentOptions.TopLeft, true);
            costMissing = PerfWindow.Text(c, "", 12, PerfOverlay.Muted, 0f, 0f, cw, 30f, false, TextAlignmentOptions.TopLeft, true);
        }

        private Rect ColName => new Rect(16f, 0f, 214f, 0f);
        private Rect ColCount => new Rect(230f, 0f, 110f, 0f);
        private Rect ColMs => new Rect(cw - 486f + 140f, 0f, 70f, 0f);
        private Rect ColShare => new Rect(ColMs.x + 74f, 0f, 52f, 0f);
        private Rect ColBar => new Rect(ColShare.x + 58f, 0f, 56f, 0f);
        private Rect ColEach => new Rect(ColBar.x + 58f, 0f, 76f, 0f);
        private Rect ColGain => new Rect(ColEach.x + 78f, 0f, cw - (ColEach.x + 78f), 0f);

        private static LocText Cell(Transform parent, string text, Rect col, int size, Color colour, TextAlignmentOptions align, float h, bool bold = false)
        {
            return PerfWindow.Text(parent, text, size, colour, col.x, 0f, col.width, h, bold, align);
        }

        // ---- Clicks ----

        private void ClickMeasure()
        {
            if (!PerfTrack.InColony || PerfScan.Busy)
            {
                return;
            }
            PerfScan.Start();
            PerfTrack.RestartMinute();
            PerfOverlay.Current?.RefreshTexts();
        }

        private void ToggleGroup(int g)
        {
            expanded = expanded == g ? -1 : g;
            PerfOverlay.Current?.RefreshTexts();
        }

        // ---- Refresh ----

        private static string F(string format, params object[] args) => string.Format(CultureInfo.InvariantCulture, format, args);

        public void Refresh()
        {
            bool colony = PerfTrack.InColony;
            PerfScanResult r = PerfScan.Result;
            if (r != null && !ReferenceEquals(r.Colony, Game.Instance))
            {
                r = null;
            }
            // Findings first: the verdict's last line depends on them.
            PerfFindings.Evaluate(findings);
            RefreshVerdict(colony);
            RefreshFooter(colony, r);

            // Findings.
            int nf = Math.Min(findings.Count, MaxFindings);
            for (int i = 0; i < MaxFindings; i++)
            {
                bool on = colony && i < nf;
                if (fBox[i].gameObject.activeSelf != on)
                {
                    fBox[i].gameObject.SetActive(on);
                }
                if (on)
                {
                    UiKit.SetText(fTitle[i], findings[i].Title);
                    SetWrapped(fBody[i], findings[i].Body);
                }
            }
            // On the main menu the verdict already says to load a colony: no findings heading, no second copy of that line.
            findingsHead.gameObject.SetActive(colony);
            findingsEmpty.gameObject.SetActive(colony && nf == 0);
            UiKit.SetText(findingsEmpty, !colony ? PerfText.NoColonyLine : r != null ? PerfText.FindingsNone : PerfText.FindingsNoneYet);

            // Costs.
            bool show = colony && r != null && r.FrameMs > 0 && !PerfScan.Busy;
            string statusText = !colony ? "" : PerfScan.State == PerfScan.Phase.Preparing ? (string)PerfText.CostPreparing
                : PerfScan.State == PerfScan.Phase.Measuring ? F(PerfText.CostCounting, Mathf.CeilToInt(PerfScan.Seconds - PerfScan.Counted))
                : r == null ? (PerfScan.Problem ?? PerfText.CostNever) : "";
            SetWrapped(costStatus, statusText);
            costStatus.gameObject.SetActive(statusText.Length > 0);
            UiKit.SetText(costSub, show ? F(PerfText.CostSub, r.Speed, r.FrameMs, r.Fps) : "");
            colHead.gameObject.SetActive(show);
            totalRow.gameObject.SetActive(show);
            costNote.gameObject.SetActive(show);
            string missing = show && r.NotTimed.Length > 0 ? F(PerfText.CostNotTimed, r.NotTimed) : "";
            if (show && r.GapPipes) missing = (missing.Length > 0 ? missing + " " : "") + (string)PerfText.CostGapNote;
            SetWrapped(costMissing, missing);
            costMissing.gameObject.SetActive(missing.Length > 0);
            int partsShown = 0;
            if (show)
            {
                FillGroups(r);
                if (expanded >= 0)
                {
                    PerfGroupCost gc = r.Groups[expanded];
                    partsShown = Math.Min(MaxParts, gc.Parts.Count);
                    for (int i = 0; i < partsShown; i++)
                    {
                        PerfPart p = gc.Parts[i];
                        UiKit.SetText(pName[i], p.Mod != null ? F(PerfText.ModTag, p.Name, p.Mod) : p.Name);
                        UiKit.SetText(pMs[i], Ms(p.Ms));
                        UiKit.SetText(pShare[i], Pct(p.Ms / r.FrameMs));
                    }
                }
                UiKit.SetText(totalMs, Ms(r.FrameMs));
            }
            for (int g = 0; g < PerfGroups.Count; g++)
            {
                if (gRow[g].gameObject.activeSelf != show)
                {
                    gRow[g].gameObject.SetActive(show);
                }
                UiKit.SetText(gArrow[g], expanded == g ? PerfText.Collapse : PerfText.Expand);
            }
            for (int i = 0; i < MaxParts; i++)
            {
                bool on = show && i < partsShown;
                if (pRow[i].gameObject.activeSelf != on)
                {
                    pRow[i].gameObject.SetActive(on);
                }
            }
            if (moono != null)
            {
                moono.gameObject.SetActive(colony);
                SetWrapped(moonoText, PerfText.MoonoShort);
            }
            SetWrapped(costNote, PerfText.CostNote);
            costHead.gameObject.SetActive(colony);
            costSub.gameObject.SetActive(colony);
            Relayout(nf, show, partsShown, r);
        }

        private void FillGroups(PerfScanResult r)
        {
            // Ranked by time; the rows that are not split by what the colony has come last in a fixed order.
            int n = 0;
            for (int g = 0; g < PerfGroups.Count; g++)
            {
                if (!PerfGroups.Remainder(g)) order[n++] = g;
            }
            Array.Sort(order, 0, n, Comparer<int>.Create((a, b) => r.Groups[b].Ms.CompareTo(r.Groups[a].Ms)));
            for (int g = PerfGroups.Anim; g < PerfGroups.Count; g++)
            {
                order[n++] = g;
            }
            double maxShare = 0;
            foreach (PerfGroupCost gc in r.Groups) maxShare = Math.Max(maxShare, gc.Ms / r.FrameMs);
            for (int g = 0; g < PerfGroups.Count; g++)
            {
                PerfGroupCost gc = r.Groups[g];
                string unit = PerfText.GroupUnit(g);
                UiKit.SetText(gCount[g], gc.Count >= 0 && unit != null ? gc.Count.ToString("N0", CultureInfo.InvariantCulture) : "");
                UiKit.SetText(gMs[g], Ms(gc.Ms));
                double share = gc.Ms / r.FrameMs;
                UiKit.SetText(gShare[g], Pct(share));
                gBar[g].rectTransform.sizeDelta = new Vector2(Mathf.Max(1f, (float)(ColBar.width * share / Math.Max(0.01, maxShare))), 6f);
                UiKit.SetText(gEach[g], gc.Count > 0 && PerfScan.PerUnit(g) && gc.Ms > 0 ? PerfFindings.EachText(gc.Ms / gc.Count) : "");
                string gain = "";
                if (PerfGroups.GainShown(g) && gc.GainFps >= 0)
                {
                    gain = gc.GainFps < 1 ? (string)PerfText.GainUnderOne : F(PerfText.GainAtMost, gc.GainFps);
                }
                UiKit.SetText(gGain[g], gain);
            }
        }

        private void Relayout(int nf, bool show, int partsShown, PerfScanResult r)
        {
            var key = new StringBuilder();
            key.Append(nf).Append('|').Append(show).Append('|').Append(partsShown).Append('|').Append(expanded).Append('|')
                .Append(costStatus.gameObject.activeSelf).Append('|').Append(costMissing.text.Length).Append('|').Append(findingsEmpty.gameObject.activeSelf)
                .Append('|').Append(moono != null && moono.gameObject.activeSelf).Append('|').Append(costHead.gameObject.activeSelf).Append('|').Append(findingsHead.gameObject.activeSelf);
            for (int i = 0; i < nf; i++) key.Append('|').Append(fBody[i].text.Length);
            if (show) for (int i = 0; i < PerfGroups.Count; i++) key.Append(',').Append(order[i]);
            string k = key.ToString();
            if (k == layoutKey)
            {
                return;
            }
            if (!scroll.gameObject.activeInHierarchy)
            {
                // Texts cannot be measured while hidden: lay out once shown.
                layoutKey = "";
                return;
            }
            layoutKey = k;
            float y = 0f;
            if (findingsHead.gameObject.activeSelf)
            {
                Place(findingsHead.rectTransform, y - 5f, 32f); // title font: room for accented letters (see PerfWindow.Text)
                y += 26f;
            }
            if (findingsEmpty.gameObject.activeSelf)
            {
                Place(findingsEmpty.rectTransform, y, 20f);
                y += 26f;
            }
            for (int i = 0; i < nf; i++)
            {
                float bh = Mathf.Max(18f, UiText.WrappedHeight(fBody[i], cw - 10f));
                fBody[i].rectTransform.sizeDelta = new Vector2(cw - 10f, bh);
                Place(fBox[i], y, 20f + bh);
                y += 20f + bh + 8f;
            }
            if (moono != null && moono.gameObject.activeSelf)
            {
                float th = Mathf.Max(18f, UiText.WrappedHeight(moonoText, cw - 20f));
                moonoText.rectTransform.sizeDelta = new Vector2(cw - 20f, th);
                moonoButton.anchoredPosition = new Vector2(moonoButton.anchoredPosition.x, -(10f + th));
                float mh = 10f + th + 24f + 8f;
                moonoAccent.sizeDelta = new Vector2(moonoAccent.sizeDelta.x, mh);
                Place(moono, y, mh);
                y += mh + 10f;
            }
            y += 6f;
            Place(costHead.rectTransform, y - 5f, 32f); // title font: room for accented letters (see PerfWindow.Text)
            Place(costSub.rectTransform, y, 22f);
            y += 26f;
            if (costStatus.gameObject.activeSelf)
            {
                float h = Mathf.Max(20f, UiText.WrappedHeight(costStatus, cw));
                costStatus.rectTransform.sizeDelta = new Vector2(cw, h);
                Place(costStatus.rectTransform, y, h);
                y += h + 6f;
            }
            if (show)
            {
                Place(colHead, y, 18f);
                y += 20f;
                for (int i = 0; i < PerfGroups.Count; i++)
                {
                    int g = order[i];
                    Place(gRow[g], y, RowH);
                    y += RowH;
                    if (g == expanded)
                    {
                        for (int p = 0; p < partsShown; p++)
                        {
                            Place(pRow[p], y, PartH);
                            y += PartH;
                        }
                    }
                }
                Place(totalRow, y, RowH);
                y += RowH + 6f;
                float nh = UiText.WrappedHeight(costNote, cw);
                costNote.rectTransform.sizeDelta = new Vector2(cw, nh);
                Place(costNote.rectTransform, y, nh);
                y += nh + 4f;
            }
            if (costMissing.gameObject.activeSelf)
            {
                float mh = UiText.WrappedHeight(costMissing, cw);
                costMissing.rectTransform.sizeDelta = new Vector2(cw, mh);
                Place(costMissing.rectTransform, y, mh);
                y += mh + 4f;
            }
            scroll.ContentHeight = y + 6f;
        }

        /// <summary>Sets a wrapping text and turns wrapping on again: LocText puts its style back when it is enabled, which
        /// switched wrapping off after the window was built a second time.</summary>
        private void SetWrapped(LocText t, string text)
        {
            if (t.textWrappingMode != TextWrappingModes.Normal)
            {
                t.textWrappingMode = TextWrappingModes.Normal;
                t.overflowMode = TextOverflowModes.Truncate;
                // Heights measured without wrapping are wrong: lay the list out again.
                layoutKey = "";
            }
            UiKit.SetText(t, text);
        }

        private static void Place(RectTransform rt, float y, float h)
        {
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, -y);
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, h);
        }

        private void RefreshFooter(bool colony, PerfScanResult r)
        {
            string text;
            string button = PerfText.Measure;
            bool busy = PerfScan.Busy;
            if (!colony) text = "";
            else if (PerfScan.State == PerfScan.Phase.Preparing) text = PerfText.ScanPreparing;
            else if (PerfScan.State == PerfScan.Phase.Measuring)
                text = F(PerfTrack.Paused ? PerfText.ScanPausedNow : PerfText.ScanCounting, Mathf.CeilToInt(PerfScan.Seconds - PerfScan.Counted));
            else if (r != null)
            {
                float ago = Time.realtimeSinceStartup - r.At;
                string agoText = ago < 120f ? F(PerfText.AgoSeconds, Mathf.FloorToInt(ago)) : F(PerfText.AgoMinutes, Mathf.FloorToInt(ago / 60f));
                text = r.SpeedChanged ? F(PerfText.ScanDoneAgoChanged, agoText, r.Seconds) : F(PerfText.ScanDoneAgo, agoText, r.Speed, r.Seconds);
                button = PerfText.MeasureAgain;
            }
            else text = PerfScan.Problem ?? PerfText.ScanNever;
            if (busy) button = PerfText.MeasuringButton;
            UiKit.SetText(status, text);
            measure.SetLabel(button);
            bool enabled = colony && !busy;
            measure.Disabled = !enabled;
            // Nothing to measure on the main menu: no button there.
            if (measure.gameObject.activeSelf != colony)
            {
                measure.gameObject.SetActive(colony);
            }
            if (measure.Label != null)
            {
                measure.Label.color = enabled ? UiPalette.Text : PerfOverlay.Muted;
                measure.Label.alpha = enabled ? 1f : 0.45f;
            }
            if (measure.Background != null)
            {
                measure.Background.canvasRenderer.SetAlpha(enabled ? 1f : 0.35f);
            }
        }

        private void RefreshVerdict(bool colony)
        {
            int fps = PerfOverlay.FpsShown;
            int light = PerfTrack.Light;
            PerfHeld held = PerfTrack.Held;
            int speed = PerfTrack.Speed;
            int perMinute = PerfTrack.StuttersPerMinute();
            int hz = PerfTrack.ShownHz;
            string title, line, advice;
            Color dot;
            if (!colony)
            {
                title = PerfText.NoColony;
                line = PerfText.NoColonyLine;
                advice = "";
                dot = PerfOverlay.Muted;
            }
            else if (PerfTrack.Paused)
            {
                title = PerfText.Paused;
                line = PerfText.PausedLine;
                advice = PerfText.PausedAdvice;
                dot = PerfOverlay.Good;
            }
            else if (PerfTrack.Measuring)
            {
                title = PerfText.Measuring;
                line = F(PerfText.MeasuringLine, Mathf.CeilToInt(PerfTrack.MeasureSeconds - PerfTrack.PlaySinceLoad));
                advice = PerfText.MeasuringAdvice;
                dot = PerfOverlay.Good;
            }
            else if (light == 2)
            {
                title = PerfText.NotKeepingUp;
                line = PerfTrack.KeepUp >= 0.95f ? F(PerfText.SlowRecoveringLine, speed) : F(PerfText.SlowLine, Mathf.RoundToInt(Math.Max(0f, PerfTrack.KeepUp) * 100f), speed);
                advice = PerfText.SlowAdvice;
                dot = PerfOverlay.Bad;
            }
            else if (light == 1)
            {
                title = PerfText.Stuttering;
                line = perMinute >= 0 ? F(PerfText.StutterLineMinute, perMinute) : F(PerfText.StutterLineRecent, PerfTrack.Stutters10s);
                advice = F(PerfText.StutterAdvice, speed);
                dot = PerfOverlay.Warn;
            }
            else
            {
                title = PerfText.RunningWell;
                // "As fast as the screen can show" only when the rate is close to the screen's own (not at 34 fps on 60 Hz).
                line = held == PerfHeld.Screen && hz > 0 && fps >= 0.9f * hz ? F(PerfText.WellScreenLine, fps, speed, hz) : F(PerfText.WellLine, fps, speed);
                // Never "nothing to change" above findings that say otherwise.
                advice = findings.Count > 0 ? PerfText.RunningWellFindings : PerfScan.Result != null && ReferenceEquals(PerfScan.Result.Colony, Game.Instance) ? PerfText.RunningWellNothing : PerfText.RunningWellUnmeasured;
                dot = PerfOverlay.Good;
            }
            verdictDot.color = dot;
            UiKit.SetText(verdictTitle, title);
            UiKit.SetText(verdictLine, line);
            UiKit.SetText(verdictAdvice, advice);

            UiKit.SetText(nowValue[0], F(PerfText.Fps2, fps));
            UiKit.SetText(nowLabel[1], colony ? F(PerfText.KeepsUpWith, speed) : PerfText.KeepsUp);
            string keep;
            if (!colony) keep = PerfText.Dash;
            else if (PerfTrack.Paused) keep = PerfText.PausedShort;
            else if (PerfTrack.Measuring || PerfTrack.KeepUp < 0f) keep = PerfText.MeasuringShort;
            else if (light == 2) keep = PerfTrack.KeepUp >= 0.95f ? PerfText.Recovering : F(PerfText.AboutPercent, Mathf.RoundToInt(PerfTrack.KeepUp * 100f));
            else keep = PerfText.Yes;
            UiKit.SetText(nowValue[1], keep);
            nowValue[1].color = colony && light == 2 && !PerfTrack.Paused ? PerfOverlay.Bad : Color.white;
            UiKit.SetText(nowValue[2], PerfWindow.StuttersText(out bool warn));
            nowValue[2].color = warn ? PerfOverlay.Warn : Color.white;
            string heldText;
            switch (held)
            {
                case PerfHeld.Screen: heldText = F(PerfText.HeldScreen, hz); break;
                case PerfHeld.Limit: heldText = F(PerfText.HeldLimit, PerfTrack.TargetFps); break;
                case PerfHeld.Work: heldText = PerfText.HeldWork; break;
                default: heldText = PerfText.Dash; break;
            }
            UiKit.SetText(nowValue[3], colony ? heldText : PerfText.Dash);
        }

        /// <summary>A time in the list's "ms a frame" column: the number only (the column says ms).</summary>
        private static string Ms(double ms) => ms < 0.005 ? (string)PerfText.UnderHundredth : ms < 10 ? ms.ToString("F2", CultureInfo.InvariantCulture) : ms.ToString("F1", CultureInfo.InvariantCulture);

        private static string Pct(double share)
        {
            double p = share * 100.0;
            return p < 0.5 ? (string)PerfText.UnderOnePercent : F(PerfText.Percent, Math.Round(p));
        }

        // ---- Tests ----

        public string FrameRateText => nowValue[0].text;

        public string State()
        {
            var sb = new StringBuilder();
            sb.Append("verdict=[").Append(verdictTitle.text).Append(" | ").Append(verdictLine.text).Append(" | ").Append(verdictAdvice.text).Append("] now=[");
            for (int i = 0; i < 4; i++) sb.Append(nowLabel[i].text).Append('=').Append(nowValue[i].text).Append(i < 3 ? " | " : "] ");
            sb.Append("status=[").Append(status.text).Append("] button=[").Append(measure.Label != null ? measure.Label.text : "").Append("] findings=").Append(findings.Count).Append(':');
            foreach (PerfFinding f in findings) sb.Append(" {").Append(f.Title).Append(" / ").Append(f.Body).Append('}');
            sb.Append(" costStatus=[").Append(costStatus.gameObject.activeSelf ? costStatus.text : "").Append("] sub=[").Append(costSub.text).Append("] rows=");
            for (int i = 0; i < PerfGroups.Count; i++)
            {
                int g = order[i];
                if (!gRow[g].gameObject.activeSelf) continue;
                sb.Append(" [").Append(gName[g].text).Append(' ').Append(gCount[g].text).Append(' ').Append(gMs[g].text).Append(' ').Append(gShare[g].text).Append(' ').Append(gEach[g].text).Append(' ').Append(gGain[g].text).Append(']');
            }
            sb.Append(" total=").Append(totalMs.text).Append(" expanded=").Append(expanded).Append(" parts=");
            for (int i = 0; i < MaxParts; i++) if (pRow[i].gameObject.activeSelf) sb.Append(" [").Append(pName[i].text).Append(' ').Append(pMs[i].text).Append(']');
            sb.Append(" moono=").Append(moono != null && moono.gameObject.activeSelf).Append(" content=").Append(scroll.ContentHeight.ToString("F0", CultureInfo.InvariantCulture))
                .Append(" view=").Append(scroll.ViewHeight.ToString("F0", CultureInfo.InvariantCulture)).Append(" offset=").Append(scroll.Offset.ToString("F0", CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        public BpScroll Scroll => scroll;

        public float ScrollContent => scroll.ContentHeight;

        public RectTransform GroupRow(int g) => gRow[g];
    }
}
