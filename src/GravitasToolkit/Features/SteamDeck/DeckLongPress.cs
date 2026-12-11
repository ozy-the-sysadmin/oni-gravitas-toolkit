using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// A long press in the world, for what a keyboard does with Shift: A held on a Switch, Signal Switch or Power Shutoff,
    /// or a finger held on one, flips it as Shift+click does (feature <c>InstantSwitchToggle</c>). A's press still selects
    /// as usual and a finger's still only closes what is open; the flip comes once the press has lasted
    /// <see cref="HoldSeconds"/> without the cursor or finger moving. Nothing else in the world takes a hold of A or of a
    /// finger, so this conflicts with no wheel.
    /// </summary>
    internal static class DeckLongPress
    {
        private const float HoldSeconds = 0.35f;

        /// <summary>The cursor or finger may wander this far (pixels at 800 high) before the press stops counting as held.</summary>
        private const float Slack = 16f;

        private static bool pending;
        private static bool byTouch;
        private static float since;
        private static Vector2 at;

        /// <summary>A's press reached the world (the select tool, the cursor over no button).</summary>
        public static void PadDown()
        {
            if (InstantSwitchToggle.On && PlayerController.Instance != null && PlayerController.Instance.ActiveTool is SelectTool tool
                && tool.hasFocus)
            {
                Begin(false);
            }
        }

        /// <summary>A finger's press in the world, which the Deck mode keeps from selecting.</summary>
        public static void TouchDown()
        {
            if (InstantSwitchToggle.On && PlayerController.Instance != null && PlayerController.Instance.ActiveTool is SelectTool)
            {
                Begin(true);
            }
        }

        public static void Up()
        {
            pending = false;
        }

        private static void Begin(bool touch)
        {
            pending = true;
            byTouch = touch;
            since = Time.unscaledTime;
            at = KInputManager.GetMousePos();
        }

        public static void Tick()
        {
            if (!pending)
            {
                return;
            }
            Vector2 now = KInputManager.GetMousePos();
            float slack = Slack * Screen.height / 800f;
            bool down = byTouch ? Input.GetMouseButton(0) : DeckInput.IsDown(global::Action.MouseLeft);
            if (!down || (now - at).sqrMagnitude > slack * slack || DeckInput.Mode != null
                || !(PlayerController.Instance != null && PlayerController.Instance.ActiveTool is SelectTool))
            {
                pending = false;
                return;
            }
            if (Time.unscaledTime - since < HoldSeconds)
            {
                return;
            }
            pending = false;
            if (InstantSwitchToggle.ToggleUnderCursor())
            {
                DeckHaptics.Tick();
            }
        }

        public static void Forget()
        {
            pending = false;
        }
    }
}
