using System;
using System.Globalization;
using GravitasToolkit.Core;
using GravitasToolkit.Core.Ui;
using GravitasToolkit.Features.Blueprints.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PerfMonitor
{
    /// <summary>
    /// The Frame tab: four headline boxes, where each frame goes (rows from <see cref="PerfFrame"/>'s timers over the last
    /// 10 s, adding up to the frame, with "Game update" split by update rate), the frame-time spread (the Hitches tab's
    /// 2-minute histogram), memory, processor, vertical sync with a switch, and Copy report / Record 60 s with the comparison
    /// against the last recording. Fixed layout: every text has its own box; only bar lengths change.
    /// </summary>
    internal sealed class PerfFramePage
    {
        private const float Pad = 14f;
        private const float LeftW = 420f;
        private const float RightX = 446f;
        private const float RightW = 296f;
        private const float RowH = 20f;
        private const float SubH = 18f;
        private const float StatH = 19f;
        private const float BarW = 46f;

        internal static readonly Color[] RowColours =
        {
            UiPalette.Hex(0x62c8e8),
            UiPalette.Hex(0x3f86c9),
            UiPalette.Hex(0xb58cf0),
            UiPalette.Hex(0xe07fbf),
            UiPalette.Hex(0xf0a24a),
            UiPalette.Hex(0x8087a0),
            UiPalette.Hex(0x50566c),
        };

        private readonly PerfOverlay overlay;
        private readonly LocText[] boxValue = new LocText[4];
        private readonly RectTransform rowsGroup;
        private readonly LocText heading;
        private readonly RectTransform strip;
        private readonly Image[] stripPart = new Image[PerfFrame.RowCount];
        private readonly LocText[] rowMs = new LocText[PerfFrame.RowCount];
        private readonly LocText[] rowShare = new LocText[PerfFrame.RowCount];
        private readonly Image[] rowBar = new Image[PerfFrame.RowCount];
        private readonly LocText[] subMs = new LocText[PerfFrame.SubCount];
        private readonly LocText[] subShare = new LocText[PerfFrame.SubCount];
        private readonly LocText status;
        private readonly LocText menuText;
        private readonly LocText[] spreadValue = new LocText[4];
        private readonly LocText[] memValue = new LocText[3];
        private readonly LocText[] cpuValue = new LocText[2];
        private readonly LocText vsyncValue;
        private readonly LocText vsyncNote;
        private readonly UiButton vsyncButton;
        private readonly LocText compare;
        private readonly UiButton copy;
        private readonly UiButton record;

        private readonly double[] rows = new double[PerfFrame.RowCount];
        private readonly double[] subs = new double[PerfFrame.SubCount];
        private float copiedFlash;
        private float savedFlash;
        private float savedLineUntil;
        private bool wasRecording;

        public PerfFramePage(PerfOverlay overlay, RectTransform page, float pageH)
        {
            this.overlay = overlay;
            float w = PerfWindow.WinW - 4f - 2f * Pad;

            string[] names = { PerfText.BoxFrameRate, PerfText.BoxAverageFrame, PerfText.SmallStutters, PerfText.BoxSpeed };
            float bw = (w - 3f * 8f) / 4f;
            for (int i = 0; i < 4; i++)
            {
                RectTransform box = UiKit.Rect(page, "FBox" + i);
                UiKit.Place(box, Pad + i * (bw + 8f), 10f, bw, 50f);
                UiKit.Image(box, PerfWindow.Panel2, UiGlyphs.Rounded);
                PerfWindow.FitLabel(PerfWindow.Text(box, names[i], 13, PerfOverlay.Muted, 10f, 3f, bw - 20f, 20f), 13);
                boxValue[i] = PerfWindow.Text(box, PerfText.Dash, 18, Color.white, 10f, 21f, bw - 20f, 28f, true);
            }

            // Left: where each frame goes.
            heading = PerfWindow.Text(page, PerfText.WhereHeading, 15, Color.white, Pad, 70f, LeftW, 22f, true, TextAlignmentOptions.MidlineLeft, false, true);
            rowsGroup = UiKit.Rect(page, "Rows");
            UiKit.Place(rowsGroup, Pad, 94f, LeftW, 320f);
            strip = UiKit.Rect(rowsGroup, "Strip");
            UiKit.Place(strip, 0f, 2f, LeftW, 10f);
            UiKit.Image(strip, PerfWindow.Panel2, null);
            for (int r = 0; r < PerfFrame.RowCount; r++)
            {
                stripPart[r] = UiKit.Rule(strip, "Part" + r, 0f, 0f, 0f, 10f, RowColours[r]);
            }
            float nameX = 16f, msX = 288f, shareX = 360f, barX = 238f;
            PerfWindow.Text(rowsGroup, PerfText.ColMs, 12, PerfOverlay.Muted, msX, 12f, 64f, 18f, false, TextAlignmentOptions.MidlineRight);
            PerfWindow.Text(rowsGroup, PerfText.ColShare, 12, PerfOverlay.Muted, shareX, 12f, 60f, 18f, false, TextAlignmentOptions.MidlineRight);
            float y = 30f;
            for (int r = 0; r < PerfFrame.RowCount; r++)
            {
                bool self = r == PerfFrame.RowSelf;
                UiKit.Rule(rowsGroup, "Sw" + r, 0f, y + 6f, 10f, 10f, RowColours[r]);
                PerfWindow.FitLabel(PerfWindow.Text(rowsGroup, PerfText.FrameRow(r), 14, self ? PerfOverlay.Muted : Color.white, nameX, y, barX - nameX - 4f, RowH), 14);
                RectTransform back = UiKit.Rect(rowsGroup, "BarBack" + r);
                UiKit.Place(back, barX, y + 8f, BarW, 5f);
                UiKit.Image(back, PerfWindow.Panel2, null);
                rowBar[r] = UiKit.Rule(back, "Bar", 0f, 0f, 0f, 5f, RowColours[r]);
                rowMs[r] = PerfWindow.Text(rowsGroup, PerfText.Dash, 14, self ? PerfOverlay.Muted : Color.white, msX, y, 64f, RowH, false, TextAlignmentOptions.MidlineRight);
                rowShare[r] = PerfWindow.Text(rowsGroup, PerfText.Dash, 13, PerfOverlay.Muted, shareX, y, 60f, RowH, false, TextAlignmentOptions.MidlineRight);
                UiKit.Rule(rowsGroup, "R", 0f, y + RowH - 1f, LeftW, 1f, UiPalette.WithAlpha(Color.white, 0.06f));
                y += RowH;
                if (r == PerfFrame.RowGame)
                {
                    for (int s = 0; s < PerfFrame.SubCount; s++)
                    {
                        PerfWindow.FitLabel(PerfWindow.Text(rowsGroup, PerfText.FrameSubRow(s), 13, PerfOverlay.Muted, nameX + 18f, y, barX - nameX - 22f, SubH), 13);
                        subMs[s] = PerfWindow.Text(rowsGroup, PerfText.Dash, 13, PerfOverlay.Muted, msX, y, 64f, SubH, false, TextAlignmentOptions.MidlineRight);
                        subShare[s] = PerfWindow.Text(rowsGroup, PerfText.Dash, 12, PerfOverlay.Muted, shareX, y, 60f, SubH, false, TextAlignmentOptions.MidlineRight);
                        y += SubH;
                    }
                }
            }
            status = PerfWindow.Text(rowsGroup, PerfText.FrameRestNote, 12, PerfOverlay.Muted, 0f, y + 2f, LeftW, 36f, false, TextAlignmentOptions.TopLeft, true);
            menuText = PerfWindow.Text(page, PerfText.FrameNoColony, 14, PerfOverlay.Muted, Pad, 100f, LeftW, 24f);

            // Right: spread, memory, processor, vertical sync.
            float ry = 70f;
            PerfWindow.Text(page, PerfText.SpreadHeading, 15, Color.white, RightX, ry, RightW, 22f, true, TextAlignmentOptions.MidlineLeft, false, true);
            ry += 24f;
            string[] spreadNames = { PerfText.SpreadTypical, PerfText.SpreadNine, PerfText.SpreadNinetyNine, PerfText.SpreadLongest };
            for (int i = 0; i < 4; i++)
            {
                spreadValue[i] = Stat(page, spreadNames[i], ry);
                ry += StatH;
            }
            ry += 6f;
            PerfWindow.Text(page, PerfText.MemoryHeading, 15, Color.white, RightX, ry, RightW, 22f, true, TextAlignmentOptions.MidlineLeft, false, true);
            ry += 24f;
            string[] memNames = { PerfText.MemoryInUse, PerfText.MemoryCleanups, PerfText.MemoryLongest };
            for (int i = 0; i < 3; i++)
            {
                memValue[i] = Stat(page, memNames[i], ry);
                ry += StatH;
            }
            ry += 6f;
            PerfWindow.Text(page, PerfText.ProcessorHeading, 15, Color.white, RightX, ry, RightW, 22f, true, TextAlignmentOptions.MidlineLeft, false, true);
            ry += 24f;
            string[] cpuNames = { PerfText.ProcessorCores, PerfText.ProcessorUse };
            for (int i = 0; i < 2; i++)
            {
                cpuValue[i] = Stat(page, cpuNames[i], ry);
                ry += StatH;
            }
            ry += 8f;
            PerfWindow.Text(page, PerfText.VsyncLabel, 15, Color.white, RightX, ry, 120f, 26f, true, TextAlignmentOptions.MidlineLeft, false, true);
            vsyncValue = PerfWindow.Text(page, PerfText.Dash, 13, Color.white, RightX + 120f, ry, RightW - 120f - 100f, 26f);
            vsyncButton = UiButton.Create(page, "Vsync", PerfText.VsyncTurnOff, null, RightX + RightW - 96f, ry + 1f, 96f, 24f, ClickVsync, null, UiButtonKind.Blue, 13);
            ry += 28f;
            vsyncNote = PerfWindow.Text(page, PerfText.VsyncExplain, 12, PerfOverlay.Muted, RightX, ry, RightW, 36f, false, TextAlignmentOptions.TopLeft, true);
            ry += 36f;
            if (!PerfEnvironment.OnMoono)
            {
                PerfWindow.Text(page, PerfText.MoonoLine, 12, PerfWindow.Accent, RightX, ry, RightW, 18f);
            }

            float footY = pageH - 44f;
            foot = new PerfFoot(pageH);
            foot.Add(UiKit.Rule(page, "FootRule", Pad, footY, w, 1f, UiPalette.WithAlpha(Color.white, 0.08f)));
            compare = PerfWindow.Text(page, PerfText.CompareNone, 12, PerfOverlay.Muted, Pad, footY + 4f, w - 290f, 38f, false, TextAlignmentOptions.MidlineLeft, true);
            copy = UiButton.Create(page, "Copy", PerfText.CopyReport, null, Pad + w - 140f - 8f - 124f, footY + 8f, 124f, 28f, ClickCopy, null, UiButtonKind.Blue, 14);
            record = UiButton.Create(page, "Record", PerfText.Record, null, Pad + w - 140f, footY + 8f, 140f, 28f, ClickRecord, null, UiButtonKind.Blue, 14);
            record.OnColour = UiPalette.Hex(0x3f7a3a);
            foot.Add(compare);
            foot.Add(copy);
            foot.Add(record);
        }

        private readonly PerfFoot foot;

        /// <summary>The page's height changed (the window takes the screen's free height): the footer stays at the bottom.</summary>
        public void Resize(float pageH) => foot.Resize(pageH);

        private static LocText Stat(RectTransform page, string name, float y)
        {
            PerfWindow.FitLabel(PerfWindow.Text(page, name, 13, PerfOverlay.Muted, RightX, y, 196f, StatH), 13);
            LocText v = PerfWindow.Text(page, PerfText.Dash, 13, Color.white, RightX + 196f, y, RightW - 196f, StatH, false, TextAlignmentOptions.MidlineRight);
            UiKit.Rule(page, "R", RightX, y + StatH - 1f, RightW, 1f, UiPalette.WithAlpha(Color.white, 0.06f));
            return v;
        }

        // ---- Clicks ----

        private void ClickVsync()
        {
            if (PerfEnvironment.MoonoVsyncOverride() >= 0)
            {
                return;
            }
            bool on = QualitySettings.vSyncCount > 0;
            PerfMonitorFeature.SetVsync(!on);
            overlay.RefreshTexts();
        }

        private void ClickCopy()
        {
            if (!PerfTrack.InColony)
            {
                return;
            }
            try
            {
                PerfRecord.Copy();
                copiedFlash = 1.5f;
                copy.SetLabel(PerfText.Copied);
            }
            catch (Exception e)
            {
                Log.WarnOnce("PerfMonitor.Copy", e);
            }
            overlay.RefreshTexts();
        }

        private void ClickRecord()
        {
            if (PerfRecord.Recording || !PerfTrack.InColony)
            {
                return;
            }
            PerfRecord.Start();
            overlay.RefreshTexts();
        }

        /// <summary>Button labels that change between readings (every frame while open).</summary>
        public void Update(float dt)
        {
            if (copiedFlash > 0f)
            {
                copiedFlash -= dt;
                if (copiedFlash <= 0f)
                {
                    copy.SetLabel(PerfText.CopyReport);
                }
            }
            if (savedFlash > 0f)
            {
                savedFlash -= dt;
            }
            RecordLabel();
        }

        private void RecordLabel()
        {
            string label;
            if (PerfRecord.Recording)
            {
                label = F(PerfText.Recording, Mathf.CeilToInt(PerfRecord.Left));
                wasRecording = true;
            }
            else
            {
                if (wasRecording)
                {
                    wasRecording = false;
                    if (PerfRecord.SavedShown != null)
                    {
                        savedFlash = 3f;
                        savedLineUntil = Time.realtimeSinceStartup + 10f;
                    }
                }
                label = savedFlash > 0f ? PerfText.Saved : PerfText.Record;
            }
            record.SetLabel(label);
            record.On = PerfRecord.Recording;
        }

        // ---- Texts ----

        private static string F(string format, params object[] args) => string.Format(CultureInfo.InvariantCulture, format, args);

        private static string Ms(double ms) => ms >= 10 ? F(PerfText.Ms1, ms) : ms < 0.005 ? (string)PerfText.UnderHundredth : F(PerfText.Ms2, ms);

        public void Refresh()
        {
            bool colony = PerfTrack.InColony;
            PerfFrame.Read(rows, subs, out double frameMs, out double seconds, out double calls, out float longest);
            bool ready = colony && PerfFrame.Live && seconds >= PerfFrame.ReadySeconds;

            UiKit.SetText(boxValue[0], F(PerfText.Fps2, PerfOverlay.FpsShown));
            UiKit.SetText(boxValue[1], !colony ? PerfText.Dash : ready ? Ms(frameMs) : (string)PerfText.MeasuringShort);
            UiKit.SetText(boxValue[2], PerfWindow.StuttersText(out bool warn));
            boxValue[2].color = warn ? PerfOverlay.Warn : Color.white;
            string speed;
            if (!colony) speed = PerfText.Dash;
            else if (PerfTrack.Paused) speed = PerfText.PausedShort;
            else if (PerfTrack.Measuring || PerfTrack.KeepUp < 0f) speed = PerfText.MeasuringShort;
            else speed = F(PerfText.SpeedReached, PerfTrack.Speed * PerfTrack.KeepUp);
            UiKit.SetText(boxValue[3], speed);

            rowsGroup.gameObject.SetActive(colony);
            heading.gameObject.SetActive(colony);
            menuText.gameObject.SetActive(!colony);
            if (colony)
            {
                for (int r = 0; r < PerfFrame.RowCount; r++)
                {
                    bool timed = RowTimed(r);
                    UiKit.SetText(rowMs[r], !ready ? PerfText.Dash : timed ? Ms(rows[r]) : (string)PerfText.NotTimed);
                    UiKit.SetText(rowShare[r], ready && timed && frameMs > 0 ? F(PerfText.Percent, Mathf.RoundToInt((float)(100.0 * rows[r] / frameMs))) : "");
                    float frac = ready && frameMs > 0 ? (float)(rows[r] / frameMs) : 0f;
                    rowBar[r].rectTransform.sizeDelta = new Vector2(Mathf.Clamp01(frac) * BarW, 5f);
                }
                for (int s = 0; s < PerfFrame.SubCount; s++)
                {
                    UiKit.SetText(subMs[s], ready && PerfFrame.Timed(s < 5 ? 1 : 0) ? Ms(subs[s]) : ready ? (string)PerfText.NotTimed : "");
                    UiKit.SetText(subShare[s], ready && frameMs > 0 ? F(PerfText.Percent, Mathf.RoundToInt((float)(100.0 * subs[s] / frameMs))) : "");
                }
                float x = 0f;
                for (int r = 0; r < PerfFrame.RowCount; r++)
                {
                    float pw = ready && frameMs > 0 ? (float)(rows[r] / frameMs) * LeftW : 0f;
                    UiKit.Place(stripPart[r].rectTransform, x, 0f, Mathf.Max(0f, Mathf.Min(pw, LeftW - x)), 10f);
                    x += pw;
                }
                string note;
                if (PerfFrame.DisabledReason != null) note = PerfText.FrameMcCore;
                else if (!PerfFrame.Live) note = PerfText.FrameStarting;
                else if (!ready) note = F(PerfText.FrameMeasuring, Mathf.CeilToInt((float)(PerfFrame.ReadySeconds - seconds)));
                else if (!AllTimed()) note = PerfText.FrameNotAll;
                else note = PerfText.FrameRestNote;
                UiKit.SetText(status, note);
            }

            PerfHitches.Spread(0, out float play, out int frames, out float worst, out float median, out float p90, out float p99);
            bool spreadReady = colony && play >= PerfHitches.ReadySeconds && frames >= 100;
            UiKit.SetText(spreadValue[0], !colony ? PerfText.Dash : spreadReady ? F(PerfText.Ms1, median) : (string)PerfText.MeasuringShort);
            UiKit.SetText(spreadValue[1], !colony ? PerfText.Dash : spreadReady ? F(PerfText.Ms1, p90) : (string)PerfText.MeasuringShort);
            UiKit.SetText(spreadValue[2], !colony ? PerfText.Dash : spreadReady ? F(PerfText.Ms1, p99) : (string)PerfText.MeasuringShort);
            UiKit.SetText(spreadValue[3], !colony ? PerfText.Dash : spreadReady ? (worst < 1000f ? F(PerfText.Ms0, worst) : F(PerfText.Seconds2, worst / 1000f)) : (string)PerfText.MeasuringShort);

            double bytes = GC.GetTotalMemory(false);
            UiKit.SetText(memValue[0], bytes >= 1e9 ? F(PerfText.Gb, bytes / 1073741824.0) : F(PerfText.Mb, bytes / 1048576.0));
            if (PerfRecord.CleanupsLastMinute(out int all, out int full, out bool generations))
            {
                UiKit.SetText(memValue[1], generations ? F(PerfText.MemorySmallFull, all - full, full) : all.ToString(CultureInfo.InvariantCulture));
            }
            else
            {
                UiKit.SetText(memValue[1], PerfText.MeasuringShort);
            }
            float gcMax = PerfHitches.LongestGcPause(120);
            UiKit.SetText(memValue[2], gcMax < 0f ? (string)PerfText.NotReported : !colony ? PerfText.Dash : F(PerfText.Ms0, gcMax));

            UiKit.SetText(cpuValue[0], SystemInfo.processorCount.ToString(CultureInfo.InvariantCulture));
            int cpu = PerfRecord.ProcessorPercent();
            UiKit.SetText(cpuValue[1], cpu == -2 ? (string)PerfText.NotReported : cpu < 0 ? (string)PerfText.MeasuringShort : F(PerfText.Percent, cpu));

            int moono = PerfEnvironment.MoonoVsyncOverride();
            bool vsOn = (moono >= 0 ? moono : QualitySettings.vSyncCount) > 0;
            string vs = vsOn ? PerfText.VsyncOn : PerfText.VsyncOff;
            vsyncButton.gameObject.SetActive(moono < 0);
            vsyncValue.rectTransform.sizeDelta = new Vector2(moono >= 0 ? RightW - 120f : RightW - 120f - 100f, 26f);
            UiKit.SetText(vsyncValue, moono >= 0 ? F(PerfText.VsyncMoonoValue, vs) : vs);
            vsyncButton.SetLabel(vsOn ? PerfText.VsyncTurnOff : PerfText.VsyncTurnOn);
            UiKit.SetText(vsyncNote, moono >= 0 ? PerfText.VsyncByMoono : PerfText.VsyncExplain);

            RecordLabel();
            string foot;
            if (PerfRecord.Problem != null && !PerfRecord.Recording) foot = PerfRecord.Problem;
            else if (PerfRecord.SavedShown != null && Time.realtimeSinceStartup < savedLineUntil && !PerfRecord.Recording) foot = F(PerfText.SavedIn, PerfRecord.SavedShown);
            else foot = PerfRecord.CompareLine(rows, ready);
            UiKit.SetText(compare, foot);
            SetEnabled(copy, colony);
            SetEnabled(record, colony || PerfRecord.Recording);
            RecordLabel();
        }

        private static bool RowTimed(int r)
        {
            switch (r)
            {
                case PerfFrame.RowGame: return PerfFrame.Timed(0);
                case PerfFrame.RowWait: return PerfFrame.Timed(2);
                case PerfFrame.RowLate: return PerfFrame.Timed(3);
                case PerfFrame.RowAnim: return PerfFrame.Timed(4) || PerfFrame.Timed(5);
                case PerfFrame.RowWorld: return PerfFrame.Timed(6) || PerfFrame.Timed(7);
                default: return true;
            }
        }

        private static bool AllTimed()
        {
            for (int i = 0; i < 8; i++)
            {
                if (!PerfFrame.Timed(i))
                {
                    return false;
                }
            }
            return true;
        }

        private static void SetEnabled(UiButton b, bool on)
        {
            b.Disabled = !on;
            if (b.Label != null)
            {
                b.Label.color = on ? UiPalette.Text : PerfOverlay.Muted;
                b.Label.alpha = on ? 1f : 0.45f;
            }
            if (b.Background != null)
            {
                b.Background.canvasRenderer.SetAlpha(on ? 1f : 0.35f);
            }
        }

        /// <summary>Tests: what the tab shows.</summary>
        public string State()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("boxes=[");
            for (int i = 0; i < 4; i++) sb.Append(boxValue[i].text).Append(i < 3 ? " | " : "]");
            sb.Append(" rows=[");
            for (int r = 0; r < PerfFrame.RowCount; r++) sb.Append(PerfText.FrameRow(r)).Append(':').Append(rowMs[r].text).Append('/').Append(rowShare[r].text).Append("; ");
            sb.Append("] subs=[");
            for (int s = 0; s < PerfFrame.SubCount; s++) sb.Append(subMs[s].text).Append(s < PerfFrame.SubCount - 1 ? " | " : "]");
            sb.Append(" status=[").Append(status.text).Append("] spread=[");
            for (int i = 0; i < 4; i++) sb.Append(spreadValue[i].text).Append(i < 3 ? " | " : "]");
            sb.Append(" mem=[");
            for (int i = 0; i < 3; i++) sb.Append(memValue[i].text).Append(i < 2 ? " | " : "]");
            sb.Append(" cpu=[").Append(cpuValue[0].text).Append(" | ").Append(cpuValue[1].text).Append("] vsync=[").Append(vsyncValue.text).Append(" button=")
                .Append(vsyncButton.gameObject.activeSelf ? vsyncButton.Label.text : "hidden").Append("] foot=[").Append(compare.text).Append("] copy=[")
                .Append(copy.Label.text).Append("] record=[").Append(record.Label.text).Append(']');
            return sb.ToString();
        }
    }
}
