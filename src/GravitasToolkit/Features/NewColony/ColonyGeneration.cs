using System;
using System.Collections.Generic;
using Klei.CustomSettings;
using ObjectCloner;
using ProcGen;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.NewColony
{
    using World = ProcGen.World;

    /// <summary>
    /// Makes world generation honour an armed setup exactly. All hooks act only while a setup is armed for
    /// the cluster and seed being generated, so the game's own screens and a disarmed state are untouched.
    ///
    /// - WorldgenMixing.DoWorldMixing (Cluster.InitializeWorlds): returns the setup's layout (composition,
    ///   order, start, radius; remix data kept where a slot still holds its remixed world) instead of remixing.
    /// - WorldGen(WorldPlacement, ...) constructor: the chosen world traits of that asteroid.
    /// - Cluster constructor, first postfix (main thread, before any world is generated and before the scenario
    ///   story traits are checked): seasons, light and radiation, set-piece removals, landmarks, geysers,
    ///   sizes (then the worlds are packed again).
    /// - Cluster.AssignClusterLocations (worldgen thread, after all worlds): every asteroid and point of
    ///   interest on its setup hex, instead of the game's random placement.
    /// - New colony: fixed traits per world (they are not in the worldgen file), harvestable capacity and
    ///   refill per point of interest, and the Demolior impact time (any number of cycles).
    /// Saves hold only the game's own data; nothing needs the mod to load.
    /// </summary>
    internal static class ColonyGeneration
    {
        /// <summary>The setup being generated (main thread writes before generation starts; the worldgen thread only reads).</summary>
        private static volatile ColonySetup armed;

        /// <summary>The layout handed to the game, its placements by setup index (the WorldGen constructor finds its asteroid by reference).</summary>
        private static List<WorldPlacement> armedPlacements;

        /// <summary>World index -> fixed traits to give the new colony's WorldContainer (not saved by the worldgen file).</summary>
        private static readonly string[] ParagraphBreak = { "\n\n" };

        private static readonly Dictionary<int, List<string>> pendingFixedTraits = new Dictionary<int, List<string>>();

        /// <summary>Starmap hex -> chosen capacity (kg) and refill (cycles) of the harvestable point of interest spawned there.</summary>
        private static readonly Dictionary<AxialI, KeyValuePair<float?, float?>> pendingPoiConfig = new Dictionary<AxialI, KeyValuePair<float?, float?>>();

        private static ProcGenGame.Cluster loadingCluster;
        private static bool tearOpenerWanted;

        public static ColonySetup LastStarted { get; private set; }

        /// <summary>The last start did not reach a new colony (generation failed or was left).</summary>
        public static bool LastStartFailed { get; private set; }

        /// <summary>The game's error text when the last start's generation reported one; null otherwise.</summary>
        public static string LastFailure { get; private set; }

        public static Func<bool> Active = () => false;

        // ------------------------------------------------------------------------------------------------
        // Start
        // ------------------------------------------------------------------------------------------------

        public static void Start(ColonySetup setup)
        {
            setup = setup.Clone();
            ColonyReader.Refresh(setup);
            WriteSettings(setup);
            Arm(setup);
            LastStarted = setup.Clone();
            LastStartFailed = true;
            LastFailure = null;
            GameObject parent = MainMenu.Instance != null && MainMenu.Instance.transform.parent != null
                ? MainMenu.Instance.transform.parent.gameObject
                : FrontEndManager.Instance != null ? FrontEndManager.Instance.gameObject : null;
            Log.Info("NewColony: starting " + setup.ClusterId + " seed " + setup.Seed + " (" + setup.Asteroids.Count + " asteroids, radius " + setup.Radius +
                ", " + setup.Pois.Count + " points of interest, star " + (Space.SpaceSun.InSetup(setup) ? setup.Space.Star.ToString() : "none") + ")" + (armed != null ? "" : ", as the game makes it") + ".");
            Util.KInstantiateUI(ScreenPrefabs.Instance.WorldGenScreen.gameObject, parent, force_active: true);
        }

        public static void UseGameScreens()
        {
            Disarm();
            // The game's own flow from here: a later failure there is not ours to report.
            LastStartFailed = false;
            LastFailure = null;
            MainMenu menu = MainMenu.Instance;
            NewGameFlow flow = menu != null ? menu.GetComponent<NewGameFlow>() : null;
            if (flow != null)
            {
                ProcGenGame.WorldGen.WaitForPendingLoadSettings();
                flow.BeginFlow();
            }
        }

        /// <summary>Writes cluster, seed, settings, stories and mixing into CustomGameSettings, as the game's screens would on Launch.</summary>
        public static void WriteSettings(ColonySetup setup)
        {
            CustomGameSettings settings = CustomGameSettings.Instance;
            if (settings == null)
            {
                return;
            }
            ColonyCatalog.EnsureClusterLevels();
            settings.SetQualitySetting(CustomGameSettingConfigs.ClusterLayout, setup.ClusterId);
            settings.SetQualitySetting(CustomGameSettingConfigs.WorldgenSeed, setup.Seed.ToString());
            ClusterLayout layout = ColonyCatalog.Layout(setup.ClusterId);
            foreach (KeyValuePair<string, string> entry in setup.GameSettings)
            {
                if (settings.QualitySettings.TryGetValue(entry.Key, out SettingConfig config) && entry.Value != null)
                {
                    settings.SetQualitySetting(config, entry.Value);
                }
            }
            if (setup.RemoveDemolior && layout?.clusterTags != null && layout.clusterTags.Contains(ColonyCatalog.DemoliorImperativeTag))
            {
                settings.SetQualitySetting(CustomGameSettingConfigs.DemoliorDifficulty, "Off");
            }
            foreach (KeyValuePair<string, SettingConfig> entry in settings.StorySettings)
            {
                settings.SetStorySetting(entry.Value, setup.Stories.Contains(entry.Key));
            }
            foreach (KeyValuePair<string, string> entry in setup.Mixing)
            {
                if (settings.MixingSettings.TryGetValue(entry.Key, out SettingConfig config) && entry.Value != null)
                {
                    settings.SetMixingSetting(config, entry.Value);
                }
            }
            settings.RemoveInvalidMixingSettings();
        }

        /// <summary>Arms the generation patches, unless the setup is exactly what the game makes anyway.</summary>
        private static void Arm(ColonySetup setup)
        {
            pendingFixedTraits.Clear();
            pendingPoiConfig.Clear();
            armedPlacements = null;
            tearOpenerWanted = false;
            if (IsGameDefault(setup))
            {
                armed = null;
                return;
            }
            List<WorldPlacement> slots = ColonyStarmap.BasePlacements(setup);
            List<WorldPlacement> placements = ColonyStarmap.Placements(setup, setup.Radius);
            // Remix data travels with a slot only while it still holds the remixed world.
            for (int i = 0; i < placements.Count; i++)
            {
                AsteroidSetup asteroid = setup.Asteroids[i];
                if (asteroid.Source >= 0 && asteroid.Source < slots.Count && slots[asteroid.Source].world == asteroid.World
                    && slots[asteroid.Source].worldMixing.mixingWasApplied)
                {
                    placements[i].worldMixing = SerializingCloner.Copy(slots[asteroid.Source].worldMixing);
                    placements[i].worldMixing.mixingWasApplied = true;
                    placements[i].worldMixing.previousWorld = slots[asteroid.Source].worldMixing.previousWorld;
                }
            }
            armedPlacements = placements;
            for (int i = 0; i < setup.Asteroids.Count; i++)
            {
                tearOpenerWanted |= ColonyLandmarks.Effective(setup, i).Contains(ColonyLandmarks.TearOpener);
            }
            armed = setup;
            Log.Info("NewColony: armed for " + setup.ClusterId + " seed " + setup.Seed + ".");
        }

        public static void Disarm()
        {
            armed = null;
            armedPlacements = null;
        }

        /// <summary>True when nothing about the cluster differs from what the game generates for this seed (settings are written either way).</summary>
        private static bool IsGameDefault(ColonySetup setup)
        {
            ClusterLayout layout = ColonyCatalog.Layout(setup.ClusterId);
            if (layout == null || setup.Radius != Math.Max(1, layout.numRings) || setup.RemovedPois.Count > 0
                || setup.RemoveGeothermal || setup.RemoveDemolior || setup.Asteroids.Count != layout.worldPlacements.Count
                || Space.SpaceSun.InSetup(setup))
            {
                return false;
            }
            for (int i = 0; i < setup.Asteroids.Count; i++)
            {
                AsteroidSetup a = setup.Asteroids[i];
                if (a.Source != i || a.WorldChosen || a.Pinned || a.TraitsChosen || a.Seasons != null || a.Sunlight != null || a.Radiation != null
                    || a.NorthernLights != null || a.SizePercent != 100 || !a.Geysers.IsEmpty || a.Landmarks != null || a.IsStart != (i == layout.startWorldIndex))
                {
                    return false;
                }
            }
            foreach (PoiSetup poi in setup.Pois)
            {
                if (poi.Source < 0 || poi.Pinned || poi.TypeChosen || poi.CapacityKg != null || poi.RefillCycles != null)
                {
                    return false;
                }
            }
            return true;
        }

        private static ColonySetup ArmedFor(string clusterId)
        {
            ColonySetup setup = armed;
            return setup != null && clusterId != null && setup.ClusterId == clusterId && Active() ? setup : null;
        }

        // ------------------------------------------------------------------------------------------------
        // Patch bodies (called by NewColonyFeature)
        // ------------------------------------------------------------------------------------------------

        /// <summary>Prefix: hands the game the setup's layout. False = skip the original.</summary>
        public static bool DoWorldMixing(ClusterLayout layout, int seed, bool isRunningWorldgenDebug, ref MutatedClusterLayout result)
        {
            ColonySetup setup = ArmedFor(layout?.filePath);
            List<WorldPlacement> placements = armedPlacements;
            if (setup == null || placements == null || isRunningWorldgenDebug || seed != setup.Seed || ColonyCatalog.Layout(layout.filePath) != layout)
            {
                return true;
            }
            ClusterLayout copy = SerializingCloner.Copy(layout);
            copy.worldPlacements = placements;
            copy.startWorldIndex = setup.StartIndex;
            copy.numRings = setup.Radius;
            MutatedClusterLayout mutated = new MutatedClusterLayout(copy);
            // The deep copy drops the remix flags ([NonSerialized]); put them back.
            for (int i = 0; i < placements.Count; i++)
            {
                mutated.layout.worldPlacements[i].worldMixing.mixingWasApplied = placements[i].worldMixing.mixingWasApplied;
                mutated.layout.worldPlacements[i].worldMixing.previousWorld = placements[i].worldMixing.previousWorld;
            }
            armedPlacements = mutated.layout.worldPlacements;
            result = mutated;
            Log.Info("NewColony: generating " + layout.filePath + " from the setup: " + placements.Count + " asteroids, start #" + copy.startWorldIndex + ", radius " + copy.numRings + ".");
            return false;
        }

        /// <summary>Prefix of WorldGen(WorldPlacement, int, List, List, bool): the chosen world traits.</summary>
        public static void WorldGenCtor(WorldPlacement world, ref List<string> chosenWorldTraits)
        {
            ColonySetup setup = armed;
            List<WorldPlacement> placements = armedPlacements;
            if (setup == null || placements == null || !Active())
            {
                return;
            }
            int index = placements.IndexOf(world);
            if (index < 0 || index >= setup.Asteroids.Count || !setup.Asteroids[index].TraitsChosen)
            {
                return;
            }
            List<string> traits = new List<string>();
            foreach (string id in setup.Asteroids[index].Traits)
            {
                if (SettingsCache.GetCachedWorldTrait(id, assertMissingTrait: false) != null)
                {
                    traits.Add(id);
                }
            }
            chosenWorldTraits = traits;
            Log.Info("NewColony: world #" + index + " " + world.world + " traits [" + string.Join(", ", traits.ToArray()) + "].");
        }

        /// <summary>First postfix of the Cluster constructor: per-world edits on the generation's world copies.</summary>
        public static void ClusterCreated(ProcGenGame.Cluster cluster)
        {
            pendingFixedTraits.Clear();
            ColonySetup setup = ArmedFor(cluster?.Id);
            if (setup == null || armedPlacements == null || cluster.worlds.Count != setup.Asteroids.Count)
            {
                if (setup != null)
                {
                    Log.Warn("NewColony: the cluster being generated does not match the setup (" + cluster?.worlds.Count + " worlds); per-asteroid choices are not applied.");
                }
                return;
            }
            ClusterLayout original = ColonyCatalog.Layout(setup.ClusterId);
            bool demoliorImperative = original?.clusterTags != null && original.clusterTags.Contains(ColonyCatalog.DemoliorImperativeTag);
            for (int i = 0; i < cluster.worlds.Count; i++)
            {
                World world = cluster.worlds[i]?.Settings?.world;
                World cached = ColonyCatalog.WorldData(world?.filePath);
                if (world == null || cached == null)
                {
                    continue;
                }
                AsteroidSetup asteroid = setup.Asteroids[i];
                if (asteroid.Seasons != null)
                {
                    bool impactor = world.seasons.Contains(ColonyCatalog.SeasonLargeImpactor);
                    List<string> seasons = new List<string>(asteroid.Seasons);
                    if (impactor && !seasons.Contains(ColonyCatalog.SeasonLargeImpactor))
                    {
                        // Demolior is its own row (story / set-piece), not a meteor shower choice.
                        seasons.Add(ColonyCatalog.SeasonLargeImpactor);
                    }
                    world.ReplaceSeasons(seasons);
                }
                if (Space.SpaceSun.InSetup(setup))
                {
                    // The sun: the distance decides light and radiation, written into the world so the colony keeps them.
                    float u = Space.SpaceRules.AreaShare(asteroid.Hex, setup.Radius);
                    SetFixed(world, ColonyCatalog.SunlightCategory, Space.SpaceRules.SunlightTrait(Space.SpaceRules.LuxIndex(u, setup.Space.Star)));
                    SetFixed(world, ColonyCatalog.RadiationCategory, Space.SpaceRules.RadiationTrait(Space.SpaceRules.RadIndex(u, setup.Space.Star)));
                }
                else
                {
                    SetFixed(world, ColonyCatalog.SunlightCategory, asteroid.Sunlight);
                    SetFixed(world, ColonyCatalog.RadiationCategory, asteroid.Radiation);
                }
                SetFixed(world, ColonyCatalog.NorthernLightsCategory, asteroid.NorthernLights);
                if (setup.RemoveGeothermal)
                {
                    // In a Ceres cluster the Geothermal Heat Pump story trait (when its option is on) adds it back for the imperative.
                    world.worldTemplateRules.RemoveAll(r => r?.names != null && r.names.Exists(n => n != null && n.IndexOf(ColonyCatalog.GeothermalTemplateMarker, StringComparison.Ordinal) >= 0));
                }
                if (setup.RemoveDemolior && !demoliorImperative && world.seasons.Remove(ColonyCatalog.SeasonLargeImpactor))
                {
                    world.worldTemplateRules.RemoveAll(r => r?.names != null && r.names.Exists(n => n != null && n.IndexOf(ColonyCatalog.BlasterRuinsMarker, StringComparison.Ordinal) >= 0));
                    world.fixedTraits.RemoveAll(t => t != null && t.StartsWith("largeImpactorFragments", StringComparison.Ordinal));
                }
                ColonyGeysers.Apply(world, cached, asteroid, cluster.worlds[i].Settings.GetWorldTraitIDs() != null ? new List<string>(cluster.worlds[i].Settings.GetWorldTraitIDs()) : new List<string>());
            }
            ColonyLandmarks.Apply(cluster, setup);
            Resize(cluster, setup);
        }

        private static void SetFixed(World world, string category, string value)
        {
            if (value == null)
            {
                return;
            }
            world.fixedTraits.RemoveAll(t => t != null && t.StartsWith(category, StringComparison.Ordinal));
            world.fixedTraits.Add(value);
        }

        /// <summary>Sizes are read by the packing in InitializeWorlds, which already ran: resize, pack again, re-place every world.</summary>
        private static void Resize(ProcGenGame.Cluster cluster, ColonySetup setup)
        {
            bool resized = false;
            List<WorldPlacement> placements = cluster.clusterLayout.worldPlacements;
            for (int i = 0; i < cluster.worlds.Count; i++)
            {
                int percent = setup.Asteroids[i].SizePercent;
                World world = cluster.worlds[i].Settings.world;
                World cached = ColonyCatalog.WorldData(world.filePath);
                if (percent == 100 || cached == null)
                {
                    continue;
                }
                Vector2I size = new Vector2I(Math.Max(32, Mathf.RoundToInt(cached.worldsize.x * percent / 100f)), Math.Max(32, Mathf.RoundToInt(cached.worldsize.y * percent / 100f)));
                world.worldsize = size;
                placements[i].SetSize(size);
                resized = true;
                Log.Info("NewColony: world #" + i + " " + world.filePath + " size " + size.x + "x" + size.y + " (" + percent + "%).");
            }
            if (!resized)
            {
                return;
            }
            cluster.size = BestFit.BestFitWorlds(placements);
            for (int i = 0; i < cluster.worlds.Count; i++)
            {
                ProcGenGame.WorldGen worldGen = cluster.worlds[i];
                Vector2I size = worldGen.Settings.world.worldsize;
                worldGen.SetWorldSize(size.x, size.y);
                worldGen.SetPosition(new Vector2I(placements[i].x, placements[i].y));
                worldGen.SetHiddenYOffset(Math.Min(worldGen.Settings.world.hiddenY, Math.Max(0, size.y - 1)));
            }
        }

        /// <summary>Last postfix of the Cluster constructor: remember fixed traits that differ from the world file (also those a story trait added).</summary>
        public static void ClusterCreatedLast(ProcGenGame.Cluster cluster)
        {
            for (int i = 0; i < cluster.worlds.Count; i++)
            {
                World world = cluster.worlds[i]?.Settings?.world;
                World cached = ColonyCatalog.WorldData(world?.filePath);
                if (world != null && cached != null && !SameSet(world.fixedTraits, cached.fixedTraits))
                {
                    pendingFixedTraits[i] = new List<string>(world.fixedTraits);
                    Log.Info("NewColony: world #" + i + " " + world.filePath + " fixed traits [" + string.Join(", ", world.fixedTraits.ToArray()) + "].");
                }
            }
        }

        private static bool SameSet(List<string> a, List<string> b)
        {
            if (a == null || b == null)
            {
                return a == b;
            }
            return a.Count == b.Count && a.TrueForAll(b.Contains);
        }

        /// <summary>Prefix of Cluster.AssignClusterLocations (worldgen thread): every object on its setup hex. False = skip the original.</summary>
        public static bool AssignClusterLocations(ProcGenGame.Cluster cluster, ref bool result)
        {
            ColonySetup setup = ArmedFor(cluster?.Id);
            if (setup == null || armedPlacements == null || cluster.worlds.Count != setup.Asteroids.Count)
            {
                return true;
            }
            int radius = cluster.numRings;
            HashSet<HexPos> taken = new HashSet<HexPos>();
            foreach (AsteroidSetup asteroid in setup.Asteroids)
            {
                if (!ColonyStarmap.OnMap(asteroid.Hex, radius) || !taken.Add(asteroid.Hex))
                {
                    Log.Warn("NewColony: asteroid " + asteroid.World + " has no valid hex " + asteroid.Hex + "; the game places the starmap itself.");
                    return true;
                }
            }
            for (int i = 0; i < cluster.worlds.Count; i++)
            {
                cluster.worlds[i].SetClusterLocation(ColonyStarmap.ToAxial(setup.Asteroids[i].Hex));
            }
            cluster.poiPlacements.Clear();
            lock (pendingPoiConfig)
            {
                pendingPoiConfig.Clear();
                if (DlcManager.FeatureClusterSpaceEnabled())
                {
                    foreach (PoiSetup poi in setup.Pois)
                    {
                        if (string.IsNullOrEmpty(poi.Type) || !ColonyStarmap.OnMap(poi.Hex, radius) || !taken.Add(poi.Hex))
                        {
                            Log.Warn("NewColony: point of interest " + poi.Type + " at " + poi.Hex + " left out (no valid free hex).");
                            continue;
                        }
                        AxialI hex = ColonyStarmap.ToAxial(poi.Hex);
                        cluster.poiPlacements[hex] = poi.Type;
                        if (poi.CapacityKg != null || poi.RefillCycles != null)
                        {
                            pendingPoiConfig[hex] = new KeyValuePair<float?, float?>(poi.CapacityKg, poi.RefillCycles);
                        }
                    }
                }
            }
            Log.Info("NewColony: starmap placed from the setup: " + cluster.worlds.Count + " asteroids, " + cluster.poiPlacements.Count + " points of interest, radius " + radius + ".");
            result = true;
            return false;
        }

        /// <summary>Prefix of ClusterManager.OnWorldGenComplete: the new colony's cluster, to find each world's index.</summary>
        public static void WorldGenComplete(ProcGenGame.Cluster clusterLayout)
        {
            loadingCluster = clusterLayout;
        }

        /// <summary>Prefix of WorldContainer.SetWorldDetails: the world's fixed traits as generated (the save only names the world).</summary>
        public static void SetWorldDetails(ProcGenGame.WorldGen world)
        {
            World settings = world?.Settings?.world;
            if (settings == null || pendingFixedTraits.Count == 0 || loadingCluster == null)
            {
                return;
            }
            int index = loadingCluster.worlds.IndexOf(world);
            if (index < 0 || !pendingFixedTraits.TryGetValue(index, out List<string> traits))
            {
                return;
            }
            pendingFixedTraits.Remove(index);
            settings.fixedTraits.Clear();
            settings.fixedTraits.AddRange(traits);
        }

        /// <summary>Postfix of HarvestablePOIConfigurator.MakeConfiguration: chosen capacity and refill of the field at this hex.</summary>
        public static void MakeConfiguration(HarvestablePOIConfigurator configurator, HarvestablePOIConfigurator.HarvestablePOIInstanceConfiguration configuration)
        {
            if (configuration == null || configurator == null || pendingPoiConfig.Count == 0)
            {
                return;
            }
            ClusterGridEntity entity = configurator.GetComponent<ClusterGridEntity>();
            if (entity == null)
            {
                return;
            }
            KeyValuePair<float?, float?> chosen;
            lock (pendingPoiConfig)
            {
                if (!pendingPoiConfig.TryGetValue(entity.Location, out chosen))
                {
                    return;
                }
                pendingPoiConfig.Remove(entity.Location);
            }
            HarvestablePOIConfigurator.HarvestablePOIType type = ColonyCatalog.FindHarvestableType(configuration.typeId);
            if (type == null)
            {
                return;
            }
            // The game maps a 0..1 roll onto the type's range (MathUtil.ReRange); rolls outside 0..1 extrapolate.
            if (chosen.Key != null && type.poiCapacityMax != type.poiCapacityMin)
            {
                configuration.capacityRoll = (chosen.Key.Value - type.poiCapacityMin) / (type.poiCapacityMax - type.poiCapacityMin);
            }
            if (chosen.Value != null && type.poiRechargeMax != type.poiRechargeMin)
            {
                configuration.rechargeRoll = (chosen.Value.Value * 600f - type.poiRechargeMin) / (type.poiRechargeMax - type.poiRechargeMin);
            }
        }

        /// <summary>Postfix of LargeImpactorEvent.GetImpactTime: a number of cycles the game's five levels cannot hold.</summary>
        public static void ImpactTime(ref float result)
        {
            CustomGameSettings settings = CustomGameSettings.Instance;
            if (settings == null)
            {
                return;
            }
            ClusterLayout layout = settings.GetCurrentClusterLayout();
            if (layout?.clusterTags != null && layout.clusterTags.Contains(ColonyCatalog.DemoliorImminentTag))
            {
                return;
            }
            if (!settings.CurrentQualityLevelsBySetting.TryGetValue(CustomGameSettingConfigs.DemoliorDifficulty.id, out string level)
                || level == null || !level.StartsWith(ColonyReader.DemoliorCustomPrefix, StringComparison.Ordinal))
            {
                return;
            }
            int cycles = ColonyReader.DemoliorCycles(level);
            if (cycles > 0)
            {
                result = cycles * 600f;
            }
        }

        /// <summary>The new colony exists: the start succeeded. Tell the player about a Temporal Tear Opener that found no room.</summary>
        public static void ColonySpawned()
        {
            ColonySetup setup = armed;
            bool checkTear = setup != null && tearOpenerWanted;
            if (SaveLoader.Instance == null || SaveLoader.Instance.loadedFromSave)
            {
                return;
            }
            if (setup != null && Space.SpaceSun.InSetup(setup))
            {
                Space.SpaceColonyData.Create(setup);
                Space.SpaceSun.Refresh();
            }
            LastStartFailed = false;
            Disarm();
            loadingCluster = null;
            pendingFixedTraits.Clear();
            if (!checkTear || GameScheduler.Instance == null)
            {
                return;
            }
            GameScheduler.Instance.Schedule("GravitasToolkit.NewColony.TearOpener", 3f, _ =>
            {
                try
                {
                    WorldGenSpawner spawner = SaveGame.Instance != null ? SaveGame.Instance.GetComponent<WorldGenSpawner>() : null;
                    if (spawner == null || spawner.GetSpawnablesWithTag(true, new Tag(TemporalTearOpenerConfig.ID)).Count > 0
                        || NotificationManager.Instance == null)
                    {
                        return;
                    }
                    NotificationManager.Instance.AddNotification(new Notification(ColonyText.TearOpenerNotPlacedTitle, NotificationType.BadMinor,
                        (notifications, data) => ColonyText.TearOpenerNotPlacedTooltip, expires: false, clear_on_click: true, show_dismiss_button: true));
                }
                catch (Exception e)
                {
                    Log.WarnOnce("NewColony.TearOpenerCheck", e);
                }
            });
        }

        /// <summary>Postfix of OfflineWorldGen.OnError (worldgen thread): keeps the game's reason for the window's message band.</summary>
        public static void GenerationError(string text, Exception exception)
        {
            if (!LastStartFailed || LastStarted == null || LastFailure != null)
            {
                return;
            }
            // The game's text is several lines (a header, the seed code, the reason); the band has one line: the last
            // paragraph, and the exception's message when the game passed one.
            string reason = null;
            if (!string.IsNullOrEmpty(text))
            {
                string[] parts = text.Split(ParagraphBreak, StringSplitOptions.RemoveEmptyEntries);
                reason = parts.Length > 0 ? parts[parts.Length - 1] : text;
            }
            if (!string.IsNullOrEmpty(exception?.Message))
            {
                reason = string.IsNullOrEmpty(reason) ? exception.Message : reason + " (" + exception.Message.TrimEnd('.') + ")";
            }
            LastFailure = string.IsNullOrEmpty(reason)
                ? ColonyText.GenerationFailedNoReason
                : string.Join(" ", reason.Split(new[] { ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries));
        }

        /// <summary>Back at the main menu: nothing stays armed (a later start through the game's screens is the game's own).</summary>
        public static void MainMenuShown()
        {
            Disarm();
            loadingCluster = null;
        }

        // ------------------------------------------------------------------------------------------------
        // Compatibility for the scenario story traits (Geothermal Heat Pump, Demolior)
        // ------------------------------------------------------------------------------------------------

        /// <summary>The armed setup for this cluster id, or null (the scenario traits then use the cluster's own data).</summary>
        public static ColonySetup ArmedSetup(string clusterId) => ArmedFor(clusterId);
    }
}
