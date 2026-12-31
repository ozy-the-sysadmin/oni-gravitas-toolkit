using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using GravitasToolkit.Features;

namespace GravitasToolkit.Core
{
    /// <summary>The list of features, and the one place that pushes the user's options into them.</summary>
    internal static class FeatureRegistry
    {
        private static readonly List<Feature> features = new List<Feature>
        {
            new ZoomOut(),
            new SensorLimits(),
            new MiniPodDeconstruct(),
            new SandboxUnlock(),
            new DrywallHidesPipes(),
            new DebrisCard(),
            new MuteAlerts(),
            new AutoEject(),
            new GeyserCalculator(),
            new AutosaveDragFix(),
            new BuildingRanges(),
            new PipPlantOverlay(),
            new GeyserOverlay(),
            new LogicLabels(),
            new NoManualDelivery(),
            new QueueForSinks(),
            new InstantSandbox(),
            new SandboxTools(),
            new SuitTrashOutput(),
            new RefuelWhenDisabled(),
            new BuildableBackwall(),
            new LoadingScreen(),
            new SweepByType(),
            new BetterAirFilters(),
            new InstantSwitchToggle(),
            new HideAlerts(),
            new MaterialProperties(),
            new SkillQueue(),
            new WrangleAndCarry(),
            new FilterableCompost(),
            new CritterInventory(),
            new PipedSuperComputer(),
            new AutoSuitDelivery(),
            new SpacePoiInfo(),
            new FallingSand(),
            new GravitasToolkit.Features.DupeGeneration.DupeGenerationFeature(),
            new TubeCrossings(),
            new WasteNot(),
            new GravitasToolkit.Features.NewColony.NewColonyFeature(),
            new MaterialFinder(),
            new BottlerAutoDrop(),
            new BottleTransport(),
            new EfficientSupply(),
            new MoreRooms(),
            new BatchStyles(),
            new RoverRecharge(),
            new RemoteWork(),
            // Keep after RoverRecharge: both add a Storage to the Rover prefab and saves match storages by position.
            new RobotBoosters(),
            new NoDrop(),
            new IncubatorSignal(),
            new PrintRefund(),
            new AthleticGenerator(),
            new ResearchQueue(),
            new StorageCapacity(),
            new RenameAsteroids(),
            new BuildableVacillator(),
            // Keep after MoreRooms (its room types come before the Gym in the game's list) and AthleticGenerator (both patch ManualGenerator).
            new GymSchedule(),
            new AchievementTracker(),
            new PipPlantNotice(),
            new PipedSodaFountain(),
            new SweepyDockPorts(),
            new HairstyleContent(),
            new ExtraDuplicants(),
            new StuckRecovery(),
            new UnburyItems(),
            new GravitasToolkit.Features.Blueprints.BlueprintsFeature(),
            new BionicStressReactions(),
            new PlanWithoutMaterials(),
            new SafeRowDeconstruct(),
            new GravitasToolkit.Features.PerfMonitor.PerfMonitorFeature(),
            new RealTimeClock(),
            new VsyncSetting(),
            new GermOverlayFilter(),
            new GermSensorFilter(),
            new PollenMood(),
            new MinnowDiver(),
            new JorgeEngineer(),
            new PreferBreathingStations(),
            new RadPills(),
            new TriageCots(),
            new GermDifficulty(),
            new GermsAbsorbed(),
            new GravitasToolkit.Features.SteamDeck.SteamDeck(),
            new ModCleanup(),
            new SandboxDebug(),
            new ClassicMagma(),
            new AllSkins(),
            new SteelLadder(),
            new UnifiedRates(),
            new Darkness(),
            new DispenserDropGuard(),
            new BuildableWoodPile(),
            new RotateBuildings(),
            new GravitasToolkit.Features.Seasonal.HolidayDecorations(),
            new CrittersFallThroughOpenDoors(),
            new ReplacePowerBridges(),
            new RocketNotices(),
            new GeyserNotice(),
            new GravitasToolkit.Features.Discord.DiscordStatus(),
            new FoodStorageDefaults(),
            new GravitasToolkit.Features.Space.ExpandedStarmap(),
            new GravitasToolkit.Features.Space.SpaceSun(),
            new GravitasToolkit.Features.Space.SkyEvents(),
            new GravitasToolkit.Features.Space.SpaceTraits(),
            new GravitasToolkit.Features.Space.SpaceDiscoveries(),
            // After SkyEvents: SpaceForecasts' panel rows follow the sky events' rows.
            new GravitasToolkit.Features.Space.SpaceFields(),
            new GravitasToolkit.Features.Space.SpaceComet(),
            new GravitasToolkit.Features.Space.SpaceForecasts(),
            new GravitasToolkit.Features.Space.RocketSolarDistance(),
            // Space phases 5-6 (wormholes, Probe the Tear, the colony ark)
            new GravitasToolkit.Features.Space.Wormholes(),
            new GravitasToolkit.Features.Space.ProbeTheTear(),
            new GravitasToolkit.Features.Space.SpaceArk(),
            new GravitasToolkit.Features.Space.SpaceSchematics(),
            new GravitasToolkit.Features.DupeLife.DupeLifeFeature(),
            new ReplacementTileJoins(),
            new RoomSeriesColours(),
            new GravitasToolkit.Features.PcHud.PcHud(),
            new GravitasToolkit.Features.RandomLooks.RandomLooksFeature(),
            new InstantDoorControl(),
            new RocketHatchAccess(),
            new DuplicantListSearch(),
            new QuietSkillPoints(),
            new QuietDailyReport(),
            new OpenPrintables(),
            new GravitasToolkit.Features.BuildingReworks.TerrariumRework(),
            new GravitasToolkit.Features.BuildingReworks.IceFanRework(),
            new GravitasToolkit.Features.BuildingReworks.DistillerRework(),
            new GravitasToolkit.Features.BuildingReworks.HydrofanRework(),
            new GravitasToolkit.Features.BuildingReworks.OreScrubberRework(),
            new GravitasToolkit.Features.BuildingReworks.IncubatorRework(),
            new GravitasToolkit.Features.BuildingReworks.SublimationRework(),
            new GravitasToolkit.Features.BuildingReworks.SteamEngineRework(),
            new GravitasToolkit.Features.BuildingReworks.RadiationLampRework(),
        };

        public static IReadOnlyList<Feature> All => features;

        public static void InstallAll(Harmony harmony)
        {
            Options options = Options.Instance;
            foreach (Feature feature in features)
            {
                feature.Install(harmony, feature.IsWanted(options));
                FeatureStage stage = FeatureStages.Of(feature.Id);
                Log.Info("feature '" + feature.Id + "'" + (stage == FeatureStage.Stable ? "" : " (" + stage.ToString().ToLowerInvariant() + ")") + ": "
                    + (feature.Broken ? "broken" : feature.Wanted ? "on" : feature.Installed ? "off" : "off, not patched until a restart"));
            }
            Log.Info("settings that differ from their defaults: " + ChangedSettings(options));
        }

        /// <summary>"Name=value, ..." for every [Option] that differs from its default, for bug reports.</summary>
        private static string ChangedSettings(Options options)
        {
            Options defaults = new Options();
            List<string> changed = new List<string>();
            foreach (PropertyInfo property in typeof(Options).GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (property.GetCustomAttribute<PeterHan.PLib.Options.OptionAttribute>() == null || !property.CanRead)
                {
                    continue;
                }
                object value = property.GetValue(options);
                if (!Equals(value, property.GetValue(defaults)))
                {
                    changed.Add(property.Name + "=" + Convert.ToString(value, CultureInfo.InvariantCulture));
                }
            }
            return changed.Count > 0 ? string.Join(", ", changed.ToArray()) : "none";
        }

        private static ICollection<string> enabledMods = Array.Empty<string>();

        /// <summary>Another mod with this staticID is enabled (known once every mod has loaded).</summary>
        public static bool IsModEnabled(string staticId) => enabledMods.Contains(staticId);

        /// <summary>Stands a feature down when a mod that does the same job is enabled.</summary>
        public static void ResolveConflicts(ICollection<string> enabledStaticIds)
        {
            enabledMods = enabledStaticIds;
            foreach (Feature feature in features)
            {
                foreach (string other in feature.ConflictingMods)
                {
                    if (enabledStaticIds.Contains(other))
                    {
                        feature.SetConflict(other);
                        Log.Info("feature '" + feature.Id + "' stands down: mod '" + other + "' is enabled");
                        break;
                    }
                }
            }
        }

        /// <summary>Applies the current options to the running game (after the options dialog closes).</summary>
        public static void ApplyOptions()
        {
            Options options = Options.Instance;
            foreach (Feature feature in features)
            {
                try
                {
                    feature.SetWanted(feature.IsWanted(options));
                    feature.OnOptionsChanged();
                }
                catch (Exception e)
                {
                    Log.WarnOnce(feature.Id + ".ApplyOptions", e);
                }
            }
        }
    }
}
