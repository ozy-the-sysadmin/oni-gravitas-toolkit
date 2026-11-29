using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// On a Steam Deck: the interface size chosen in the options, applied over the game's own setting without writing
    /// it (KCanvasScaler.SetUserScale is given the Deck size; the game's preference stays as the player set it, so it
    /// comes back when the option is off), and two-finger zoom and pan on the touchscreen.
    /// </summary>
    internal static class DeckScreen
    {
        private static float applied;
        private static bool pinching;
        private static float lastDistance;
        private static Vector2 lastMiddle;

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
            float scale = KPlayerPrefs.HasKey(KCanvasScaler.UIScalePrefKey) ? KPlayerPrefs.GetFloat(KCanvasScaler.UIScalePrefKey) / 100f : 1f;
            foreach (KCanvasScaler scaler in Object.FindObjectsByType<KCanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                scaler.SetUserScale(scale);
            }
            if (ScreenResize.Instance != null)
            {
                ScreenResize.Instance.TriggerResize();
            }
        }

        public static void Tick()
        {
            Apply();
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
