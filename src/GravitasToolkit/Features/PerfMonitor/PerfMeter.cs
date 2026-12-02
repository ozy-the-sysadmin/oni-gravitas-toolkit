using System;
using System.Globalization;
using GravitasToolkit.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PerfMonitor
{
    /// <summary>
    /// The frame rate as one more entry at the end of the game's colony meters (<see cref="MeterEntry"/>, first among the
    /// mod's entries). The number changes with each reading (twice a second) and only when it differs; the tooltip is built
    /// on hover; a click opens or closes the Performance window.
    /// </summary>
    internal sealed class PerfMeter : MeterEntry, IPointerClickHandler
    {
        private static readonly string[] IconNames = { "icon_clock", "OverviewUI_reports_icon" };

        private static readonly string[] numberTexts = new string[1000];
        private static string numberFormat;

        public static PerfMeter Current { get; private set; }

        /// <summary>Clicks so far (tests).</summary>
        public static int Clicks;

        private int shownFps = -1;
        private int shownVersion = -1;
        private bool widthSet;

        internal override int Order => 0;

        public static PerfMeter Create()
        {
            PerfMeter meter = Create<PerfMeter>("GravitasToolkitFrameRate", Icon(), "PerfMonitor.Meter");
            if (meter != null)
            {
                Current = meter;
                meter.Refresh();
            }
            return meter;
        }

        public static void RemoveCurrent()
        {
            if (Current != null)
            {
                Destroy(Current.gameObject);
            }
            Current = null;
        }

        private static Sprite Icon()
        {
            foreach (string name in IconNames)
            {
                Sprite sprite = Assets.GetSprite(name);
                if (sprite != null)
                {
                    return sprite;
                }
            }
            return null;
        }

        private void OnDestroy()
        {
            if (Current == this)
            {
                Current = null;
            }
        }

        /// <summary>Shows a new reading if there is one; called once a frame by the feature.</summary>
        public void Refresh()
        {
            if (PerfTrack.Version == shownVersion)
            {
                return;
            }
            shownVersion = PerfTrack.Version;
            int fps = Mathf.Clamp(PerfOverlay.FpsShown, 0, numberTexts.Length - 1);
            if (fps == shownFps)
            {
                return;
            }
            shownFps = fps;
            Label.SetText(NumberText(fps));
            if (!widthSet && Label.isActiveAndEnabled)
            {
                // Room for three digits, so the entry keeps its width (and its tooltip its place) as the number changes.
                widthSet = true;
                LayoutElement le = Label.GetComponent<LayoutElement>();
                if (le == null)
                {
                    le = Label.gameObject.AddComponent<LayoutElement>();
                }
                le.minWidth = Mathf.Ceil(Label.GetPreferredValues(NumberText(888)).x);
            }
        }

        /// <summary>The shown text for a frame rate; 0 (no reading yet) shows a dash.</summary>
        private static string NumberText(int fps)
        {
            string format = PerfText.MeterValue;
            if (!ReferenceEquals(format, numberFormat))
            {
                numberFormat = format;
                Array.Clear(numberTexts, 0, numberTexts.Length);
            }
            return numberTexts[fps] ?? (numberTexts[fps] = fps > 0
                ? string.Format(CultureInfo.InvariantCulture, format, fps)
                : string.Format(CultureInfo.InvariantCulture, format, PerfText.Dash));
        }

        protected override string OnTooltip()
        {
            try
            {
                Tooltip.ClearMultiStringTooltip();
                int fps = PerfOverlay.FpsShown;
                Tooltip.AddMultiStringTooltip(string.Format(CultureInfo.InvariantCulture, PerfText.MeterTipTitle, fps), HeaderStyle);
                Tooltip.AddMultiStringTooltip("", PropertyStyle);
                if (fps > 0)
                {
                    Tooltip.AddMultiStringTooltip(string.Format(CultureInfo.InvariantCulture, PerfText.MeterTipFrame, 1000f / PerfTrack.Fps), PropertyStyle);
                }
                PerfHitches.Stats(0, out float play, out int frames, out _, out float p99);
                if (play >= PerfHitches.ReadySeconds && frames >= 100 && p99 > 0f)
                {
                    Tooltip.AddMultiStringTooltip(string.Format(CultureInfo.InvariantCulture, PerfText.MeterTipSlowest, Mathf.RoundToInt(1000f / p99)), PropertyStyle);
                }
                Tooltip.AddMultiStringTooltip(PerfText.MeterTipClick, PropertyStyle);
            }
            catch (Exception e)
            {
                Log.WarnOnce("PerfMonitor.MeterTip", e);
            }
            return "";
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left)
            {
                return;
            }
            try
            {
                Clicks++;
                bool open = PerfOverlay.ToggleFromMeter();
                KMonoBehaviour.PlaySound(GlobalAssets.GetSound(open ? "HUD_Click_Open" : "HUD_Click_Close"));
            }
            catch (Exception ex)
            {
                Log.WarnOnce("PerfMonitor.MeterClick", ex);
            }
        }

        /// <summary>The entry's rectangle in canvas units of a canvas at <paramref name="scale"/> (top left origin).</summary>
        public Rect CanvasRect(float scale)
        {
            Canvas c = GetComponentInParent<Canvas>();
            return PerfOverlay.CanvasRectOf((RectTransform)transform, c != null ? c.rootCanvas : null, scale);
        }
    }
}
