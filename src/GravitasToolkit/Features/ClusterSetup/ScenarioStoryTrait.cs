using System;
using ProcGen;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// A set-piece that the game only generates in particular clusters, offered as a story trait in the
    /// new-game screen. Registered with <see cref="ScenarioTraitHost"/>, which does all the work: the
    /// worldgen trait, the Db story, the screen rules (never picked at random, hidden where it would not
    /// be generated) and the non-fatal placement (the colony is generated without it if it fits nowhere).
    /// </summary>
    internal sealed class ScenarioStoryTrait
    {
        /// <summary>Log prefix and warning key.</summary>
        public string LogName;

        /// <summary>Db story id. Saved in colonies (StoryInstance.storyId): never rename.</summary>
        public string StoryId;

        /// <summary>Key in SettingsCache's story trait table; saved as a world's story trait id: never rename.</summary>
        public string TraitKey;

        /// <summary>Position in the story list; the game's six use 0-5 (see GeothermalStoryTrait for the sandbox catch).</summary>
        public int DisplayOrder;

        /// <summary>The DLC that owns the content. Nothing is registered unless it is installed and enabled, nothing is placed unless the colony includes it.</summary>
        public string RequiredDlcId;

        /// <summary>Used in "not placed because ..." log lines, e.g. "the colony does not include Frosty Planet Pack content".</summary>
        public string MissingDlcReason;

        /// <summary>Worldgen trait definition (ProcGen.WorldTrait YAML).</summary>
        public string TraitYaml;

        /// <summary>String keys referenced by the YAML. Their texts (and "&lt;DescriptionKey&gt;_SHORT", the base-game tooltip)
        /// are LocString fields of the trait's string table (Core/StringTables.cs), so they are in the game's string table
        /// from load and translated with the rest.</summary>
        public string NameKey;
        public string DescriptionKey;

        /// <summary>The icon name in the YAML, its large picture name ("&lt;icon minus _icon&gt;_image"), and the game sprite both point at.</summary>
        public string IconName;
        public string ImageName;
        public string GameSpriteName;

        /// <summary>Notification shown in the new colony when the trait fitted on no asteroid.</summary>
        public Func<string> NotPlacedTitle;
        public Func<string> NotPlacedTooltip;

        /// <summary>True while the owning feature's option is on.</summary>
        public Func<bool> OwnerActive;

        /// <summary>The cluster already generates this set-piece by itself (checked on the layout, for the screen summary). Optional.</summary>
        public Func<ClusterLayout, bool> LayoutHasIt;

        /// <summary>The resolved cluster (after world mixing) already places this set-piece. Optional.</summary>
        public Func<ProcGenGame.Cluster, bool> ClusterHasIt;

        /// <summary>Log text for <see cref="ClusterHasIt"/>, e.g. "the cluster already has a Geothermal Heat Pump".</summary>
        public string ClusterHasItReason;

        /// <summary>
        /// Optional: called on the main thread, before any world is generated, when the trait will be
        /// offered to the worlds. For a set-piece that is more than templates (e.g. a season on the
        /// starting asteroid), applied to the generation's own world copies.
        /// </summary>
        public Action<ProcGenGame.Cluster> ApplyToCluster;

        /// <summary>
        /// Offered to the starting asteroid first, then the asteroid at the far end of the teleporter, then the others
        /// from the nearest to the start, before the game's story traits on each (story traits belong on the main
        /// asteroids); the generation order is made so (ScenarioTraitHost.OutwardOrder). False: offered to every world
        /// in the game's generation order, after the game's story traits.
        /// </summary>
        public bool FromStartOutward;

        /// <summary>
        /// Optional: called on the worldgen thread just before and just after the game applies the biome
        /// remixes (WorldgenMixing.DoSubworldMixing), while the trait is to be placed. For a set-piece that
        /// needs biomes the starting asteroid may lack; acts on the generation's own world copies.
        /// </summary>
        public Action<ProcGenGame.Cluster> BeforeSubworldMixing;
        public Action<ProcGenGame.Cluster> AfterSubworldMixing;

        /// <summary>
        /// Optional, for a <see cref="FromStartOutward"/> trait: called on the worldgen thread just before each asteroid
        /// after the start is generated, while the trait has not been placed. Acts on that world's generation copy
        /// (its subworld lists are read when its layout is made, right after).
        /// </summary>
        public Action<ProcGen.World> BeforeLaterWorld;

        /// <summary>Optional: called on the worldgen thread when the cluster's generation ends, whatever the result.</summary>
        public System.Action GenerationEnded;

        /// <summary>
        /// Optional: true when the cluster needs this set-piece although the player did not tick the
        /// trait: a cluster whose victory imperative assumes it (cluster tag) after its own asteroid
        /// that carried it was swapped out in Customize Cluster.
        /// </summary>
        public Func<ProcGenGame.Cluster, bool> ForceFor;

        /// <summary>
        /// Optional: the screen-side twin of <see cref="ForceFor"/>, on the cluster's layout with the
        /// player's choices, so the destination summary lists the set-piece that will be added.
        /// </summary>
        public Func<ClusterLayout, bool> LayoutForces;

        /// <summary>
        /// Optional: true when the player removed this set-piece for the cluster (by cluster id) in
        /// Customize Cluster. The removal wins over a ticked story trait: it is not placed and not listed.
        /// </summary>
        public Func<string, bool> RemovedFor;

        /// <summary>
        /// Optional: the cluster tag (ColonyAchievement.clusterTag) of the victory this set-piece belongs to. A
        /// colony that has this story counts as carrying the tag, so the victory is shown and offered there.
        /// </summary>
        public string AchievementClusterTag;

        // Generation state. Set on the main thread before the worldgen thread starts, then read and
        // cleared on that thread (see ScenarioTraitHost).
        internal volatile WorldTrait PendingTrait;
        internal volatile bool NotPlacedNotice;
    }
}
