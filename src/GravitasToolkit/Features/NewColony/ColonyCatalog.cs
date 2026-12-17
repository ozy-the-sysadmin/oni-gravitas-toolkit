using System;
using System.Collections.Generic;
using System.Text;
using Database;
using Klei.AI;
using Klei.CustomSettings;
using ProcGen;
using GravitasToolkit.Core;
using TUNING;
using UnityEngine;

namespace GravitasToolkit.Features.NewColony
{
    using World = ProcGen.World;

    /// <summary>
    /// Read-only access to the game's new-game data: clusters, worlds, traits, seasons, settings, points of
    /// interest, geysers, stories. Only loaded content exists here (SettingsCache loads the files of
    /// subscribed content only), so nothing of an unowned DLC is ever offered. Main thread.
    /// </summary>
    internal static class ColonyCatalog
    {
        public const string SunlightCategory = "sunlight";
        public const string RadiationCategory = "cosmicRadiation";
        public const string NorthernLightsCategory = "northernLights";

        public const string GeothermalImperativeTag = "GeothermalImperative";
        public const string DemoliorImperativeTag = "DemoliorImperative";
        public const string DemoliorImminentTag = "DemoliorImminentImpact";
        public const string MinnowImperativeTag = "MinnowRecruitedAchievement";

        public const string SeasonLargeImpactor = "LargeImpactor";
        public const string GeothermalTemplateMarker = "poi/geothermal/";
        public const string BlasterRuinsMarker = "blaster_ruins";
        public const string MinnowTemplateMarker = "poi/imperative/minnowPOI";

        public const string TearPrefab = "TemporalTear";
        public const string ArtifactPrefix = "ArtifactSpacePOI_";
        public const string GeyserPrefix = "GeyserGeneric_";

        public const string Enabled = "Enabled";
        public const string Disabled = "Disabled";

        /// <summary>World ids are bytes and the game keeps room for rocket interiors (ClusterManager).</summary>
        public const int MaxAsteroids = 239;

        // ------------------------------------------------------------------------------------------------
        // Raw data
        // ------------------------------------------------------------------------------------------------

        public static ClusterLayout Layout(string id)
        {
            return id != null && SettingsCache.clusterLayouts.clusterCache.TryGetValue(id, out ClusterLayout layout) ? layout : null;
        }

        public static World WorldData(string path)
        {
            return path != null && SettingsCache.worlds.worldCache.TryGetValue(path, out World world) ? world : null;
        }

        public static bool SpacedOut => DlcManager.FeatureClusterSpaceEnabled();

        /// <summary>Clusters the player can pick (not editor-only, DLC subscribed).</summary>
        public static IEnumerable<ClusterLayout> AvailableLayouts()
        {
            foreach (ClusterLayout layout in SettingsCache.clusterLayouts.clusterCache.Values)
            {
                if (layout != null && layout.skip == ClusterLayout.Skip.Never && layout.worldPlacements != null
                    && layout.worldPlacements.Count > 0 && DlcManager.IsCorrectDlcSubscribed(layout))
                {
                    yield return layout;
                }
            }
        }

        public static string Str(string key, string fallback = "")
        {
            if (string.IsNullOrEmpty(key))
            {
                return fallback;
            }
            return Strings.TryGet(key, out StringEntry entry) ? entry.String : fallback;
        }

        /// <summary>Orders names as the player reads them: game names carry link markup whose ids sort differently.</summary>
        private static int CompareShown(string a, string b) =>
            string.Compare(UiText.Plain(a), UiText.Plain(b), StringComparison.CurrentCultureIgnoreCase);

        public static string WorldName(string path)
        {
            World world = WorldData(path);
            return world != null ? Str(world.name, path) : path ?? "?";
        }

        /// <summary>"cosmicRadiationVeryLow" -> "Very Low" (after the prefix), "ClusterIronShower" -> "Cluster Iron Shower".</summary>
        public static string Pretty(string id, string prefix = null)
        {
            if (string.IsNullOrEmpty(id))
            {
                return "";
            }
            if (prefix != null && id.StartsWith(prefix, StringComparison.Ordinal))
            {
                id = id.Substring(prefix.Length);
            }
            StringBuilder text = new StringBuilder(id.Length + 8);
            for (int i = 0; i < id.Length; i++)
            {
                char c = id[i];
                if (i > 0 && char.IsUpper(c) && !char.IsUpper(id[i - 1]))
                {
                    text.Append(' ');
                }
                text.Append(i == 0 ? char.ToUpperInvariant(c) : c);
            }
            return text.ToString();
        }

        // ------------------------------------------------------------------------------------------------
        // DLC of a colony
        // ------------------------------------------------------------------------------------------------

        /// <summary>The DLC a colony of this setup gets: the cluster's required DLC plus the enabled content packs (as SaveLoader decides).</summary>
        public static HashSet<string> ColonyDlcs(ColonySetup setup)
        {
            HashSet<string> dlcs = new HashSet<string> { "" };
            ClusterLayout layout = Layout(setup?.ClusterId);
            if (layout?.requiredDlcIds != null)
            {
                dlcs.UnionWith(layout.requiredDlcIds);
            }
            if (setup != null)
            {
                foreach (string id in EnabledContentPacks(setup))
                {
                    dlcs.Add(id);
                }
            }
            if (DlcManager.IsExpansion1Active())
            {
                dlcs.Add(DlcManager.EXPANSION1_ID);
            }
            return dlcs;
        }

        /// <summary>Content pack (DLC mixing) ids switched on in the setup, minus those the cluster requires anyway.</summary>
        public static List<string> EnabledContentPacks(ColonySetup setup)
        {
            List<string> ids = new List<string>();
            CustomGameSettings settings = CustomGameSettings.Instance;
            if (settings == null || setup == null)
            {
                return ids;
            }
            ClusterLayout layout = Layout(setup.ClusterId);
            foreach (KeyValuePair<string, SettingConfig> entry in settings.MixingSettings)
            {
                if (entry.Value is DlcMixingSettingConfig && DlcManager.IsContentSubscribed(entry.Key)
                    && setup.Mixing.TryGetValue(entry.Key, out string level) && level == Enabled
                    && (layout?.requiredDlcIds == null || Array.IndexOf(layout.requiredDlcIds, entry.Key) < 0))
                {
                    ids.Add(entry.Key);
                }
            }
            return ids;
        }

        /// <summary>Null when the content can be in this colony, else why not ("needs ... content in this colony").</summary>
        public static string DlcReason(IHasDlcRestrictions item, HashSet<string> colonyDlcs)
        {
            if (item == null)
            {
                return ColonyText.Missing;
            }
            if (!DlcManager.IsCorrectDlcSubscribed(item))
            {
                return ColonyText.NotInstalled;
            }
            string[] required = item.GetRequiredDlcIds();
            if (required != null)
            {
                foreach (string id in required)
                {
                    if (!string.IsNullOrEmpty(id) && !colonyDlcs.Contains(id))
                    {
                        return string.Format(ColonyText.NeedsContentFormat, DlcNames.Title(id));
                    }
                }
            }
            return null;
        }

        // ------------------------------------------------------------------------------------------------
        // Clusters and worlds
        // ------------------------------------------------------------------------------------------------

        public static ClusterInfo ClusterInfo(ClusterLayout layout)
        {
            if (layout == null)
            {
                return null;
            }
            ClusterInfo info = new ClusterInfo
            {
                Id = layout.filePath,
                Name = Str(layout.name, layout.filePath),
                Description = Str(layout.description),
                Category = (int)layout.clusterCategory,
                Radius = layout.numRings,
                MenuOrder = layout.menuOrder,
                Difficulty = layout.difficulty,
                StartWorld = layout.GetStartWorld(),
                FixedSeed = layout.fixedCoordinate,
            };
            foreach (WorldPlacement placement in layout.worldPlacements)
            {
                info.Worlds.Add(placement.world);
            }
            if (layout.clusterTags != null)
            {
                info.Tags.AddRange(layout.clusterTags);
            }
            if (layout.requiredDlcIds != null)
            {
                info.RequiredDlcs.AddRange(layout.requiredDlcIds);
            }
            return info;
        }

        private static readonly Dictionary<string, WorldInfo> worldInfos = new Dictionary<string, WorldInfo>();

        /// <summary>
        /// The ClusterLayout setting has no levels until the game's mode screen (or a save load) calls LoadClusters;
        /// any read or write of it before that throws inside ListSettingConfig.GetLevel.
        /// </summary>
        public static void EnsureClusterLevels()
        {
            if (CustomGameSettingConfigs.ClusterLayout.levels == null && CustomGameSettings.Instance != null)
            {
                CustomGameSettings.Instance.LoadClusters();
            }
        }

        public static void ClearCaches()
        {
            worldInfos.Clear();
            startWorlds = null;
            geyserTemplates.Clear();
            ColonyGeysers.ClearCaches();
        }

        public static WorldInfo WorldInfo(string path)
        {
            if (path == null)
            {
                return null;
            }
            if (worldInfos.TryGetValue(path, out WorldInfo cached))
            {
                return cached;
            }
            World world = WorldData(path);
            if (world == null)
            {
                return null;
            }
            WorldInfo info = new WorldInfo
            {
                Path = path,
                Name = Str(world.name, path),
                Description = Str(world.description),
                Icon = world.asteroidIcon ?? "",
                Width = world.worldsize.x,
                Height = world.worldsize.y,
                CanStart = IsStartWorld(path),
                HasStartLocation = !string.IsNullOrEmpty(world.startSubworldName),
                RollsTraits = !world.disableWorldTraits && world.worldTraitRules != null && world.worldTraitRules.Count > 0,
                FixedLayout = HasFixedPlacements(world),
                OwnSunlight = OwnFixed(world, SunlightCategory),
                OwnRadiation = OwnFixed(world, RadiationCategory),
                OwnNorthernLights = OwnFixed(world, NorthernLightsCategory),
            };
            string[] required = world.GetRequiredDlcIds();
            if (required != null)
            {
                info.RequiredDlcs.AddRange(required);
            }
            if (world.seasons != null)
            {
                info.OwnSeasons.AddRange(world.seasons);
            }
            info.OwnLandmarks.AddRange(ColonyLandmarks.OwnLandmarks(world));
            worldInfos[path] = info;
            return info;
        }

        private static bool HasFixedPlacements(World world)
        {
            if (world.worldTemplateRules == null)
            {
                return false;
            }
            foreach (World.TemplateSpawnRules rule in world.worldTemplateRules)
            {
                if (rule != null && rule.overridePlacement != Vector2I.minusone)
                {
                    return true;
                }
            }
            return false;
        }

        private static HashSet<string> startWorlds;

        /// <summary>Worlds that are a starting asteroid of some cluster (they bring the Printing Pod start).</summary>
        public static bool IsStartWorld(string path)
        {
            if (startWorlds == null)
            {
                startWorlds = new HashSet<string>();
                foreach (ClusterLayout layout in SettingsCache.clusterLayouts.clusterCache.Values)
                {
                    if (layout?.worldPlacements != null && layout.startWorldIndex >= 0 && layout.startWorldIndex < layout.worldPlacements.Count)
                    {
                        startWorlds.Add(layout.worldPlacements[layout.startWorldIndex].world);
                    }
                }
            }
            World world = WorldData(path);
            return world != null && startWorlds.Contains(path) && !string.IsNullOrEmpty(world.startingBaseTemplate)
                && !string.IsNullOrEmpty(world.startSubworldName);
        }

        /// <summary>Every world a cluster of the current mode places, plus the asteroid remix worlds; owned content only.</summary>
        public static List<string> AllWorldPaths()
        {
            HashSet<string> seen = new HashSet<string>();
            List<string> paths = new List<string>();
            foreach (ClusterLayout layout in AvailableLayouts())
            {
                foreach (WorldPlacement placement in layout.worldPlacements)
                {
                    if (WorldData(placement.world) != null && seen.Add(placement.world))
                    {
                        paths.Add(placement.world);
                    }
                }
            }
            foreach (WorldMixingSettings mixing in SettingsCache.worldMixingSettings.Values)
            {
                if (mixing?.world != null && WorldData(mixing.world) != null && DlcManager.IsCorrectDlcSubscribed(WorldData(mixing.world)) && seen.Add(mixing.world))
                {
                    paths.Add(mixing.world);
                }
            }
            paths.RemoveAll(p => !DlcManager.IsCorrectDlcSubscribed(WorldData(p)));
            paths.Sort((a, b) => CompareShown(WorldName(a), WorldName(b)));
            return paths;
        }

        // ------------------------------------------------------------------------------------------------
        // Fixed traits (light and radiation)
        // ------------------------------------------------------------------------------------------------

        public static readonly string[] SunlightLevels =
        {
            FIXEDTRAITS.SUNLIGHT.NAME.NONE, FIXEDTRAITS.SUNLIGHT.NAME.VERY_VERY_LOW, FIXEDTRAITS.SUNLIGHT.NAME.VERY_LOW,
            FIXEDTRAITS.SUNLIGHT.NAME.LOW, FIXEDTRAITS.SUNLIGHT.NAME.MED_LOW, FIXEDTRAITS.SUNLIGHT.NAME.MED,
            FIXEDTRAITS.SUNLIGHT.NAME.MED_HIGH, FIXEDTRAITS.SUNLIGHT.NAME.HIGH, FIXEDTRAITS.SUNLIGHT.NAME.VERY_HIGH,
            FIXEDTRAITS.SUNLIGHT.NAME.VERY_VERY_HIGH, FIXEDTRAITS.SUNLIGHT.NAME.VERY_VERY_VERY_HIGH,
        };

        private static readonly int[] SunlightValues =
        {
            FIXEDTRAITS.SUNLIGHT.NONE, FIXEDTRAITS.SUNLIGHT.VERY_VERY_LOW, FIXEDTRAITS.SUNLIGHT.VERY_LOW, FIXEDTRAITS.SUNLIGHT.LOW,
            FIXEDTRAITS.SUNLIGHT.MED_LOW, FIXEDTRAITS.SUNLIGHT.MED, FIXEDTRAITS.SUNLIGHT.MED_HIGH, FIXEDTRAITS.SUNLIGHT.HIGH,
            FIXEDTRAITS.SUNLIGHT.VERY_HIGH, FIXEDTRAITS.SUNLIGHT.VERY_VERY_HIGH, FIXEDTRAITS.SUNLIGHT.VERY_VERY_VERY_HIGH,
        };

        public static readonly string[] RadiationLevels =
        {
            FIXEDTRAITS.COSMICRADIATION.NAME.NONE, FIXEDTRAITS.COSMICRADIATION.NAME.VERY_VERY_LOW, FIXEDTRAITS.COSMICRADIATION.NAME.VERY_LOW,
            FIXEDTRAITS.COSMICRADIATION.NAME.LOW, FIXEDTRAITS.COSMICRADIATION.NAME.MED_LOW, FIXEDTRAITS.COSMICRADIATION.NAME.MED,
            FIXEDTRAITS.COSMICRADIATION.NAME.MED_HIGH, FIXEDTRAITS.COSMICRADIATION.NAME.HIGH, FIXEDTRAITS.COSMICRADIATION.NAME.VERY_HIGH,
            FIXEDTRAITS.COSMICRADIATION.NAME.VERY_VERY_HIGH,
        };

        private static readonly int[] RadiationValues =
        {
            FIXEDTRAITS.COSMICRADIATION.NONE, FIXEDTRAITS.COSMICRADIATION.VERY_VERY_LOW, FIXEDTRAITS.COSMICRADIATION.VERY_LOW,
            FIXEDTRAITS.COSMICRADIATION.LOW, FIXEDTRAITS.COSMICRADIATION.MED_LOW, FIXEDTRAITS.COSMICRADIATION.MED,
            FIXEDTRAITS.COSMICRADIATION.MED_HIGH, FIXEDTRAITS.COSMICRADIATION.HIGH, FIXEDTRAITS.COSMICRADIATION.VERY_HIGH,
            FIXEDTRAITS.COSMICRADIATION.VERY_VERY_HIGH,
        };

        public static readonly string[] NorthernLightsLevels = { FIXEDTRAITS.NORTHERNLIGHTS.NAME.NONE, FIXEDTRAITS.NORTHERNLIGHTS.NAME.ENABLED };

        public static string[] LevelIds(string category)
        {
            switch (category)
            {
                case SunlightCategory: return SunlightLevels;
                case RadiationCategory: return RadiationLevels;
                case NorthernLightsCategory: return NorthernLightsLevels;
                default: return Array.Empty<string>();
            }
        }

        public static List<FixedLevelInfo> FixedLevels(string category)
        {
            string[] ids = LevelIds(category);
            List<FixedLevelInfo> levels = new List<FixedLevelInfo>(ids.Length);
            for (int i = 0; i < ids.Length; i++)
            {
                int value = category == SunlightCategory ? SunlightValues[i] : category == RadiationCategory ? RadiationValues[i] : i;
                levels.Add(new FixedLevelInfo { Id = ids[i], Name = Pretty(ids[i], category), Value = value });
            }
            return levels;
        }

        /// <summary>The world's own fixed trait of a category, or the game's default for it.</summary>
        public static string OwnFixed(World world, string category)
        {
            if (world?.fixedTraits != null)
            {
                foreach (string trait in world.fixedTraits)
                {
                    if (trait != null && trait.StartsWith(category, StringComparison.Ordinal))
                    {
                        return trait;
                    }
                }
            }
            switch (category)
            {
                case SunlightCategory: return FIXEDTRAITS.SUNLIGHT.NAME.DEFAULT;
                case RadiationCategory: return FIXEDTRAITS.COSMICRADIATION.NAME.DEFAULT;
                default: return FIXEDTRAITS.NORTHERNLIGHTS.NAME.DEFAULT;
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Traits
        // ------------------------------------------------------------------------------------------------

        /// <summary>Traits the world's own rules can roll (the filters of SettingsCache.GetRandomTraits).</summary>
        public static HashSet<string> UsualTraits(World world)
        {
            HashSet<string> result = new HashSet<string>();
            if (world == null || world.disableWorldTraits || world.worldTraitRules == null)
            {
                return result;
            }
            List<WorldTrait> all = SettingsCache.GetCachedWorldTraits();
            foreach (World.TraitRule rule in world.worldTraitRules)
            {
                if (rule == null)
                {
                    continue;
                }
                if (rule.specificTraits != null)
                {
                    result.UnionWith(rule.specificTraits);
                }
                if (Math.Max(rule.min, rule.max) <= 0)
                {
                    continue;
                }
                TagSet required = rule.requiredTags != null ? new TagSet(rule.requiredTags) : null;
                TagSet forbidden = rule.forbiddenTags != null ? new TagSet(rule.forbiddenTags) : null;
                foreach (WorldTrait trait in all)
                {
                    if (trait == null || (required != null && !trait.traitTagsSet.ContainsAll(required))
                        || (forbidden != null && trait.traitTagsSet.ContainsOne(forbidden))
                        || (rule.forbiddenTraits != null && rule.forbiddenTraits.Contains(trait.filePath))
                        || !trait.IsValid(world, logErrors: false))
                    {
                        continue;
                    }
                    result.Add(trait.filePath);
                }
            }
            return result;
        }

        public static bool NeverTogether(WorldTrait a, WorldTrait b)
        {
            if (a == null || b == null || a == b)
            {
                return false;
            }
            if (a.exclusiveWith.Contains(b.filePath) || b.exclusiveWith.Contains(a.filePath))
            {
                return true;
            }
            foreach (string tag in a.exclusiveWithTags)
            {
                if (b.exclusiveWithTags.Contains(tag))
                {
                    return true;
                }
            }
            return false;
        }

        public static List<TraitInfo> Traits(World world)
        {
            HashSet<string> usual = UsualTraits(world);
            List<WorldTrait> all = SettingsCache.GetCachedWorldTraits();
            List<TraitInfo> result = new List<TraitInfo>(all.Count);
            foreach (WorldTrait trait in all)
            {
                if (trait == null)
                {
                    continue;
                }
                TraitInfo info = new TraitInfo
                {
                    Id = trait.filePath,
                    Name = Str(trait.name, trait.filePath),
                    Description = Str(trait.description),
                    ColorHex = trait.colorHex,
                    Icon = !string.IsNullOrEmpty(trait.icon) ? trait.icon : trait.filePath.Substring(trait.filePath.LastIndexOf('/') + 1),
                    Usual = usual.Contains(trait.filePath),
                };
                foreach (WorldTrait other in all)
                {
                    if (NeverTogether(trait, other))
                    {
                        info.NeverWith.Add(other.filePath);
                    }
                }
                result.Add(info);
            }
            result.Sort((a, b) => a.Usual != b.Usual ? (a.Usual ? -1 : 1) : CompareShown(a.Name, b.Name));
            return result;
        }

        /// <summary>The traits the seed gives this world at this layout index: the same call as Cluster.InitializeWorlds.</summary>
        public static List<string> SeedTraits(int seed, int index, World world)
        {
            if (world == null || seed <= 0)
            {
                return new List<string>();
            }
            return SettingsCache.GetRandomTraits(seed + Math.Max(0, index), world);
        }

        /// <summary>The game's trait roll (SettingsCache.GetRandomTraits) with another random source.</summary>
        public static List<string> RollTraits(World world, System.Random random)
        {
            List<string> ids = new List<string>();
            if (world == null || world.disableWorldTraits || world.worldTraitRules == null)
            {
                return ids;
            }
            List<WorldTrait> pool = new List<WorldTrait>(SettingsCache.GetCachedWorldTraits());
            List<WorldTrait> picked = new List<WorldTrait>();
            HashSet<string> tags = new HashSet<string>();
            foreach (World.TraitRule rule in world.worldTraitRules)
            {
                if (rule.specificTraits != null)
                {
                    foreach (string id in rule.specificTraits)
                    {
                        WorldTrait specific = SettingsCache.GetCachedWorldTrait(id, assertMissingTrait: false);
                        if (specific != null)
                        {
                            picked.Add(specific);
                        }
                    }
                }
                TagSet required = rule.requiredTags != null ? new TagSet(rule.requiredTags) : null;
                TagSet forbidden = rule.forbiddenTags != null ? new TagSet(rule.forbiddenTags) : null;
                List<WorldTrait> candidates = pool.FindAll(t => !((required != null && !t.traitTagsSet.ContainsAll(required))
                    || (forbidden != null && t.traitTagsSet.ContainsOne(forbidden))
                    || (rule.forbiddenTraits != null && rule.forbiddenTraits.Contains(t.filePath))
                    || !t.IsValid(world, logErrors: false)));
                int wanted = random.Next(rule.min, Math.Max(rule.min, rule.max + 1));
                int before = picked.Count;
                while (picked.Count < before + wanted && candidates.Count > 0)
                {
                    int index = random.Next(candidates.Count);
                    WorldTrait trait = candidates[index];
                    bool excluded = trait.exclusiveWith.Exists(x => picked.Exists(p => p.filePath == x)) || trait.exclusiveWithTags.Exists(tags.Contains);
                    if (!excluded)
                    {
                        picked.Add(trait);
                        pool.Remove(trait);
                        tags.UnionWith(trait.exclusiveWithTags);
                    }
                    candidates.RemoveAt(index);
                }
            }
            foreach (WorldTrait trait in picked)
            {
                ids.Add(trait.filePath);
            }
            return ids;
        }

        // ------------------------------------------------------------------------------------------------
        // Seasons
        // ------------------------------------------------------------------------------------------------

        /// <summary>
        /// The meteor seasons an asteroid can have, one entry per distinct season: seasons that send the same showers on the same
        /// timing are one entry (SpacedOutStyleWarp and ClassicStyleStart, for instance), and seasons that send nothing are left
        /// out (choosing one is the same as "No meteors"). Entries name what falls; two entries that drop the same things carry
        /// their period as a note.
        /// </summary>
        public static List<SeasonInfo> Seasons(ColonySetup setup, World world)
        {
            HashSet<string> dlcs = ColonyDlcs(setup);
            HashSet<string> own = new HashSet<string>(world?.seasons ?? new List<string>());
            Dictionary<string, SeasonInfo> byKey = new Dictionary<string, SeasonInfo>();
            List<SeasonInfo> result = new List<SeasonInfo>();
            foreach (GameplaySeason season in Db.Get().GameplaySeasons.resources)
            {
                if (!(season is MeteorShowerSeason meteor) || season.type != GameplaySeason.Type.World || season.Id == SeasonLargeImpactor
                    || !DlcManager.IsCorrectDlcSubscribed(season))
                {
                    continue;
                }
                List<MeteorShowerEvent> events = new List<MeteorShowerEvent>();
                foreach (GameplayEvent ev in season.events ?? new List<GameplayEvent>())
                {
                    if (ev is MeteorShowerEvent shower)
                    {
                        events.Add(shower);
                    }
                }
                if (events.Count == 0)
                {
                    continue;
                }
                string key = SeasonKey(meteor, events);
                if (byKey.TryGetValue(key, out SeasonInfo same))
                {
                    // One entry for both: stored as the asteroid's own one, else as one the colony can have.
                    same.Ids.Add(season.Id);
                    string reason = DlcReason(season, dlcs);
                    if (own.Contains(season.Id) && !same.Own)
                    {
                        same.Own = true;
                        same.Id = season.Id;
                    }
                    else if (same.Unavailable != null && reason == null && !same.Own)
                    {
                        same.Id = season.Id;
                    }
                    if (reason == null)
                    {
                        same.Unavailable = null;
                    }
                    continue;
                }
                SeasonInfo info = new SeasonInfo
                {
                    Id = season.Id,
                    Name = Pretty(season.Id),
                    Own = own.Contains(season.Id),
                    Unavailable = DlcReason(season, dlcs),
                    PeriodCycles = season.period,
                };
                info.Ids.Add(season.Id);
                foreach (MeteorShowerEvent ev in events)
                {
                    DescribeShower(ev, info);
                }
                byKey[key] = info;
                result.Add(info);
            }
            // Entries that drop the same things differ in timing only: the period tells them apart.
            for (int i = 1; i < result.Count; i++)
            {
                for (int j = 0; j < i; j++)
                {
                    if (SameSet(result[j].Showers, result[i].Showers))
                    {
                        // Same words in the same order on both tiles.
                        result[i].Showers = new List<string>(result[j].Showers);
                        result[i].ShowerPrefabs = new List<string>(result[j].ShowerPrefabs);
                        result[i].Note = string.Format(ColonyText.PeriodShortFormat, result[i].PeriodCycles);
                        result[j].Note = string.Format(ColonyText.PeriodShortFormat, result[j].PeriodCycles);
                        break;
                    }
                }
            }
            result.Sort((a, b) => a.Own != b.Own ? (a.Own ? -1 : 1)
                : string.Compare(string.Join(",", a.Showers.ToArray()), string.Join(",", b.Showers.ToArray()), StringComparison.CurrentCultureIgnoreCase));
            return result;
        }

        private static string SeasonKey(MeteorShowerSeason season, List<MeteorShowerEvent> events)
        {
            List<string> ids = new List<string>();
            foreach (MeteorShowerEvent ev in events)
            {
                ids.Add(ev.Id);
            }
            ids.Sort(StringComparer.Ordinal);
            return string.Join("+", ids.ToArray()) + "|" + season.period + "|" + season.numEventsToStartEachPeriod + "|" + season.startActive + "|"
                + season.minCycle + "|" + season.maxCycle + "|" + season.finishAfterNumEvents + "|" + season.affectedByDifficultySettings + "|" + season.clusterTravelDuration;
        }

        private static bool SameSet(List<string> a, List<string> b) => a.Count == b.Count && !a.Exists(x => !b.Contains(x));

        /// <summary>Comets that only pad a shower out (rock, regolith, dust fluff): left out of "what falls" when something else falls too.</summary>
        private static readonly HashSet<string> FillerComets = new HashSet<string> { RockCometConfig.ID, DustCometConfig.ID, LightDustCometConfig.ID };

        private static Dictionary<string, string> clusterShowerByComet;

        /// <summary>Adds what one shower drops to the entry: the cluster-map shower's name ("Slimy"), else the comets it throws ("Iron").</summary>
        private static void DescribeShower(MeteorShowerEvent ev, SeasonInfo info)
        {
            string map = ev.GetClusterMapMeteorShowerID();
            GameObject mapPrefab = string.IsNullOrEmpty(map) ? null : Assets.TryGetPrefab(map);
            if (mapPrefab != null)
            {
                AddFall(info, ShortName(mapPrefab.GetProperName(), ColonyText.ShowerSuffixes), map);
                return;
            }
            List<MeteorShowerEvent.BombardmentInfo> comets = ev.GetMeteorsInfo();
            comets.Sort((a, b) => b.weight.CompareTo(a.weight));
            bool onlyFiller = !comets.Exists(c => !FillerComets.Contains(c.prefab));
            foreach (MeteorShowerEvent.BombardmentInfo comet in comets)
            {
                if (!onlyFiller && FillerComets.Contains(comet.prefab))
                {
                    continue;
                }
                GameObject prefab = Assets.TryGetPrefab(comet.prefab);
                string name = prefab != null ? ShortName(prefab.GetProperName(), ColonyText.CometSuffixes) : Pretty(comet.prefab);
                AddFall(info, name, ClusterShowerOf(comet.prefab) ?? comet.prefab);
                if (onlyFiller)
                {
                    break;
                }
            }
        }

        private static void AddFall(SeasonInfo info, string name, string icon)
        {
            if (!string.IsNullOrEmpty(name) && !info.Showers.Contains(name))
            {
                info.Showers.Add(name);
                info.ShowerPrefabs.Add(icon);
            }
        }

        private static string ShortName(string name, string[] suffixes)
        {
            name = STRINGS.UI.StripLinkFormatting(name ?? "");
            foreach (string suffix in suffixes)
            {
                if (name.Length > suffix.Length && name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                {
                    return name.Substring(0, name.Length - suffix.Length).TrimEnd();
                }
            }
            return name;
        }

        /// <summary>The cluster-map shower whose main comet this is (for the icon of a base-game shower), or null.</summary>
        private static string ClusterShowerOf(string comet)
        {
            if (clusterShowerByComet == null)
            {
                clusterShowerByComet = new Dictionary<string, string>();
                foreach (GameplayEvent ev in Db.Get().GameplayEvents.resources)
                {
                    string map = (ev as MeteorShowerEvent)?.GetClusterMapMeteorShowerID();
                    if (string.IsNullOrEmpty(map) || Assets.TryGetPrefab(map) == null)
                    {
                        continue;
                    }
                    List<MeteorShowerEvent.BombardmentInfo> comets = ((MeteorShowerEvent)ev).GetMeteorsInfo();
                    comets.RemoveAll(c => FillerComets.Contains(c.prefab));
                    if (comets.Count == 1 && !clusterShowerByComet.ContainsKey(comets[0].prefab))
                    {
                        clusterShowerByComet[comets[0].prefab] = map;
                    }
                }
            }
            return clusterShowerByComet.TryGetValue(comet, out string id) ? id : null;
        }

        // ------------------------------------------------------------------------------------------------
        // Geyser types and points of interest
        // ------------------------------------------------------------------------------------------------

        private static readonly Dictionary<string, string> geyserTemplates = new Dictionary<string, string>();

        /// <summary>The template that holds exactly this geyser type ("geysers/steam", scoped for DLC); for a type the game ships
        /// without one, this mod's own (OwnGeyserTemplates); null when the geyser itself is missing.</summary>
        public static string GeyserTemplate(string typeId)
        {
            if (geyserTemplates.TryGetValue(typeId, out string cached))
            {
                return cached;
            }
            string found = null;
            foreach (string scope in new[] { "", "expansion1::", "dlc2::", "dlc3::", "dlc4::", "dlc5::" })
            {
                string path = scope + "geysers/" + typeId;
                try
                {
                    if (TemplateCache.TemplateExists(path))
                    {
                        found = path;
                        break;
                    }
                }
                catch (Exception)
                {
                    // A content folder that is not installed: try the next one.
                }
            }
            if (found == null && Assets.TryGetPrefab(GeyserPrefix + typeId) != null)
            {
                found = OwnGeyserTemplates.NameFor(typeId);
            }
            geyserTemplates[typeId] = found;
            return found;
        }

        public static List<GeyserTypeInfo> GeyserTypes(ColonySetup setup)
        {
            HashSet<string> dlcs = ColonyDlcs(setup);
            List<GeyserTypeInfo> result = new List<GeyserTypeInfo>();
            if (GeyserConfigurator.geyserTypes == null)
            {
                return result;
            }
            // Every GeyserType registers itself: the deprecated NiobiumGeyser entity adds a second "molten_niobium",
            // without DLC requirements. One row per id; the registration that names its DLCs is the generic geyser's.
            Dictionary<string, GeyserConfigurator.GeyserType> byId = new Dictionary<string, GeyserConfigurator.GeyserType>();
            foreach (GeyserConfigurator.GeyserType type in GeyserConfigurator.geyserTypes)
            {
                if (type != null && (!byId.TryGetValue(type.id, out GeyserConfigurator.GeyserType kept)
                    || ((kept.requiredDlcIds == null || kept.requiredDlcIds.Length == 0) && type.requiredDlcIds != null && type.requiredDlcIds.Length > 0)))
                {
                    byId[type.id] = type;
                }
            }
            foreach (GeyserConfigurator.GeyserType type in byId.Values)
            {
                if (!DlcManager.IsCorrectDlcSubscribed(type))
                {
                    continue;
                }
                string prefab = GeyserPrefix + type.id;
                if (Assets.TryGetPrefab(prefab) == null)
                {
                    continue;
                }
                Element element = ElementLoader.FindElementByHash(type.element);
                GeyserTypeInfo info = new GeyserTypeInfo
                {
                    Id = type.id,
                    PrefabId = prefab,
                    Name = GeyserName(prefab),
                    Element = element != null ? element.name : type.element.ToString(),
                    Temperature = type.temperature,
                    Unavailable = DlcReason(type, dlcs),
                };
                if (info.Unavailable == null && GeyserTemplate(type.id) == null)
                {
                    info.Unavailable = ColonyText.NoGeyserTemplate;
                }
                result.Add(info);
            }
            result.Sort((a, b) => CompareShown(a.Name, b.Name));
            return result;
        }

        public static string GeyserName(string prefabId)
        {
            GameObject prefab = Assets.TryGetPrefab(prefabId);
            string name = prefab != null ? prefab.GetProperName() : null;
            return string.IsNullOrEmpty(name) ? Pretty(prefabId, GeyserPrefix) : name;
        }

        private static readonly Dictionary<string, PoiTypeInfo> poiInfos = new Dictionary<string, PoiTypeInfo>();

        public static PoiTypeInfo PoiType(string id)
        {
            if (id == null)
            {
                return null;
            }
            if (poiInfos.TryGetValue(id, out PoiTypeInfo cached))
            {
                return cached;
            }
            GameObject prefab = Assets.TryGetPrefab(id);
            if (prefab == null)
            {
                return null;
            }
            // Space POI prefabs are created with their id as the entity name; the player-facing name is the map entity's.
            ClusterGridEntity entity = prefab.GetComponent<ClusterGridEntity>();
            string entityName = null;
            try
            {
                entityName = entity != null ? entity.Name : null;
            }
            catch (Exception)
            {
                // Some entities build their name from live state; the prefab's proper name is used then.
            }
            PoiTypeInfo info = new PoiTypeInfo
            {
                Id = id,
                Name = !string.IsNullOrEmpty(entityName) && entityName != id ? entityName : prefab.GetProperName(),
                IsTear = id == TearPrefab,
                IsArtifact = id.StartsWith(ArtifactPrefix, StringComparison.Ordinal),
            };
            InfoDescription description = prefab.GetComponent<InfoDescription>();
            info.Description = description != null ? description.description : "";
            ArtifactPOIConfigurator artifact = prefab.GetComponent<ArtifactPOIConfigurator>();
            if (artifact != null && ArtifactPOIConfigurator._poiTypes != null)
            {
                // Looked up directly: FindType logs an error for an unknown id.
                ArtifactPOIConfigurator.ArtifactPOIType artifactType = ArtifactPOIConfigurator._poiTypes.Find(t => t.idHash == artifact.presetType);
                if (artifactType != null && artifactType.destroyOnHarvest && !string.IsNullOrEmpty(artifactType.harvestableArtifactID))
                {
                    GameObject item = Assets.TryGetPrefab(artifactType.harvestableArtifactID);
                    info.BecomesArtifactId = artifactType.harvestableArtifactID;
                    info.BecomesArtifact = item != null ? STRINGS.UI.StripLinkFormatting(item.GetProperName()) : Pretty(artifactType.harvestableArtifactID);
                }
            }
            HarvestablePOIConfigurator configurator = prefab.GetComponent<HarvestablePOIConfigurator>();
            HarvestablePOIConfigurator.HarvestablePOIType type = configurator != null ? FindHarvestableType(configurator.presetType) : null;
            if (type != null)
            {
                info.IsHarvestable = true;
                info.CapacityMinKg = type.poiCapacityMin;
                info.CapacityMaxKg = type.poiCapacityMax;
                info.RefillMinCycles = type.poiRechargeMin / 600f;
                info.RefillMaxCycles = type.poiRechargeMax / 600f;
                float total = 0f;
                foreach (float weight in type.harvestableElements.Values)
                {
                    total += weight;
                }
                foreach (KeyValuePair<SimHashes, float> entry in type.harvestableElements)
                {
                    Element element = ElementLoader.FindElementByHash(entry.Key);
                    info.Elements.Add(new KeyValuePair<string, float>(element != null ? element.name : entry.Key.ToString(), total > 0f ? entry.Value / total : 0f));
                }
            }
            poiInfos[id] = info;
            return info;
        }

        /// <summary>
        /// The capacity and refill time the game gives a harvestable field left to the seed. HarvestablePOIConfigurator.CreateRandomInstance
        /// draws both from a KRandom seeded with the colony's globalWorldSeed plus the field's starmap position (whole units), and
        /// globalWorldSeed is the last world's seed: seed + number of asteroids - 1 (OfflineWorldGen passes the seed, Cluster.Generate
        /// adds the world index, SaveLoader keeps the last world's). Assumes the field is alone on its hex, as generation places it.
        /// </summary>
        public static bool PoiRolls(ColonySetup setup, int index, out float capacityKg, out float refillCycles)
        {
            capacityKg = 0f;
            refillCycles = 0f;
            PoiSetup poi = index >= 0 && index < setup.Pois.Count ? setup.Pois[index] : null;
            GameObject prefab = poi != null ? Assets.TryGetPrefab(poi.Type) : null;
            HarvestablePOIConfigurator configurator = prefab != null ? prefab.GetComponent<HarvestablePOIConfigurator>() : null;
            HarvestablePOIConfigurator.HarvestablePOIType type = configurator != null ? FindHarvestableType(configurator.presetType) : null;
            if (type == null)
            {
                return false;
            }
            Vector3 position = AxialUtil.AxialToWorld(poi.Hex.R, poi.Hex.Q);
            int seed = setup.Seed + Math.Max(0, setup.Asteroids.Count - 1) + (int)position.x + (int)position.y;
            KRandom random = new KRandom(seed);
            float min = configurator.presetMin;
            float max = configurator.presetMax;
            float capacityRoll = (float)(random.NextDouble() * (max - min)) + min;
            float rechargeRoll = (float)(random.NextDouble() * (max - min)) + min;
            capacityKg = MathUtil.ReRange(capacityRoll, 0f, 1f, type.poiCapacityMin, type.poiCapacityMax);
            refillCycles = MathUtil.ReRange(rechargeRoll, 0f, 1f, type.poiRechargeMin, type.poiRechargeMax) / 600f;
            return true;
        }

        /// <summary>HarvestablePOIConfigurator.FindType without its error log for an unknown id.</summary>
        public static HarvestablePOIConfigurator.HarvestablePOIType FindHarvestableType(HashedString typeId)
        {
            if (HarvestablePOIConfigurator._poiTypes == null || typeId == HashedString.Invalid)
            {
                return null;
            }
            return HarvestablePOIConfigurator._poiTypes.Find(t => t.idHash == typeId);
        }

        /// <summary>Every point of interest a cluster or content pack of the current mode places, plus the Temporal Tear.</summary>
        public static List<PoiTypeInfo> PoiTypes(ColonySetup setup)
        {
            HashSet<string> ids = new HashSet<string> { TearPrefab };
            foreach (ClusterLayout layout in AvailableLayouts())
            {
                AddPoiNames(layout.poiPlacements, ids);
            }
            foreach (string id in EnabledContentPacks(setup))
            {
                AddPoiNames(SettingsCache.GetCachedDlcMixingSettings(id)?.spacePois, ids);
            }
            Space.SkyVariety.AddPoiTypes(setup, ids);
            List<PoiTypeInfo> result = new List<PoiTypeInfo>();
            foreach (string id in ids)
            {
                PoiTypeInfo info = PoiType(id);
                if (info != null)
                {
                    result.Add(info);
                }
            }
            result.Sort((a, b) => CompareShown(a.Name, b.Name));
            return result;
        }

        private static void AddPoiNames(List<SpaceMapPOIPlacement> placements, HashSet<string> ids)
        {
            if (placements == null)
            {
                return;
            }
            foreach (SpaceMapPOIPlacement placement in placements)
            {
                if (placement?.pois != null)
                {
                    ids.UnionWith(placement.pois);
                }
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Settings and stories
        // ------------------------------------------------------------------------------------------------

        public static List<SettingInfo> GameSettings(ColonySetup setup)
        {
            List<SettingInfo> result = new List<SettingInfo>();
            CustomGameSettings settings = CustomGameSettings.Instance;
            if (settings == null)
            {
                return result;
            }
            HashSet<string> dlcs = ColonyDlcs(setup);
            foreach (KeyValuePair<string, SettingConfig> entry in settings.QualitySettings)
            {
                SettingConfig config = entry.Value;
                if (config == null || config.debug_only || config.hide_in_ui || config.deprecated
                    || config.id == CustomGameSettingConfigs.ClusterLayout.id || config.id == CustomGameSettingConfigs.WorldgenSeed.id
                    || !DlcManager.IsAllContentSubscribed(config.required_content))
                {
                    continue;
                }
                SettingInfo info = Setting(config, SettingKind.Quality);
                if (config.required_content != null)
                {
                    foreach (string id in config.required_content)
                    {
                        if (!string.IsNullOrEmpty(id) && !dlcs.Contains(id))
                        {
                            info.Unavailable = string.Format(ColonyText.NeedsContentFormat, DlcNames.Title(id));
                        }
                    }
                }
                result.Add(info);
            }
            return result;
        }

        public static SettingInfo Setting(SettingConfig config, SettingKind kind)
        {
            SettingInfo info = new SettingInfo
            {
                Id = config.id,
                Kind = kind,
                Name = config.label,
                Tooltip = config.tooltip,
                DefaultLevel = config.GetDefaultLevelId(),
                NoSweatLevel = config.GetNoSweatDefaultLevelId(),
            };
            List<SettingLevel> levels = config.GetLevels();
            if (levels != null)
            {
                foreach (SettingLevel level in levels)
                {
                    info.Levels.Add(new SettingLevelInfo { Id = level.id, Name = level.label, Tooltip = level.tooltip });
                }
            }
            return info;
        }

        public static List<SettingInfo> MixingSettings(ColonySetup setup)
        {
            List<SettingInfo> result = new List<SettingInfo>();
            CustomGameSettings settings = CustomGameSettings.Instance;
            ClusterLayout layout = Layout(setup?.ClusterId);
            if (settings == null || layout == null)
            {
                return result;
            }
            HashSet<string> dlcs = ColonyDlcs(setup);
            foreach (KeyValuePair<string, SettingConfig> entry in settings.MixingSettings)
            {
                SettingConfig config = entry.Value;
                if (config == null || config.deprecated)
                {
                    continue;
                }
                SettingInfo info;
                if (config is DlcMixingSettingConfig)
                {
                    if (!DlcManager.IsContentSubscribed(config.id))
                    {
                        continue;
                    }
                    info = Setting(config, SettingKind.ContentPack);
                    info.Dlc = config.id;
                    if (layout.requiredDlcIds != null && Array.IndexOf(layout.requiredDlcIds, config.id) >= 0)
                    {
                        info.Unavailable = ColonyText.PackPartOfCluster;
                    }
                }
                else if (config is MixingSettingConfig mixing)
                {
                    if (!DlcManager.IsAllContentSubscribed(config.required_content))
                    {
                        continue;
                    }
                    bool world = config is WorldMixingSettingConfig;
                    if (world && !SpacedOut)
                    {
                        continue;
                    }
                    if (!RemixLoaded(mixing, world))
                    {
                        continue;
                    }
                    info = Setting(config, world ? SettingKind.AsteroidRemix : SettingKind.BiomeRemix);
                    info.WorldgenPath = mixing.worldgenPath;
                    if (mixing.isModded)
                    {
                        // A mod's remix file may leave out its name or description; the game then shows the raw value.
                        if (string.IsNullOrEmpty(info.Name))
                        {
                            info.Name = RemixFallbackName(mixing.worldgenPath);
                        }
                        info.Tooltip = (info.Tooltip ?? "") + "\n\n" + STRINGS.UI.FRONTEND.COLONYDESTINATIONSCREEN.MIXING_TOOLTIP_MODDED_SETTING;
                    }
                    info.Dlc = config.required_content != null && config.required_content.Length > 0 ? config.required_content[config.required_content.Length - 1] : "";
                    if (config.required_content != null)
                    {
                        foreach (string id in config.required_content)
                        {
                            if (!string.IsNullOrEmpty(id) && !dlcs.Contains(id))
                            {
                                info.Unavailable = string.Format(ColonyText.NeedsContentFormat, DlcNames.Title(id));
                            }
                        }
                    }
                    if (info.Unavailable == null && layout.HasAnyTags(mixing.forbiddenClusterTags))
                    {
                        info.Unavailable = ColonyText.RemixNotForCluster;
                    }
                }
                else
                {
                    continue;
                }
                result.Add(info);
            }
            return result;
        }

        /// <summary>
        /// The remix's file is in the worldgen cache: the game's label, tooltip and icon of a remix setting read it
        /// and throw without it (a mod's remix whose files failed to load, or whose content folder is not loaded).
        /// </summary>
        internal static bool RemixLoaded(MixingSettingConfig mixing, bool world) => world
            ? SettingsCache.TryGetCachedWorldMixingSetting(mixing.worldgenPath) != null
            : SettingsCache.TryGetCachedSubworldMixingSetting(mixing.worldgenPath) != null;

        /// <summary>"JungleMixingSettings" from "subworldMixing/JungleMixingSettings": a mod's remix without a name.</summary>
        private static string RemixFallbackName(string worldgenPath)
        {
            string name = worldgenPath ?? "";
            name = name.Substring(name.LastIndexOf('/') + 1);
            return name.EndsWith("MixingSettings", StringComparison.Ordinal) && name.Length > "MixingSettings".Length
                ? name.Substring(0, name.Length - "MixingSettings".Length)
                : name;
        }

        public static List<StoryInfo> Stories(ColonySetup setup)
        {
            List<StoryInfo> result = new List<StoryInfo>();
            ClusterLayout layout = Layout(setup?.ClusterId);
            HashSet<string> dlcs = ColonyDlcs(setup);
            foreach (Story story in Db.Get().Stories.resources)
            {
                WorldTrait trait = SettingsCache.GetCachedStoryTrait(story.worldgenStoryTraitKey, assertMissingTrait: false);
                if (trait == null)
                {
                    continue;
                }
                StoryInfo info = new StoryInfo
                {
                    Id = story.Id,
                    Name = Str(trait.name, story.Id),
                    Description = Str(trait.description),
                    Icon = trait.icon,
                    Image = string.IsNullOrEmpty(trait.icon) ? "" : trait.icon.Replace("_icon", "_image"),
                    SetPiece = story.Id.StartsWith("GravitasToolkit_", StringComparison.Ordinal),
                };
                if (layout != null && layout.disableStoryTraits)
                {
                    info.Unavailable = ColonyText.NoStoriesInCluster;
                }
                SetPiece piece = info.SetPiece ? FindSetPiece(story.Id) : null;
                if (piece != null)
                {
                    if (!dlcs.Contains(piece.Dlc))
                    {
                        info.Unavailable = string.Format(ColonyText.NeedsContentFormat, DlcNames.Title(piece.Dlc));
                    }
                    bool brings = setup != null && piece.Brings(setup);
                    if (brings && piece.Removed == null)
                    {
                        info.Unavailable = info.Unavailable ?? piece.AlreadyThere();
                    }
                    else
                    {
                        info.ClusterBrings = brings;
                    }
                    info.Imperative = layout?.clusterTags != null && layout.clusterTags.Contains(piece.ImperativeTag);
                }
                result.Add(info);
            }
            return result;
        }

        /// <summary>A GravitasToolkit set-piece story as the setup sees it.</summary>
        private sealed class SetPiece
        {
            public string StoryId;
            public string Dlc;
            /// <summary>An asteroid (or the cluster) of the setup already brings it.</summary>
            public Func<ColonySetup, bool> Brings;
            /// <summary>The cluster tag of the victory that needs it.</summary>
            public string ImperativeTag;
            /// <summary>The setup's "left out" switch where the cluster brings it; null: it cannot be left out, and the row is unavailable there.</summary>
            public Func<ColonySetup, bool> Removed;
            public Action<ColonySetup, bool> SetRemoved;
            /// <summary>Why the row is unavailable where the cluster brings it (pieces without <see cref="Removed"/>).</summary>
            public Func<string> AlreadyThere;
        }

        private static readonly SetPiece[] SetPieces =
        {
            new SetPiece
            {
                StoryId = GeothermalStoryTrait.StoryId, Dlc = DlcManager.DLC2_ID, Brings = ColonyLandmarks.SetupHasGeothermal, ImperativeTag = GeothermalImperativeTag,
                Removed = s => s.RemoveGeothermal, SetRemoved = (s, v) => s.RemoveGeothermal = v,
            },
            new SetPiece
            {
                StoryId = DemoliorStoryTrait.StoryId, Dlc = DlcManager.DLC4_ID, Brings = ColonyLandmarks.SetupHasDemolior, ImperativeTag = DemoliorImperativeTag,
                Removed = s => s.RemoveDemolior, SetRemoved = (s, v) => s.RemoveDemolior = v,
            },
            new SetPiece
            {
                StoryId = MinnowStoryTrait.StoryId, Dlc = DlcManager.DLC5_ID, Brings = ColonyLandmarks.SetupHasMinnow, ImperativeTag = MinnowImperativeTag,
                AlreadyThere = () => ColonyText.MinnowInCluster,
            },
        };

        private static SetPiece FindSetPiece(string storyId) => Array.Find(SetPieces, p => p.StoryId == storyId);

        /// <summary>A set-piece the cluster brings is left out of this setup.</summary>
        public static bool SetPieceRemoved(ColonySetup setup, string storyId)
        {
            SetPiece piece = FindSetPiece(storyId);
            return piece?.Removed != null && piece.Removed(setup);
        }

        public static void SetSetPieceRemoved(ColonySetup setup, string storyId, bool removed)
        {
            FindSetPiece(storyId)?.SetRemoved?.Invoke(setup, removed);
        }
    }
}
