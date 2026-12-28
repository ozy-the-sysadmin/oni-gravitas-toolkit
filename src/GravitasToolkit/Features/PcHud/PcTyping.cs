using TMPro;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Who is typed in: any focused text field in the interface keeps the game's keys away, read from the field itself every
    /// frame. Fields report nothing: one that is replaced by a redraw ends its edit after the new one began, and would give
    /// the keys back in the middle of a word.
    /// </summary>
    internal static class PcTyping
    {
        /// <summary>The key that ends an edit (Enter, Esc) and a field that takes the focus over are still typing.</summary>
        private const int GraceFrames = 2;

        private static GameObject last;
        private static TMP_InputField field;
        private static int typedFrame = -GraceFrames - 1;

        /// <summary>Every frame.</summary>
        public static void Tick()
        {
            KScreen screen = PcHudLayer.Screen;
            UnityEngine.EventSystems.EventSystem events = UnityEngine.EventSystems.EventSystem.current;
            if (screen == null || events == null)
            {
                return;
            }
            GameObject selected = events.currentSelectedGameObject;
            if (!ReferenceEquals(selected, last))
            {
                last = selected;
                field = selected != null && selected.TryGetComponent(out TMP_InputField input) ? input : null;
            }
            if (field != null && field.isFocused && field.transform.IsChildOf(PcHudLayer.Root))
            {
                typedFrame = Time.frameCount;
            }
            bool typing = Time.frameCount - typedFrame <= GraceFrames;
            if (screen.isEditing != typing)
            {
                screen.SetIsEditing(typing);
            }
        }

        public static void Forget()
        {
            last = null;
            field = null;
            typedFrame = -GraceFrames - 1;
        }
    }
}
