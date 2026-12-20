namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Player-facing text of the PC interface's build block (search, recent buildings, categories, Copy), keyed under
    /// STRINGS.GRAVITASTOOLKIT.PC_HUD.BUILD. Building and category names are the game's own. Read when shown.
    /// </summary>
    internal static class PcBuildText
    {
        public static LocString Search = "Search";
        public static LocString SearchTip = "Search all buildings: / or {0}";
        public static LocString NoMatch = "No building matches";
        public static LocString Copy = "COPY";
        public static LocString CopyEmpty = "select a building";
        public static LocString ModifierTip = "{0} + the key in the corner";
    }
}
