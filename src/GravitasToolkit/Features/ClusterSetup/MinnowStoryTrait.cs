using System;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The Aquatic content's "Finding Minnow" quest as a story trait for any cluster. In the game it is part
    /// of the three Aquatic asteroids: three survivor sites (dlc5 templates poi/imperative/minnowPOI_A, _B,
    /// _C or _C_small) placed in the Reef, Kelp Forest and Abyss biomes, whose deliveries (Pearls, Sushi,
    /// Caviar) recruit Minnow; the Aquatic clusters carry the cluster tag "MinnowRecruitedAchievement",
    /// which shows the victory "Better Together" (ColonyAchievement.IsValidForSave).
    ///
    /// Here the three sites are the trait's templates, all on one asteroid (a story trait is placed whole
    /// on one world), in those three biomes. Outside the Aquatic asteroids those biomes come from the Aquatic
    /// biome remixes; an asteroid without all three takes nothing, and if none has them the colony is
    /// generated without it (notice in the colony, see ScenarioTraitHost). A colony that has the story gets
    /// the victory as if it carried the cluster tag (<see cref="ScenarioStoryTrait.AchievementClusterTag"/>);
    /// the game's own tracker already completes it whatever the cluster.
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
                "Needs Aquatic Planet Pack content and one asteroid with Reef, Kelp Forest and Abyss biomes (the Aquatic biome remixes). Not added to clusters that already have Minnow.";
            public static LocString DescriptionShort = "Three Aquatic sites whose deliveries recruit Minnow, on an asteroid with Reef, Kelp Forest and Abyss biomes.";
            public static LocString NotPlacedTitle = "Minnow not placed";
            public static LocString NotPlacedTooltip =
                "No asteroid of this cluster had Reef, Kelp Forest and Abyss biomes, so the colony was generated without Minnow's sites.";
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
        // small Abyss site (11x13, as A and B) because a remixed Abyss is a single small region. Relaxed
        // filtering and the start exclusion like the other scenario traits.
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
            };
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
                "    allowExtremeTemperatureOverlap: true\n" +
                "    allowedCellsFilter:\n" +
                "      - command: Replace\n" +
                "        zoneTypes: [" + zone + "]\n" +
                StartExclusion;
        }
    }
}
