using System;
using GravitasToolkit.Core;
using GravitasToolkit.Core.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PerfMonitor
{
    /// <summary>
    /// The Performance window's canvas, made the first time the frame rate meter (<see cref="PerfMeter"/>) is clicked in a
    /// colony and kept until the colony is left. The canvas follows the player's interface scale (KCanvasScaler); the
    /// window's place is kept as a fraction of the screen in Gravitas Toolkit's config. Nothing runs per frame while the
    /// window is closed.
    ///
    /// Input: the window's title bar drags it. <see cref="PerfScreen"/> puts the canvas in the game's screen stack so the
    /// wheel, the middle and right buttons and clicks over the window do not reach the world, and Escape closes it. While
    /// one of the game's modal dialogs is up the window hides.
    /// </summary>
    internal sealed class PerfOverlay : MonoBehaviour
    {
        public static readonly Color Good = UiPalette.Hex(0x7fd66b);
        public static readonly Color Warn = UiPalette.Hex(0xf0c64a);
        public static readonly Color Bad = UiPalette.Hex(0xef6b5b);
        public static readonly Color Muted = UiPalette.Hex(0xa3a9bd);

        public static PerfOverlay Current { get; private set; }

        private Canvas canvas;
        private KCanvasScaler scaler;
        private RectTransform root;
        private PerfScreen screen;
        public PerfWindow Window { get; private set; }

        private float scale = 1f;
        private int screenW, screenH;
        private float lastScale;
        private bool inert;
        private int shownVersion = -1;

        // A press on the window's title bar being followed.
        private bool pressing;
        private Vector2 pressMouse;
        private Vector2 pressStart;
        private bool dragged;
        private const float DragPixels = 5f;

        public bool Inert => inert;
        public bool WindowOpen => Window != null && Window.Open;
        public Vector2 CanvasSize => new Vector2(screenW / scale, screenH / scale);
        public float Scale => scale;

        /// <summary>
        /// The frame rate meter's rectangle in canvas units, which the window opens below and never covers; without a
        /// meter, a point at the top left.
        /// </summary>
        public Rect AnchorRect
        {
            get
            {
                PerfMeter meter = PerfMeter.Current;
                return meter != null && meter.isActiveAndEnabled ? meter.CanvasRect(scale) : new Rect(0f, 0f, 1f, 1f);
            }
        }

        /// <summary>Opens the window, or closes it when open; true when it is open afterwards.</summary>
        public static bool ToggleFromMeter()
        {
            PerfOverlay o = Current != null ? Current : Create();
            if (o == null)
            {
                return false;
            }
            o.ToggleWindow();
            return o.WindowOpen;
        }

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
            Window = new PerfWindow(this, root);
            RectTransform input = UiKit.Rect(root, "Input");
            UiKit.Place(input, 0f, 0f, 0f, 0f);
            screen = input.gameObject.AddComponent<PerfScreen>();
            screen.Overlay = this;
            screen.ConsumeMouseScroll = false;
            FollowScreen(true);
        }

        private void OnDestroy()
        {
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

        // ---- Every frame while the window is open ----

        private void Update()
        {
            if (Window == null || !Window.Open)
            {
                return;
            }
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                FollowScreen(false);
                UpdateInert();
                FollowPress();
                if (PerfTrack.Version != shownVersion)
                {
                    RefreshTexts();
                }
                Window.Update(Time.unscaledDeltaTime);
            }
            catch (Exception e)
            {
                Log.WarnOnce("PerfMonitor.Update", e);
            }
            finally
            {
                PerfMonitorFeature.CostTicks += System.Diagnostics.Stopwatch.GetTimestamp() - t0;
            }
        }

        /// <summary>Re-applies the interface scale and the window's place when the screen size or the scale changes.</summary>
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
            Window.OnScreenChanged();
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
            if (inert)
            {
                pressing = false;
            }
            Window.SetHidden(inert);
        }

        // ---- Mouse ----

        private static readonly Vector3[] corners = new Vector3[4];

        /// <summary>A UI element's rectangle in canvas units of a canvas at <paramref name="scale"/> (top left origin).</summary>
        internal static Rect CanvasRectOf(RectTransform rt, Canvas rootCanvas, float scale)
        {
            rt.GetWorldCorners(corners);
            Camera cam = rootCanvas == null || rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : rootCanvas.worldCamera;
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
            Vector2 b = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
            float x0 = Mathf.Min(a.x, b.x) / scale, x1 = Mathf.Max(a.x, b.x) / scale;
            float y0 = (Screen.height - Mathf.Max(a.y, b.y)) / scale, y1 = (Screen.height - Mathf.Min(a.y, b.y)) / scale;
            return new Rect(x0, y0, x1 - x0, y1 - y0);
        }

        public Vector2 MouseCanvas()
        {
            Vector3 m = Input.mousePosition;
            return new Vector2(m.x / scale, (Screen.height - m.y) / scale);
        }

        public bool PointerOver()
        {
            return Window.Open && !Window.Hidden && Window.Rect.Contains(MouseCanvas());
        }

        /// <summary>A press on the window's title bar: followed every frame, a move of more than 5 screen pixels drags.</summary>
        public void BeginTitlePress()
        {
            if (inert)
            {
                return;
            }
            pressing = true;
            pressMouse = MouseCanvas();
            pressStart = Window.Pos;
            dragged = false;
        }

        private void FollowPress()
        {
            if (!pressing)
            {
                return;
            }
            Vector2 d = MouseCanvas() - pressMouse;
            if (!dragged && d.magnitude * scale > DragPixels)
            {
                dragged = true;
            }
            if (dragged)
            {
                Window.MoveTo(pressStart + d);
            }
            if (Input.GetMouseButton(0))
            {
                return;
            }
            pressing = false;
            if (dragged)
            {
                Window.SavePlace();
            }
            dragged = false;
        }

        public void ToggleWindow()
        {
            if (Window.Open)
            {
                Window.Close();
                return;
            }
            FollowScreen(false);
            Window.Show();
        }

        // ---- Text ----

        public static int FpsShown => (int)Math.Round(PerfTrack.Fps);

        /// <summary>The open window from the current reading: every refresh of it goes through here.</summary>
        public void RefreshTexts()
        {
            shownVersion = PerfTrack.Version;
            if (Window.Open && !Window.Hidden)
            {
                Window.Refresh();
            }
        }

        /// <summary>Tests: the overlay's state.</summary>
        public string State()
        {
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "scale={0:F3} inert={1} window={2} anchor={3}",
                scale, inert, Window.Open && !Window.Hidden, AnchorRect);
        }
    }

    /// <summary>
    /// The overlay's entry in the game's screen stack (KScreenManager), above the HUD's screens and below the pause menu
    /// and the modal dialogs. While the pointer is over the open window it takes the wheel's zoom, the middle and right
    /// buttons (the camera's pan) and clicks; Escape closes the open window and does nothing else. Key releases are left
    /// alone, so a pan begun elsewhere ends normally.
    /// </summary>
    internal sealed class PerfScreen : KScreen
    {
        public PerfOverlay Overlay;

        /// <summary>Events taken so far (tests).</summary>
        public static int Taken;

        public override float GetSortKey() => 22f;

        public override void OnKeyDown(KButtonEvent e)
        {
            if (e.Consumed || Overlay == null || Overlay.Inert || !Overlay.isActiveAndEnabled || !Overlay.WindowOpen)
            {
                return;
            }
            try
            {
                if (e.TryConsume(Action.Escape))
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
