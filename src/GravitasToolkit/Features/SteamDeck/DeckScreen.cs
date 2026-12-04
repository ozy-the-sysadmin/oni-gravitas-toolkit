using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// On a Steam Deck: the interface size chosen in the options, applied over the game's own setting without writing
    /// it (KCanvasScaler.SetUserScale is given the Deck size; the game's preference stays as the player set it, so it
    /// comes back when the option is off), the main menu's button column kept on screen, and two-finger zoom and pan on
    /// the touchscreen.
    /// </summary>
    internal static class DeckScreen
    {
        private static float applied;
        private static bool pinching;
        private static float lastDistance;
        private static Vector2 lastMiddle;
        private static float nextMenuCheck;
        private static readonly Vector3[] corners = new Vector3[4];

        /// <summary>Gap kept under the main menu's last button, in screen pixels.</summary>
        private const float MenuMargin = 8f;
        /// <summary>The main menu is never shrunk below this share of its size.</summary>
        private const float MenuMinShrink = 0.6f;

        /// <summary>The Deck interface size in force (1 = 100 %), or 0 when the game's own setting applies.</summary>
        public static float Override
        {
            get
            {
                // In a colony only: the main menu's button column is taller than 800 / 1.25 px.
                if (!SteamDeck.ActiveOnDeck || Game.Instance == null)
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

        public static void Tick()
        {
            Apply();
            FitMainMenu();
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
