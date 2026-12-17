namespace GravitasToolkit.Features.Space
{
    /// <summary>Player-facing texts of the Space features (the sun, eclipses and solar flares) and of the New colony Space sheet.</summary>
    internal static class SpaceText
    {
        // ---- Stars ----------------------------------------------------------------------------------
        public static LocString StarNone = "None";
        public static LocString StarRed = "Red dwarf";
        public static LocString StarYellow = "Yellow";
        public static LocString StarBlue = "Blue-white";
        public static LocString StarNoneNote = "No sun";
        /// <summary>Tooltip and help of a Space sheet row that is greyed out while the star is None.</summary>
        public static LocString NeedsStar = "Needs a star: choose one above.";
        /// <summary>{0}: the star's factor on light and radiation, e.g. 0.75 (shown after each one's icon).</summary>
        public static LocString StarFactorFormat = "×{0}";
        public static LocString StarNoneTooltip = "No sun: the starmap stays as the game makes it.";
        /// <summary>{0}: the star's name; {1}: its factor on light and radiation, e.g. 1.25.</summary>
        public static LocString StarTooltipFormat = "{0} star on the centre hex. Every asteroid is placed by its climate, hottest nearest; its light and radiation come from its distance, ×{1} compared with a yellow star.";

        /// <summary>The sun on the starmap. {0}: the star's name.</summary>
        public static LocString SunNameFormat = "Sun ({0})";
        public static LocString SunPathBlocked = "Rockets cannot fly into the sun";

        // ---- Space sheet ----------------------------------------------------------------------------
        public static LocString Title = "Space";
        public static LocString StarCaption = "STAR";
        public static LocString Eclipses = "Eclipses";
        public static LocString SolarFlares = "Solar flares";
        public static LocString EventsStart = "Events start";
        public static LocString LevelOff = "Off";
        public static LocString LevelCalm = "Calm";
        public static LocString LevelNormal = "Normal";
        public static LocString LevelWild = "Wild";
        public static LocString StartAfterLaunch = "After first launch";
        public static LocString StartAtOnce = "At once";
        public static LocString StartAtCycle = "At cycle";
        public static LocString EclipsesHelp = "Each asteroid has its own eclipse schedule, shown in its starmap panel. No sunlight during an eclipse; radiation stays.";
        public static LocString FlaresHelp = "Some asteroids have solar flares, set on each asteroid's card next to meteor showers. A flare raises light and radiation for a while, then repeats. Flares never break buildings.";
        public static LocString LevelsHelp = "How often, and how long or strong:";
        public static LocString CalmHelp = "rarer and milder";
        public static LocString NormalHelp = "the default";
        public static LocString WildHelp = "more often and stronger";
        public static LocString EventsStartHelp = "When eclipses and solar flares begin.";
        public static LocString AfterLaunchHelp = "once your first rocket leaves";
        public static LocString AtOnceHelp = "from the first cycle";
        public static LocString AtCycleHelp = "from the cycle you choose";
        public static LocString RadiusRaised = "The starmap grew to radius 8 to leave room around the sun.";

        /// <summary>Toolbar tooltip. {0}: the star's name.</summary>
        public static LocString ToolbarFormat = "Space: {0} star";
        public static LocString ToolbarNone = "Space: no sun (the game's own starmap)";
        public static LocString StepSpace = "Space";
        /// <summary>Change list line. {0}: the star's name.</summary>
        public static LocString ChangeFormat = "Space: {0} star";

        // ---- Asteroid card --------------------------------------------------------------------------
        public static LocString FlareNone = "None";
        public static LocString FlareMild = "Mild";
        public static LocString FlareStrong = "Strong";
        /// <summary>{0}: the flare level, {1}: cycles between flares.</summary>
        public static LocString FlareChipFormat = "{0}  {1}c";
        public static LocString FlareRolled = "rolled from the distance to the sun";
        public static LocString FlaresOff = "off in Space settings";
        public static LocString FlareMildHelp = "A flare about every 40 cycles: light and radiation ×1.5 for a quarter cycle.";
        public static LocString FlareStrongHelp = "A flare about every 25 cycles: light and radiation ×2 for a quarter cycle.";
        public static LocString FlareNoneHelp = "No solar flares on this asteroid.";
        /// <summary>{0}: hexes from the sun.</summary>
        public static LocString HexesFromSunFormat = "{0:0} hexes from the sun";
        /// <summary>{0}: hexes from the sun.</summary>
        public static LocString LightSetByDistanceFormat = "Set by the distance from the sun: {0:0} hexes. Picking another step moves the asteroid.";
        /// <summary>{0}, {1}: hexes from the sun before and after.</summary>
        public static LocString MovedFormat = "Moved from {0:0} to {1:0} hexes from the sun.";
        public static LocString NoHexForStep = "No hex of this starmap gives that step.";
        /// <summary>A short light value. {0}: lux, already shortened ("35k").</summary>
        public static LocString LuxShortFormat = "{0} lux";
        /// <summary>{0}: rads.</summary>
        public static LocString RadsShortFormat = "{0} rads";
        public static LocString HexIsSun = "The sun";

        // ---- Validation -----------------------------------------------------------------------------
        /// <summary>{0}: the asteroid's name.</summary>
        public static LocString MissingWorldFormat = "No {0}.";
        /// <summary>{0}: the asteroid's name.</summary>
        public static LocString AddWorldFormat = "Add {0}";
        public static LocString MissingWater = "Graphite comes only from the Water Asteroid.";
        public static LocString MissingNiobium = "The niobium volcano comes only from the Superconductive Asteroid.";
        public static LocString MissingMarshy = "Experiment 52B and the tungsten volcano come only from the Marshy Asteroid.";
        public static LocString MissingTundra = "The Temporal Tear Opener's lab comes with the Tundra Asteroid.";
        public static LocString RequiredList = "Always part of a colony with a sun: Water, Superconductive, Tundra and Marshy Asteroids.";
        /// <summary>{0}: the asteroid's name.</summary>
        public static LocString ColdNearFormat = "{0}: a frozen world close to the sun.";
        /// <summary>{0}: the asteroid's name.</summary>
        public static LocString HotFarFormat = "{0}: a hot world far from the sun.";
        public static LocString ClimateDetail = "It is placed against its climate. That works; its light and radiation follow its distance.";

        // ---- In game --------------------------------------------------------------------------------
        public static LocString EclipseLabel = "Eclipse";
        public static LocString FlareLabel = "Flare";
        public static LocString InfoEclipses = "Eclipses";
        public static LocString InfoNextEclipse = "Next";
        public static LocString InfoFlares = "Solar flares";
        /// <summary>{0}: cycles.</summary>
        public static LocString EveryFormat = "Every {0} cycles";
        public static LocString EclipseNow = "Now";
        /// <summary>{0}: cycles until it starts, {1}: the cycle it starts in.</summary>
        public static LocString EclipseInFormat = "In {0:0.0} cycles (cycle {1})";
        public static LocString AfterFirstLaunch = "After the first launch";
        /// <summary>The planetoid panel's short value (it shares the row with its label). {0}: the flare level, {1}: cycles between flares.</summary>
        public static LocString FlaresEveryFormat = "{0}, ~{1} cycles";
        /// <summary>{0}: the light and radiation factor.</summary>
        public static LocString FlareNowFormat = "Now: ×{0:0.#}";
        /// <summary>{0}: how long an eclipse lasts.</summary>
        public static LocString EclipseTooltipFormat = "No sunlight while it lasts (about {0}); radiation stays. Plan batteries for solar panels and light for plants.";
        /// <summary>{0}: the asteroid's name.</summary>
        public static LocString EclipseNotificationFormat = "Eclipse on {0}";
        /// <summary>{0}: the asteroid's name, {1}: how long.</summary>
        public static LocString EclipseNotificationTooltipFormat = "No sunlight on {0} for about {1}.";
        /// <summary>{0}: the asteroid's name.</summary>
        public static LocString FlareNotificationFormat = "Solar flare on {0}";
        /// <summary>{0}: the asteroid's name, {1}: the factor, {2}: how long.</summary>
        public static LocString FlareNotificationTooltipFormat = "Light and radiation on {0} are ×{1:0.#} for about {2}.";
    }
}
