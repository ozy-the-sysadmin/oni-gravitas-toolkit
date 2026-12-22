using GravitasToolkit.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// Slows the game's virtual cursor over buttons and, in snap mode, settles it on the button it rests on. Works on
    /// the cursor speed and position the game's VirtualInputModule keeps, before it moves the cursor each frame.
    /// </summary>
    internal static class DeckCursor
    {
        private const float SlowSpeed = 0.45f;
        private const float SnapAfterSeconds = 0.12f;
        private const float SnapRate = 0.3f;
        /// <summary>Larger targets (panels, lists) are not buttons: no slowing, no snapping (pixels at 1080p).</summary>
        private const float MaxTargetWidth = 420f;
        private const float MaxTargetHeight = 160f;

        private static GameObject lastHit;
        private static RectTransform target;
        private static float stillSince;
        private static bool changedSpeed;

        /// <summary>The button under the cursor that the help acts on, or null.</summary>
        public static RectTransform Target => target;

        /// <summary>A cursor this near a marked point has not moved (pixels at 1080p).</summary>
        private const float StillPixels = 6f;

        /// <summary>The cursor's screen point as the game reads it (the virtual cursor in gamepad mode).</summary>
        public static Vector2 Position => KInputManager.GetMousePos();

        /// <summary>The cursor is still where it was at <paramref name="mark"/> (a list opened, a focus step).</summary>
        public static bool StillAt(Vector2 mark)
        {
            float still = StillPixels * Screen.height / 1080f;
            return (Position - mark).sqrMagnitude <= still * still;
        }

        /// <summary>When the cursor last moved: the stick or a trackpad, or the mod placing it (<see cref="MoveTo"/>).</summary>
        public static float MovedAt { get; private set; } = -1f;

        public static void BeforeMove(VirtualInputModule module)
        {
            if (KInputManager.steamInputInterpreter.GetSteamCursorMovement().sqrMagnitude > 0.0001f)
            {
                MovedAt = Time.unscaledTime;
            }
            if (!KInputManager.currentControllerIsGamepad || DeckInput.HoldsCursor)
            {
                Reset(module);
                return;
            }
            CursorHelpMode help = Options.Instance.SteamDeckCursor;
            UpdateTarget(help != CursorHelpMode.Off ? module.m_CurrentFocusedGameObject : null);
            module.m_VirtualCursorSpeed = Options.Instance.SteamDeckCursorSpeed / 100f * (target != null ? SlowSpeed : 1f);
            changedSpeed = true;
            if (help != CursorHelpMode.SlowAndSnap || target == null || module.m_VirtualCursor == null)
            {
                return;
            }
            if (KInputManager.steamInputInterpreter.GetSteamCursorMovement().sqrMagnitude > 0.0001f)
            {
                stillSince = Time.unscaledTime;
                return;
            }
            if (Time.unscaledTime - stillSince < SnapAfterSeconds)
            {
                return;
            }
            Vector2 centre = ScreenCentre(target);
            RectTransform cursor = module.m_VirtualCursor;
            cursor.anchoredPosition = Vector2.Lerp(cursor.anchoredPosition, centre, SnapRate);
        }

        public static void Reset(VirtualInputModule module)
        {
            if (changedSpeed)
            {
                module.m_VirtualCursorSpeed = 1f;
                changedSpeed = false;
            }
            lastHit = null;
            target = null;
        }

        private static void UpdateTarget(GameObject hit)
        {
            if (hit == lastHit)
            {
                return;
            }
            lastHit = hit;
            target = null;
            if (hit == null)
            {
                return;
            }
            GameObject handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit)
                ?? ExecuteEvents.GetEventHandler<IPointerDownHandler>(hit);
            if (handler == null || !(handler.transform is RectTransform rt))
            {
                return;
            }
            Vector2 size = ScreenSize(rt);
            float k = Screen.height / 1080f;
            if (size.x <= MaxTargetWidth * k && size.y <= MaxTargetHeight * k)
            {
                target = rt;
            }
        }

        public static Vector2 ScreenCentre(RectTransform rt)
        {
            return RectTransformUtility.WorldToScreenPoint(CameraOf(rt), rt.TransformPoint(rt.rect.center));
        }

        private static Vector2 ScreenSize(RectTransform rt)
        {
            Camera cam = CameraOf(rt);
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, rt.TransformPoint(rt.rect.min));
            Vector2 b = RectTransformUtility.WorldToScreenPoint(cam, rt.TransformPoint(rt.rect.max));
            return new Vector2(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y));
        }

        private static Camera CameraOf(RectTransform rt)
        {
            Canvas canvas = rt.GetComponentInParent<Canvas>();
            if (canvas == null)
            {
                return null;
            }
            canvas = canvas.rootCanvas;
            return canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        }

        /// <summary>Puts the game's virtual cursor on a screen point (the panel walk moves it from row to row).</summary>
        public static void MoveTo(Vector2 screen)
        {
            // The position the game reads in gamepad mode; the drawn cursor follows when the virtual module is the one in use.
            KInputManager.virtualCursorPos = new Vector3F(screen.x, screen.y, 0f);
            MovedAt = Time.unscaledTime;
            UnityEngine.EventSystems.EventSystem events = UnityEngine.EventSystems.EventSystem.current;
            if (!(events != null && events.currentInputModule is VirtualInputModule module) || module.m_VirtualCursor == null)
            {
                return;
            }
            module.m_VirtualCursor.anchoredPosition = screen;
            stillSince = Time.unscaledTime;
        }
    }
}
