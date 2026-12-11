namespace GravitasToolkit.Features.Space
{
    /// <summary>Player-facing texts of wormholes and white holes.</summary>
    internal static class WormholeText
    {
        // ---- Starmap ----------------------------------------------------------------------------------
        public static LocString WormholeName = "Wormhole";
        public static LocString WhiteHoleName = "White hole";
        public static LocString WormholeDesc = "A tear in space that leads somewhere else on the starmap. A rocket sent here comes out at its white hole, at once and without fuel. One way only.";
        /// <summary>{0}: hexes.</summary>
        public static LocString WormholeUnknownFormat = "Where it leads: unknown. Carry fuel for up to {0} hexes to fly home from the far side.";
        /// <summary>{0}: hexes from the white hole to the starting asteroid.</summary>
        public static LocString WormholeKnownFormat = "Leads to its white hole, {0} hexes from home.";
        public static LocString WhiteHoleDesc = "The far end of a wormhole. Rockets come out here. Nothing can fly into it.";
        public static LocString ShowExit = "Show white hole";
        public static LocString ShowExitTooltip = "Selects the white hole this wormhole leads to.";
        public static LocString ShowEntry = "Show wormhole";
        public static LocString ShowEntryTooltip = "Selects the wormhole that leads here.";
        public static LocString ExitUnknownTooltip = "Send a rocket through first.";

        // ---- Routing and notices ----------------------------------------------------------------------
        public static LocString WhiteHoleBlocked = "Nothing can enter a white hole";
        /// <summary>{0}: the rocket.</summary>
        public static LocString CameOutFormat = "{0} came out of a white hole";
        public static LocString CameOutTooltip = "The wormhole's far end is now marked on the starmap. Click to show the rocket.";

        // ---- New colony -------------------------------------------------------------------------------
        public static LocString SheetRow = "Wormholes";
        public static LocString SheetHelp = "Pairs of wormhole and white hole on the starmap. A rocket that flies into a wormhole comes out at its white hole, farther from home, for free. One way; they never close. Where one leads is unknown until a rocket goes through.";
        public static LocString NoneHelp = "No wormholes.";
        public static LocString OneHelp = "One wormhole and its white hole.";
        public static LocString TwoHelp = "Two pairs.";
        public static LocString None = "None";
    }
}
