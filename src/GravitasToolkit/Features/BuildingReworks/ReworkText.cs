namespace GravitasToolkit.Features.BuildingReworks
{
    /// <summary>Texts of the reworked buildings, grouped by building.</summary>
    internal static class ReworkText
    {
        // [Terrarium]

        // [IceFan]

        // [Distiller]

        // [Hydrofan]

        // [OreScrubber]
        public static LocString ScrubberGas = "{0}: up to {1} per use";
        public static LocString ScrubberGasTooltip = "Consumes up to {1} of {0} per use, less when there are fewer germs to clean";
        public static LocString ScrubberBody = "Duplicant's own germs: up to -{0} per use";
        public static LocString ScrubberBodyTooltip = "Once the carried items are clean, removes up to {0} from the Duplicant too";

        // [Incubator]
        public static LocString IncubatorWarm = "Kept Warm";
        public static LocString IncubatorWarmTooltip = "This egg is in a powered Incubator\n\nThe warmth stops counting while the egg is Lullabied";
        public static LocString IncubatorWarmLine = "Incubation rate: +{0} while powered";
        public static LocString IncubatorWarmLineTooltip = "Eggs hatch faster in a powered Incubator\n\nA lullaby replaces this bonus with its own, larger one";
        public static LocString IncubatorSongLine = "Lullaby: lasts {0}";
        public static LocString IncubatorSongLineTooltip = "A lullaby lasts {0} while the egg stays in the Incubator";

        // [Sublimation]

        // [SteamEngine]
        public static LocString SteamPower = "Engine power: +1 per {0} of the steam above {1}";
        public static LocString SteamPowerTooltip = "The hotter the steam aboard at launch, the faster the flight\n\nAt most +{0}, with steam at {1}";

        // [RadiationLamp]
        public static LocString LampRads = "Radiation: {0}";
        public static LocString LampRadsTooltip = "{0} with Uranium Ore, {1} with Enriched Uranium";
        public static LocString LampFuelTooltip = "Emits {0} and burns {1}";
    }
}
