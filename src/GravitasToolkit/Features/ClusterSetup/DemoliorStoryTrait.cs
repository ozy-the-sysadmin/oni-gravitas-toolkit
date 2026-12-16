using System;
using System.Collections.Generic;
using Klei.CustomSettings;
using ProcGen;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    using World = ProcGen.World;

    /// <summary>
    /// The Prehistoric Planet Pack's Demolior impactor as a story trait for any cluster. What makes
    /// Demolior in the game's own data (dlc4 Prehistoric worlds): the world season "LargeImpactor" on
    /// the starting asteroid (its event targets that world), the fixed trait
    /// "largeImpactorFragmentsAllowed", the Gravitas blaster ruins template (a Missile Launcher and
    /// missile lockers, placed in the Prehistoric surface biome) and the "DemoliorDifficulty" setting
    /// (impact time; "Off" disables the event).
    ///
    /// Here: the season and fixed trait go on the starting asteroid when the trait is generated
    /// (ScenarioStoryTrait.ApplyToCluster), and the ruins are the trait's template, placed just below
    /// the surface of the first asteroid with room (non-fatal like every scenario trait). The game shows
    /// the Demolior setting only in clusters tagged "DemoliorImperative"; elsewhere its stored value is
    /// used, and "Off" is turned to "Default" (the player asked for the impactor). Victory conditions
    /// come from the cluster's tags, so outside Prehistoric clusters there is no "defeat Demolior"
    /// imperative; the event itself does not need the tag.
    /// </summary>
    internal static class DemoliorStoryTrait
    {
        /// <summary>Texts under the keys the trait's YAML names (STRINGS.GRAVITASTOOLKIT.STORY_TRAITS.&lt;trait&gt;): NAME,
        /// DESCRIPTION, DESCRIPTION_SHORT (the base-game destination screen's tooltip), then the not-placed notice.</summary>
        internal static class Text
        {
            public static LocString Name = "Demolior";
            public static LocString Description =
                "Demolior, a large asteroid, is on a collision course with the starting asteroid. Adds the Prehistoric Planet Pack's impactor to the starting asteroid, and the ruins of a Gravitas blaster with a Missile Launcher just below the surface.\n\n" +
                "The time to impact follows the Demolior setting (Default where the cluster does not offer it). Requires Prehistoric Planet Pack content in the colony; not added where the starting asteroid already has Demolior.";
            public static LocString DescriptionShort = "Demolior, a large asteroid, is on a collision course with the starting asteroid. Comes with the ruins of a Gravitas blaster.";
            public static LocString NotPlacedTitle = "Blaster ruins not placed";
            public static LocString NotPlacedTooltip =
                "The Gravitas blaster ruins of the Demolior story trait did not fit on any asteroid. Demolior still comes; the Missile Launcher can be researched.";
        }

        private const string StringsRoot = "STRINGS.GRAVITASTOOLKIT.STORY_TRAITS.DEMOLIOR";
        private const string NameKey = StringsRoot + ".NAME";
        private const string DescriptionKey = StringsRoot + ".DESCRIPTION";

        /// <summary>Saved in colonies: never rename.</summary>
        internal const string StoryId = "GravitasToolkit_Demolior";
        private const string TraitKey = "storytraits/GravitasToolkit_Demolior";

        private const string IconName = "GravitasToolkit_Demolior_icon";
        private const string ImageName = "GravitasToolkit_Demolior_image";

        /// <summary>The game's own art: the colony achievement badge for defeating Demolior.</summary>
        private const string GameSpriteName = "blast_line_of_defense";

        private const string Season = "LargeImpactor";
        private const string DifficultyOff = "Off";
        private const string DifficultyDefault = "Default";

        // Just below the surface, away from the edges and the start biome.
        private const string TraitYaml =
            "name: " + NameKey + "\n" +
            "description: " + DescriptionKey + "\n" +
            "icon: " + IconName + "\n" +
            "colorHex: FFFFFF\n" +
            "additionalWorldTemplateRules:\n" +
            "  - names:\n" +
            "      - dlc4::poi/blaster_ruins\n" +
            "    listRule: GuaranteeOne\n" +
            "    priority: 500\n" +
            "    useRelaxedFiltering: true\n" +
            "    allowExtremeTemperatureOverlap: true\n" +
            "    allowedCellsFilter:\n" +
            "      - command: Replace\n" +
            "        tagcommand: DistanceFromTag\n" +
            "        tag: AtSurface\n" +
            "        minDistance: 1\n" +
            "        maxDistance: 2\n" +
            "      - command: ExceptWith\n" +
            "        tagcommand: DistanceFromTag\n" +
            "        tag: AtEdge\n" +
            "        minDistance: 0\n" +
            "        maxDistance: 3\n" +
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
                LogName = "DemoliorStoryTrait",
                StoryId = StoryId,
                TraitKey = TraitKey,
                DisplayOrder = 4,
                RequiredDlcId = DlcManager.DLC4_ID,
                MissingDlcReason = "the colony does not include Prehistoric Planet Pack content",
                TraitYaml = TraitYaml,
                NameKey = NameKey,
                DescriptionKey = DescriptionKey,
                IconName = IconName,
                ImageName = ImageName,
                GameSpriteName = GameSpriteName,
                NotPlacedTitle = () => Text.NotPlacedTitle,
                NotPlacedTooltip = () => Text.NotPlacedTooltip,
                OwnerActive = ownerActive,
                LayoutHasIt = LayoutHasIt,
                ClusterHasIt = cluster => cluster.worlds.Exists(w => w?.Settings?.world?.seasons != null && w.Settings.world.seasons.Contains(Season)),
                ClusterHasItReason = "an asteroid of the cluster already has Demolior",
                ApplyToCluster = Apply,
                // A Prehistoric cluster whose Prehistoric asteroid was replaced in Customize Cluster keeps its imperative,
                // unless the player removed Demolior (then the game's own setting is Off).
                ForceFor = cluster => cluster.clusterLayout?.clusterTags != null && cluster.clusterLayout.clusterTags.Contains(ClusterSetupModel.DemoliorImperativeTag)
                    && !cluster.worlds.Exists(w => w?.Settings?.world?.seasons != null && w.Settings.world.seasons.Contains(Season))
                    && !Removed(cluster.Id),
                LayoutForces = LayoutForces,
                RemovedFor = Removed,
            };
        }

        /// <summary>"Keep the Demolior impactor" unticked in Customize Cluster, where it applies.</summary>
        private static bool Removed(string clusterId)
        {
            return ClusterSetupModel.DemoliorRemoved(ClusterSetupModel.Original(clusterId), ClusterSetupModel.Get(clusterId));
        }

        private static bool LayoutHasIt(ClusterLayout layout)
        {
            List<World> worlds = ClusterSetupModel.EffectiveWorlds(layout, out ClusterSetupState state);
            return (state == null || !state.RemoveDemolior) && worlds.Exists(ClusterSetupModel.HasDemolior);
        }

        /// <summary>A Prehistoric cluster whose asteroids, as chosen, no longer bring Demolior (and the player did not remove it).</summary>
        private static bool LayoutForces(ClusterLayout layout)
        {
            if (layout.clusterTags == null || !layout.clusterTags.Contains(ClusterSetupModel.DemoliorImperativeTag))
            {
                return false;
            }
            List<World> worlds = ClusterSetupModel.EffectiveWorlds(layout, out ClusterSetupState state);
            return state != null && !Removed(layout.filePath) && !worlds.Exists(ClusterSetupModel.HasDemolior);
        }

        /// <summary>
        /// A new starmap impactor, before it spawns: aimed at its event's asteroid. The game aims it at world 0 and sets
        /// its course only after LargeImpactorStatus has started, so until then it heads for hex (0, 0). Both are the
        /// starting asteroid only where the cluster lists the start first and places it at the centre; elsewhere the
        /// impactor finds no path, LargeImpactorStatus reads no time left and Demolior lands at once on world 0's
        /// columns (and ClusterMapLargeImpactor.Instance.Setup throws when world 0 is hidden). The def is shared by
        /// every impactor; Setup and LargeImpactorCrashStamp.OnSpawn read it when the impactor spawns.
        /// </summary>
        internal static void AimNew(GameObject impactor, int eventWorldId)
        {
            ClusterMapLargeImpactor.Def def = impactor.GetDef<ClusterMapLargeImpactor.Def>();
            WorldContainer world = ClusterManager.Instance.GetWorld(eventWorldId);
            if (def == null || world == null || !impactor.TryGetComponent(out ClusterDestinationSelector selector))
            {
                return;
            }
            AxialI location = world.GetComponent<ClusterGridEntity>().Location;
            if (def.destinationWorldID == eventWorldId && selector.GetDestination() == location)
            {
                return;
            }
            AxialI previous = selector.GetDestination();
            Log.Info("DemoliorStoryTrait: the impactor heads for world " + eventWorldId + " at (" + location.R + ", " + location.Q + ") (its event's asteroid), not world " +
                def.destinationWorldID + " at (" + previous.R + ", " + previous.Q + ").");
            def.destinationWorldID = eventWorldId;
            selector.SetDestination(location);
        }

        private static void Apply(ProcGenGame.Cluster cluster)
        {
            World start = cluster.currentWorld?.Settings?.world;
            if (start == null)
            {
                Log.Warn("DemoliorStoryTrait: no starting asteroid; the impactor is not added.");
                return;
            }
            if (!start.seasons.Contains(Season))
            {
                start.AddSeasons(new List<string> { Season });
            }
            start.fixedTraits.RemoveAll(t => t != null && t.StartsWith("largeImpactorFragments", StringComparison.Ordinal));
            start.fixedTraits.Add(TUNING.FIXEDTRAITS.LARGEIMPACTORFRAGMENTS.NAME.ALLOWED);
            Log.Info("DemoliorStoryTrait: season " + Season + " and fixed trait " + TUNING.FIXEDTRAITS.LARGEIMPACTORFRAGMENTS.NAME.ALLOWED +
                " added to " + start.filePath + ".");
            CustomGameSettings settings = CustomGameSettings.Instance;
            if (settings == null)
            {
                return;
            }
            string level = settings.GetCurrentQualitySetting(CustomGameSettingConfigs.DemoliorDifficulty)?.id;
            bool offered = cluster.clusterLayout?.clusterTags != null && cluster.clusterLayout.clusterTags.Contains(ClusterSetupModel.DemoliorImperativeTag);
            if (level == DifficultyOff && !offered)
            {
                settings.SetQualitySetting(CustomGameSettingConfigs.DemoliorDifficulty, DifficultyDefault);
                Log.Info("DemoliorStoryTrait: the Demolior setting was Off and is not shown for this cluster; set to Default.");
            }
            else
            {
                Log.Info("DemoliorStoryTrait: Demolior setting " + level + ".");
            }
        }
    }
}
