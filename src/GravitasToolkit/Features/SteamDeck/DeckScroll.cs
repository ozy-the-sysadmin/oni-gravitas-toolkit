using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// The camera stick scrolls the list under the cursor, in any window: ours (UiScroll), the game's and PLib's
    /// (ScrollRect, KScrollRect). The game itself only does so on the Skills screen and the starmap. While it scrolls
    /// the camera does not pan. Over the details panel <see cref="DeckPanel"/> walks the controls instead.
    /// </summary>
    internal static class DeckScroll
    {
        private const float DeadZone = 0.15f;
        /// <summary>Full push, in pixels per second at 1080p.</summary>
        private const float Speed = 1400f;
        /// <summary>UiScroll moves this many pixels per wheel step.</summary>
        private const float UiScrollStep = 40f;
        private const float RefreshAfter = 0.3f;
        private const float RefreshDistance = 4f;

        private static readonly List<RaycastResult> hits = new List<RaycastResult>(16);
        private static PointerEventData pointer;
        private static UnityEngine.EventSystems.EventSystem pointerEvents;
        private static UiScroll uiTarget;
        private static ScrollRect rectTarget;
        private static Vector2 foundAt;
        private static float foundTime = float.MinValue;

        /// <summary>The stick scrolls a list right now.</summary>
        public static bool Scrolling { get; private set; }

        public static bool HoldsCamera => Scrolling;

        public static void Tick()
        {
            Scrolling = false;
            if (!SteamDeck.Engaged || DeckInput.HoldsCursor || DeckPanel.Walking)
            {
                return;
            }
            Vector2 stick = DeckInput.CameraStick();
            if (stick.magnitude < DeadZone)
            {
                foundTime = float.MinValue;
                return;
            }
            Vector2 cursor = new Vector2(KInputManager.virtualCursorPos.x, KInputManager.virtualCursorPos.y);
            float now = Time.unscaledTime;
            if (now - foundTime > RefreshAfter || (cursor - foundAt).sqrMagnitude > RefreshDistance * RefreshDistance)
            {
                Find(cursor);
                foundAt = cursor;
                foundTime = now;
            }
            // Squared response: a light push reads text, a full push crosses a long list.
            float pixels = Speed * Screen.height / 1080f * Time.unscaledDeltaTime;
            Vector2 move = new Vector2(stick.x * Mathf.Abs(stick.x), stick.y * Mathf.Abs(stick.y)) * pixels;
            if (uiTarget != null && uiTarget.isActiveAndEnabled && uiTarget.Overflowing)
            {
                uiTarget.SetOffset(uiTarget.Offset - move.y / ScaleOf(uiTarget.Viewport));
                Scrolling = true;
            }
            else if (rectTarget != null && rectTarget.isActiveAndEnabled && Overflows(rectTarget))
            {
                Scroll(rectTarget, move);
                Scrolling = true;
            }
        }

        public static void Forget()
        {
            uiTarget = null;
            rectTarget = null;
            pointer = null;
            pointerEvents = null;
            foundTime = float.MinValue;
            Scrolling = false;
        }

        /// <summary>The innermost list under the cursor that has more than it shows.</summary>
        private static void Find(Vector2 cursor)
        {
            uiTarget = null;
            rectTarget = null;
            UnityEngine.EventSystems.EventSystem events = UnityEngine.EventSystems.EventSystem.current;
            if (events == null)
            {
                return;
            }
            if (pointer == null || pointerEvents != events)
            {
                pointer = new PointerEventData(events);
                pointerEvents = events;
            }
            pointer.position = cursor;
            hits.Clear();
            events.RaycastAll(pointer, hits);
            if (hits.Count == 0 || hits[0].gameObject == null)
            {
                return;
            }
            for (Transform t = hits[0].gameObject.transform; t != null; t = t.parent)
            {
                UiScroll ui = t.GetComponent<UiScroll>();
                if (ui != null && ui.isActiveAndEnabled && ui.Overflowing)
                {
                    uiTarget = ui;
                    return;
                }
                ScrollRect rect = t.GetComponent<ScrollRect>();
                if (rect != null && rect.isActiveAndEnabled && Overflows(rect))
                {
                    rectTarget = rect;
                    return;
                }
            }
        }

        private static bool Overflows(ScrollRect rect)
        {
            Axes(rect, out bool vertical, out bool horizontal);
            return vertical || horizontal;
        }

        /// <summary>The axes in which the list has more than it shows and may scroll.</summary>
        private static void Axes(ScrollRect rect, out bool vertical, out bool horizontal)
        {
            vertical = horizontal = false;
            if (rect.content == null)
            {
                return;
            }
            Rect view = (rect.viewport != null ? rect.viewport : (RectTransform)rect.transform).rect;
            Rect content = rect.content.rect;
            vertical = rect.vertical && content.height > view.height + 1f;
            horizontal = rect.horizontal && content.width > view.width + 1f;
        }

        /// <summary>Moves the content directly, as the game's own stick scrolling does, and keeps it in bounds.</summary>
        private static void Scroll(ScrollRect rect, Vector2 move)
        {
            Axes(rect, out bool vertical, out bool horizontal);
            rect.StopMovement();
            rect.content.anchoredPosition -= new Vector2(horizontal ? move.x : 0f, vertical ? move.y : 0f) / ScaleOf(rect.content);
            if (vertical)
            {
                rect.verticalNormalizedPosition = Mathf.Clamp01(rect.verticalNormalizedPosition);
            }
            if (horizontal)
            {
                rect.horizontalNormalizedPosition = Mathf.Clamp01(rect.horizontalNormalizedPosition);
            }
        }

        /// <summary>Screen pixels per local unit (the canvas scale).</summary>
        private static float ScaleOf(Transform t)
        {
            return Mathf.Max(0.01f, t.lossyScale.y);
        }
    }
}
