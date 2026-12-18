using System.Collections.Generic;

namespace GravitasToolkit.Features.NewColony
{
    public enum ProblemSeverity
    {
        Info,
        Warning,
        /// <summary>Generation would fail or the colony would break.</summary>
        Error,
    }

    public sealed class SetupProblem
    {
        public ProblemSeverity Severity;
        /// <summary>Stable key, e.g. "HexTaken", "SizeSmall" (for tests and icons).</summary>
        public string Code;
        /// <summary>One short line for the player.</summary>
        public string Text;
        /// <summary>What follows from it, shown behind "?" (may be null).</summary>
        public string Detail;
        /// <summary>Asteroid index it concerns, or -1.</summary>
        public int Asteroid = -1;
        /// <summary>Point of interest index it concerns, or -1.</summary>
        public int Poi = -1;
        /// <summary>A world path the band offers to add ("Add ..."), or null.</summary>
        public string FixWorld;

        public override string ToString() => Severity + " " + Code + ": " + Text;
    }

    public enum ChangeScope
    {
        Cluster,
        Asteroid,
        Settings,
    }

    public sealed class ChangeLine
    {
        public ChangeScope Scope;
        /// <summary>Asteroid index for Scope.Asteroid, else -1.</summary>
        public int Asteroid = -1;
        /// <summary>Stable key: "World", "Added", "Removed", "Radius", "Hex", "Traits", "Seasons", "Sunlight", "Radiation", "NorthernLights", "Size", "Geysers", "Landmarks", "Biomes" (Minnow's, on the start), "Pois", "Stories", "Setting", "Mixing", "SetPiece".</summary>
        public string Kind;
        public string Text;

        public override string ToString() => Kind + ": " + Text;
    }

    public sealed class ClusterInfo
    {
        public string Id;
        public string Name;
        public string Description;
        /// <summary>ProcGen.ClusterLayout.ClusterCategory: 0 Vanilla, 1 Classic (Spaced Out, base-game style), 2 Spaced Out, 3 Special.</summary>
        public int Category;
        public int Radius;
        public int MenuOrder;
        public int Difficulty;
        public string StartWorld;
        public List<string> Worlds = new List<string>();
        public List<string> Tags = new List<string>();
        public List<string> RequiredDlcs = new List<string>();
        /// <summary>The cluster always uses this seed (the seed cannot be rolled), or -1.</summary>
        public int FixedSeed = -1;
    }

    public sealed class WorldInfo
    {
        public string Path;
        public string Name;
        public string Description;
        /// <summary>Asteroid art: kanim name (Spaced Out) or sprite name; may be empty (use the default asteroid).</summary>
        public string Icon;
        public int Width;
        public int Height;
        public List<string> RequiredDlcs = new List<string>();
        /// <summary>Has a Printing Pod start: may be the starting asteroid.</summary>
        public bool CanStart;
        /// <summary>Has a start location (start or warp worlds): may carry the teleporter's far end.</summary>
        public bool HasStartLocation;
        /// <summary>Its own rules roll world traits.</summary>
        public bool RollsTraits;
        /// <summary>Its template rules pin templates at fixed coordinates: resizing it may break them.</summary>
        public bool FixedLayout;
        public List<string> OwnSeasons = new List<string>();
        public string OwnSunlight;
        public string OwnRadiation;
        public string OwnNorthernLights;
        public List<string> OwnLandmarks = new List<string>();
    }

    public sealed class WorldChoice
    {
        public WorldInfo World;
        /// <summary>Why it cannot be used in this colony (e.g. its content pack is off in Content), or null.</summary>
        public string Unavailable;
        /// <summary>Already in the cluster (a copy is allowed).</summary>
        public bool InCluster;
        /// <summary>The slot's own asteroid.</summary>
        public bool IsOwn;
        /// <summary>The asteroid now in the slot.</summary>
        public bool IsCurrent;
    }

    public sealed class TraitInfo
    {
        public string Id;
        public string Name;
        public string Description;
        public string ColorHex;
        /// <summary>Sprite name (Assets.GetSprite), from the trait's file name.</summary>
        public string Icon;
        /// <summary>The asteroid's own rules can roll it.</summary>
        public bool Usual;
        /// <summary>Trait ids the game never rolls together with this one (informative: combining is allowed).</summary>
        public List<string> NeverWith = new List<string>();
    }

    public sealed class SeasonInfo
    {
        /// <summary>The season stored when the tile is ticked (the asteroid's own one when it is among <see cref="Ids"/>).</summary>
        public string Id;
        /// <summary>Every season id this entry stands for: seasons identical in showers and timing are one entry.</summary>
        public List<string> Ids = new List<string>();
        public string Name;
        /// <summary>What falls, one short name per kind ("Iron", "Gold"); empty: it sends nothing.</summary>
        public List<string> Showers = new List<string>();
        /// <summary>Prefab ids for the icons of <see cref="Showers"/> (cluster-map shower or comet; may be empty).</summary>
        public List<string> ShowerPrefabs = new List<string>();
        /// <summary>Cycles between showers.</summary>
        public float PeriodCycles;
        /// <summary>Set when another entry drops the same things: the period in a few characters ("14c"), else null.</summary>
        public string Note;
        public bool Own;
        public string Unavailable;
    }

    public sealed class FixedLevelInfo
    {
        public string Id;
        public string Name;
        /// <summary>Lux for sunlight, rads per cycle for cosmic radiation, 0/1 for northern lights.</summary>
        public int Value;
    }

    public sealed class GeyserTypeInfo
    {
        /// <summary>Type id, e.g. "steam" (key of GeyserSetup.Added).</summary>
        public string Id;
        public string PrefabId;
        public string Name;
        public string Element;
        public float Temperature;
        public string Unavailable;
    }

    public sealed class GeyserSummary
    {
        /// <summary>Certain geysers: the asteroid's guarantee rules, then the added ones.</summary>
        public List<GeyserRow> Guaranteed = new List<GeyserRow>();
        /// <summary>Try rules of the asteroid: placed while there is room.</summary>
        public List<GeyserRow> Usually = new List<GeyserRow>();
        /// <summary>Random geysers (type decided where they land): the asteroid's own number and the chosen one.</summary>
        public int RandomOwn;
        public int Random;
        /// <summary>The total asked is unusually high for this asteroid's area: some may not fit (never blocks).</summary>
        public bool MayNotFit;
        /// <summary>Geysers the asteroid always has (and set-pieces no forced geyser can replace).</summary>
        public int Mandatory;
        /// <summary>Geysers the player forced (the added ones).</summary>
        public int Forced;
        /// <summary>The asteroid's random places (its geyser Try rules and random geysers): how many the player can force.</summary>
        public int Capacity;
        /// <summary>Random places left once the forced ones took theirs.</summary>
        public int RandomLeft;
        /// <summary>Geysers on the asteroid: mandatory, forced and random.</summary>
        public int Total;
        /// <summary>What the random places can turn into (prefab ids).</summary>
        public List<string> RandomPrefabs = new List<string>();
    }

    public sealed class GeyserRow
    {
        /// <summary>Key for GeyserSetup.Own (own rules), or the type id for added rows.</summary>
        public string Key;
        /// <summary>Geyser prefab ids; several = "one of these".</summary>
        public List<string> Prefabs = new List<string>();
        public List<string> Names = new List<string>();
        public int Count;
        public int OwnCount;
        public bool Added;
        /// <summary>Can be lowered or removed (own rules holding only geyser templates, and added rows).</summary>
        public bool Removable;
        /// <summary>Why not removable (e.g. part of a biome set-piece), or null.</summary>
        public string Fixed;
    }

    public sealed class LandmarkInfo
    {
        public string Id;
        public string Name;
        public string Description;
        /// <summary>Sprite or kanim name for an icon (may be empty).</summary>
        public string Icon;
        /// <summary>At most one in the colony (adding it elsewhere moves it).</summary>
        public bool Single;
    }

    public sealed class PoiTypeInfo
    {
        public string Id;
        public string Name;
        public string Description;
        public bool IsTear;
        public bool IsArtifact;
        /// <summary>
        /// Name of the artifact it turns into when the colony starts (Russell's Teapot: it drops its artifact into its hex and
        /// removes itself), else null. Such a point of interest is no starmap object in the colony.
        /// </summary>
        public string BecomesArtifact;
        /// <summary>Prefab id of that artifact (for its picture).</summary>
        public string BecomesArtifactId;
        public bool IsHarvestable;
        public float CapacityMinKg;
        public float CapacityMaxKg;
        public float RefillMinCycles;
        public float RefillMaxCycles;
        /// <summary>Element names and their share (0..1) of what is harvested.</summary>
        public List<KeyValuePair<string, float>> Elements = new List<KeyValuePair<string, float>>();
    }

    public sealed class StoryInfo
    {
        public string Id;
        public string Name;
        public string Description;
        public string Icon;
        public string Image;
        /// <summary>A GravitasToolkit set-piece story (Geothermal Heat Pump, Demolior, Minnow).</summary>
        public bool SetPiece;
        /// <summary>An asteroid of the cluster already brings this set-piece: shown as Keep/Off (ColonyCatalog.SetPieceRemoved) instead of a tick.
        /// A set-piece that cannot be left out (Minnow) is unavailable there instead.</summary>
        public bool ClusterBrings;
        /// <summary>Part of the cluster's victory imperative.</summary>
        public bool Imperative;
        /// <summary>Why it cannot be ticked in this colony, or null.</summary>
        public string Unavailable;
    }

    public enum SettingKind
    {
        Quality,
        ContentPack,
        AsteroidRemix,
        BiomeRemix,
    }

    public sealed class SettingInfo
    {
        public string Id;
        public SettingKind Kind;
        public string Name;
        public string Tooltip;
        public List<SettingLevelInfo> Levels = new List<SettingLevelInfo>();
        public string DefaultLevel;
        public string NoSweatLevel;
        /// <summary>Content pack id for ContentPack rows; the pack a remix needs otherwise (may be empty).</summary>
        public string Dlc;
        /// <summary>World or subworld file of a remix.</summary>
        public string WorldgenPath;
        /// <summary>Why it cannot be changed in this colony (locked or not applicable), or null.</summary>
        public string Unavailable;
    }

    public sealed class SettingLevelInfo
    {
        public string Id;
        public string Name;
        public string Tooltip;
    }
}
