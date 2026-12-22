namespace GravitasToolkit.Features.BuildingReworks
{
    /// <summary>Texts of the reworked buildings, grouped by building.</summary>
    internal static class ReworkText
    {
        /// <summary>A measured heat rate to one decimal; the game's formatter prints every digit it is given.</summary>
        internal static string HeatRate(float kilowatts) => GameUtil.GetFormattedHeatEnergyRate(UnityEngine.Mathf.Round(kilowatts * 10f) * 100f);

        // [Terrarium]
        public static LocString TerrariumWrongLiquid = "Wrong Liquid in Pipe";
        public static LocString TerrariumWrongLiquidTooltip =
            "The Algae Terrarium only takes Polluted Water from its liquid pipe.\n\nAnother liquid blocks its input.";
        public static LocString TerrariumAlternative = "Polluted Water instead of Water: {0}";
        public static LocString TerrariumAlternativeTooltip =
            "Uses {0} of Polluted Water instead of Water when it has some, from its liquid pipe or the pool it stands in.\n\nIt then makes the same Oxygen and leaves nothing to empty.";

        // [IceFan]
        public static LocString IceFanDesc = "The ice does the work. The better the metal conducts heat, the faster the room cools.";
        public static LocString IceFanEffect = "Cools the area around it with stored ice, and faster while a Duplicant cranks it.\n\nMeltwater leaves by pipe, or falls on the floor when no pipe is connected.";
        public static LocString IceFanCooling = "Ice cooling: {0}";
        public static LocString IceFanCoolingTooltip = "The ice takes {0} from the fan's metal body, which cools the area around it.\n\nIce left: {1}";
        public static LocString IceFanHeatSource = "Ice";
        public static LocString IceFanAlone = "Ice cooling: up to {0}, or {1} if built from refined metal";
        public static LocString IceFanAloneTooltip = "Stored ice takes up to {0} from the fan's metal body, or {1} if it is refined metal, without a Duplicant.\n\nThe metal's thermal conductivity sets how fast the area around it cools. It never cools below {2}.";

        // [Distiller]
        public static LocString DistillerWrongGas = "Wrong Gas in Pipe";
        public static LocString DistillerWrongGasTooltip =
            "The Algae Distiller only takes Carbon Dioxide from its gas pipe.\n\nAnother gas blocks its input.";
        public static LocString DistillerAlternative = "Optional Carbon Dioxide: {0}";
        public static LocString DistillerAlternativeTooltip =
            "With {0} of Carbon Dioxide from its gas pipe, it makes {1} of Algae and {2} of Polluted Water from the same Slime.";

        // [Hydrofan]
        public static LocString HydrofanDesc = "It makes neither heat nor cold. It only needs a liquid that has some to spare.";
        public static LocString HydrofanEffect = "Moves heat between the liquid piped through it and the gas around it, to bring the room to the temperature you set.";
        public static LocString HydrofanCooling = "Cooling: {0}";
        public static LocString HydrofanHeating = "Heating: {0}";
        public static LocString HydrofanWorkingTooltip = "Heat moves between the piped liquid and the gas around, until the gas reaches {0}.";
        public static LocString HydrofanIdle = "Nothing to exchange";
        public static LocString HydrofanIdleTooltip = "The liquid passes through unchanged.\n\nThe gas around is at {0}, or no liquid that can bring it there flows through.";
        public static LocString HydrofanExchange = "Heat exchange: up to {0}";
        public static LocString HydrofanExchangeTooltip = "Moves {0} per degree Celsius between the liquid and the gas around, up to {1}.\n\nThe liquid is never brought close to freezing or boiling.";
        public static LocString HydrofanSliderTitle = "Room Temperature";
        public static LocString HydrofanSliderTooltip = "Cools the gas around when it is above {0} and heats it when it is below, if the liquid can.";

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
        public static LocString SublimationDirtTooltip = "Makes {0} of Polluted Oxygen.";
        public static LocString SublimationMudTooltip = "Polluted Mud makes {0} of Polluted Oxygen and spills {1} of Polluted Water on the floor.";
        public static LocString SublimationAlternative = "Takes Polluted Mud instead, if chosen in the side panel";

        // [SteamEngine]
        public static LocString SteamPower = "Engine power: +1 per {0} of the steam above {1}";
        public static LocString SteamPowerTooltip = "The hotter the steam aboard at launch, the faster the flight\n\nAt most +{0}, with steam at {1}";

        // [RadiationLamp]
        public static LocString LampRads = "Radiation: {0}";
        public static LocString LampRadsTooltip = "{0} with Uranium Ore, {1} with Enriched Uranium";
        public static LocString LampFuelTooltip = "Emits {0} and burns {1}";
    }
}
