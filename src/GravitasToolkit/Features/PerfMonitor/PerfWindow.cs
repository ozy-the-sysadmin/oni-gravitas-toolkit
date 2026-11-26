using System;
using System.Globalization;
using GravitasToolkit.Core;
using GravitasToolkit.Features.Blueprints.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PerfMonitor
{
    /// <summary>
    /// The Performance window: title bar (drag to move, close), three tabs, and the Colony tab. Fixed layout: every
    /// text has its own box, so changing numbers never move anything. Clicks act in the click's own frame (tabs are
    /// pages switched on and off, Scan again counts at once). Texts are rebuilt with each new reading (twice a second,
    /// in the same frame as the badge's number) and at once after a click, always through
    /// <see cref="PerfOverlay.RefreshTexts"/> so the badge and the window never show different readings. The Frame tab is
    /// <see cref="PerfFramePage"/>, the Hitches tab <see cref="PerfHitchesPage"/>. Where the band between the game's top bar
    /// and bottom toolbar is smaller than the window (1920x1080 at 150 %), the window shrinks to fit it (<see cref="Fit"/>).
    /// </summary>
    internal sealed class PerfWindow
    {
        public const float WinW = 760f;
        public const float WinH = 530f;
        private const float TitleH = 34f;
        private const float TabsH = 32f;
        private const float BodyY = TitleH + TabsH;
        private const float Pad = 14f;
        private const float RowH = 23f;
        private const float Keep = 8f;

        private static readonly Color Panel = BpColors.Hex(0x3a3f52);
        internal static readonly Color Panel2 = BpColors.Hex(0x2f3445);
        private static readonly Color PanelRule = BpColors.Hex(0x555b73);
        private static readonly Color Head = BpColors.Hex(0x7b3b5e);
        internal static readonly Color Accent = BpColors.Hex(0x62c8e8);
        private static readonly Color Ink = BpColors.Hex(0xe9ebf2);

        private readonly PerfOverlay overlay;
        private readonly RectTransform win;
        private readonly CanvasGroup group;
        private readonly BpButton[] tabs = new BpButton[3];
        private readonly Image[] underlines = new Image[3];
        private readonly RectTransform[] pages = new RectTransform[3];

        private PerfColonyPage colonyPage;
        private PerfHitchesPage hitches;
        private PerfFramePage frame;
        private float lastRefresh;

        /// <summary>
        /// The window's scale: 1, or less when the band between the game's top bar and bottom toolbar (or the screen) is
        /// smaller than the window (1920x1080 at 150 % interface scale), so it fits there instead of covering the bars. Never
        /// below <see cref="MinFit"/>, so the text stays readable.
        /// </summary>
        public float Fit { get; private set; } = 1f;

        private const float MinFit = 0.72f;

        public float ShownW => WinW * Fit;
        public float ShownH => winH * Fit;

        /// <summary>The window's height (canvas units, before <see cref="Fit"/>): the free height between the game's top bar and
        /// bottom toolbar, at least <see cref="WinH"/> and at most <see cref="MaxH"/>. The same on every tab, so switching tabs
        /// never changes the window's size; the Colony tab's list takes the room, the other tabs keep their footer at the bottom.</summary>
        private float winH = WinH;
        public const float MaxH = 1000f;
        public float Height => winH;

        /// <summary>The Frame tab's timers are needed: the window shows the Frame or Hitches tab.</summary>
        public bool TimersWanted => Open && !Hidden && (Tab == 1 || Tab == 2);
        private Vector2 pos;
        private bool placed;

        public bool Open { get; private set; }
        public bool Hidden { get; private set; }
        public int Tab { get; private set; }
        public Vector2 Pos => pos;
        public Rect Rect => new Rect(pos.x, pos.y, ShownW, ShownH);

        /// <summary>Opens a web page (tests replace it so nothing opens on the desktop).</summary>
        public static Action<string> OpenUrl = url =>
        {
            try
            {
                App.OpenWebURL(url);
            }
            catch (Exception)
            {
                Application.OpenURL(url);
            }
        };

        /// <summary>Clicks on the Moono card's button (tests).</summary>
        public static int MoonoClicks;

        public PerfWindow(PerfOverlay overlay, RectTransform root)
        {
            this.overlay = overlay;
            win = W.Rect(root, "PerfWindow");
            W.Place(win, 0f, 0f, WinW, WinH);
            group = win.gameObject.AddComponent<CanvasGroup>();
            // Border, then the panel: both catch the mouse so nothing reaches the world under the window.
            W.Image(win, BpColors.Hex(0x232632), BpGlyphs.Rounded, true);
            RectTransform inner = W.Fill(win, "Inner", 2f, 2f, 2f, 2f);
            W.Image(inner, Panel, BpGlyphs.Rounded, true);
            BuildTitle(inner);
            BuildTabs(inner);
            for (int i = 0; i < 3; i++)
            {
                pages[i] = W.Rect(inner, "Page" + i);
                W.Place(pages[i], 0f, BodyY, WinW - 4f, WinH - 4f - BodyY);
            }
            colonyPage = new PerfColonyPage(pages[0], WinW - 4f, WinH - 4f - BodyY);
            frame = new PerfFramePage(overlay, pages[1], WinH - 4f - BodyY);
            hitches = new PerfHitchesPage(pages[2], WinH - 4f - BodyY);
            SetTab(0);
            win.gameObject.SetActive(false);
        }

        // ---- Building ----

        private void BuildTitle(RectTransform inner)
        {
            RectTransform bar = W.Rect(inner, "Title");
            W.Place(bar, 0f, 0f, WinW - 4f, TitleH);
            W.Image(bar, Head, BpGlyphs.Rounded, true);
            BpPointer p = bar.gameObject.AddComponent<BpPointer>();
            p.Down = e =>
            {
                if (e.button == PointerEventData.InputButton.Left)
                {
                    overlay.BeginPress(2);
                }
            };
            LocText title = W.Text(bar, "Text", PerfText.Title, BpStyle.Ui(18, Color.white, true), TextAlignmentOptions.MidlineLeft);
            W.Place(title.rectTransform, 12f, 0f, 300f, TitleH);
            BpButton close = W.Button(bar, "Close", null, BpGlyphs.Close, WinW - 4f - 32f, 5f, 24f, 24f, Close, PerfText.Close);
            close.Flat = true;
            close.Refresh();
        }

        private void BuildTabs(RectTransform inner)
        {
            RectTransform bar = W.Rect(inner, "Tabs");
            W.Place(bar, 0f, TitleH, WinW - 4f, TabsH);
            W.Image(bar, Panel2, null, true);
            W.Rule(bar, "Rule", 0f, TabsH - 1f, WinW - 4f, 1f, PanelRule);
            string[] names = { PerfText.TabColony, PerfText.TabFrame, PerfText.TabHitches };
            float x = 6f;
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                float w = 104f;
                BpButton b = Shrinkable(W.Button(bar, "Tab" + i, names[i], null, x, 0f, w, TabsH - 1f, () => ClickTab(index), null, false, 15), 15);
                b.Flat = true;
                b.FlatHover = BpColors.Hex(0x454b62);
                b.OnColour = BpColors.Hex(0x3e4459);
                b.Background.sprite = null;
                b.Refresh();
                tabs[i] = b;
                underlines[i] = W.Rule(b.transform, "Underline", 6f, TabsH - 4f, w - 12f, 3f, Accent);
                x += w + 2f;
            }
        }

        /// <summary>
        /// Lets a button's label shrink down to 70 % of <paramref name="size"/> before it is cut. W.Button takes the label's
        /// auto-size range from the label's size when it is built; built under the overlay's inactive canvas that is TMP's
        /// default (36), so the range was 25..36 and a longer label (HITCHES, MEASURE AGAIN, and most translations) was cut
        /// with an ellipsis. The upper end stays as it was, so a label that fits looks as before.
        /// </summary>
        internal static BpButton Shrinkable(BpButton b, int size)
        {
            if (b != null && b.Label != null)
            {
                b.Label.fontSizeMin = Mathf.Max(8f, Mathf.Floor(size * 0.7f));
            }
            return b;
        }

        /// <summary>A fixed label in a narrow box (a column head, a row name, a legend): shrinks down to 75 % of
        /// <paramref name="size"/> before it is cut, as translations run longer. Only for labels set once: auto-size lays a
        /// text out several times, which values set twice a second should not pay.</summary>
        internal static LocText FitLabel(LocText t, int size)
        {
            t.fontSizeMax = size;
            t.fontSizeMin = Mathf.Max(8f, Mathf.Floor(size * 0.75f));
            t.enableAutoSizing = true;
            return t;
        }

        internal static LocText Text(Transform parent, string text, int size, Color colour, float x, float y, float w, float h, bool bold = false,
            TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft, bool wrap = false, bool ui = false)
        {
            if (ui && !wrap)
            {
                // The title font takes accented letters from a taller fallback font: a line with one (most translations)
                // is higher than the box and was cut with an ellipsis. More room above and below, same middle.
                y -= 5f;
                h += 10f;
            }
            TextStyleSetting style = ui ? BpStyle.Ui(size, colour, bold) : BpStyle.Body(size, colour, bold);
            if (wrap)
            {
                // The shared styles turn wrapping off, and LocText applies its style again when enabled.
                style = UnityEngine.Object.Instantiate(style);
                style.enableWordWrapping = true;
            }
            LocText t = W.Text(parent, "T", text, style, align, wrap);
            W.Place(t.rectTransform, x, y, w, h);
            if (wrap)
            {
                t.overflowMode = TextOverflowModes.Truncate;
            }
            return t;
        }

        // ---- Opening, closing, placing ----

        public void Show()
        {
            if (Open)
            {
                return;
            }
            Open = true;
            if (!placed)
            {
                Place();
            }
            else
            {
                MoveTo(pos);
                if (Rect.Overlaps(overlay.BadgeRect))
                {
                    Place();
                }
            }
            // Shown first, then filled: the Colony tab measures its texts for the list's layout only while visible.
            ApplyVisible();
            overlay.RefreshTexts();
        }

        public void Close()
        {
            Open = false;
            ApplyVisible();
        }

        public void SetHidden(bool hidden)
        {
            bool was = Hidden;
            Hidden = hidden;
            ApplyVisible();
            if (was && !hidden && Open)
            {
                overlay.RefreshTexts();
            }
        }

        private void ApplyVisible()
        {
            bool show = Open && !Hidden;
            if (win.gameObject.activeSelf != show)
            {
                win.gameObject.SetActive(show);
            }
            if (show)
            {
                win.SetAsLastSibling();
            }
        }

        public void OnScreenChanged()
        {
            if (Open)
            {
                Place();
            }
            else
            {
                placed = false;
            }
        }

        public void ResetPlace()
        {
            Options.Instance.PerfMonitorWindowPlace = null;
            placed = false;
            if (Open)
            {
                Place();
            }
        }

        /// <summary>The player's place if one is saved and clear of the badge, else clear of the badge and the game's top bar.</summary>
        private void Place()
        {
            Vector2 size = overlay.CanvasSize;
            float barTop = GameBarBottom() + Keep;
            float barBottom = BottomBarTop() - Keep;
            float band = Mathf.Min(barBottom - barTop, size.y - 2f * Keep);
            float fit = Mathf.Min(1f, (barBottom - barTop) / WinH, (size.x - 2f * Keep) / WinW, (size.y - 2f * Keep) / WinH);
            SetFit(Mathf.Max(MinFit, fit));
            // In a colony, as tall as the free band allows (only when the window is not shrunk to fit, so it never grows past
            // it). On the main menu there is nothing to list: the usual size, clear of the menu's news panels.
            bool grow = Fit >= 1f && Game.Instance != null;
            SetHeight(grow ? band : WinH);
            float[] saved = Options.Instance.PerfMonitorWindowPlace;
            if (saved != null && saved.Length == 2)
            {
                Vector2 at = new Vector2(saved[0] * size.x, saved[1] * size.y);
                // At the player's place: down to the toolbar at most (never shorter than the usual size).
                SetHeight(Mathf.Min(winH, barBottom - Mathf.Max(barTop, at.y)));
                MoveTo(at);
                if (!Rect.Overlaps(overlay.BadgeRect))
                {
                    placed = true;
                    return;
                }
                SetHeight(grow ? band : WinH);
            }
            Rect badge = overlay.BadgeRect;
            Rect clear = new Rect(badge.x - BadgeGap, badge.y - BadgeGap, badge.width + 2f * BadgeGap, badge.height + 2f * BadgeGap);
            float top = barTop;
            float bottom = barBottom;
            lastTop = top;
            lastBottom = bottom;
            float ww = ShownW, wh = ShownH;
            float cx = Mathf.Clamp(badge.center.x - ww / 2f, Keep, Mathf.Max(Keep, size.x - ww - Keep));
            float midY = Mathf.Max(top, (top + bottom - wh) / 2f);
            Vector2[] tries =
            {
                new Vector2(cx, Mathf.Max(top, clear.yMax)),
                new Vector2(cx, clear.yMin - wh),
                new Vector2(clear.xMax, Mathf.Clamp(badge.center.y - wh / 2f, top, Mathf.Max(top, bottom - wh))),
                new Vector2(clear.xMin - ww, Mathf.Clamp(badge.center.y - wh / 2f, top, Mathf.Max(top, bottom - wh))),
                new Vector2(cx, midY),
                new Vector2(Keep, midY),
                new Vector2(size.x - ww - Keep, midY),
            };
            // Best: inside the band between the game's top bar and bottom toolbar, clear of the badge. When the screen
            // is too small for that, the place clear of the badge that covers the least of the two bars.
            Vector2 chosen = tries[0];
            float best = float.MaxValue;
            foreach (Vector2 t in tries)
            {
                Vector2 p = new Vector2(Mathf.Clamp(t.x, Keep, Mathf.Max(Keep, size.x - ww - Keep)), Mathf.Clamp(t.y, Keep, Mathf.Max(Keep, size.y - wh - Keep)));
                Rect r = new Rect(p.x, p.y, ww, wh);
                float cost = Mathf.Max(0f, top - r.yMin) + Mathf.Max(0f, r.yMax - bottom);
                if (r.Overlaps(clear))
                {
                    cost += 100000f;
                }
                if (cost < best - 0.01f)
                {
                    best = cost;
                    chosen = p;
                }
            }
            if (best > 0.5f && best < 100000f && winH > WinH)
            {
                // The place clear of the badge reaches into a bar: shorter by that much (never below the usual size), same place.
                SetHeight(winH - best);
                MoveTo(chosen);
                placed = true;
                return;
            }
            MoveTo(chosen);
            placed = true;
        }

        private const float BadgeGap = 16f;
        private float lastTop, lastBottom;

        /// <summary>Tests: the band the window was placed in (canvas units).</summary>
        public string Band => string.Format(CultureInfo.InvariantCulture, "band={0:F0}..{1:F0}", lastTop, lastBottom);

        /// <summary>The highest edge of the game's bottom toolbar (build menu, tools), in canvas units; the screen's
        /// height when there is none (main menu).</summary>
        private float BottomBarTop()
        {
            Vector2 size = overlay.CanvasSize;
            float topEdge = size.y;
            try
            {
                float s = overlay.Scale;
                Component[] parts = { PlanScreen.Instance, ToolMenu.Instance };
                Vector3[] corners = new Vector3[4];
                foreach (Component part in parts)
                {
                    if (part == null || !part.gameObject.activeInHierarchy)
                    {
                        continue;
                    }
                    foreach (Graphic g in part.GetComponentsInChildren<Graphic>(false))
                    {
                        if (g == null || !g.isActiveAndEnabled || g.color.a <= 0.01f || g.canvas == null)
                        {
                            continue;
                        }
                        g.rectTransform.GetWorldCorners(corners);
                        Canvas c = g.canvas.rootCanvas;
                        Camera cam = c.renderMode == RenderMode.ScreenSpaceOverlay ? null : c.worldCamera;
                        Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
                        Vector2 b = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
                        float y0 = (Screen.height - Mathf.Max(a.y, b.y)) / s;
                        float y1 = (Screen.height - Mathf.Min(a.y, b.y)) / s;
                        float h = y1 - y0;
                        // Only the bar along the bottom: low on the screen, not a tall panel opened above it.
                        if (h <= 0f || h > size.y * 0.25f || y0 < size.y * 0.7f || y1 > size.y + 2f)
                        {
                            continue;
                        }
                        topEdge = Mathf.Min(topEdge, y0);
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PerfMonitor.BottomBar", e);
            }
            return topEdge;
        }

        /// <summary>The lowest edge of the game's top bar (management buttons, cycle clock, speed controls), in canvas units.</summary>
        private float GameBarBottom() => TopBarBottom(overlay, float.MinValue, float.MaxValue, false);

        /// <summary>The lowest edge of the game's top bar over the columns xMin..xMax (canvas units); 0 where there is none.</summary>
        internal static float TopBarBottom(PerfOverlay overlay, float xMin, float xMax, bool shapesOnly = true)
        {
            float bottom = 0f;
            try
            {
                Vector2 size = overlay.CanvasSize;
                float s = overlay.Scale;
                Component[] parts = { ManagementMenu.Instance, TopLeftControlScreen.Instance, SpeedControlScreen.Instance };
                Vector3[] corners = new Vector3[4];
                foreach (Component part in parts)
                {
                    if (part == null || !part.gameObject.activeInHierarchy)
                    {
                        continue;
                    }
                    foreach (Graphic g in part.GetComponentsInChildren<Graphic>(false))
                    {
                        if (g == null || !g.isActiveAndEnabled || g.color.a <= 0.01f || g.canvas == null || (shapesOnly && g is TMPro.TMP_Text))
                        {
                            // A text's box can be much wider than its words (the colony name's spans half the screen).
                            continue;
                        }
                        g.rectTransform.GetWorldCorners(corners);
                        Canvas c = g.canvas.rootCanvas;
                        Camera cam = c.renderMode == RenderMode.ScreenSpaceOverlay ? null : c.worldCamera;
                        Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
                        Vector2 b = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
                        float top = (Screen.height - Mathf.Max(a.y, b.y)) / s;
                        float low = (Screen.height - Mathf.Min(a.y, b.y)) / s;
                        float h = low - top;
                        if (h <= 0f || h > size.y * 0.3f || top > size.y * 0.25f)
                        {
                            continue;
                        }
                        float left = Mathf.Min(a.x, b.x) / s, right = Mathf.Max(a.x, b.x) / s;
                        if (right < xMin || left > xMax)
                        {
                            continue;
                        }
                        bottom = Mathf.Max(bottom, low);
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PerfMonitor.Bar", e);
            }
            return bottom;
        }

        public void MoveTo(Vector2 p)
        {
            Vector2 size = overlay.CanvasSize;
            p.x = Mathf.Clamp(p.x, Keep, Mathf.Max(Keep, size.x - ShownW - Keep));
            p.y = Mathf.Clamp(p.y, Keep, Mathf.Max(Keep, size.y - ShownH - Keep));
            pos = p;
            win.anchoredPosition = new Vector2(p.x, -p.y);
        }

        /// <summary>Sets the window's height: the panel, the pages, the Colony tab's list and every footer follow.</summary>
        private void SetHeight(float h)
        {
            h = Mathf.Clamp(Mathf.Round(h), WinH, MaxH);
            if (Mathf.Abs(h - winH) < 0.5f)
            {
                return;
            }
            winH = h;
            win.sizeDelta = new Vector2(WinW, h);
            float pageH = h - 4f - BodyY;
            for (int i = 0; i < 3; i++)
            {
                pages[i].sizeDelta = new Vector2(pages[i].sizeDelta.x, pageH);
            }
            colonyPage.Resize(pageH);
            frame.Resize(pageH);
            hitches.Resize(pageH);
        }

        private void SetFit(float f)
        {
            Fit = f;
            win.localScale = new Vector3(f, f, 1f);
        }

        public void SavePlace()
        {
            Vector2 size = overlay.CanvasSize;
            Options.Instance.PerfMonitorWindowPlace = new[] { pos.x / size.x, pos.y / size.y };
            placed = true;
            PerfMonitorFeature.SaveOptions();
        }

        // ---- Clicks (each acts in its own frame) ----

        private void ClickTab(int index)
        {
            SetTab(index);
            overlay.RefreshTexts();
        }

        /// <summary>Tests: the Colony tab's frame rate as shown.</summary>
        public string FrameRateText => colonyPage.FrameRateText;

        public PerfColonyPage Colony => colonyPage;

        /// <summary>Tests: what the Hitches tab shows.</summary>
        public string HitchesState() => hitches.State();

        public PerfHitchesPage Hitches => hitches;

        private void SetTab(int index)
        {
            Tab = index;
            if (index == 2 && hitches != null)
            {
                hitches.ForceGraph();
            }
            for (int i = 0; i < 3; i++)
            {
                bool on = i == index;
                pages[i].gameObject.SetActive(on);
                tabs[i].On = on;
                underlines[i].enabled = on;
                if (tabs[i].Label != null)
                {
                    tabs[i].Label.color = on ? Color.white : PerfOverlay.Muted;
                }
            }
        }

        // ---- Every frame while open ----

        public void Update(float dt)
        {
            if (Tab == 1 && !Hidden)
            {
                frame.Update(dt);
            }
        }

        /// <summary>Tests: what the Frame tab shows.</summary>
        public string FrameState() => frame.State();

        private static string F(string format, params object[] args)
        {
            return string.Format(CultureInfo.InvariantCulture, format, args);
        }

        /// <summary>Small stutters a minute as Right now and the Hitches box show it (the same text in both places).</summary>
        public static string StuttersText(out bool warn)
        {
            bool colony = PerfTrack.InColony;
            int perMinute = PerfTrack.StuttersPerMinute();
            warn = colony && PerfTrack.Light == 1 && !PerfTrack.Paused;
            if (!colony) return PerfText.Dash;
            if (perMinute < 0) return PerfTrack.Paused && !PerfTrack.Measuring ? PerfText.PausedShort : PerfText.MeasuringShort;
            return F(PerfText.PerMinute, perMinute);
        }

        /// <summary>The shown tab from one reading of <see cref="PerfTrack"/>. Call through <see cref="PerfOverlay.RefreshTexts"/>.</summary>
        public void Refresh()
        {
            float now = Time.realtimeSinceStartup;
            float since = lastRefresh > 0f ? now - lastRefresh : 0f;
            lastRefresh = now;
            if (Tab == 2)
            {
                hitches.Refresh(since);
                return;
            }
            if (Tab == 1)
            {
                frame.Refresh();
                return;
            }
            colonyPage.Refresh();
        }

        /// <summary>Tests: what the window shows.</summary>
        public string State()
        {
            return F("fit={0:F3} open={1} hidden={2} tab={3} rect={4:F0},{5:F0},{6:F0}x{7:F0} ", Fit, Open, Hidden, Tab, pos.x, pos.y, ShownW, ShownH) + colonyPage.State();
        }
    }

    /// <summary>A page's footer: the parts placed against the page's bottom edge, moved when the page's height changes.</summary>
    internal sealed class PerfFoot
    {
        private readonly System.Collections.Generic.List<RectTransform> parts = new System.Collections.Generic.List<RectTransform>();
        private float height;

        public PerfFoot(float height)
        {
            this.height = height;
        }

        public void Add(Component c) => parts.Add((RectTransform)c.transform);

        public void Resize(float h)
        {
            float d = h - height;
            height = h;
            foreach (RectTransform rt in parts)
            {
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, rt.anchoredPosition.y - d);
            }
        }
    }
}
