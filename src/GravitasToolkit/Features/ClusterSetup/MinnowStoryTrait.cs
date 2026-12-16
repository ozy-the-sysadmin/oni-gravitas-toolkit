using System;
using System.Collections.Generic;
using Klei.CustomSettings;
using ObjectCloner;
using ProcGen;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    using World = ProcGen.World;

    /// <summary>
    /// The Aquatic content's "Finding Minnow" quest as a story trait for any cluster. In the game it is part
    /// of the three Aquatic asteroids: three survivor sites (dlc5 templates poi/imperative/minnowPOI_A, _B,
    /// _C or _C_small) placed in the Reef, Kelp Forest and Abyss biomes, whose deliveries (Pearls, Sushi,
    /// Caviar) recruit Minnow; the Aquatic clusters carry the cluster tag "MinnowRecruitedAchievement",
    /// which shows the victory "Better Together" (ColonyAchievement.IsValidForSave).
    ///
    /// Here the three sites are the trait's templates, on the starting asteroid, else the teleporter's asteroid,
    /// else the nearest asteroid with room (ScenarioStoryTrait.FromStartOutward), in those three biomes. The starting
    /// asteroid gets each biome it does not already have (natively or from the player's own remixes) as an extra
    /// biome remix: right after the game applies the remixes, the Aquatic remix subworld is added the way
    /// WorldgenMixing.ApplySubworldMixingToWorld adds one (same cell counts as the world's remix slot), in the
    /// cell filters where the world's remix slots were. Each later asteroid gets them the same way just before it is
    /// generated, only while the sites have not been placed (the start is generated first), and only one big enough
    /// for them (<see cref="CanTakeBiomes"/>). The remix's own template rules
    /// (geysers, clams) are left out: placed before the world's own templates, three biomes' worth of them
    /// crowded out a mini start's guaranteed teleporters and failed the generation. Those are
    /// extra slots: the player's remixes keep theirs, whatever the mixing settings. An asteroid without remix
    /// slots (some tiny starts) cannot take them; the colony is then generated without Minnow unless another asteroid takes it (notice in the
    /// colony, see ScenarioTraitHost; New colony warns first). A colony that has the story gets the victory as
    /// if it carried the cluster tag (<see cref="ScenarioStoryTrait.AchievementClusterTag"/>); the game's own
    /// tracker already completes it whatever the cluster.
    ///
    /// Not added where an asteroid already places the sites (the Aquatic asteroids).
    /// </summary>
    internal static class MinnowStoryTrait
    {
        /// <summary>Texts under the keys the trait's YAML names (STRINGS.GRAVITASTOOLKIT.STORY_TRAITS.&lt;trait&gt;): NAME,
        /// DESCRIPTION, DESCRIPTION_SHORT (the base-game destination screen's tooltip), then the not-placed notice.</summary>
        internal static class Text
        {
            public static LocString Name = "Finding Minnow";
            public static LocString Description =
                "Three Aquatic sites where a survivor asks for Pearls, Sushi and Caviar; deliver all three and Minnow joins the colony.\n\n" +
                "Placed on the starting asteroid, which gets Reef, Kelp Forest and Abyss biomes if it lacks them, on top of the biome remixes; if it has no room, on the teleporter's asteroid, then the nearest asteroid with room, the same way. Requires Aquatic Planet Pack content in the colony; not added to clusters that already have Minnow.";
            public static LocString DescriptionShort = "Three Aquatic sites whose deliveries recruit Minnow, in Reef, Kelp Forest and Abyss biomes added to the starting asteroid.";
            public static LocString NotPlacedTitle = "Minnow not placed";
            public static LocString NotPlacedTooltip =
                "No asteroid had room for Minnow's sites, so the colony was generated without them.";
        }

        private const string StringsRoot = "STRINGS.GRAVITASTOOLKIT.STORY_TRAITS.MINNOW";
        private const string NameKey = StringsRoot + ".NAME";
        private const string DescriptionKey = StringsRoot + ".DESCRIPTION";

        /// <summary>Saved in colonies (StoryInstance.storyId): never rename.</summary>
        internal const string StoryId = "GravitasToolkit_Minnow";

        /// <summary>Key in SettingsCache's story trait table; saved as a world's story trait id: never rename.</summary>
        private const string TraitKey = "storytraits/GravitasToolkit_Minnow";

        private const string IconName = "GravitasToolkit_Minnow_icon";
        private const string ImageName = "GravitasToolkit_Minnow_image";

        /// <summary>The game's own art: the colony achievement badge for recruiting Minnow.</summary>
        private const string GameSpriteName = "finding_minnow";

        /// <summary>Like the other set-pieces: before Hijacked Headquarters (5), which must stay last (see GeothermalStoryTrait).</summary>
        private const int DisplayOrder = 4;

        // The three rules of the Aquatic asteroids (AquaticSpacedOutAsteroid), one site per biome, with the
        // small Abyss site (11x13, as A and B) because a remixed Abyss is a small region. Relaxed
        // filtering and the start exclusion like the other scenario traits, plus allowNearStart (as the
        // game's Abyss site), which only drops the "near the start" cell tags from the check: the sites
        // never fitted on mini starts without it, and the exclusion still keeps them out of the start biome
        // and its ring.
        private static readonly string TraitYaml =
            "name: " + NameKey + "\n" +
            "description: " + DescriptionKey + "\n" +
            "icon: " + IconName + "\n" +
            "colorHex: FFFFFF\n" +
            "additionalWorldTemplateRules:\n" +
            Rule("minnowPOI_A", "Reef") +
            Rule("minnowPOI_B", "KelpForest") +
            Rule("minnowPOI_C_small", "Abyss");

        private const string StartExclusion =
            "      - command: ExceptWith\n" +
            "        tagcommand: DistanceFromTag\n" +
            "        tag: AtStart\n" +
            "        minDistance: 0\n" +
            "        maxDistance: 1\n" +
            "        ignoreIfMissingTag: true\n";

        public static ScenarioStoryTrait Create(Func<bool> ownerActive)
        {
            return new ScenarioStoryTrait
            {
                LogName = "MinnowStoryTrait",
                StoryId = StoryId,
                TraitKey = TraitKey,
                DisplayOrder = DisplayOrder,
                RequiredDlcId = DlcManager.DLC5_ID,
                MissingDlcReason = "the colony does not include Aquatic Planet Pack content",
                TraitYaml = TraitYaml,
                NameKey = NameKey,
                DescriptionKey = DescriptionKey,
                IconName = IconName,
                ImageName = ImageName,
                GameSpriteName = GameSpriteName,
                NotPlacedTitle = () => Text.NotPlacedTitle,
                NotPlacedTooltip = () => Text.NotPlacedTooltip,
                OwnerActive = ownerActive,
                LayoutHasIt = layout => ClusterSetupModel.EffectiveWorlds(layout, out _).Exists(ClusterSetupModel.HasMinnow),
                ClusterHasIt = cluster => cluster.worlds.Exists(w => ClusterSetupModel.HasMinnow(w?.Settings?.world)),
                ClusterHasItReason = "an asteroid of the cluster already has Minnow's sites",
                AchievementClusterTag = ClusterSetupModel.MinnowImperativeTag,
                FromStartOutward = true,
                BeforeSubworldMixing = RecordSlots,
                AfterSubworldMixing = AddStartBiomes,
                BeforeLaterWorld = AddLaterBiomes,
                GenerationEnded = () =>
                {
                    startSlots = null;
                    laterSlots.Clear();
                },
            };
        }

        /// <summary>The biomes of the three sites, with the biome remix that brings each.</summary>
        internal static readonly SubWorld.ZoneType[] Zones = { SubWorld.ZoneType.Reef, SubWorld.ZoneType.KelpForest, SubWorld.ZoneType.Abyss };

        private static readonly SettingConfig[] ZoneRemixes =
        {
            CustomMixingSettingsConfigs.ReefMixing, CustomMixingSettingsConfigs.KelpForestMixing, CustomMixingSettingsConfigs.AbyssMixing,
        };

        /// <summary>Minnow's biomes this world does not list among its own subworlds, in <see cref="Zones"/> order.</summary>
        internal static List<SubWorld.ZoneType> MissingZones(World world)
        {
            var missing = new List<SubWorld.ZoneType>(Zones);
            if (world?.subworldFiles == null)
            {
                return missing;
            }
            foreach (WeightedSubworldName file in world.subworldFiles)
            {
                SubWorld sub = file == null ? null : SettingsCache.TryGetCachedSubWorld(string.IsNullOrEmpty(file.overrideName) ? file.name : file.overrideName);
                if (sub != null)
                {
                    missing.Remove(sub.zoneType);
                }
            }
            return missing;
        }

        /// <summary>The world has biome remix slots, where the missing biomes can go.</summary>
        internal static bool HasRemixSlots(World world) => world?.subworldMixingRules != null && world.subworldMixingRules.Count > 0;

        /// <summary>Smallest asteroid after the start that gets Minnow's biomes: the mini asteroids (128x153).</summary>
        private const int MinLaterArea = 128 * 153;

        /// <summary>
        /// The world can take Minnow's sites: it has the three biomes, or it can get those it lacks. The starting asteroid
        /// needs one remix slot; a later asteroid at least two and the size of a mini asteroid, since the moonlets' single
        /// slot holding three biomes could leave the world's own subworlds short, which fails the whole generation.
        /// </summary>
        internal static bool CanTakeBiomes(World world, bool start)
        {
            if (world == null)
            {
                return false;
            }
            if (MissingZones(world).Count == 0)
            {
                return true;
            }
            if (start)
            {
                return HasRemixSlots(world);
            }
            return world.subworldMixingRules != null && world.subworldMixingRules.Count >= 2 && world.worldsize.x * world.worldsize.y >= MinLaterArea;
        }

        /// <summary>A remix slot of a world: its rule and the cell filters that name it.</summary>
        private sealed class Slot
        {
            public World.SubworldMixingRule Rule;
            public readonly List<World.AllowedCellsFilter> Filters = new List<World.AllowedCellsFilter>();
        }

        /// <summary>A world's remix slots, recorded before the remixes.</summary>
        private sealed class WorldSlots
        {
            public World World;
            public readonly List<Slot> Slots = new List<Slot>();
        }

        // Worldgen thread only: written just before the game applies the remixes, read just after (start) or
        // when a later asteroid is about to be generated.
        private static WorldSlots startSlots;
        private static readonly List<WorldSlots> laterSlots = new List<WorldSlots>();

        /// <summary>Before the remixes: where each asteroid's slots are (the game removes the slot names from the filters).</summary>
        private static void RecordSlots(ProcGenGame.Cluster cluster)
        {
            startSlots = Record(cluster.currentWorld?.Settings?.world);
            laterSlots.Clear();
            foreach (ProcGenGame.WorldGen world in cluster.worlds)
            {
                if (world != null && world != cluster.currentWorld && CanTakeBiomes(world.Settings?.world, false))
                {
                    laterSlots.Add(Record(world.Settings.world));
                }
            }
        }

        private static WorldSlots Record(World world)
        {
            if (world == null)
            {
                return null;
            }
            var result = new WorldSlots { World = world };
            if (!HasRemixSlots(world) || world.unknownCellsAllowedSubworlds == null)
            {
                return result;
            }
            foreach (World.SubworldMixingRule rule in world.subworldMixingRules)
            {
                var slot = new Slot { Rule = rule };
                foreach (World.AllowedCellsFilter filter in world.unknownCellsAllowedSubworlds)
                {
                    if (filter?.subworldNames != null && filter.subworldNames.Contains(rule.name))
                    {
                        slot.Filters.Add(filter);
                    }
                }
                if (slot.Filters.Count > 0)
                {
                    result.Slots.Add(slot);
                }
            }
            return result;
        }

        /// <summary>After the remixes: the biomes the starting asteroid lacks.</summary>
        private static void AddStartBiomes(ProcGenGame.Cluster cluster)
        {
            WorldSlots recorded = startSlots;
            startSlots = null;
            AddMissingBiomes(cluster.currentWorld?.Settings?.world, recorded, "starting asteroid");
        }

        /// <summary>Just before a later asteroid is generated, while the sites have not been placed: the biomes it lacks, where it can take them.</summary>
        private static void AddLaterBiomes(World world)
        {
            WorldSlots recorded = laterSlots.Find(w => w != null && w.World == world);
            if (recorded == null)
            {
                Log.Info("MinnowStoryTrait: " + world?.filePath + " is too small for Minnow's biomes; offered as it is.");
                return;
            }
            laterSlots.Remove(recorded);
            AddMissingBiomes(world, recorded, "asteroid");
        }

        /// <summary>Each biome the world still lacks comes as an extra remix, one per slot in turn.</summary>
        private static void AddMissingBiomes(World world, WorldSlots recorded, string role)
        {
            if (world == null || recorded == null || world != recorded.World)
            {
                Log.Info("MinnowStoryTrait: no " + role + " to add the biomes to.");
                return;
            }
            List<Slot> slots = recorded.Slots;
            List<SubWorld.ZoneType> missing = MissingZones(world);
            if (missing.Count == 0)
            {
                Log.Info("MinnowStoryTrait: " + world.filePath + " already has Reef, Kelp Forest and Abyss.");
                return;
            }
            if (slots.Count == 0)
            {
                Log.Info("MinnowStoryTrait: " + world.filePath + " has no biome remix slots; it cannot take Minnow's biomes.");
                return;
            }
            for (int i = 0; i < missing.Count; i++)
            {
                SettingConfig remix = ZoneRemixes[Array.IndexOf(Zones, missing[i])];
                string path = (remix as MixingSettingConfig)?.worldgenPath;
                SubworldMixingSettings mixing = path != null ? SettingsCache.TryGetCachedSubworldMixingSetting(path) : null;
                if (mixing?.subworld == null)
                {
                    Log.Info("MinnowStoryTrait: biome remix " + path + " not loaded; " + missing[i] + " not added.");
                    continue;
                }
                Slot slot = slots[i % slots.Count];
                WeightedSubworldName subworld = SerializingCloner.Copy(mixing.subworld);
                // The slot's counts, as the game gives a remix: more guaranteed cells could leave the world's own
                // subworlds short of theirs, which fails the generation.
                subworld.maxCount = Math.Max(1, Math.Min(slot.Rule.maxCount, subworld.maxCount));
                subworld.minCount = Math.Max(1, Math.Min(subworld.maxCount, Math.Max(slot.Rule.minCount, subworld.minCount)));
                world.subworldFiles.Add(subworld);
                foreach (World.AllowedCellsFilter filter in slot.Filters)
                {
                    if (!filter.subworldNames.Contains(subworld.name))
                    {
                        filter.subworldNames.Add(subworld.name);
                    }
                }
                Log.Info("MinnowStoryTrait: " + subworld.name + " added to " + world.filePath + " (" + subworld.minCount + "-" + subworld.maxCount +
                    " cells, beside " + slot.Rule.name + ").");
            }
        }

        /// <summary>One GuaranteeOne rule placing a dlc5 imperative template in a zone type, as a YAML list item.</summary>
        private static string Rule(string template, string zone)
        {
            return
                "  - names:\n" +
                "      - dlc5::poi/imperative/" + template + "\n" +
                "    listRule: GuaranteeOne\n" +
                "    priority: 500\n" +
                "    useRelaxedFiltering: true\n" +
                "    allowNearStart: true\n" +
                "    allowExtremeTemperatureOverlap: true\n" +
                "    allowedCellsFilter:\n" +
                "      - command: Replace\n" +
                "        zoneTypes: [" + zone + "]\n" +
                StartExclusion;
        }
    }
}
