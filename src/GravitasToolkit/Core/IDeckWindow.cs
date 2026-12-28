using UnityEngine;

namespace GravitasToolkit.Core
{
    /// <summary>
    /// A window drawn in code that the Steam Deck's buttons drive while it is the top screen (Features/SteamDeck/DeckWindows.cs):
    /// B steps back, held B closes, the D-pad walks its controls, the bumpers and Y / X do what the window says.
    /// </summary>
    internal interface IDeckWindow
    {
        /// <summary>The controls the D-pad walks (those a click would reach).</summary>
        Component DeckRoot { get; }

        /// <summary>One step back (a menu, a popover, a picker, a card); false when only the window itself is left.</summary>
        bool DeckBack();

        /// <summary>Closes the window (B held).</summary>
        void DeckClose();

        /// <summary>L1 (false) / R1 (true) when no slider is under the cursor; true when used.</summary>
        bool DeckBumper(bool next);

        /// <summary>What a bumper brought in, whose first control the cursor goes to; null leaves the cursor.</summary>
        Component DeckBumperTarget { get; }

        /// <summary>Y (true) / X (false); true when used.</summary>
        bool DeckShortcut(bool y);
    }
}
