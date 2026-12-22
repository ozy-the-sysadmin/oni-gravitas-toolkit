using System;

namespace GravitasToolkit.Core
{
    /// <summary>Where a feature is listed in the options screen. Display names are in <see cref="OptionsText"/>.</summary>
    internal enum FeatureCategory
    {
        Duplicants,
        Buildings,
        /// <summary>Changes how one building of the base game works. Its tab lists every stage.</summary>
        Reworks,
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
        /// <summary>Adds to the game (Duplicants, rooms, mechanics, looks) rather than fixing or informing. Its chip is
        /// left out beside "Adds buildings", which says as much.</summary>
        AddsContent = 8,
    }

    /// <summary>How settled a feature is. A feature that is not <see cref="Stable"/> starts off for a new player (its
    /// switch's default is off, see <see cref="FeatureStages"/>) and is listed in its stage's tab, not in the categories.</summary>
    internal enum FeatureStage
    {
        /// <summary>Tested and settled.</summary>
        Stable,
        /// <summary>Works and was tested in game, but may still change in balance, looks or behaviour.</summary>
        Beta,
        /// <summary>New or experimental: may have bugs and change a lot.</summary>
        Alpha,
    }

    /// <summary>The DLCs a feature (or one option, <see cref="OptionDlcAttribute"/>) needs to do anything. Several
    /// flags mean all of them.</summary>
    [Flags]
    internal enum FeatureDlc
    {
        None = 0,
        SpacedOut = 1,
        FrostyPlanet = 2,
        BionicBooster = 4,
        PrehistoricPlanet = 8,
        AquaticPlanet = 16,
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

        /// <summary>
        /// Prefab id of the base-game building a <see cref="FeatureCategory.Reworks"/> feature changes. Its card carries
        /// the building's name in the game's language, and features naming the same building share one card, each as a
        /// change with its own switch and stage.
        /// </summary>
        public string Building { get; set; }

        public FeatureDlc Dlc { get; set; }

        public FeatureStage Stage { get; set; }

        /// <summary>Card title where neither the on/off option's title nor <see cref="Building"/>'s name fits.</summary>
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

    /// <summary>
    /// The DLCs one option needs on top of its feature's <see cref="FeatureInfoAttribute.Dlc"/>, for a setting that
    /// acts on part of a feature only (off-world remote control needs Spaced Out). The options screen greys its row
    /// where that content cannot be used.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = false)]
    internal sealed class OptionDlcAttribute : Attribute
    {
        public OptionDlcAttribute(FeatureDlc dlc)
        {
            Dlc = dlc;
        }

        public FeatureDlc Dlc { get; }
    }

    /// <summary>Starts a section of its feature's card: a heading above this option and those after it, up to the next
    /// section. For a card with six settings or more.</summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = false)]
    internal sealed class OptionSectionAttribute : Attribute
    {
        public OptionSectionAttribute(string title)
        {
            Title = title;
        }

        public string Title { get; }
    }

    /// <summary>A setting that does something only while another on/off setting of its feature is on: its row sits
    /// indented under that one and is greyed with it. Declare it after the switch.</summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = false)]
    internal sealed class OptionUnderAttribute : Attribute
    {
        public OptionUnderAttribute(string property)
        {
            Property = property;
        }

        public string Property { get; }
    }

    /// <summary>
    /// The value the base game uses where this setting has an equivalent (the zoom limit: 20). The options screen shows
    /// it in the card's base-game note, in the setting's help and as a mark on its slider.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = false)]
    internal sealed class GameValueAttribute : Attribute
    {
        public GameValueAttribute(object value)
        {
            Value = value;
        }

        public object Value { get; }
    }
}
