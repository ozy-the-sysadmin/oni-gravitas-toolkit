using System.Collections.Generic;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The game's card of what is under the pointer, while one of our windows or the selection card is open: hidden while the
    /// pointer is over them, moved left when it would reach under their left edge, and never drawn above them. The game asks
    /// the event system whether the pointer is over the interface, which is not so while a tool is dragged or right after a
    /// panel opened under a pointer that did not move.
    /// </summary>
    internal sealed class PcHoverCard : PcPart
    {
        private const float Gap = 10f;

        /// <summary>Under the overlay canvas (0), where our layer is; the game's value is 3.</summary>
        private const int UnderPanels = -1;

        private static readonly List<RectTransform> panels = new List<RectTransform>();
        private static readonly Vector3[] corners = new Vector3[4];

        private static Canvas canvas;
        private static int gameOrder;
        private static Transform moved;
        private static Vector3 gamePosition;

        public override string Name => "HoverCard";

        /// <summary>A panel that covers the world while it exists.</summary>
        public static void Cover(RectTransform panel) => panels.Add(panel);

        public override void Build(RectTransform root)
        {
        }

        public override void Tick()
        {
            for (int i = panels.Count - 1; i >= 0; i--)
            {
                if (panels[i] == null || !panels[i].gameObject.activeInHierarchy)
                {
                    panels.RemoveAt(i);
                }
            }
            if (panels.Count == 0)
            {
                GiveBack();
            }
            else if (canvas == null && HoverTextScreen.Instance != null)
            {
                canvas = HoverTextScreen.Instance.GetComponentInParent<Canvas>().rootCanvas;
                gameOrder = canvas.sortingOrder;
                canvas.sortingOrder = UnderPanels;
                moved = HoverTextScreen.Instance.transform;
                gamePosition = moved.localPosition;
            }
        }

        /// <summary>After the game decided whether its card shows (HoverTextScreen.Update).</summary>
        public static void AfterGame(HoverTextScreen screen)
        {
            if (PcStarmap.Serves && screen.drawer != null)
            {
                // The starmap says it in its own tip.
                screen.drawer.SetEnabled(false);
                return;
            }
            if (panels.Count == 0 || moved == null || screen.drawer == null)
            {
                return;
            }
            Vector2 pointer = KInputManager.GetMousePos();
            foreach (RectTransform panel in panels)
            {
                if (panel != null && RectTransformUtility.RectangleContainsScreenPoint(panel, pointer, null))
                {
                    screen.drawer.SetEnabled(false);
                    return;
                }
            }
            float shift = Shift(screen.drawer, pointer);
            moved.localPosition = gamePosition;
            if (shift < 0f)
            {
                moved.position += new Vector3(shift, 0f, 0f);
            }
        }

        /// <summary>How far left the card must go to stay clear of the panels (screen pixels, 0 or less).</summary>
        private static float Shift(HoverTextDrawer drawer, Vector2 pointer)
        {
            float left = float.MaxValue, right = float.MinValue, bottom = float.MaxValue, top = float.MinValue;
            for (int i = 0; i < drawer.shadowBars.DrawnCount; i++)
            {
                drawer.shadowBars.entries[i].rect.GetWorldCorners(corners);
                left = Mathf.Min(left, corners[0].x);
                bottom = Mathf.Min(bottom, corners[0].y);
                right = Mathf.Max(right, corners[2].x);
                top = Mathf.Max(top, corners[2].y);
            }
            if (right < left)
            {
                return 0f;
            }
            // The card stands where it was moved to last frame.
            float already = moved.position.x - moved.parent.TransformPoint(gamePosition).x;
            left -= already;
            right -= already;
            float shift = 0f;
            foreach (RectTransform panel in panels)
            {
                if (panel == null)
                {
                    continue;
                }
                panel.GetWorldCorners(corners);
                if (pointer.x < corners[0].x && right > corners[0].x && bottom < corners[2].y && top > corners[0].y)
                {
                    shift = Mathf.Min(shift, corners[0].x - Gap - right);
                }
            }
            return Mathf.Max(shift, Mathf.Min(0f, -left));
        }

        private static void GiveBack()
        {
            if (canvas != null)
            {
                canvas.sortingOrder = gameOrder;
            }
            if (moved != null)
            {
                moved.localPosition = gamePosition;
            }
            canvas = null;
            moved = null;
        }

        public override void Forget()
        {
            panels.Clear();
            GiveBack();
        }
    }
}
