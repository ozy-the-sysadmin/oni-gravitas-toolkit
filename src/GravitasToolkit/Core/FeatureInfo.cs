using System;

namespace GravitasToolkit.Core
{
    /// <summary>Where a feature is listed in the options screen. Display names are in <see cref="OptionsText"/>.</summary>
    internal enum FeatureCategory
    {
        Duplicants,
        Buildings,
        Automation,
        Rooms,
        Robots,
        Storage,
        Information,
        Interface,
        WorldGeneration,
        Sandbox,
        /// <summary>Options that no feature claims. Never given in a <see cref="FeatureInfoAttribute"/>.</summary>
        Other,
    }

    /// <summary>Facts about a feature shown as chips on its card. "Restart needed" is not here: it comes from the
    /// PLib [RestartRequired] attribute on the feature's options, which also makes PLib's own dialog prompt.</summary>
    [Flags]
    internal enum FeatureTags
    {
        None = 0,
        /// <summary>Adds a building to the build menu.</summary>
        AddsBuildings = 1,
        /// <summary>Makes the game easier or harder than the base game, not only more convenient.</summary>
        ChangesBalance = 2,
        /// <summary>Keeps data in the colony's save file.</summary>
        SavedWithColony = 4,
    }

    /// <summary>The DLCs a feature needs to do anything. Several flags mean all of them.</summary>
    [Flags]
    internal enum FeatureDlc
    {
        None = 0,
        SpacedOut = 1,
        FrostyPlanet = 2,
        BionicBooster = 4,
    }

    /// <summary>
    /// Describes a feature for the options screen. Put it on the <see cref="Feature"/> subclass, so the list the
    /// screen shows is built from <see cref="FeatureRegistry"/> and cannot drift from it. A feature without it is
    /// still shown, under <see cref="FeatureCategory.Other"/>.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    internal sealed class FeatureInfoAttribute : Attribute
    {
        public FeatureInfoAttribute(FeatureCategory category, string icon)
        {
            Category = category;
            Icon = icon;
        }

        public FeatureCategory Category { get; }

        /// <summary>
        /// The card's icon, taken from the game at run time: '|'-separated candidates tried in order, each
        /// "sprite:&lt;Assets sprite name&gt;" or "building:&lt;prefab id&gt;" (any prefab with a "ui" anim, critters too).
        /// </summary>
        public string Icon { get; }

        public FeatureTags Tags { get; set; }

        public FeatureDlc Dlc { get; set; }

        /// <summary>Card title for a feature without a single on/off option; otherwise that option's title is used.</summary>
        public string Title { get; set; }

        /// <summary>One sentence for the card, when the first sentence of the main option's description does not read
        /// well on its own.</summary>
        public string Summary { get; set; }

        /// <summary>Author of the Workshop mod whose idea this feature re-implements (shown in the help pane and README);
        /// null for an idea of our own. Never translated.</summary>
        public string IdeaBy { get; set; }

        /// <summary>Title of that Workshop mod, as its page names it. Never translated.</summary>
        public string IdeaMod { get; set; }
    }

    /// <summary>
    /// Ties an option to a feature whose id its property name does not start with. By default an option belongs to
    /// the feature whose <see cref="Feature.Id"/> is the longest prefix of the property name, and the bool property
    /// named exactly like the id is the feature's on/off switch.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = false)]
    internal sealed class FeatureOptionAttribute : Attribute
    {
        public FeatureOptionAttribute(string featureId)
        {
            FeatureId = featureId;
        }

        public string FeatureId { get; }
    }
}
