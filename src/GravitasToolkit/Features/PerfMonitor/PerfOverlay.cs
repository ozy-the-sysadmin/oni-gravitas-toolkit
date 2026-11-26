using System;
using System.Globalization;
using GravitasToolkit.Core;
using GravitasToolkit.Features.Blueprints.Ui;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PerfMonitor
{
    /// <summary>
    /// The badge (status light + frame rate) and the Performance window, on a canvas of their own that belongs to the
    /// current scene (main menu or colony; made again in the next scene). The canvas follows the player's interface
    /// scale (KCanvasScaler). Places are kept as fractions of the screen in Gravitas Toolkit's config.
    ///
    /// Input: the left button pressed on the badge is followed every frame; a move of more than 5 screen pixels is a drag
    /// (moves the badge, never opens the window), less is a click (opens or closes the window). The window's title bar
    /// drags the same way. <see cref="PerfScreen"/> puts the overlay in the game's screen stack so the wheel, the middle
    /// and right buttons and clicks over the badge or window do not reach the world, and Escape closes the window. While
    /// one of the game's modal dialogs is up the badge is dimmed and ignores the mouse, and the window hides.
    /// </summary>
    internal sealed class PerfOverlay : MonoBehaviour
    {
        public const float BadgeW = 96f;
        public const float BadgeH = 24f;
        private const float Edge = 2f;
        private const float DragPixels = 5f;

        private static readonly Color BadgeBack = BpColors.Hex(0x20242f, 0.92f);
        private static readonly Color RingNormal = BpColors.Hex(0x555b73);
        private static readonly Color RingHover = BpColors.Hex(0xa9b0cc);
        private static readonly Color RingDrag = BpColors.Hex(0x62c8e8);
        public static readonly Color Good = BpColors.Hex(0x7fd66b);
        public static readonly Color Warn = BpColors.Hex(0xf0c64a);
        public static readonly Color Bad = BpColors.Hex(0xef6b5b);
        public static readonly Color Muted = BpColors.Hex(0xa3a9bd);

        public static PerfOverlay Current { get; private set; }

        private Canvas canvas;
        private KCanvasScaler scaler;
        private RectTransform root;
        private RectTransform badge;
        private CanvasGroup badgeGroup;
        private Image ring;
        private Image lightDot;
        private Image glow;
        private LocText counter;
        private PerfScreen screen;
        public PerfWindow Window { get; private set; }

        private float scale = 1f;
        private int screenW, screenH;
        private float lastScale;
        private Vector2 badgePos;
        private bool hover;
        private bool inert;
        private int shownFps = -1;
        private int shownLight = -1;
        private int shownVersion = -1;

        // The press being followed: 0 none, 1 badge, 2 window title bar.
        private int pressKind;
        private Vector2 pressMouse;
        private Vector2 pressStart;
        private bool dragged;

        /// <summary>Badge clicks and drags so far (tests).</summary>
        public static int Clicks, Drags;

        public bool Inert => inert;
        public bool WindowOpen => Window != null && Window.Open;
        public Vector2 CanvasSize => new Vector2(screenW / scale, screenH / scale);
        public Rect BadgeRect => new Rect(badgePos.x, badgePos.y, BadgeW, BadgeH);
        public float Scale => scale;

        public static PerfOverlay Create()
        {
            if (ScreenResize.Instance == null || KScreenManager.Instance == null)
            {
                return null;
            }
            GameObject go = new GameObject("GravitasToolkitPerfOverlay");
            go.SetActive(false);
            go.layer = LayerMask.NameToLayer("UI");
            go.AddComponent<RectTransform>();
            Canvas c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 120;
            CanvasScaler cs = go.AddComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            cs.referencePixelsPerUnit = 100f;
            KCanvasScaler ks = go.AddComponent<KCanvasScaler>();
            go.AddComponent<GraphicRaycaster>();
            PerfOverlay o = go.AddComponent<PerfOverlay>();
            o.canvas = c;
            o.scaler = ks;
            o.root = (RectTransform)go.transform;
            try
            {
                o.Build();
                go.SetActive(true);
                o.screen.Activate();
                Current = o;
                return o;
            }
            catch (Exception e)
            {
                Log.WarnOnce("PerfMonitor.Build", e);
                Destroy(go);
                return null;
            }
        }

        private void Build()
        {
            badge = W.Rect(root, "Badge");
            W.Place(badge, 0f, 0f, BadgeW, BadgeH);
            badgeGroup = badge.gameObject.AddComponent<CanvasGroup>();
            ring = W.Image(badge, RingNormal, BpGlyphs.Pill, true);
            RectTransform inner = W.Fill(badge, "Inner", 1f, 1f, 1f, 1f);
            W.Image(inner, BadgeBack, BpGlyphs.Pill, false);
            glow = W.Icon(badge, "Glow", BpGlyphs.Dot, BpColors.WithAlpha(Good, 0.3f), 6f, 5f, 14f);
            lightDot = W.Icon(badge, "Light", BpGlyphs.Dot, Good, 8.5f, 7.5f, 9f);
            counter = W.Text(badge, "Fps", "", BpStyle.Body(15, Color.white, true), TMPro.TextAlignmentOptions.Midline);
            counter.richText = true;
            counter.overflowMode = TMPro.TextOverflowModes.Overflow;
            W.Place(counter.rectTransform, 22f, 0f, BadgeW - 28f, BadgeH);
            BpPointer p = badge.gameObject.AddComponent<BpPointer>();
            p.Down = e =>
            {
                if (e.button == PointerEventData.InputButton.Left)
                {
                    BeginPress(1);
                }
            };
            p.Enter = e => SetHover(true);
            p.Exit = e => SetHover(false);

            Window = new PerfWindow(this, root);

            RectTransform input = W.Rect(root, "Input");
            W.Place(input, 0f, 0f, 0f, 0f);
            screen = input.gameObject.AddComponent<PerfScreen>();
            screen.Overlay = this;
            screen.ConsumeMouseScroll = false;
            FollowScreen(true);
        }

        private void OnDestroy()
        {
            if (Window != null && Window.Hitches != null)
            {
                Window.Hitches.Destroy();
            }
            if (Current == this)
            {
                Current = null;
            }
        }

        public static void RemoveCurrent()
        {
            PerfOverlay o = Current;
            if (o != null)
            {
                o.Remove();
            }
            Current = null;
        }

        public void Remove()
        {
            try
            {
                Window?.Close();
                if (screen != null)
                {
                    screen.Leave();
                }
            }
            catch (Exception)
            {
            }
            if (Current == this)
            {
                Current = null;
            }
            Destroy(gameObject);
        }

        // ---- Every frame ----

        private void Update()
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                UpdateInner();
            }
            finally
            {
                PerfMonitorFeature.CostTicks += System.Diagnostics.Stopwatch.GetTimestamp() - t0;
            }
        }

        private void UpdateInner()
        {
            try
            {
                FollowScreen(false);
                RecheckDefault(Time.unscaledDeltaTime);
                UpdateInert();
                FollowPress();
                if (PerfTrack.Version != shownVersion)
                {
                    // A new reading (twice a second): the badge and the window take it in the same frame.
                    RefreshTexts();
                }
                if (Window.Open)
                {
                    Window.Update(Time.unscaledDeltaTime);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PerfMonitor.Update", e);
            }
        }

        /// <summary>Re-applies the interface scale and the places when the screen size or the scale changes.</summary>
        private void FollowScreen(bool force)
        {
            if (!force && Screen.width == screenW && Screen.height == screenH && canvas.scaleFactor == lastScale)
            {
                return;
            }
            if (Screen.width != screenW || Screen.height != screenH)
            {
                screenW = Screen.width;
                screenH = Screen.height;
                if (scaler != null)
                {
                    scaler.SetUserScale(scaler.GetUserScale());
                }
            }
            lastScale = canvas.scaleFactor;
            scale = lastScale > 0.01f ? lastScale : 1f;
            // The game's top bar is laid out again at the new scale over the next frames: check the default place again.
            defaultCheckCount = 0;
            defaultChecks = 0f;
            ApplyBadgePlace();
            Window.OnScreenChanged();
        }

        private void ApplyBadgePlace()
        {
            Vector2 size = CanvasSize;
            float[] saved = Options.Instance.PerfMonitorBadgePlace;
            Vector2 p = saved != null && saved.Length == 2
                ? new Vector2(saved[0] * size.x - BadgeW / 2f, saved[1] * size.y - BadgeH / 2f)
                : DefaultBadge();
            SetBadge(p);
        }

        /// <summary>
        /// Where the badge goes until the player drags it: centred, at the top of the screen on the main menu, and in a colony
        /// just under the game's top bar where the bar is above it (the management buttons at the centre are taller at
        /// 125 and 150 % interface scale), so it never covers them.
        /// </summary>
        private Vector2 DefaultBadge()
        {
            Vector2 size = CanvasSize;
            float x = (size.x - BadgeW) / 2f;
            float y = 4f;
            if (Game.Instance != null)
            {
                float below = PerfWindow.TopBarBottom(this, x - 6f, x + BadgeW + 6f);
                if (below > 0f)
                {
                    y = below + 6f;
                }
            }
            return new Vector2(x, y);
        }

        private float defaultChecks;
        private int defaultCheckCount;

        /// <summary>The top bar is laid out over the first frames of a colony: the default place is checked again a few times.</summary>
        private void RecheckDefault(float dt)
        {
            if (defaultCheckCount >= 5 || pressKind != 0 || Options.Instance.PerfMonitorBadgePlace != null)
            {
                return;
            }
            defaultChecks += dt;
            if (defaultChecks < 1f + defaultCheckCount)
            {
                return;
            }
            defaultCheckCount++;
            Vector2 before = badgePos;
            ApplyBadgePlace();
            if ((badgePos - before).sqrMagnitude > 0.25f && Window.Open)
            {
                Window.OnScreenChanged();
            }
        }

        /// <summary>Tests: the badge's place in canvas units.</summary>
        public Vector2 BadgePos => badgePos;

        private void SetBadge(Vector2 p)
        {
            Vector2 size = CanvasSize;
            p.x = Mathf.Clamp(p.x, Edge, Mathf.Max(Edge, size.x - BadgeW - Edge));
            p.y = Mathf.Clamp(p.y, Edge, Mathf.Max(Edge, size.y - BadgeH - Edge));
            badgePos = p;
            badge.anchoredPosition = new Vector2(p.x, -p.y);
        }

        public void ResetPlaces()
        {
            defaultCheckCount = 0;
            defaultChecks = 0f;
            ApplyBadgePlace();
            Window.ResetPlace();
        }

        /// <summary>Whether one of the game's modal screens is up (pause menu, options, save and mod dialogs).</summary>
        private bool ModalUp()
        {
            KScreenManager m = KScreenManager.Instance;
            if (m == null || m.screenStack == null)
            {
                return false;
            }
            var stack = m.screenStack;
            for (int i = stack.Count - 1; i >= 0; i--)
            {
                KScreen s = stack[i];
                if (s != null && s != screen && s.IsModal() && s.IsScreenActive())
                {
                    return true;
                }
            }
            return false;
        }

        private void UpdateInert()
        {
            bool now;
            try
            {
                now = ModalUp();
            }
            catch (Exception)
            {
                now = false;
            }
            if (now == inert)
            {
                return;
            }
            inert = now;
            badgeGroup.alpha = inert ? 0.4f : 1f;
            badgeGroup.blocksRaycasts = !inert;
            badgeGroup.interactable = !inert;
            if (inert)
            {
                pressKind = 0;
                hover = false;
            }
            UpdateRing();
            Window.SetHidden(inert);
        }

        // ---- Mouse ----

        public Vector2 MouseCanvas()
        {
            Vector3 m = Input.mousePosition;
            return new Vector2(m.x / scale, (Screen.height - m.y) / scale);
        }

        public bool PointerOver()
        {
            Vector2 m = MouseCanvas();
            return BadgeRect.Contains(m) || (Window.Open && !Window.Hidden && Window.Rect.Contains(m));
        }

        public void BeginPress(int kind)
        {
            if (inert)
            {
                return;
            }
            pressKind = kind;
            pressMouse = MouseCanvas();
            pressStart = kind == 1 ? badgePos : Window.Pos;
            dragged = false;
            UpdateRing();
        }

        private void FollowPress()
        {
            if (pressKind == 0)
            {
                return;
            }
            Vector2 d = MouseCanvas() - pressMouse;
            if (!dragged && d.magnitude * scale > DragPixels)
            {
                dragged = true;
                UpdateRing();
            }
            if (dragged)
            {
                if (pressKind == 1)
                {
                    SetBadge(pressStart + d);
                }
                else
                {
                    Window.MoveTo(pressStart + d);
                }
            }
            if (Input.GetMouseButton(0))
            {
                return;
            }
            int kind = pressKind;
            pressKind = 0;
            if (kind == 1)
            {
                if (dragged)
                {
                    Drags++;
                    Vector2 size = CanvasSize;
                    Options.Instance.PerfMonitorBadgePlace = new[] { (badgePos.x + BadgeW / 2f) / size.x, (badgePos.y + BadgeH / 2f) / size.y };
                    PerfMonitorFeature.SaveOptions();
                }
                else
                {
                    Clicks++;
                    W.Click();
                    ToggleWindow();
                }
            }
            else if (dragged)
            {
                Window.SavePlace();
            }
            dragged = false;
            UpdateRing();
        }

        private void SetHover(bool on)
        {
            hover = on && !inert;
            UpdateRing();
        }

        private void UpdateRing()
        {
            if (ring != null)
            {
                ring.color = pressKind == 1 && dragged ? RingDrag : hover ? RingHover : RingNormal;
            }
        }

        public void ToggleWindow()
        {
            if (Window.Open)
            {
                Window.Close();
            }
            else
            {
                Window.Show();
            }
        }

        // ---- Text ----

        public static int FpsShown => (int)Math.Round(PerfTrack.Fps);

        /// <summary>The badge and, when open, the window from the same reading: every refresh of either goes through here.</summary>
        public void RefreshTexts()
        {
            shownVersion = PerfTrack.Version;
            ShowRate();
            if (Window.Open && !Window.Hidden)
            {
                Window.Refresh();
            }
        }

        /// <summary>Tests: the number on the badge.</summary>
        public int BadgeFps => shownFps;

        public static Color LightColour(int light)
        {
            return light == 2 ? Bad : light == 1 ? Warn : Good;
        }

        private void ShowRate()
        {
            int fps = FpsShown;
            int lit = PerfTrack.Light;
            if (fps == shownFps && lit == shownLight)
            {
                return;
            }
            shownFps = fps;
            string number = fps.ToString(CultureInfo.InvariantCulture);
            if (lit != 0)
            {
                number = "<color=#" + ColorUtility.ToHtmlStringRGB(LightColour(lit)) + ">" + number + "</color>";
            }
            counter.SetText(number + " <size=12><color=#" + ColorUtility.ToHtmlStringRGB(Muted) + ">" + (string)PerfText.Fps + "</color></size>");
            if (lit != shownLight)
            {
                shownLight = lit;
                Color c = LightColour(lit);
                lightDot.color = c;
                glow.color = BpColors.WithAlpha(c, 0.3f);
            }
        }

        /// <summary>Tests: the badge's text and state.</summary>
        public string State()
        {
            return string.Format(CultureInfo.InvariantCulture, "badge={0:F0},{1:F0} scale={2:F3} inert={3} window={4} text=[{5}] ring={6}",
                badgePos.x * scale, badgePos.y * scale, scale, inert, Window.Open && !Window.Hidden, counter.text, ColorUtility.ToHtmlStringRGB(ring.color));
        }
    }

    /// <summary>
    /// The overlay's entry in the game's screen stack (KScreenManager), above the HUD's screens and below the pause menu
    /// and the modal dialogs. While the pointer is over the badge or the open window it takes the wheel's zoom, the
    /// middle and right buttons (the camera's pan) and clicks; Escape closes the open window and does nothing else.
    /// Key releases are left alone, so a pan begun elsewhere ends normally.
    /// </summary>
    internal sealed class PerfScreen : KScreen
    {
        public PerfOverlay Overlay;

        /// <summary>Events taken so far (tests).</summary>
        public static int Taken;

        public override float GetSortKey() => 22f;

        public override void OnKeyDown(KButtonEvent e)
        {
            if (e.Consumed || Overlay == null || Overlay.Inert || !Overlay.isActiveAndEnabled)
            {
                return;
            }
            try
            {
                if (Overlay.WindowOpen && e.TryConsume(Action.Escape))
                {
                    Overlay.Window.Close();
                    Taken++;
                    return;
                }
                if (!Overlay.PointerOver())
                {
                    return;
                }
                if (e.TryConsume(Action.ZoomIn) || e.TryConsume(Action.ZoomOut) || e.TryConsume(Action.MouseMiddle)
                    || e.TryConsume(Action.MouseRight) || e.TryConsume(Action.MouseLeft) || e.TryConsume(Action.ShiftMouseLeft))
                {
                    Taken++;
                }
            }
            catch (Exception ex)
            {
                Log.WarnOnce("PerfMonitor.Keys", ex);
            }
        }

        public override void OnKeyUp(KButtonEvent e)
        {
        }

        /// <summary>Leaves the stack without destroying the overlay (the game deactivates every screen when it quits).</summary>
        public override void Deactivate()
        {
            Leave();
        }

        public void Leave()
        {
            try
            {
                KScreenManager m = KScreenManager.Instance;
                if (m != null)
                {
                    m.PopScreen(this);
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
