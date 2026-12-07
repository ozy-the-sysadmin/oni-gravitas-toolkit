using System;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// Klei's Deck layout sends the lower back buttons (L5, R5) as toggle_resources and toggle_diagnostics, which the game
    /// never reads: its table from game actions to Steam actions has no row for them. Adding the two rows (Resources,
    /// Diagnostics) makes the game queue their presses like any other button, with their glyphs, so the mod can use them;
    /// <see cref="DeckInput"/> keeps them from the game itself.
    /// </summary>
    internal static class BackButtons
    {
        private static bool failed;

        /// <summary>Adds the rows when Steam Input is up and they are missing (it rebuilds the table when a controller comes back).</summary>
        public static void Ensure()
        {
            SteamInputInterpreter steam = KInputManager.steamInputInterpreter;
            if (failed || steam == null || !steam.Initialized)
            {
                return;
            }
            try
            {
                var table = steam.kleiActionToSteamDigitalActionLookup;
                if (table.Count == 0 || table.ContainsKey(global::Action.ManageResources))
                {
                    return;
                }
                table[global::Action.ManageResources] = SteamInputInterpreter.EDigitalActions_MainGameActionSet.toggle_resources;
                table[global::Action.ManageDiagnostics] = SteamInputInterpreter.EDigitalActions_MainGameActionSet.toggle_diagnostics;
                DeckGlyphs.Forget();
            }
            catch (Exception e)
            {
                failed = true;
                Log.WarnOnce("SteamDeck.BackButtons", e);
            }
        }
    }
}
