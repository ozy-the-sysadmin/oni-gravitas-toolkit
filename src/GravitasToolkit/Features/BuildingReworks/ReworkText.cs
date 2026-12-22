namespace GravitasToolkit.Features.BuildingReworks
{
    /// <summary>Texts of the reworked buildings, grouped by building.</summary>
    internal static class ReworkText
    {
        // [Terrarium]
        public static LocString TerrariumWrongLiquid = "Wrong Liquid in Pipe";
        public static LocString TerrariumWrongLiquidTooltip =
            "The Algae Terrarium only takes Polluted Water from its liquid pipe.\n\nAnother liquid blocks its input.";
        public static LocString TerrariumAlternative = "Polluted Water instead of Water: {0}";
        public static LocString TerrariumAlternativeTooltip =
            "Uses {0} of Polluted Water instead of Water when it has some, from its liquid pipe or the pool it stands in.\n\nIt then makes the same Oxygen and leaves nothing to empty.";

        // [IceFan]

        // [Distiller]
        public static LocString DistillerWrongGas = "Wrong Gas in Pipe";
        public static LocString DistillerWrongGasTooltip =
            "The Algae Distiller only takes Carbon Dioxide from its gas pipe.\n\nAnother gas blocks its input.";
        public static LocString DistillerAlternative = "Optional Carbon Dioxide: {0}";
        public static LocString DistillerAlternativeTooltip =
            "With {0} of Carbon Dioxide from its gas pipe, it makes {1} of Algae and {2} of Polluted Water from the same Slime.";

        // [Hydrofan]

        // [OreScrubber]

        // [Incubator]

        // [Sublimation]
        public static LocString SublimationDirtTooltip = "Makes {0} of Polluted Oxygen.";
        public static LocString SublimationMudTooltip = "Polluted Mud makes {0} of Polluted Oxygen and spills {1} of Polluted Water on the floor.";
        public static LocString SublimationAlternative = "Takes Polluted Mud instead, if chosen in the side panel";

        // [SteamEngine]

        // [RadiationLamp]
    }
}
