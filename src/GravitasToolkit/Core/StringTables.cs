using System;
using System.Collections.Generic;
using GravitasToolkit.Features;

namespace GravitasToolkit.Core
{
    /// <summary>
    /// Every class that holds player-facing texts (<c>static LocString</c> fields), with its place under
    /// STRINGS.GRAVITASTOOLKIT. A class with texts that is not listed here stays English: add a line when you add one
    /// (a pseudo-locale check shows its texts as English left on screen). Paths are upper snake case; feature texts go under the feature's
    /// id, big features' text classes under their area. See documentation/translations.md.
    /// </summary>
    internal static class StringTables
    {
        internal static readonly KeyValuePair<Type, string>[] All =
        {
            T(typeof(OptionsText), "OPTIONS_SCREEN"),
            T(typeof(BaseGameText), "OPTIONS_SCREEN.BASE_GAME"),
            T(typeof(GravitasToolkit.Features.NewColony.Ui.NcText), "NEW_COLONY.WINDOW"),
            T(typeof(GravitasToolkit.Features.NewColony.ColonyText), "NEW_COLONY.COLONY"),
            T(typeof(GravitasToolkit.Features.Space.SpaceText), "SPACE"),
            T(typeof(GravitasToolkit.Features.Space.SpaceDiscoveriesText), "SPACE.DISCOVERIES"),
            T(typeof(GravitasToolkit.Features.Space.SpaceTraitsText), "SPACE.TRAITS"),
            T(typeof(GravitasToolkit.Features.Space.SpaceCryoPodText), "SPACE.CRYO_POD"),
            T(typeof(GravitasToolkit.Features.Space.SpaceFieldsText), "SPACE.FIELDS"),
            T(typeof(GravitasToolkit.Features.Space.WormholeText), "SPACE.WORMHOLES"),
            T(typeof(GravitasToolkit.Features.Space.ProbeTheTearText), "SPACE.PROBE_THE_TEAR"),
            T(typeof(GravitasToolkit.Features.Space.SpaceArkText), "SPACE.ARK"),
            T(typeof(GravitasToolkit.Features.Space.SpaceSchematicsText), "SPACE.SCHEMATICS"),
            T(typeof(GravitasToolkit.Features.DupeGeneration.Ui.DupeText), "DUPLICANT_CUSTOMISER"),
            T(typeof(GravitasToolkit.Features.Blueprints.BlueprintsText), "BLUEPRINTS.DATA"),
            T(typeof(GravitasToolkit.Features.Blueprints.Ui.BlueprintsUiText), "BLUEPRINTS.UI"),
            T(typeof(GravitasToolkit.Features.Blueprints.PlacementText), "BLUEPRINTS.PLACEMENT"),
            T(typeof(GravitasToolkit.Features.DupeGeneration.DupeReason), "DUPLICANT_CUSTOMISER.REASONS"),
            T(typeof(GravitasToolkit.Features.DupeGeneration.DupeSession), "DUPLICANT_CUSTOMISER.STEPS"),
            T(typeof(GravitasToolkit.Features.DupeGeneration.DupeCarePackages), "DUPLICANT_CUSTOMISER.CARE_PACKAGES"),
            T(typeof(GravitasToolkit.Features.Loading.LoadingLines), "LOADING_SCREEN.LINES"),
            T(typeof(GravitasToolkit.Features.PerfMonitor.PerfText), "PERF_MONITOR"),
            T(typeof(GravitasToolkit.Features.PcHud.PcHudText), "PC_HUD"),
            T(typeof(GravitasToolkit.Features.PcHud.PcAlertsText), "PC_HUD.ALERTS"),
            T(typeof(GravitasToolkit.Features.PcHud.PcBuildText), "PC_HUD.BUILD"),
            T(typeof(GravitasToolkit.Features.PcHud.PcCardText), "PC_HUD.CARD"),
            T(typeof(GravitasToolkit.Features.PcHud.PcColumnText), "PC_HUD.COLUMN"),
            T(typeof(GravitasToolkit.Features.PcHud.PcMessagesText), "PC_HUD.MESSAGES"),
            T(typeof(GravitasToolkit.Features.PcHud.PcPicksText), "PC_HUD.PICKS"),
            T(typeof(GravitasToolkit.Features.PcHud.PcPopupsText), "PC_HUD.POPUPS"),
            T(typeof(GravitasToolkit.Features.PcHud.PcRocketText), "PC_HUD.ROCKET"),
            T(typeof(GravitasToolkit.Features.PcHud.PcScreensText), "PC_HUD.SCREENS"),
            T(typeof(GravitasToolkit.Features.PcHud.PcSelectionText), "PC_HUD.SELECTION"),
            T(typeof(GravitasToolkit.Features.PcHud.PcDialsText), "PC_HUD.DIALS"),
            T(typeof(GravitasToolkit.Features.PcHud.PcStarmapText), "PC_HUD.STARMAP"),
            T(typeof(GravitasToolkit.Features.PcHud.PcToolsText), "PC_HUD.TOOLS"),
            T(typeof(GravitasToolkit.Features.PerfMonitor.PerfPartNames), "PERF_MONITOR.PARTS"),
            T(typeof(GravitasToolkit.Features.DupeLife.LifeText), "DUPE_LIFE"),

            // Story traits: keys named in their YAML, kept as they were.
            T(typeof(DemoliorStoryTrait.Text), "STORY_TRAITS.DEMOLIOR"),
            T(typeof(GeothermalStoryTrait.Text), "STORY_TRAITS.GEOTHERMAL_HEAT_PUMP"),
            T(typeof(MinnowStoryTrait.Text), "STORY_TRAITS.MINNOW"),
            T(typeof(ScenarioTraitHost.HostText), "STORY_TRAITS.NOT_PLACED"),

            // Features, under their ids.
            T(typeof(AchievementTrackerText), "ACHIEVEMENT_TRACKER"),
            T(typeof(AthleticGenerator), "ATHLETIC_GENERATOR"),
            T(typeof(AutoSuitDelivery), "AUTO_SUIT_DELIVERY"),
            T(typeof(BatchStyles), "BATCH_STYLES"),
            T(typeof(GravitasToolkit.Features.RandomLooks.RandomLooksFeature), "RANDOM_LOOKS"),
            T(typeof(BottlerAutoDrop), "BOTTLER_AUTO_DROP"),
            T(typeof(GravitasToolkit.Features.BuildingReworks.ReworkText), "BUILDING_REWORKS"),
            T(typeof(DispenserDropGuard), "DISPENSER_DROP_GUARD"),
            T(typeof(QueueForSinks), "QUEUE_FOR_SINKS"),
            T(typeof(BuildableBackwall), "BUILDABLE_BACKWALL"),
            T(typeof(BuildableVacillator), "BUILDABLE_VACILLATOR"),
            T(typeof(SteelLadder), "STEEL_LADDER"),
            T(typeof(ReplacePowerBridges), "REPLACE_POWER_BRIDGES"),
            T(typeof(GravitasToolkit.Features.Seasonal.HolidayDecorations), "HOLIDAY_DECORATIONS"),
            T(typeof(GravitasToolkit.Features.Seasonal.SeasonalSkins), "SEASONAL_SKINS"),
            T(typeof(CritterText), "CRITTER_INVENTORY"),
            T(typeof(DebrisCard), "DEBRIS_CARD"),
            T(typeof(GravitasToolkit.Features.Discord.DiscordStatus), "DISCORD_STATUS"),
            T(typeof(GravitasToolkit.Features.DupeGeneration.DupeGenerationFeature), "DUPE_GENERATION"),
            T(typeof(FilterableCompost), "FILTERABLE_COMPOST"),
            T(typeof(GermDifficultyText), "GERM_DIFFICULTY"),
            T(typeof(GermsAbsorbedText), "GERMS_ABSORBED"),
            T(typeof(GermOverlayFilter), "GERM_OVERLAY_FILTER"),
            T(typeof(GermSensorFilter), "GERM_SENSOR_FILTER"),
            T(typeof(RocketHatchAccess), "ROCKET_HATCH_ACCESS"),
            T(typeof(GeyserCalculator), "GEYSER_CALCULATOR"),
            T(typeof(GeyserOverlay), "GEYSER_OVERLAY"),
            T(typeof(GymSchedule), "GYM_SCHEDULE"),
            T(typeof(HideAlerts), "HIDE_ALERTS"),
            T(typeof(IncubatorSignal), "INCUBATOR_SIGNAL"),
            T(typeof(LogicLabels), "LOGIC_LABELS"),
            T(typeof(MaterialFinder), "MATERIAL_FINDER"),
            T(typeof(MaterialProperties), "MATERIAL_PROPERTIES"),
            T(typeof(MoreRooms), "MORE_ROOMS"),
            T(typeof(MuteAlerts), "MUTE_ALERTS"),
            T(typeof(NoManualDelivery), "NO_MANUAL_DELIVERY"),
            T(typeof(PipedSodaFountain.GasIntake), "PIPED_SODA_FOUNTAIN"),
            T(typeof(PipedSuperComputer.PipeOrHand), "PIPED_SUPER_COMPUTER"),
            T(typeof(PipPlantNotice), "PIP_PLANT_NOTICE"),
            T(typeof(PipPlantOverlay), "PIP_PLANT_OVERLAY"),
            T(typeof(PreferBreathingStations), "PREFER_BREATHING_STATIONS"),
            T(typeof(RadPills), "RAD_PILLS"),
            T(typeof(TriageCots), "TRIAGE_COTS"),
            T(typeof(PrintRefund), "PRINT_REFUND"),
            T(typeof(RemoteWork), "REMOTE_WORK"),
            T(typeof(ResearchQueue), "RESEARCH_QUEUE"),
            T(typeof(RobotBoosters), "ROBOT_BOOSTERS"),
            T(typeof(RocketNotices), "ROCKET_NOTICES"),
            T(typeof(GeyserNotice), "GEYSER_NOTICE"),
            T(typeof(RoverRecharge), "ROVER_RECHARGE"),
            T(typeof(SafeRowDeconstruct), "SAFE_ROW_DECONSTRUCT"),
            T(typeof(SandboxDebug), "SANDBOX_DEBUG"),
            T(typeof(SandboxTools), "SANDBOX_TOOLS"),
            T(typeof(SkillQueue), "SKILL_QUEUE"),
            T(typeof(SpacePoiInfo), "SPACE_POI_INFO"),
            T(typeof(GravitasToolkit.Features.SteamDeck.DeckText), "STEAM_DECK"),
            T(typeof(GravitasToolkit.Features.SteamDeck.Hud.DeckControlsText), "STEAM_DECK_CONTROLS"),
            T(typeof(SweepByType), "SWEEP_BY_TYPE"),
            T(typeof(VsyncSetting), "VSYNC_SETTING"),
            T(typeof(ClockText), "REAL_TIME_CLOCK"),
            T(typeof(WasteNot), "WASTE_NOT"),
        };

        private static KeyValuePair<Type, string> T(Type type, string path) => new KeyValuePair<Type, string>(type, path);
    }
}
