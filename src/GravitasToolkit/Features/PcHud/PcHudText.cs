namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Player-facing text of the PC interface, keyed under STRINGS.GRAVITASTOOLKIT.PC_HUD (documentation/translations.md).
    /// Read when shown. Most words the interface shows are the game's own (screen names, tool names, building names, the
    /// meters' values), taken from the game when drawn; only what the game has no word for is here.
    /// </summary>
    internal static class PcHudText
    {
        // Time panel.
        public static LocString Paused = "PAUSED";
        public static LocString CycleWord = "Cycle";
        public static LocString SpeedPause = "Pause";
        public static LocString SpeedNormal = "Normal speed";
        public static LocString SpeedFast = "Fast speed";
        public static LocString SpeedFastest = "Fastest speed";

        // Search fields.
        public static LocString ClearSearch = "Clear";
    }
}
