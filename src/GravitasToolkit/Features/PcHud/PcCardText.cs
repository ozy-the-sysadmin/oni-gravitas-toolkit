namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Player-facing text of the building card, keyed under STRINGS.GRAVITASTOOLKIT.PC_HUD.CARD. Read when shown. The
    /// building's name, description, needs and effects, the materials and the looks are the game's own words.
    /// </summary>
    internal static class PcCardText
    {
        // Section labels.
        public static LocString Takes = "Takes";
        public static LocString Makes = "→ Makes";
        public static LocString Does = "→ Does";
        public static LocString AroundIt = "Around it";
        public static LocString Material = "MATERIAL";
        public static LocString Look = "LOOK";
        public static LocString Priority = "PRIORITY";

        // Sorting and the filter.
        public static LocString SortName = "Name";
        public static LocString Filter = "Filter";
        public static LocString SortTip = "Sort the materials";

        // The stats table.
        public static LocString Conductivity = "Conductivity";
        public static LocString HeatCapacity = "Heat capacity";
        public static LocString MeltsAt = "Melts at";
        public static LocString RadAbsorption = "Rad. absorption";
        public static LocString OverheatsAt = "Overheats at";
        public static LocString InStore = "In store";
        public static LocString ToBuild = "To build";
        public static LocString BlocksRadiation = "Blocks radiation";
        public static LocString Never = "never";
        public static LocString NoMaterial = "No material found yet.";
        public static LocString NoMatch = "No material matches.";

        // Header, looks, priority.
        /// <summary>{0}: the category, {1}: the size ("Utilities · 2×2").</summary>
        public static LocString CategorySize = "{0} · {1}";
        /// <summary>{0}: width, {1}: height in tiles.</summary>
        public static LocString Size = "{0}×{1}";
        /// <summary>{0}: the effect's name ("Decor"), {1}: its reach in tiles.</summary>
        public static LocString Reach = "{0}, {1} tiles";
        public static LocString Fold = "Fold the card";
        public static LocString Unfold = "Unfold the card";
        /// <summary>{0}: the chosen look's place in the list, {1}: how many looks are owned.</summary>
        public static LocString LookCount = "{0} of {1}";
        /// <summary>{0}: how many looks are owned.</summary>
        public static LocString LooksOwned = "{0} owned";
        public static LocString LookTitle = "Look";
        public static LocString Close = "Close";
        public static LocString TopPriority = "Top priority";
        public static LocString Rotate = "Rotate";
    }
}
