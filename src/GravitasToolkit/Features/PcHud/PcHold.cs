using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// When a window or the selection card must wait before it is drawn again by itself: what the mouse holds and the field
    /// the player types in would be destroyed, losing a click, a drag or half a name.
    /// </summary>
    internal static class PcHold
    {
        public static bool Holds(Transform drawn)
        {
            // The frame of the release too: its click may not have been given out yet.
            if (Input.GetKey(KeyCode.Mouse0) || Input.GetKeyUp(KeyCode.Mouse0))
            {
                return true;
            }
            return drawn != null && KeyInput.TextFieldFocused() && UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject.transform.IsChildOf(drawn);
        }
    }
}
