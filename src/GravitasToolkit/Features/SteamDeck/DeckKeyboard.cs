using System;
using GravitasToolkit.Core;
using Steamworks;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// Steam's on-screen keyboard (Big Picture text input) for a line of text: Enter gives the text to the caller,
    /// closing the keyboard keeps the old text. False when Steam cannot show it (not running, no gamepad UI).
    /// </summary>
    internal static class DeckKeyboard
    {
        private const uint MaxChars = 64;
        private static Callback<GamepadTextInputDismissed_t> dismissed;
        private static Action<string> pending;

        public static bool Ask(string description, string current, Action<string> done)
        {
            try
            {
                if (!DistributionPlatform.Initialized || !SteamAPI.IsSteamRunning())
                {
                    return false;
                }
                if (dismissed == null)
                {
                    dismissed = Callback<GamepadTextInputDismissed_t>.Create(OnDismissed);
                }
                pending = done;
                if (SteamUtils.ShowGamepadTextInput(EGamepadTextInputMode.k_EGamepadTextInputModeNormal,
                    EGamepadTextInputLineMode.k_EGamepadTextInputLineModeSingleLine, description, MaxChars, current ?? string.Empty))
                {
                    return true;
                }
                pending = null;
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteamDeck.Keyboard", e);
                pending = null;
                return false;
            }
        }

        private static void OnDismissed(GamepadTextInputDismissed_t result)
        {
            Action<string> done = pending;
            pending = null;
            if (done == null || !result.m_bSubmitted)
            {
                return;
            }
            try
            {
                SteamUtils.GetEnteredGamepadTextInput(out string text, MaxChars + 1);
                done(text ?? string.Empty);
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteamDeck.Keyboard.Text", e);
            }
        }
    }
}
