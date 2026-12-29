namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Text of the PC interface's overlays and tools blocks and the priority row, keyed under
    /// STRINGS.GRAVITASTOOLKIT.PC_HUD.TOOLS (documentation/translations.md). Read when shown. Tool and overlay names and
    /// the priority tooltips are the game's own.
    /// </summary>
    internal static class PcToolsText
    {
        public static LocString PriorityLabel = "PRIORITY";
        public static LocString FilterLabel = "FILTER";

        /// <summary>The top-priority mark: a symbol, not translated.</summary>
        public const string TopPriorityMark = "!!";
    }
}
