using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// On a Steam Deck: the interface size chosen in the options, applied over the game's own setting without writing
    /// it (KCanvasScaler.SetUserScale is given the Deck size; the game's preference stays as the player set it, so it
    /// comes back when the option is off), the main menu's button column kept on screen, windows wider or taller than the
    /// screen at that size shrunk to fit, and two-finger zoom and pan on the touchscreen.
    /// </summary>
    internal static class DeckScreen
    {
        private static float applied;
        private static bool pinching;
        private static float lastDistance;
        private static Vector2 lastMiddle;
        private static float nextMenuCheck;
        private static readonly Vector3[] corners = new Vector3[4];
        /// <summary>Screens shown while the Deck size may apply, in the order they were shown.</summary>
        private static readonly List<KScreen> open = new List<KScreen>();
        /// <summary>Windows shrunk to fit, with the scale they had before.</summary>
        private static readonly List<KeyValuePair<RectTransform, Vector3>> fitted = new List<KeyValuePair<RectTransform, Vector3>>();
        /// <summary>Windows made shorter to end above the tool bar, with the size they had before.</summary>
        private static readonly List<KeyValuePair<RectTransform, Vector2>> shortened = new List<KeyValuePair<RectTransform, Vector2>>();
        /// <summary>
        /// Frames at which the open screens are measured again, or -1: once the layout has settled (it does at the end of
        /// a frame), and once more later for tables that fill in over a few frames (a table screen shows at scale 0 until
        /// its first update).
        /// </summary>
        private static int fitFrame = -1, lateFitFrame = -1;

        /// <summary>Gap kept under the main menu's last button, in screen pixels.</summary>
        private const float MenuMargin = 8f;
        /// <summary>The main menu is never shrunk below this share of its size.</summary>
        private const float MenuMinShrink = 0.6f;
        /// <summary>Gap kept between a shrunk window and the screen's edge, in screen pixels.</summary>
        private const float WindowMargin = 4f;
        /// <summary>A window is never shrunk below this share of its size.</summary>
        private const float WindowMinShrink = 0.5f;

        /// <summary>The Deck interface size in force (1 = 100 %), or 0 when the game's own setting applies.</summary>
        public static float Override
        {
            get
            {
                // In a started colony only: the main menu's button column and the Duplicant selection that starts a
                // colony (Game.GameStarted is set when it closes, or at once for a loaded save) are taller than 800 / 1.25 px.
                if (!SteamDeck.ActiveOnDeck || Game.Instance == null || !Game.Instance.GameStarted())
                {
                    return 0f;
                }
                switch (Options.Instance.SteamDeckUiSize)
                {
                    case DeckUiSize.Large:
                        return 1.25f;
                    case DeckUiSize.Larger:
                        return 1.4f;
                    default:
                        return 0f;
                }
            }
        }

        /// <summary>Prefix of KCanvasScaler.SetUserScale.</summary>
        public static void ReplaceScale(ref float scale)
        {
            float size = Override;
            if (size > 0f)
            {
                scale = size;
            }
        }

        /// <summary>Applies the size to every canvas when it changed (feature or option toggled, colony entered or left).</summary>
        public static void Apply()
        {
            float size = Override;
            if (Mathf.Approximately(size, applied))
            {
                return;
            }
            applied = size;
            Unfit();
            MeasureSoon();
            float scale = OwnScale();
            foreach (KCanvasScaler scaler in Object.FindObjectsByType<KCanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                scaler.SetUserScale(scale);
            }
            if (ScreenResize.Instance != null)
            {
                ScreenResize.Instance.TriggerResize();
            }
        }

        /// <summary>
        /// On a Deck, in the main menu: when the button column (Moono, other mods or a large interface size may lengthen
        /// it) runs below the screen, shrinks the front end's canvas until the last button shows. The column hangs from
        /// the top of the screen, so its extent scales with the canvas. That canvas is the menu's own and goes with it.
        /// </summary>
        private static void FitMainMenu()
        {
            // The mod's own main menu, when shown, keeps itself on screen and hides the game's column.
            if (!SteamDeck.ActiveOnDeck || Game.Instance != null || DeckMainMenu.Shown || Time.unscaledTime < nextMenuCheck)
            {
                return;
            }
            nextMenuCheck = Time.unscaledTime + 0.5f;
            MainMenu menu = MainMenu.Instance;
            if (menu == null || !menu.isActiveAndEnabled || menu.buttonParent == null)
            {
                return;
            }
            Canvas canvas = menu.buttonParent.GetComponentInParent<Canvas>();
            KCanvasScaler scaler = canvas == null ? null : canvas.rootCanvas.GetComponent<KCanvasScaler>();
            if (scaler == null)
            {
                return;
            }
            Camera camera = canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.rootCanvas.worldCamera;
            float bottom = float.MaxValue;
            foreach (Transform child in menu.buttonParent.transform)
            {
                if (child.gameObject.activeSelf && child is RectTransform rt)
                {
                    rt.GetWorldCorners(corners);
                    bottom = Mathf.Min(bottom, RectTransformUtility.WorldToScreenPoint(camera, corners[0]).y);
                }
            }
            if (bottom >= MenuMargin || bottom == float.MaxValue)
            {
                return;
            }
            float own = OwnScale();
            float extent = Screen.height - bottom;
            float scale = Mathf.Max(scaler.GetUserScale() * (Screen.height - MenuMargin) / extent, own * MenuMinShrink);
            if (scale < scaler.GetUserScale() - 0.001f)
            {
                scaler.SetUserScale(scale);
            }
        }

        /// <summary>The interface size the player set in the game's options (1 = 100 %).</summary>
        private static float OwnScale()
        {
            return KPlayerPrefs.HasKey(KCanvasScaler.UIScalePrefKey) ? KPlayerPrefs.GetFloat(KCanvasScaler.UIScalePrefKey) / 100f : 1f;
        }

        /// <summary>
        /// Gives the main menu's canvas back the player's size when <see cref="FitMainMenu"/> shrank it for the game's
        /// column: the mod's own main menu hides that column and fits itself.
        /// </summary>
        public static void UndoMenuFit(MainMenu menu)
        {
            Canvas canvas = menu.buttonParent.GetComponentInParent<Canvas>();
            KCanvasScaler scaler = canvas == null ? null : canvas.rootCanvas.GetComponent<KCanvasScaler>();
            float own = OwnScale();
            if (SteamDeck.ActiveOnDeck && scaler != null && scaler.GetUserScale() < own - 0.001f)
            {
                scaler.SetUserScale(own);
            }
        }

        /// <summary>Postfix of KScreen.OnShow, which every screen's own OnShow calls: notes the screens open on a Deck.</summary>
        public static void ScreenShown(KScreen screen, bool show)
        {
            if (!show)
            {
                open.Remove(screen);
            }
            else if (SteamDeck.ActiveOnDeck)
            {
                if (!open.Contains(screen))
                {
                    open.Add(screen);
                }
                MeasureSoon();
            }
        }

        private static void MeasureSoon()
        {
            fitFrame = Time.frameCount + 2;
            lateFitFrame = Time.frameCount + 20;
        }

        /// <summary>
        /// At the Deck size, shrinks each open window that runs off the screen about its own pivot until it fits (wide
        /// tables and the Load screen are laid out for the game's own size). The window is the screen itself when it hangs
        /// from a point (the management screens), or a modal screen's panels when the screen covers the whole canvas.
        /// </summary>
        private static void FitOpen()
        {
            if (Override <= 0f)
            {
                return;
            }
            fitted.RemoveAll(f => f.Key == null);
            shortened.RemoveAll(f => f.Key == null);
            for (int i = open.Count - 1; i >= 0; i--)
            {
                KScreen screen = open[i];
                if (screen == null)
                {
                    open.RemoveAt(i);
                }
                else if (screen.isActiveAndEnabled && screen.IsScreenActive() && screen.transform is RectTransform root)
                {
                    if (screen is AllResourcesScreen || screen is AllDiagnosticsScreen)
                    {
                        AboveToolBar(root);
                    }
                    else if (root.anchorMin == root.anchorMax)
                    {
                        Fit(root);
                    }
                    else if (screen.IsModal())
                    {
                        foreach (Transform child in root)
                        {
                            if (child.gameObject.activeSelf && child is RectTransform panel && panel.anchorMin == panel.anchorMax)
                            {
                                Fit(panel);
                            }
                        }
                    }
                }
            }
        }

        private static void Fit(RectTransform window)
        {
            int index = fitted.Count - 1;
            while (index >= 0 && fitted[index].Key != window)
            {
                index--;
            }
            Vector3 original = index >= 0 ? fitted[index].Value : window.localScale;
            window.localScale = original;
            Canvas canvas = window.GetComponentInParent<Canvas>();
            if (canvas == null || original.x <= 0f)
            {
                return;
            }
            Canvas rootCanvas = canvas.rootCanvas;
            Camera camera = rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : rootCanvas.worldCamera;
            window.GetWorldCorners(corners);
            Vector2 min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
            Vector2 pivot = RectTransformUtility.WorldToScreenPoint(camera, window.position);
            float k = 1f;
            k = Shrink(k, pivot.x, pivot.x - min.x);
            k = Shrink(k, Screen.width - pivot.x, max.x - pivot.x);
            k = Shrink(k, pivot.y, pivot.y - min.y);
            k = Shrink(k, Screen.height - pivot.y, max.y - pivot.y);
            if (k < 0.999f)
            {
                window.localScale = original * Mathf.Max(k, WindowMinShrink);
                if (index < 0)
                {
                    fitted.Add(new KeyValuePair<RectTransform, Vector3>(window, original));
                }
            }
            else if (index >= 0)
            {
                fitted.RemoveAt(index);
            }
        }

        /// <summary>
        /// The pinned resources' and diagnostics' "See all" windows hang from the top right and are as tall as the side
        /// panel: at the Deck size they reach the bottom of the screen, under the tool bar. Made shorter (their list
        /// scrolls) so they end above it, keeping the larger text.
        /// </summary>
        private static void AboveToolBar(RectTransform window)
        {
            int index = shortened.FindIndex(f => f.Key == window);
            Vector2 original = index >= 0 ? shortened[index].Value : window.sizeDelta;
            window.sizeDelta = original;
            ToolMenu tools = ToolMenu.Instance;
            if (tools == null || !(tools.transform is RectTransform bar) || window.lossyScale.y <= 0f)
            {
                return;
            }
            bar.GetWorldCorners(corners);
            float floor = corners[1].y + WindowMargin;
            window.GetWorldCorners(corners);
            float cut = (floor - corners[0].y) / window.lossyScale.y;
            if (cut > 0.5f && cut < original.y * (1f - WindowMinShrink))
            {
                window.sizeDelta = new Vector2(original.x, original.y - cut);
                if (index < 0)
                {
                    shortened.Add(new KeyValuePair<RectTransform, Vector2>(window, original));
                }
            }
            else if (index >= 0)
            {
                shortened.RemoveAt(index);
            }
        }

        /// <summary>
        /// When one side, <paramref name="extent"/> from the pivot, runs past the screen's edge <paramref name="room"/>
        /// away, the scale that brings it back inside the margin. A screen that exactly fills the screen (the skills
        /// screen, the starmap) is left alone.
        /// </summary>
        private static float Shrink(float k, float room, float extent)
        {
            return extent > room + 0.5f ? Mathf.Min(k, Mathf.Max(room - WindowMargin, 0f) / extent) : k;
        }

        /// <summary>Gives every shrunk window its own scale back.</summary>
        private static void Unfit()
        {
            foreach (KeyValuePair<RectTransform, Vector3> f in fitted)
            {
                if (f.Key != null)
                {
                    f.Key.localScale = f.Value;
                }
            }
            fitted.Clear();
            foreach (KeyValuePair<RectTransform, Vector2> s in shortened)
            {
                if (s.Key != null)
                {
                    s.Key.sizeDelta = s.Value;
                }
            }
            shortened.Clear();
        }

        /// <summary>Feature off or colony left: windows back to their own scale, nothing kept.</summary>
        public static void Forget()
        {
            Unfit();
            open.Clear();
            fitFrame = -1;
            lateFitFrame = -1;
        }

        /// <summary>Test entry: the windows shrunk to fit now.</summary>
        internal static int FittedCount => fitted.Count + shortened.Count;

        public static void Tick()
        {
            Apply();
            FitMainMenu();
            if (fitFrame >= 0 && Time.frameCount >= fitFrame)
            {
                fitFrame = -1;
                FitOpen();
            }
            if (lateFitFrame >= 0 && Time.frameCount >= lateFitFrame)
            {
                lateFitFrame = -1;
                FitOpen();
            }
            if (!SteamDeck.ActiveOnDeck || !Options.Instance.SteamDeckTouch || Input.touchCount < 2)
            {
                pinching = false;
                return;
            }
            CameraController camera = CameraController.Instance;
            if (camera == null)
            {
                return;
            }
            Vector2 a = Input.GetTouch(0).position;
            Vector2 b = Input.GetTouch(1).position;
            float distance = Vector2.Distance(a, b);
            Vector2 middle = (a + b) / 2f;
            if (!pinching || distance < 1f)
            {
                pinching = true;
                lastDistance = Mathf.Max(distance, 1f);
                lastMiddle = middle;
                return;
            }
            float size = camera.targetOrthographicSize * lastDistance / distance;
            camera.targetOrthographicSize = Mathf.Clamp(size, camera.minOrthographicSize, camera.maxOrthographicSize);
            float worldPerPixel = camera.baseCamera.orthographicSize * 2f / Screen.height;
            Vector2 moved = (middle - lastMiddle) * worldPerPixel;
            camera.SetPosition(camera.transform.position - new Vector3(moved.x, moved.y, 0f));
            lastDistance = distance;
            lastMiddle = middle;
        }
    }
}
