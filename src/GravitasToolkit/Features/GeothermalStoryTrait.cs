using System;
using System.Collections.Generic;
using ProcGen;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Offers the Frosty Planet Pack's geothermal power plant (Geothermal Heat Pump, three Geo Vents and
    /// their quest) as a story trait in the new-game screen, so it can be generated on clusters other
    /// than Ceres. The trait reuses the game's own DLC2 templates, so the mod ships no data files.
    ///
    /// The story trait machinery (registration, screen rules, non-fatal placement, notice) is shared
    /// with other scenario traits: see <see cref="ScenarioTraitHost"/>. This class only describes the
    /// set-piece.
    ///
    /// Without the Frosty Planet Pack enabled nothing is registered. The trait is dropped at
    /// generation when the colony will not have Frosty Planet content or when a world of the cluster
    /// already places the heat pump (every Ceres cluster), so a cluster never gets two.
    /// </summary>
    [FeatureInfo(FeatureCategory.WorldGeneration, "sprite:geothermalplant|sprite:codexIconStoryTraits", Dlc = FeatureDlc.FrostyPlanet, IdeaBy = "Sgt_Imalas", IdeaMod = "Geothermal Story Trait")]
    internal sealed class GeothermalStoryTrait : ScenarioTraitHost
    {
        /// <summary>Texts under the keys the trait's YAML names (STRINGS.GRAVITASTOOLKIT.STORY_TRAITS.&lt;trait&gt;): NAME,
        /// DESCRIPTION, DESCRIPTION_SHORT (the base-game destination screen's tooltip), then the not-placed notice.</summary>
        internal static class Text
        {
            public static LocString Name = "Geothermal Heat Pump";
            public static LocString Description =
                "A buried Gravitas geothermal power plant. Its Geothermal Heat Pump uses the heat of the core to raise the temperature of liquids sent into it and releases them at three Geo Vents, one of which is blocked.\n\n" +
                "Placed near the bottom of the asteroid. Requires Frosty Planet Pack content in the colony; not added to clusters that already have the heat pump.";
            public static LocString DescriptionShort = "A buried geothermal power plant: a Geothermal Heat Pump and three Geo Vents, near the bottom of the asteroid.";
            public static LocString NotPlacedTitle = "Geothermal Heat Pump not placed";
            public static LocString NotPlacedTooltip =
                "The Geothermal Heat Pump story trait did not fit on any asteroid of this cluster, so the colony was generated without it.";
        }

        private const string StringsRoot = "STRINGS.GRAVITASTOOLKIT.STORY_TRAITS.GEOTHERMAL_HEAT_PUMP";
        private const string NameKey = StringsRoot + ".NAME";
        private const string DescriptionKey = StringsRoot + ".DESCRIPTION";

        /// <summary>Saved in colonies (StoryInstance.storyId): never rename.</summary>
        private const string StoryId = "GravitasToolkit_GeothermalHeatPump";

        /// <summary>Key in SettingsCache's story trait table; saved as a world's story trait id: never rename.</summary>
        private const string TraitKey = "storytraits/GravitasToolkit_GeothermalHeatPump";

        /// <summary>The new-game screen shows "&lt;icon&gt;" in lists and "&lt;icon minus _icon&gt;_image" as the large picture.</summary>
        private const string IconName = "GravitasToolkit_GeothermalHeatPump_icon";
        private const string ImageName = "GravitasToolkit_GeothermalHeatPump_image";

        /// <summary>The game's own art: the colony achievement badge for activating the geothermal plant.</summary>
        private const string GameSpriteName = "geothermalplant";

        /// <summary>Marks a world that already places the heat pump (all Ceres worlds, also the "shattered_" variant).</summary>
        private const string ControllerTemplateMarker = "geothermal_controller";

        /// <summary>Cluster tag carried by every cluster that has the heat pump (used by the achievement).</summary>
        private const string GeothermalClusterTag = "GeothermalImperative";

        /// <summary>
        /// The game's six stories use 0-5 and the list is sorted by this value. The sandbox Story Trait
        /// tool defaults to the LAST story, and this one has no sandbox stamp, so it must not sort last:
        /// 4 puts it just before Hijacked Headquarters (5), which stays last.
        /// </summary>
        private const int DisplayOrder = 4;

        // Rules adapted from the DLC2 world files (CeresSpacedOutAsteroid, MiniShatteredGeoAsteroid):
        // the heat pump just above the bottom layer, three vents in or near it. Like the game's own
        // story traits, it stays out of the start biome and its neighbours (ignored on worlds without a
        // start). Story traits are placed after the world's own templates, and this one after every
        // other story trait of that world, so it cannot crowd anything out; if it fits no world, the
        // colony is generated without it (see ScenarioTraitHost).
        private const string TraitYaml =
            "name: " + NameKey + "\n" +
            "description: " + DescriptionKey + "\n" +
            "icon: " + IconName + "\n" +
            "colorHex: FFFFFF\n" +
            "additionalWorldTemplateRules:\n" +
            "  - names:\n" +
            "      - dlc2::poi/geothermal/geothermal_controller\n" +
            "    listRule: GuaranteeAll\n" +
            "    priority: 500\n" +
            "    useRelaxedFiltering: true\n" +
            "    allowExtremeTemperatureOverlap: true\n" +
            "    allowedCellsFilter:\n" +
            "      - command: Replace\n" +
            "        tagcommand: DistanceFromTag\n" +
            "        tag: AtDepths\n" +
            "        minDistance: 1\n" +
            "        maxDistance: 3\n" +
            "      - command: ExceptWith\n" +
            "        tagcommand: DistanceFromTag\n" +
            "        tag: AtEdge\n" +
            "        minDistance: 0\n" +
            "        maxDistance: 0\n" +
            "      - command: ExceptWith\n" +
            "        tagcommand: AtTag\n" +
            "        tag: NoGlobalFeatureSpawning\n" +
            "      - command: ExceptWith\n" +
            "        tagcommand: DistanceFromTag\n" +
            "        tag: AtStart\n" +
            "        minDistance: 0\n" +
            "        maxDistance: 1\n" +
            "        ignoreIfMissingTag: true\n" +
            "  - names:\n" +
            "      - dlc2::poi/geothermal/geothermal_vent_1\n" +
            "      - dlc2::poi/geothermal/geothermal_vent_2\n" +
            "      - dlc2::poi/geothermal/geothermal_vent_3\n" +
            "      - dlc2::poi/geothermal/geothermal_vent_1\n" +
            "      - dlc2::poi/geothermal/geothermal_vent_2\n" +
            "      - dlc2::poi/geothermal/geothermal_vent_3\n" +
            "    listRule: GuaranteeRange\n" +
            "    range:\n" +
            "      X: 3\n" +
            "      Y: 3\n" +
            "    priority: 400\n" +
            "    useRelaxedFiltering: true\n" +
            "    allowExtremeTemperatureOverlap: true\n" +
            "    allowDuplicates: true\n" +
            "    allowedCellsFilter:\n" +
            "      - command: Replace\n" +
            "        tagcommand: DistanceFromTag\n" +
            "        tag: AtDepths\n" +
            "        minDistance: 0\n" +
            "        maxDistance: 3\n" +
            "      - command: ExceptWith\n" +
            "        tagcommand: DistanceFromTag\n" +
            "        tag: AtEdge\n" +
            "        minDistance: 0\n" +
            "        maxDistance: 0\n" +
            "      - command: ExceptWith\n" +
            "        tagcommand: AtTag\n" +
            "        tag: NoGlobalFeatureSpawning\n" +
            "      - command: ExceptWith\n" +
            "        tagcommand: DistanceFromTag\n" +
            "        tag: AtStart\n" +
            "        minDistance: 0\n" +
            "        maxDistance: 1\n" +
            "        ignoreIfMissingTag: true\n";

        private static GeothermalStoryTrait instance;

        public GeothermalStoryTrait()
        {
            instance = this;
        }

        public override string Id => "GeothermalStoryTrait";

        public override bool IsWanted(Options options) => options.GeothermalStoryTrait;

        protected override void InstallPatches()
        {
            InstallScenarioHost();
            RegisterScenarioTrait(new ScenarioStoryTrait
            {
                LogName = "GeothermalStoryTrait",
                StoryId = StoryId,
                TraitKey = TraitKey,
                DisplayOrder = DisplayOrder,
                RequiredDlcId = DlcManager.DLC2_ID,
                MissingDlcReason = "the colony does not include Frosty Planet Pack content",
                TraitYaml = TraitYaml,
                NameKey = NameKey,
                DescriptionKey = DescriptionKey,
                IconName = IconName,
                ImageName = ImageName,
                GameSpriteName = GameSpriteName,
                NotPlacedTitle = () => Text.NotPlacedTitle,
                NotPlacedTooltip = () => Text.NotPlacedTooltip,
                OwnerActive = () => instance != null && instance.Active,
                LayoutHasIt = LayoutHasPlant,
                ClusterHasIt = ClusterHasController,
                ClusterHasItReason = "the cluster already has a Geothermal Heat Pump",
                // A Ceres cluster whose Ceres asteroid was replaced in Customize Cluster keeps its imperative.
                ForceFor = cluster => cluster.clusterLayout?.clusterTags != null && cluster.clusterLayout.clusterTags.Contains(GeothermalClusterTag)
                    && !ClusterHasController(cluster),
                LayoutForces = LayoutForcesPlant,
            });
        }

        /// <summary>For the screen summary: a Ceres cluster whose asteroids, as chosen in Customize Cluster, no longer bring the plant.</summary>
        private static bool LayoutForcesPlant(ClusterLayout layout)
        {
            if (layout.clusterTags == null || !layout.clusterTags.Contains(GeothermalClusterTag))
            {
                return false;
            }
            List<ProcGen.World> worlds = ClusterSetupModel.EffectiveWorlds(layout, out ClusterSetupState state);
            return state != null && !worlds.Exists(w => HasControllerTemplate(w?.worldTemplateRules));
        }

        /// <summary>For the screen summary: a Ceres cluster, or an asteroid chosen in Customize Cluster that brings the plant (unless removed there).</summary>
        private static bool LayoutHasPlant(ClusterLayout layout)
        {
            if (layout.clusterTags != null && layout.clusterTags.Contains(GeothermalClusterTag))
            {
                return true;
            }
            List<ProcGen.World> worlds = ClusterSetupModel.EffectiveWorlds(layout, out ClusterSetupState state);
            return (state == null || !state.RemoveGeothermal) && worlds.Exists(ClusterSetupModel.HasGeothermal);
        }

        private static bool ClusterHasController(ProcGenGame.Cluster cluster)
        {
            foreach (ProcGenGame.WorldGen worldGen in cluster.worlds)
            {
                if (HasControllerTemplate(worldGen?.Settings?.world?.worldTemplateRules))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool HasControllerTemplate(List<ProcGen.World.TemplateSpawnRules> rules)
        {
            if (rules == null)
            {
                return false;
            }
            foreach (ProcGen.World.TemplateSpawnRules rule in rules)
            {
                if (rule?.names == null)
                {
                    continue;
                }
                foreach (string name in rule.names)
                {
                    if (name != null && name.IndexOf(ControllerTemplateMarker, StringComparison.Ordinal) >= 0)
                    {
                        return true;
                    }
                }
            }
            return false;
        }
    }
}
