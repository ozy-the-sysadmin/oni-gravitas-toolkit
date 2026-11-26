using System;
using System.Globalization;
using GravitasToolkit.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PerfMonitor
{
    /// <summary>
    /// The frame rate as one more entry at the end of the game's colony meters (Duplicants, stress, sickness, calories):
    /// a copy of the game's calories entry with its icon, number and tooltip, so font, size, spacing, tooltip style and
    /// interface scale are the game's own. The number changes with each reading (twice a second) and only when it
    /// differs; the tooltip is built on hover; a click opens or closes the Performance window.
    /// Where the game's management buttons leave no room at the end of the row (large interface scale on a small screen,
    /// where they already cover the calories), the entry moves to the end of the row below (speed controls, red alert)
    /// and back when there is room again; checked with each reading.
    /// </summary>
    internal sealed class PerfMeter : MonoBehaviour, IPointerClickHandler
    {
        /// <summary>The fill colour of the game's meter icons, for the white clock sprite.</summary>
        private static readonly Color IconTint = new Color(0.78f, 0.8f, 0.87f, 1f);

        /// <summary>The visible part of the game's 32-unit meter icons (their sprites carry a margin; the clock has none).</summary>
        private const float GlyphSize = 25f;

        private static readonly string[] IconNames = { "icon_clock", "OverviewUI_reports_icon" };

        private static readonly string[] numberTexts = new string[1000];
        private static string numberFormat;

        public static PerfMeter Current { get; private set; }

        /// <summary>Clicks so far (tests).</summary>
        public static int Clicks;

        private LocText label;
        private ToolTip tooltip;
        private TextStyleSetting headerStyle;
        private TextStyleSetting propertyStyle;
        private int shownFps = -1;
        private int shownVersion = -1;
        private bool widthSet;
        private RectTransform row;
        private RectTransform spareRow;
        private ContentSizeFitter fitter;
        private static readonly Vector3[] corners = new Vector3[4];

        /// <summary>The entry sits in the row below the meters for lack of room (tests).</summary>
        public bool InSpareRow => spareRow != null && transform.parent == spareRow;

        public string Text => label != null ? label.text : null;

        /// <summary>Adds the entry to the current colony's meter row; null when the row has no entry to copy.</summary>
        public static PerfMeter Create()
        {
            MeterScreen screen = MeterScreen.Instance;
            MeterScreen_ValueTrackerDisplayer template = Template(screen);
            if (template == null || template.Label == null)
            {
                return null;
            }
            GameObject holder = new GameObject("GravitasToolkitMeterHolder");
            holder.SetActive(false);
            try
            {
                GameObject go = Instantiate(template.gameObject, holder.transform, false);
                go.name = "GravitasToolkitFrameRate";
                PerfMeter meter = go.AddComponent<PerfMeter>();
                meter.Build(template, go);
                meter.row = (RectTransform)template.transform.parent;
                meter.spareRow = TopLeftControlScreen.Instance != null ? TopLeftControlScreen.Instance.secondaryRow : null;
                meter.fitter = go.AddComponent<ContentSizeFitter>();
                meter.fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                meter.fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                meter.fitter.enabled = false;
                go.transform.SetParent(meter.row, false);
                go.transform.SetAsLastSibling();
                go.SetActive(true);
                Current = meter;
                meter.Refresh();
                return meter;
            }
            catch (Exception e)
            {
                Log.WarnOnce("PerfMonitor.Meter", e);
                return null;
            }
            finally
            {
                Destroy(holder);
            }
        }

        public static void RemoveCurrent()
        {
            if (Current != null)
            {
                Destroy(Current.gameObject);
            }
            Current = null;
        }

        private static MeterScreen_ValueTrackerDisplayer Template(MeterScreen screen)
        {
            if (screen == null || screen.valueDisplayers == null)
            {
                return null;
            }
            MeterScreen_ValueTrackerDisplayer any = null;
            foreach (MeterScreen_ValueTrackerDisplayer d in screen.valueDisplayers)
            {
                if (d == null)
                {
                    continue;
                }
                if (d is MeterScreen_Rations)
                {
                    return d;
                }
                if (any == null && d.gameObject.activeSelf)
                {
                    any = d;
                }
            }
            return any;
        }

        private void Build(MeterScreen_ValueTrackerDisplayer template, GameObject go)
        {
            Transform root = go.transform;
            label = Twin(template.transform, root, template.Label.transform).GetComponent<LocText>();
            headerStyle = template.ToolTipStyle_Header;
            propertyStyle = template.ToolTipStyle_Property;
            if (template.diagnosticGraph != null)
            {
                // The graph and everything after it (the calories entry's sparkline and its trailing spacer).
                int graph = Twin(template.transform, root, template.diagnosticGraph.transform).GetSiblingIndex();
                for (int i = root.childCount - 1; i >= graph; i--)
                {
                    DestroyImmediate(root.GetChild(i).gameObject);
                }
            }
            DestroyImmediate(go.GetComponent<MeterScreen_ValueTrackerDisplayer>());
            EventTrigger trigger = go.GetComponent<EventTrigger>();
            if (trigger != null)
            {
                DestroyImmediate(trigger);
            }
            SetIcon(root.Find("Icon"));
            tooltip = go.GetComponent<ToolTip>();
            if (tooltip != null)
            {
                tooltip.OnToolTip = OnTooltip;
            }
        }

        /// <summary>The copy's counterpart of <paramref name="part"/>, a child of <paramref name="from"/>.</summary>
        private static Transform Twin(Transform from, Transform copy, Transform part)
        {
            if (part == from)
            {
                return copy;
            }
            Transform parent = Twin(from, copy, part.parent);
            return parent.GetChild(part.GetSiblingIndex());
        }

        private static void SetIcon(Transform icon)
        {
            if (icon == null)
            {
                return;
            }
            Sprite sprite = null;
            foreach (string name in IconNames)
            {
                sprite = Assets.GetSprite(name);
                if (sprite != null)
                {
                    break;
                }
            }
            if (sprite == null)
            {
                icon.gameObject.SetActive(false);
                return;
            }
            Image slot = icon.GetComponent<Image>();
            if (slot != null)
            {
                slot.sprite = null;
                slot.color = Color.clear;
            }
            GameObject glyph = new GameObject("Glyph", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            glyph.layer = icon.gameObject.layer;
            RectTransform rt = (RectTransform)glyph.transform;
            rt.SetParent(icon, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(GlyphSize, GlyphSize);
            Image image = glyph.GetComponent<Image>();
            image.sprite = sprite;
            image.color = IconTint;
            image.preserveAspect = true;
            image.raycastTarget = false;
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
            KeepClear();
            int fps = Mathf.Clamp(PerfOverlay.FpsShown, 0, numberTexts.Length - 1);
            if (fps == shownFps)
            {
                return;
            }
            shownFps = fps;
            label.SetText(NumberText(fps));
            if (!widthSet && label.isActiveAndEnabled)
            {
                // Room for three digits, so the entry keeps its width (and its tooltip its place) as the number changes.
                widthSet = true;
                LayoutElement le = label.GetComponent<LayoutElement>();
                if (le == null)
                {
                    le = label.gameObject.AddComponent<LayoutElement>();
                }
                le.minWidth = Mathf.Ceil(label.GetPreferredValues(NumberText(888)).x);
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

        /// <summary>Moves the entry to the row below when the management buttons would cover it, and back when not.</summary>
        private void KeepClear()
        {
            if (spareRow == null || row == null)
            {
                return;
            }
            float scale = row.lossyScale.x;
            float right = RowRight() + ((RectTransform)transform).rect.width * scale + 8f * scale;
            bool fits = right <= ButtonsLeft();
            if (fits != InSpareRow)
            {
                return;
            }
            Transform target = fits ? row : spareRow;
            fitter.enabled = !fits;
            transform.SetParent(target, false);
            transform.SetAsLastSibling();
        }

        /// <summary>The right edge of the meter row's shown entries other than this one, in screen pixels.</summary>
        private float RowRight()
        {
            row.GetWorldCorners(corners);
            float right = corners[0].x;
            for (int i = 0; i < row.childCount; i++)
            {
                Transform child = row.GetChild(i);
                if (child == transform || !child.gameObject.activeSelf)
                {
                    continue;
                }
                ((RectTransform)child).GetWorldCorners(corners);
                right = Mathf.Max(right, corners[2].x);
            }
            return right;
        }

        /// <summary>The left edge of the game's management buttons (Vitals ... Starmap) in screen pixels.</summary>
        private static float ButtonsLeft()
        {
            ManagementMenu menu = ManagementMenu.Instance;
            float left = float.MaxValue;
            if (menu == null || menu.toggles == null)
            {
                return left;
            }
            foreach (KToggle toggle in menu.toggles)
            {
                if (toggle == null || !toggle.gameObject.activeInHierarchy)
                {
                    continue;
                }
                ((RectTransform)toggle.transform).GetWorldCorners(corners);
                left = Mathf.Min(left, corners[0].x);
            }
            return left;
        }

        private string OnTooltip()
        {
            try
            {
                tooltip.ClearMultiStringTooltip();
                int fps = PerfOverlay.FpsShown;
                tooltip.AddMultiStringTooltip(string.Format(CultureInfo.InvariantCulture, PerfText.MeterTipTitle, fps), headerStyle);
                tooltip.AddMultiStringTooltip("", propertyStyle);
                if (fps > 0)
                {
                    tooltip.AddMultiStringTooltip(string.Format(CultureInfo.InvariantCulture, PerfText.MeterTipFrame, 1000f / PerfTrack.Fps), propertyStyle);
                }
                PerfHitches.Stats(0, out float play, out int frames, out _, out float p99);
                if (play >= PerfHitches.ReadySeconds && frames >= 100 && p99 > 0f)
                {
                    tooltip.AddMultiStringTooltip(string.Format(CultureInfo.InvariantCulture, PerfText.MeterTipSlowest, Mathf.RoundToInt(1000f / p99)), propertyStyle);
                }
                tooltip.AddMultiStringTooltip(PerfText.MeterTipClick, propertyStyle);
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
            RectTransform rt = (RectTransform)transform;
            rt.GetWorldCorners(corners);
            Canvas c = GetComponentInParent<Canvas>();
            Canvas rootCanvas = c != null ? c.rootCanvas : null;
            Camera cam = rootCanvas == null || rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : rootCanvas.worldCamera;
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
            Vector2 b = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
            float x0 = Mathf.Min(a.x, b.x) / scale, x1 = Mathf.Max(a.x, b.x) / scale;
            float y0 = (Screen.height - Mathf.Max(a.y, b.y)) / scale, y1 = (Screen.height - Mathf.Min(a.y, b.y)) / scale;
            return new Rect(x0, y0, x1 - x0, y1 - y0);
        }
    }
}
