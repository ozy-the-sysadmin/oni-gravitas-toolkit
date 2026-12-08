using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// The Deck's buttons in the mod's own windows (<see cref="IDeckWindow"/>, the New colony window) while one is the
    /// top screen: B steps back and does nothing once only the window is left, B held closes it; the D-pad walks the
    /// controls a click would reach (held, it repeats; at the end of a list it scrolls the list); L1 / R1 step the
    /// slider under the cursor, else do what the window says, as do Y and X. A stays the click at the cursor.
    /// </summary>
    internal static class DeckWindows
    {
        /// <summary>Longer than the Deck's other holds: closing throws away what the window holds.</summary>
        private const float CloseHold = 0.6f;
        private const float FirstRepeat = 0.35f;
        private const float Repeat = 0.12f;
        /// <summary>Part of the list's view scrolled when the D-pad finds no control further on.</summary>
        private const float ScrollPart = 0.6f;

        private static readonly bool[] swallowUp = new bool[(int)global::Action.NumActions];
        private static IDeckWindow bWindow;
        private static float bSince;
        private static bool bFired;
        private static Vector2Int held;
        private static float nextRepeat;
        /// <summary>The tooltip a D-pad step showed: the game shows one on hover, which a jump of the cursor may not raise.</summary>
        private static ToolTip shownTip;

        /// <summary>Test entry: the tooltip the last D-pad step showed, or null.</summary>
        internal static ToolTip ShownTip => shownTip;

        /// <summary>The mod's window on top of the screen stack, or null (another screen, a dialog, is above it).</summary>
        public static IDeckWindow Top()
        {
            KScreenManager manager = KScreenManager.Instance;
            if (manager?.screenStack == null)
            {
                return null;
            }
            for (int i = manager.screenStack.Count - 1; i >= 0; i--)
            {
                KScreen screen = manager.screenStack[i];
                if (screen != null && screen.isActiveAndEnabled)
                {
                    return screen as IDeckWindow;
                }
            }
            return null;
        }

        /// <summary>A controller button, before DeckInput's own handling; true when used here.</summary>
        public static bool OnButton(global::Action action, bool down)
        {
            if ((int)action < 0 || (int)action >= swallowUp.Length)
            {
                return false;
            }
            if (!down)
            {
                if (action == global::Action.MouseRight && bWindow != null)
                {
                    IDeckWindow window = bWindow;
                    bWindow = null;
                    if (!bFired && window == Top() && window.DeckBack())
                    {
                        UiKit.Click();
                    }
                }
                if (Direction(action) == held)
                {
                    held = Vector2Int.zero;
                }
                bool swallow = swallowUp[(int)action];
                swallowUp[(int)action] = false;
                return swallow;
            }
            IDeckWindow top = Top();
            if (top == null || !SteamDeck.Engaged)
            {
                return false;
            }
            bool used = true;
            Vector2Int dir = Direction(action);
            if (action == global::Action.MouseRight)
            {
                bWindow = top;
                bSince = Time.unscaledTime;
                bFired = false;
            }
            else if (dir != Vector2Int.zero)
            {
                held = dir;
                nextRepeat = Time.unscaledTime + FirstRepeat;
                Step(top, dir);
            }
            else if (action == global::Action.ZoomIn || action == global::Action.ZoomOut)
            {
                bool next = action == global::Action.ZoomIn;
                if (StepSlider(next ? 1 : -1) || top.DeckBumper(next))
                {
                    UiKit.Click();
                }
            }
            else if (action == global::Action.BuildingCancel || action == global::Action.Dig)
            {
                if (top.DeckShortcut(action == global::Action.BuildingCancel))
                {
                    UiKit.Click();
                }
            }
            else
            {
                used = false;
            }
            if (used)
            {
                swallowUp[(int)action] = true;
                KInputManager.SetUserActive();
            }
            return used;
        }

        public static void Tick()
        {
            if (shownTip != null)
            {
                GameObject hit = DeckPanel.HitAtCursor();
                if (Top() == null || hit == null || !hit.transform.IsChildOf(shownTip.transform))
                {
                    HideTip();
                }
            }
            if (bWindow != null && !bFired && Time.unscaledTime - bSince >= CloseHold)
            {
                bFired = true;
                if (bWindow == Top())
                {
                    bWindow.DeckClose();
                }
            }
            if (held != Vector2Int.zero && Time.unscaledTime >= nextRepeat)
            {
                IDeckWindow top = Top();
                if (top == null || !SteamDeck.Engaged)
                {
                    held = Vector2Int.zero;
                    return;
                }
                nextRepeat = Time.unscaledTime + Repeat;
                Step(top, held);
            }
        }

        public static void Forget()
        {
            bWindow = null;
            held = Vector2Int.zero;
            shownTip = null;
            System.Array.Clear(swallowUp, 0, swallowUp.Length);
        }

        /// <summary>Test entry: a D-pad step as the window reads it (screen y up); the control it lands on shows its tooltip.</summary>
        internal static bool Step(IDeckWindow window, Vector2Int dir)
        {
            bool moved = Move(window, dir);
            if (moved)
            {
                ShowTip();
            }
            return moved;
        }

        private static bool Move(IDeckWindow window, Vector2Int dir)
        {
            // The cursor is not on a control (outside the window, on a gap): the first press goes to the first control.
            if (!DeckPanel.CursorOnTarget(window.DeckRoot))
            {
                return DeckPanel.FirstReachable(window.DeckRoot) != null;
            }
            if (DeckPanel.Walk(window.DeckRoot, dir.x, dir.y, reachableOnly: true))
            {
                return true;
            }
            // At the end of what a list shows: scroll it, then walk on into the rows it brought in.
            GameObject hit = DeckPanel.HitAtCursor();
            UiScroll scroll = hit != null ? hit.GetComponentInParent<UiScroll>() : null;
            if (dir.y == 0 || scroll == null || !scroll.Overflowing)
            {
                return false;
            }
            float before = scroll.Offset;
            scroll.SetOffset(before - dir.y * scroll.ViewHeight * ScrollPart);
            return !Mathf.Approximately(before, scroll.Offset) && DeckPanel.Walk(window.DeckRoot, dir.x, dir.y, reachableOnly: true);
        }

        private static void ShowTip()
        {
            GameObject hit = DeckPanel.HitAtCursor();
            ToolTip tip = hit != null ? hit.GetComponentInParent<ToolTip>() : null;
            if (tip == shownTip)
            {
                return;
            }
            HideTip();
            if (tip != null && tip.isActiveAndEnabled)
            {
                tip.OnPointerEnter(null);
                shownTip = tip;
            }
        }

        private static void HideTip()
        {
            if (shownTip != null)
            {
                shownTip.OnPointerExit(null);
                shownTip = null;
            }
        }

        /// <summary>The official layout's D-pad: up Skills, down Starmap, right Research, left Priorities.</summary>
        private static Vector2Int Direction(global::Action action)
        {
            switch (action)
            {
                case global::Action.ManageSkills:
                    return Vector2Int.up;
                case global::Action.ManageStarmap:
                    return Vector2Int.down;
                case global::Action.ManageResearch:
                    return Vector2Int.right;
                case global::Action.ManagePriorities:
                    return Vector2Int.left;
                default:
                    return Vector2Int.zero;
            }
        }

        /// <summary>Steps the kit's or the game's slider under the cursor by one notch; false when there is none.</summary>
        private static bool StepSlider(int dir)
        {
            GameObject target = DeckPanel.HitAtCursor();
            if (target == null)
            {
                return false;
            }
            UiSlider ui = target.GetComponentInParent<UiSlider>();
            if (ui != null)
            {
                ui.Drag(ui.Value + dir);
                return true;
            }
            UnityEngine.UI.Slider slider = target.GetComponentInParent<UnityEngine.UI.Slider>();
            return slider != null && slider.IsInteractable() && DeckPanel.StepSlider(slider, dir / 20f);
        }
    }
}
