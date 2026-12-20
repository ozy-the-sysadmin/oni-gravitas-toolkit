namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Player-facing text of the PC interface's right column, keyed under STRINGS.GRAVITASTOOLKIT.PC_HUD.COLUMN
    /// (documentation/translations.md). Read when shown. Resource, critter, plant and diagnostic names are the game's.
    /// </summary>
    internal static class PcColumnText
    {
        public static LocString Duplicants = "{0} Duplicants";
        public static LocString OneDuplicant = "1 Duplicant";
        public static LocString Landed = "Landed";
        public static LocString InFlight = "In flight · {0} cycles";
        public static LocString InFlightSoon = "In flight · < 1 cycle";
        public static LocString InOrbit = "In orbit";
        public static LocString Launching = "Launching";
        public static LocString Landing = "Landing";

        public static LocString TabPinned = "Pinned";
        public static LocString TabLife = "Critters & plants";
        public static LocString TabNeeds = "Needs";

        public static LocString PerCycle = "AVG / CYCLE";
        public static LocString Flat = "±0";
        public static LocString NoRate = "—";
        public static LocString SeeAll = "See all ({0}) ›";
        public static LocString MorePinned = "+{0} pinned · ";
        public static LocString NothingPinned = "Nothing pinned. Pin resources from See all.";
        public static LocString Unpin = "Unpin";
        public static LocString RateTip = "Average change per cycle over the last {0} cycles.";

        public static LocString Critters = "Critters";
        public static LocString Plants = "Plants";
        public static LocString Tame = "Tame";
        public static LocString Wild = "Wild";
        public static LocString Farmed = "Farmed";
        public static LocString Babies = "{0} babies";
        public static LocString OneBaby = "1 baby";
        public static LocString Eggs = "{0} eggs";
        public static LocString OneEgg = "1 egg";
        public static LocString Wilting = "{0} wilting";
        public static LocString NoLife = "No critters or plants on this asteroid.";
        public static LocString MoreRows = "+{0} more";

        public static LocString NeedsOk = "ok";
        public static LocString NoNeeds = "Nothing to watch here.";
    }
}
