namespace GravitasToolkit.Features.Blueprints
{
    /// <summary>Player-facing text of the placement tool (STRINGS.GRAVITASTOOLKIT.BLUEPRINTS.PLACEMENT).</summary>
    internal static class PlacementText
    {
        public static LocString ToolTitle = "PLACE BLUEPRINT";
        public static LocString OutlineTitle = "OUTLINE BLUEPRINT";
        public static LocString ToolTitleInstant = "PLACE BLUEPRINT (INSTANT BUILD)";
        public static LocString MoveTitle = "MOVE PARTS";
        public static LocString MoveBlockedFormat = "{0} parts have something in the way";
        public static LocString ActionPlace = "PLACE";
        public static LocString ActionOutline = "LEAVE OUTLINE";

        public static LocString OrdersFormat = "{0} build orders";
        public static LocString OrderOne = "1 build order";
        public static LocString InstantFormat = "{0} parts built at once";
        public static LocString DigFormat = ", {0} cells to dig";
        public static LocString SkippedFormat = "{0} already there, skipped";
        public static LocString BlockedFormat = "{0} blocked, left out";
        public static LocString UnavailableFormat = "{0} can't be built here, left out";
        public static LocString OutlineHint = "Click to leave an outline on the map (no build orders)";
        public static LocString MirrorHintFormat = "{0}: mirror";
        public static LocString MirrorRefused = "Mirror not possible with these parts";
        public static LocString UndoHint = "Ctrl+Z: undo last placement";

        // Reason lines (PlacementResult.Reasons). DLC lines come from BlueprintAnalysis and name the DLC only.
        public static LocString ReasonBlockedFormat = "{0} blocked: something is in the way or the cell can't be built on";
        public static LocString ReasonNoMaterial = "No usable material known in this colony";
        public static LocString ReasonRocketInterior = "Can only be built inside a rocket, or never inside one";
        public static LocString ReasonOnePerWorld = "Only one allowed per asteroid";
        public static LocString ReasonNotPlaceable = "Rocket platform parts are placed from the build menu only";
    }
}
