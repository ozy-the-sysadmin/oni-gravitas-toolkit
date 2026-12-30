namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Text of the lists to choose from on the selection card (eggs, filters, geysers, what a Duplicant has), keyed under
    /// STRINGS.GRAVITASTOOLKIT.PC_HUD.PICKS (documentation/translations.md). Read when shown.
    /// </summary>
    internal static class PcPicksText
    {
        public static LocString Nothing = "Nothing";
        public static LocString ShowIt = "Show where it is";
        public static LocString NotFound = "Nothing found.";
        public static LocString NoneInStock = "None in stock";

        // Eggs, pedestals, critters.
        public static LocString Incubating = "Incubating";
        public static LocString Hatched = "Hatched";
        public static LocString OnDisplay = "On display";
        public static LocString Inside = "Inside";
        public static LocString WaitingNone = "Waiting, none in stock";
        public static LocString FindEgg = "Find an egg";
        public static LocString FindItem = "Find an item";
        public static LocString FindCritter = "Find a critter";
        public static LocString NothingFits = "Nothing found yet that fits here.";
        public static LocString SameEggAgain = "Keep incubating this kind";

        // Filters.
        public static LocString Stores = "Stores";
        public static LocString Detects = "Detects";
        public static LocString Filters = "Filters";
        public static LocString FilteredOutput = "Filtered output";
        public static LocString OtherOutput = "Other output";
        public static LocString EverythingElse = "Everything else";

        // A compost.
        public static LocString CompostedFromFloor = "Composted when found on the floor:";
        public static LocString EveryCompost = "The choice counts for every Compost of the colony.";
        public static LocString Seeds = "Seeds";
        public static LocString Food = "Food";
        public static LocString OtherItems = "Other";

        // What a Duplicant has.
        public static LocString LockedSlots = "Locked slots";
        public static LocString ChangeBoosters = "Change boosters";
        public static LocString FindBooster = "Find a booster";
        public static LocString FreeCount = "{0} free";
        public static LocString ToInstall = "To be installed";
        public static LocString CannotHave = "can't have one";
        public static LocString NoneFree = "None found";

        // Geysers and stations.
        public static LocString Geyser = "Geyser";
        public static LocString NotAnalysed = "Not analyzed yet";
        /// <summary>{0}: degrees added ("+15 °C"), {1}: the material it uses.</summary>
        public static LocString TuningGives = "{0}, uses {1}";
        public static LocString AnalysedArtifacts = "Analyzed artifacts";
        public static LocString NoSuit = "No suit";
        public static LocString Analyses = "Analyzes";
        public static LocString Rotate = "Rotate";

        // A perk to choose.
        public static LocString ChoosePerk = "Choose a perk";
        /// <summary>{0}: a track ("Mining"), {1}: the level it reached.</summary>
        public static LocString PerkFor = "{0} {1}";
    }
}
