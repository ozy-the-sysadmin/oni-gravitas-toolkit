using System;
using System.Collections.Generic;
using Database;
using Klei.AI;
using Klei.CustomSettings;
using ProcGen;

namespace GravitasToolkit.Features.NewColony
{
    using World = ProcGen.World;

    /// <summary>
    /// Technical limits of a setup. Nothing here is about balance (any scenario is allowed);
    /// each line says what will fail, break or be lost. Errors: generation would fail or the colony would
    /// break. Warnings: it may fail (warn and try), or something is silently lost or unreachable.
    /// </summary>
    internal static class ColonyValidation
    {
        private const int SmallWorldArea = 20000;
        private const int SafeMinPercent = 80;
        private const int SafeMinPercentSmall = 90;
        private const int CoarsePercent = 130;

        private delegate void Adder(ProblemSeverity severity, string code, string text, int asteroid, int poi, string detail);

        private static string MissingDetail(string path)
        {
            switch (Space.SpaceRules.ShortName(path))
            {
                case "WaterMoonlet": return Space.SpaceText.MissingWater;
                case "NiobiumMoonlet": return Space.SpaceText.MissingNiobium;
                case "MarshyMoonlet": return Space.SpaceText.MissingMarshy;
                default: return Space.SpaceText.MissingTundra;
            }
        }

        public static List<SetupProblem> Validate(ColonySetup setup)
        {
            List<SetupProblem> problems = new List<SetupProblem>();
            void Add(ProblemSeverity severity, string code, string text, int asteroid = -1, int poi = -1, string detail = null) =>
                problems.Add(new SetupProblem { Severity = severity, Code = code, Text = text, Asteroid = asteroid, Poi = poi, Detail = detail });

            ClusterLayout layout = ColonyCatalog.Layout(setup.ClusterId);
            if (layout == null || !DlcManager.IsCorrectDlcSubscribed(layout))
            {
                Add(ProblemSeverity.Error, "NoCluster", string.Format(ColonyText.NoClusterFormat, setup.ClusterId));
                return problems;
            }
            HashSet<string> dlcs = ColonyCatalog.ColonyDlcs(setup);
            bool spacedOut = ColonyCatalog.SpacedOut;

            // Composition
            int start = setup.StartIndex;
            if (start < 0)
            {
                Add(ProblemSeverity.Error, "NoStart", ColonyText.NoStart);
            }
            if (setup.Asteroids.Count > ColonyCatalog.MaxAsteroids)
            {
                Add(ProblemSeverity.Error, "TooMany", string.Format(ColonyText.TooManyAsteroidsFormat, ColonyCatalog.MaxAsteroids), detail: ColonyText.TooManyAsteroidsDetail);
            }
            if (!spacedOut && setup.Asteroids.Count > 1)
            {
                Add(ProblemSeverity.Error, "NoStarmap", ColonyText.NoSpacedOutStarmap, detail: ColonyText.NoSpacedOutStarmapDetail);
            }
            for (int i = 0; i < setup.Asteroids.Count; i++)
            {
                AsteroidSetup asteroid = setup.Asteroids[i];
                World world = ColonyCatalog.WorldData(asteroid.World);
                string name = ColonyCatalog.WorldName(asteroid.World);
                if (world == null)
                {
                    Add(ProblemSeverity.Error, "WorldMissing", string.Format(ColonyText.WorldMissingFormat, asteroid.World), i);
                    continue;
                }
                string dlc = ColonyCatalog.DlcReason(world, dlcs);
                if (dlc != null)
                {
                    Add(ProblemSeverity.Error, "WorldDlc", string.Format(ColonyText.WorldDlcFormat, name, dlc), i);
                }
                if (asteroid.IsStart && !ColonyCatalog.IsStartWorld(asteroid.World))
                {
                    Add(ProblemSeverity.Error, "StartWorld", string.Format(ColonyText.StartNotStartWorldFormat, name), i, detail: ColonyText.StartNotStartWorldDetail);
                }
                ValidateAsteroid(setup, i, world, name, dlcs, Add);
            }

            // Starmap
            if (spacedOut)
            {
                ValidateStarmap(setup, Add);
            }

            // Landmarks and the cluster's goals
            ValidateLandmarks(setup, layout, spacedOut, Add);

            // The sun: required worlds (warnings with an Add action), worlds placed against their climate
            if (Space.SpaceSun.InSetup(setup))
            {
                foreach (string path in Space.SpaceRules.MissingWorlds(setup))
                {
                    string name = ColonyCatalog.WorldName(path);
                    problems.Add(new SetupProblem
                    {
                        Severity = ProblemSeverity.Warning,
                        Code = "RequiredWorld",
                        Text = string.Format(Space.SpaceText.MissingWorldFormat, name),
                        Detail = MissingDetail(path) + " " + Space.SpaceText.RequiredList,
                        FixWorld = path,
                    });
                }
                for (int i = 0; i < setup.Asteroids.Count; i++)
                {
                    AsteroidSetup asteroid = setup.Asteroids[i];
                    if (Space.SpaceRules.AgainstClimate(asteroid.World, Space.SpaceRules.AreaShare(asteroid.Hex, setup.Radius), out bool cold))
                    {
                        Add(ProblemSeverity.Warning, "AgainstClimate", string.Format(cold ? Space.SpaceText.ColdNearFormat : Space.SpaceText.HotFarFormat,
                            ColonyCatalog.WorldName(asteroid.World)), i, detail: Space.SpaceText.ClimateDetail);
                    }
                }
            }

            // Sky variety: something rare in the last two rings
            if (Space.SkyVariety.OuterRingEmpty(setup))
            {
                Add(ProblemSeverity.Warning, "OuterRing", Space.SpaceFieldsText.OuterRingEmpty, detail: Space.SpaceFieldsText.OuterRingDetail);
            }

            // Mixing
            foreach (string id in ColonyStarmap.MixingShortfall(setup))
            {
                SettingConfig config = null;
                CustomGameSettings.Instance?.MixingSettings.TryGetValue(id, out config);
                Add(ProblemSeverity.Warning, "MixingShortfall", string.Format(ColonyText.MixingShortfallFormat, config?.label ?? id), detail: ColonyText.MixingShortfallDetail);
            }

            // Stories
            int stories = 0;
            foreach (StoryInfo story in ColonyCatalog.Stories(setup))
            {
                if (!setup.Stories.Contains(story.Id))
                {
                    continue;
                }
                stories++;
                if (story.Unavailable != null)
                {
                    Add(ProblemSeverity.Info, "StoryUnavailable", string.Format(ColonyText.StoryUnavailableFormat, story.Name, story.Unavailable));
                }
            }
            if (stories > 5)
            {
                Add(ProblemSeverity.Info, "StoriesUnstable", ColonyText.StoriesUnstable, detail: ColonyText.StoriesUnstableDetail);
            }
            return problems;
        }

        private static void ValidateAsteroid(ColonySetup setup, int i, World world, string name, HashSet<string> dlcs, Adder add)
        {
            AsteroidSetup asteroid = setup.Asteroids[i];
            if (asteroid.SizePercent != 100)
            {
                int area = world.worldsize.x * world.worldsize.y;
                int min = area < SmallWorldArea ? SafeMinPercentSmall : SafeMinPercent;
                if (asteroid.SizePercent < min)
                {
                    add(ProblemSeverity.Warning, "SizeSmall", string.Format(ColonyText.SizeSmallFormat, name, asteroid.SizePercent), i, -1, ColonyText.SizeSmallDetail);
                }
                else if (asteroid.SizePercent > CoarsePercent)
                {
                    add(ProblemSeverity.Info, "SizeLarge", string.Format(ColonyText.SizeLargeFormat, name, asteroid.SizePercent), i, -1, ColonyText.SizeLargeDetail);
                }
                if (ColonyCatalog.WorldInfo(asteroid.World)?.FixedLayout == true)
                {
                    add(ProblemSeverity.Warning, "SizeFixed", string.Format(ColonyText.SizeFixedFormat, name), i, -1, ColonyText.SizeFixedDetail);
                }
            }
            if (asteroid.TraitsChosen)
            {
                foreach (string trait in asteroid.Traits)
                {
                    if (SettingsCache.GetCachedWorldTrait(trait, assertMissingTrait: false) == null)
                    {
                        add(ProblemSeverity.Error, "TraitMissing", string.Format(ColonyText.TraitMissingFormat, name, trait), i, -1, null);
                    }
                }
            }
            if (asteroid.Seasons != null)
            {
                foreach (string id in asteroid.Seasons)
                {
                    GameplaySeason season = Db.Get().GameplaySeasons.TryGet(id);
                    if (season == null || ColonyCatalog.DlcReason(season, dlcs) != null)
                    {
                        add(ProblemSeverity.Error, "SeasonMissing", string.Format(ColonyText.SeasonMissingFormat, name, id), i, -1, null);
                    }
                }
            }
            if (!asteroid.Geysers.IsEmpty && ColonyGeysers.Summary(setup, i).MayNotFit)
            {
                add(ProblemSeverity.Info, "GeysersMayNotFit", string.Format(ColonyText.GeysersMayNotFitFormat, name), i, -1, ColonyText.GeysersMayNotFitDetail);
            }
            if (asteroid.OutsideOwnRings)
            {
                add(ProblemSeverity.Info, "OutsideRings", string.Format(ColonyText.OutsideRingsFormat, name), i, -1, ColonyText.OutsideRingsDetail);
            }
        }

        private static void ValidateStarmap(ColonySetup setup, Adder add)
        {
            int objects = setup.Asteroids.Count + setup.Pois.Count;
            int hexes = ColonyStarmap.HexCount(setup.Radius);
            if (objects > hexes)
            {
                add(ProblemSeverity.Error, "TooFewHexes", string.Format(ColonyText.TooFewHexesFormat, setup.Radius), -1, -1, string.Format(ColonyText.TooFewHexesDetailFormat, hexes, objects));
            }
            Dictionary<HexPos, string> owners = new Dictionary<HexPos, string>();
            Dictionary<HexPos, int> asteroidAt = new Dictionary<HexPos, int>();
            for (int i = 0; i < setup.Asteroids.Count; i++)
            {
                AsteroidSetup asteroid = setup.Asteroids[i];
                string name = ColonyCatalog.WorldName(asteroid.World);
                if (!ColonyStarmap.OnMap(asteroid.Hex, setup.Radius))
                {
                    add(ProblemSeverity.Error, "OffMap", string.Format(ColonyText.OffMapFormat, name), i, -1, null);
                }
                if (owners.TryGetValue(asteroid.Hex, out string other))
                {
                    add(ProblemSeverity.Error, "HexTaken", string.Format(ColonyText.HexTakenFormat, other, name), i, -1, null);
                }
                else
                {
                    owners[asteroid.Hex] = name;
                    asteroidAt[asteroid.Hex] = i;
                }
            }
            for (int p = 0; p < setup.Pois.Count; p++)
            {
                PoiSetup poi = setup.Pois[p];
                PoiTypeInfo type = ColonyCatalog.PoiType(poi.Type);
                string name = type?.Name ?? poi.Type;
                if (type == null)
                {
                    add(ProblemSeverity.Error, "PoiMissing", string.Format(ColonyText.PoiTypeMissingFormat, poi.Type), -1, p, null);
                }
                if (!ColonyStarmap.OnMap(poi.Hex, setup.Radius))
                {
                    add(ProblemSeverity.Error, "OffMap", string.Format(ColonyText.OffMapFormat, name), -1, p, null);
                }
                if (asteroidAt.TryGetValue(poi.Hex, out int under))
                {
                    add(ProblemSeverity.Error, "PoiOnAsteroid", string.Format(ColonyText.PoiOnAsteroidFormat, name, ColonyCatalog.WorldName(setup.Asteroids[under].World)), -1, p, ColonyText.PoiOnAsteroidDetail);
                }
                else if (owners.TryGetValue(poi.Hex, out string other))
                {
                    add(ProblemSeverity.Error, "HexTaken", string.Format(ColonyText.HexTakenFormat, other, name), -1, p, null);
                }
                else
                {
                    owners[poi.Hex] = name;
                }
            }
        }

        private static void ValidateLandmarks(ColonySetup setup, ClusterLayout layout, bool spacedOut, Adder add)
        {
            int tears = 0;
            foreach (PoiSetup poi in setup.Pois)
            {
                if (poi.Type == ColonyCatalog.TearPrefab)
                {
                    tears++;
                }
            }
            int openers = 0;
            int farEnds = 0;
            for (int i = 0; i < setup.Asteroids.Count; i++)
            {
                foreach (string id in ColonyLandmarks.Effective(setup, i))
                {
                    string reason = ColonyLandmarks.Unavailable(setup, i, id);
                    if (reason != null)
                    {
                        add(ProblemSeverity.Error, "Landmark", string.Format(ColonyText.LandmarkFormat, LandmarkName(id), ColonyCatalog.WorldName(setup.Asteroids[i].World), reason), i, -1, null);
                    }
                    else if (!ColonyLandmarks.Native(setup, i).Contains(id))
                    {
                        // Moved landmarks: the teleporter must fit (a half pair would break the portal), the others are placed where room allows.
                        bool teleporter = id == ColonyLandmarks.Teleporter;
                        add(teleporter ? ProblemSeverity.Warning : ProblemSeverity.Info, teleporter ? "TeleporterMoved" : "LandmarkMoved",
                            string.Format(teleporter ? ColonyText.TeleporterMovedFormat : ColonyText.LandmarkMovedFormat, LandmarkName(id), ColonyCatalog.WorldName(setup.Asteroids[i].World)), i, -1,
                            teleporter ? ColonyText.TeleporterMovedDetail : ColonyText.LandmarkMovedDetail);
                    }
                    if (id == ColonyLandmarks.TearOpener)
                    {
                        openers++;
                    }
                    else if (id == ColonyLandmarks.Teleporter)
                    {
                        farEnds++;
                    }
                }
            }
            bool demolior = DemoliorComes(setup, layout);
            if (spacedOut)
            {
                if (tears == 0)
                {
                    // LargeImpactorEvent aims at the Tear's location: without a Tear the event throws.
                    add(demolior ? ProblemSeverity.Error : ProblemSeverity.Warning, demolior ? "NoTearDemolior" : "NoTear", demolior ? ColonyText.NoTearDemolior : ColonyText.NoTear, -1, -1,
                        demolior ? ColonyText.NoTearDemoliorDetail : ColonyText.NoTearDetail);
                }
                else if (tears > 1)
                {
                    add(ProblemSeverity.Info, "ExtraTears", ColonyText.ExtraTears, -1, -1, ColonyText.ExtraTearsDetail);
                }
                if (openers == 0 && tears > 0)
                {
                    add(ProblemSeverity.Warning, "NoTearOpener", ColonyText.NoTearOpener, -1, -1, ColonyText.NoTearOpenerDetail);
                }
                if (farEnds > 1)
                {
                    add(ProblemSeverity.Info, "ManyTeleporters", ColonyText.ManyTeleporters, -1, -1, ColonyText.ManyTeleportersDetail);
                }
                bool teleportersOn = !setup.GameSettings.TryGetValue(CustomGameSettingConfigs.Teleporters.id, out string level) || level != ColonyCatalog.Disabled;
                if (farEnds > 0 && !teleportersOn)
                {
                    add(ProblemSeverity.Info, "TeleporterOff", ColonyText.TeleporterOff, -1, -1, ColonyText.TeleporterOffDetail);
                }
            }
            List<string> tags = layout.clusterTags ?? new List<string>();
            int start = setup.StartIndex;
            bool minnowAdded = MinnowAdded(setup);
            // A ticked Minnow story trait puts the sites back where the start lost them.
            if (tags.Contains(ColonyCatalog.MinnowImperativeTag) && start >= 0 && !minnowAdded
                && !ColonyLandmarks.WorldHasMinnow(ColonyCatalog.WorldData(setup.Asteroids[start].World)))
            {
                add(ProblemSeverity.Warning, "MinnowLost", ColonyText.MinnowLost, start, -1, ColonyText.VictoryLost);
            }
            // Minnow's biomes go into the starting asteroid's biome remix slots, which some tiny starts do not have,
            // or else into the teleporter's asteroid's.
            if (minnowAdded && start >= 0 && MinnowBiomesAdded(setup).Count > 0
                && !MinnowStoryTrait.HasRemixSlots(ColonyCatalog.WorldData(setup.Asteroids[start].World))
                && !MinnowFitsTeleporterAsteroid(setup))
            {
                add(ProblemSeverity.Warning, "MinnowNoRoom", string.Format(ColonyText.MinnowNoRoomFormat, ColonyCatalog.WorldName(setup.Asteroids[start].World)), start, -1,
                    ColonyText.MinnowNoRoomDetail);
            }
            if (tags.Contains(ColonyCatalog.GeothermalImperativeTag))
            {
                // The Geothermal Heat Pump story trait puts the plant back wherever the cluster's victory needs it.
                if (setup.RemoveGeothermal)
                {
                    add(ProblemSeverity.Info, "GeothermalStays", ColonyText.GeothermalStaysFormat, -1, -1, ColonyText.GeothermalStaysDetail);
                }
            }
            if (tags.Contains(ColonyCatalog.DemoliorImperativeTag) && !demolior)
            {
                add(ProblemSeverity.Warning, "DemoliorImperative", ColonyText.DemoliorImperativeLost, -1, -1, ColonyText.VictoryLost);
            }
        }

        private static string LandmarkName(string id)
        {
            foreach (LandmarkInfo info in ColonyLandmarks.Infos())
            {
                if (info.Id == id)
                {
                    return info.Name;
                }
            }
            return id;
        }

        /// <summary>The Finding Minnow story trait will be offered: ticked, Aquatic content in the colony, and no asteroid brings Minnow already.</summary>
        public static bool MinnowAdded(ColonySetup setup)
        {
            return setup.Stories.Contains(MinnowStoryTrait.StoryId) && ColonyCatalog.ColonyDlcs(setup).Contains(DlcManager.DLC5_ID)
                && !ColonyLandmarks.SetupHasMinnow(setup);
        }

        /// <summary>An asteroid at the teleporter's far end has Minnow's biomes or remix slots for them.</summary>
        private static bool MinnowFitsTeleporterAsteroid(ColonySetup setup)
        {
            for (int i = 0; i < setup.Asteroids.Count; i++)
            {
                if (i == setup.StartIndex || !ColonyLandmarks.Effective(setup, i).Contains(ColonyLandmarks.Teleporter))
                {
                    continue;
                }
                World world = ColonyCatalog.WorldData(setup.Asteroids[i].World);
                return MinnowStoryTrait.HasRemixSlots(world) || MinnowStoryTrait.MissingZones(world).Count == 0;
            }
            return false;
        }

        /// <summary>The biomes the starting asteroid gets for Minnow (those it lacks), or an empty list.</summary>
        public static List<SubWorld.ZoneType> MinnowBiomesAdded(ColonySetup setup)
        {
            int start = setup.StartIndex;
            if (start < 0 || !MinnowAdded(setup))
            {
                return new List<SubWorld.ZoneType>();
            }
            return MinnowStoryTrait.MissingZones(ColonyCatalog.WorldData(setup.Asteroids[start].World));
        }

        /// <summary>Demolior will come: an asteroid or the cluster brings it and it is not left out, or its story is ticked; and the setting is not Off.</summary>
        public static bool DemoliorComes(ColonySetup setup, ClusterLayout layout)
        {
            if (!DlcManager.IsContentSubscribed(DlcManager.DLC4_ID))
            {
                return false;
            }
            bool brought = ColonyLandmarks.SetupHasDemolior(setup) && !setup.RemoveDemolior;
            bool ticked = setup.Stories.Contains(DemoliorStoryTrait.StoryId) && ColonyCatalog.ColonyDlcs(setup).Contains(DlcManager.DLC4_ID);
            bool off = setup.GameSettings.TryGetValue(CustomGameSettingConfigs.DemoliorDifficulty.id, out string level) && level == "Off"
                && layout?.clusterTags != null && layout.clusterTags.Contains(ColonyCatalog.DemoliorImperativeTag);
            return (brought || ticked) && !off;
        }
    }
}
