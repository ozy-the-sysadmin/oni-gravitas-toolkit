using UnityEngine;
using UnityEngine.EventSystems;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// A finger's tap while the game is in controller mode. The game hands the pointer back to the mouse only when the mouse
    /// position changes, and while it stays in controller mode its virtual input module clicks at the game cursor, not
    /// under the finger, and the mouse's events reach nothing: every tap is lost. A tap then puts the game back in mouse
    /// mode and clicks the control under the finger itself (the standalone module, coming on mid-press, does not).
    /// </summary>
    internal static class DeckTouch
    {
        private static GameObject pressed;
        private static PointerEventData data;

        public static void Tick()
        {
            if (Input.GetMouseButtonDown(0) && KInputManager.currentControllerIsGamepad)
            {
                KInputManager.currentControllerIsGamepad = false;
                KInputManager.InputChange.Invoke();
                GameObject hit = DeckPanel.HitAt(Input.mousePosition);
                pressed = hit != null ? ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit) : null;
                return;
            }
            if (pressed == null || !Input.GetMouseButtonUp(0))
            {
                return;
            }
            GameObject target = pressed;
            pressed = null;
            GameObject under = DeckPanel.HitAt(Input.mousePosition);
            if (under == null || ExecuteEvents.GetEventHandler<IPointerClickHandler>(under) != target)
            {
                return;
            }
            UnityEngine.EventSystems.EventSystem events = UnityEngine.EventSystems.EventSystem.current;
            if (events == null)
            {
                return;
            }
            if (data == null || data.GetType() != typeof(PointerEventData))
            {
                data = new PointerEventData(events);
            }
            data.Reset();
            data.position = Input.mousePosition;
            data.button = PointerEventData.InputButton.Left;
            data.dragging = false;
            data.eligibleForClick = true;
            data.pointerPress = target;
            ExecuteEvents.Execute(target, data, ExecuteEvents.pointerClickHandler);
        }

        public static void Forget()
        {
            pressed = null;
            data = null;
        }
    }
}
