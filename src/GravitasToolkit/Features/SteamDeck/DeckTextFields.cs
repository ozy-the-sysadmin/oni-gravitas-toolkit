using System;
using TMPro;
using UnityEngine;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// Steam's on-screen keyboard for the text fields the game does not handle: the game's own fields (KInputTextField)
    /// open it when they get focus, plain TextMeshPro fields (PLib's, so every field of the mod's windows) do not. A
    /// plain field that gets focus while Steam would show the game's keyboard opens it the same way: Enter puts the
    /// text in the field, closing the keyboard keeps the old text, and the field lets go of focus either way.
    /// </summary>
    internal static class DeckTextFields
    {
        private static TMP_InputField asked;

        /// <summary>Test entry: replaces the keyboard (description, current text, done).</summary>
        internal static Action<string, string, Action<SteamGamepadTextInputData>> ShowOverride { get; set; }

        public static void Tick()
        {
            UnityEngine.EventSystems.EventSystem events = UnityEngine.EventSystems.EventSystem.current;
            GameObject selected = events != null ? events.currentSelectedGameObject : null;
            TMP_InputField field = null;
            if (selected != null && selected.TryGetComponent(out TMP_InputField found) && found.isFocused && !(found is KInputTextField))
            {
                field = found;
            }
            if (field == null)
            {
                asked = null;
                return;
            }
            if (field == asked || !KeyboardAvailable())
            {
                return;
            }
            asked = field;
            string description = field.placeholder is TMP_Text hint ? hint.text : string.Empty;
            Action<SteamGamepadTextInputData> done = data => Dismissed(field, data);
            if (ShowOverride != null)
            {
                ShowOverride(description, field.text, done);
            }
            else
            {
                SteamGamepadTextInput.ShowTextInputScreen(description, field.text, done);
            }
        }

        private static bool KeyboardAvailable()
        {
            if (ShowOverride != null)
            {
                return true;
            }
            try
            {
                return !SteamGamepadTextInput.active && SteamGamepadTextInput.IsActive();
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteamDeck.TextFieldKeyboard", e);
                return false;
            }
        }

        private static void Dismissed(TMP_InputField field, SteamGamepadTextInputData data)
        {
            try
            {
                if (field == null)
                {
                    return;
                }
                if (data.submitted)
                {
                    field.text = data.input;
                }
                field.DeactivateInputField();
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteamDeck.TextFieldKeyboard.Text", e);
            }
        }

        public static void Forget()
        {
            asked = null;
        }
    }
}
