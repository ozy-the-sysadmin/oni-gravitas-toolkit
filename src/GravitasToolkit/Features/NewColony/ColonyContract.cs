using System.Collections.Generic;

namespace GravitasToolkit.Features.NewColony
{
    // Contract between the "New colony" window and everything else.
    //
    // How the window gets in:
    //   - It registers itself once: NewColonyFeature.Window = new MyWindow(); (any time after mod load).
    //   - The main menu's New Game then calls Window.Open(service, setup) instead of the game's setup screens
    //     (option on, not switched to the game's screens). Without a registered window the game's own flow runs.
    //   - NewColonyFeature.Service is the service (null while the option is off).
    //
    // Typical window flow:
    //   var s = NewColonyFeature.Service; var setup = s.CreateFromCurrentSettings(); var history = new ColonySetupHistory();
    //   on every edit: history.Push("label", setup); change the model; s.Refresh(setup); redraw;
    //   Start: if (!s.Validate(setup).Exists(p => p.Severity == ProblemSeverity.Error)) { close; s.Start(setup); }
    //   "Use the game's setup screens": close; s.UseGameScreens();
    // Every call is main-thread only. Nothing here changes game state except Start and UseGameScreens.

    /// <summary>Implemented by the window.</summary>
    public interface IColonySetupWindow
    {
        /// <summary>Opens the window on <paramref name="setup"/> (a fresh model, or the last one started when its generation failed).</summary>
        void Open(IColonySetupService service, ColonySetup setup);
    }

    public interface IColonySetupService
    {
        // ---- creating, refreshing, comparing ----

        /// <summary>The game's current new-game settings (cluster, seed, settings, stories, mixing) as a model; asteroids as the game would make them.</summary>
        ColonySetup CreateFromCurrentSettings();

        /// <summary>The cluster's own asteroids for this seed, keeping the settings, stories and mixing of <paramref name="settingsFrom"/> (null: current ones).</summary>
        ColonySetup Create(string clusterId, int seed, ColonySetup settingsFrom);

        /// <summary>Recomputes everything that follows the seed: remix slots, hexes of unpinned objects, the seed's traits, seeded points of interest. Call after any edit.</summary>
        void Refresh(ColonySetup setup);

        /// <summary>What "nothing changed" means for this setup: the cluster's own asteroids with this seed and the settings the session started with.</summary>
        ColonySetup Baseline(ColonySetup setup);

        /// <summary>Differences from Baseline, cluster-wide lines first, then per asteroid.</summary>
        List<ChangeLine> Changes(ColonySetup setup);

        int ChangeCount(ColonySetup setup);

        /// <summary>A random seed (the cluster's fixed coordinate when it has one: then the seed cannot change).</summary>
        int RandomSeed(ColonySetup setup);

        /// <summary>Sets the seed and refreshes (unpinned hexes, seed traits and remixes follow).</summary>
        void SetSeed(ColonySetup setup, int seed);

        /// <summary>Switches to another cluster: its own asteroids, this seed (or its fixed one), same settings.</summary>
        ColonySetup ChangeCluster(ColonySetup setup, string clusterId);

        /// <summary>Same seed, the cluster's own asteroids and points of interest, same game settings, stories and mixing.</summary>
        ColonySetup ResetAsteroids(ColonySetup setup);

        // ---- composition ----

        /// <summary>Puts <paramref name="world"/> in slot <paramref name="index"/> (start or not). Per-asteroid choices of the slot are reset; landmarks stay with the slot.</summary>
        void SetWorld(ColonySetup setup, int index, string world);

        /// <summary>A different random asteroid in this slot (prefers asteroids not yet in the cluster). False when there is none.</summary>
        bool RerollAsteroid(ColonySetup setup, int index, System.Random random);

        /// <summary>Adds an asteroid (pinned on <paramref name="at"/> when given). Returns its index.</summary>
        int AddAsteroid(ColonySetup setup, string world, HexPos? at);

        /// <summary>Adds a random addable asteroid; -1 when none. </summary>
        int AddRandomAsteroid(ColonySetup setup, System.Random random);

        /// <summary>Removes a non-start asteroid. Landmarks it carried move to the nearest remaining asteroid when <paramref name="keepLandmarks"/>.</summary>
        void RemoveAsteroid(ColonySetup setup, int index, bool keepLandmarks);

        /// <summary>Keeps the start; replaces the outer asteroids by a random set sized to the radius (count scaled by hex area).</summary>
        void NewAsteroidSet(ColonySetup setup, System.Random random);

        /// <summary>A new seed, new outer asteroids and new points of interest around the same start, at the same radius and counts.</summary>
        void RerollAll(ColonySetup setup, System.Random random);

        /// <summary>Adds random asteroids or removes some (outer rings first, edited ones last, never the start) to reach <paramref name="count"/>.</summary>
        void SetAsteroidCount(ColonySetup setup, int count, System.Random random);

        /// <summary>Adds points of interest (the seed's removed ones first, then random) or removes some (farthest first, edited ones and Tears last).</summary>
        void SetPoiCount(ColonySetup setup, int count, System.Random random);

        /// <summary>Points of interest that stay starmap objects (not those that become an artifact at the start).</summary>
        int MapPoiCount(ColonySetup setup);

        /// <summary>The most asteroids and map points of interest the starmap holds at the setup's radius.</summary>
        void CountRanges(ColonySetup setup, out int maxAsteroids, out int maxPois);

        /// <summary>A trait set drawn by the game's rules for this asteroid with <paramref name="random"/> (for "reroll traits"); not applied.</summary>
        List<string> RandomTraits(ColonySetup setup, int index, System.Random random);

        /// <summary>Back to the asteroid's own settings (traits from the seed, showers, light, size, geysers, landmarks).</summary>
        void ResetAsteroid(ColonySetup setup, int index);

        // ---- starmap ----

        /// <summary>Radius bounds the window offers (technical: every object needs its own hex; see Validate).</summary>
        void RadiusRange(ColonySetup setup, out int min, out int max);

        /// <summary>Radii at which the game's own placement rules give every asteroid a hex with this seed (nothing moved to a nearest free hex).</summary>
        List<int> NaturalRadii(ColonySetup setup);

        /// <summary>Null when an asteroid (poi = false) or point of interest may be dropped on <paramref name="hex"/>; else the reason. <paramref name="self"/> is the moved object's index (-1 for a new one).</summary>
        string CanPlace(ColonySetup setup, HexPos hex, bool poi, int self);

        /// <summary>The nearest free hex to <paramref name="hex"/> (inside the radius), or null when the map is full.</summary>
        HexPos? NearestFreeHex(ColonySetup setup, HexPos hex);

        /// <summary>Adds a point of interest (pinned on <paramref name="at"/> when given, else on a free hex). Returns its index.</summary>
        int AddPoi(ColonySetup setup, string type, HexPos? at);

        void RemovePoi(ColonySetup setup, int index);

        /// <summary>Another random map type for a point of interest, on its hex (types not yet on the map first). False when there is none.</summary>
        bool RerollPoi(ColonySetup setup, int index, System.Random random);

        // ---- catalog (only content of owned and enabled DLC; "Unavailable" texts explain the colony-level gaps) ----

        List<ClusterInfo> Clusters();
        ClusterInfo Cluster(string id);
        WorldInfo World(string path);

        /// <summary>Asteroids for slot <paramref name="index"/> (-1: adding). Start slot: asteroids with a Printing Pod start.</summary>
        List<WorldChoice> WorldChoices(ColonySetup setup, int index);

        /// <summary>Every world trait; the ones the asteroid's own rules can roll first.</summary>
        List<TraitInfo> Traits(ColonySetup setup, int index);

        List<SeasonInfo> Seasons(ColonySetup setup, int index);

        /// <summary>Levels of "sunlight", "cosmicRadiation" or "northernLights", darkest/lowest first.</summary>
        List<FixedLevelInfo> FixedLevels(string category);

        /// <summary>The level an asteroid has: its choice or its own (category as in FixedLevels).</summary>
        string FixedLevel(ColonySetup setup, int index, string category);

        List<GeyserTypeInfo> GeyserTypes(ColonySetup setup);
        GeyserSummary Geysers(ColonySetup setup, int index);

        List<LandmarkInfo> Landmarks();

        /// <summary>Landmark ids the asteroid will carry (its choice or its own).</summary>
        List<string> LandmarksOf(ColonySetup setup, int index);

        /// <summary>Null when the landmark can go on this asteroid; else the technical reason.</summary>
        string LandmarkUnavailable(ColonySetup setup, int index, string landmarkId);

        List<PoiTypeInfo> PoiTypes(ColonySetup setup);
        PoiTypeInfo PoiType(string id);

        /// <summary>
        /// The capacity (kg) and refill time (cycles) the game will give a harvestable field left to the seed, on its current
        /// hex; false when it is not a harvestable field.
        /// </summary>
        bool PoiRolls(ColonySetup setup, int poi, out float capacityKg, out float refillCycles);

        List<StoryInfo> Stories(ColonySetup setup);

        /// <summary>The game's custom settings (Survival defaults etc.), in the game's order; hidden and debug ones left out.</summary>
        List<SettingInfo> GameSettings(ColonySetup setup);

        /// <summary>Content packs, asteroid remixes and biome remixes.</summary>
        List<SettingInfo> MixingSettings(ColonySetup setup);

        /// <summary>"Survival", "NoSweat" or "Custom", derived as the game derives it.</summary>
        string Preset(ColonySetup setup);

        void ApplyPreset(ColonySetup setup, string preset);

        /// <summary>Demolior impact in cycles (0 = Off). Any number; the five game presets map to the game's own levels.</summary>
        int DemoliorCycles(ColonySetup setup);
        void SetDemoliorCycles(ColonySetup setup, int cycles);

        // ---- checks, code, start ----

        /// <summary>Technical problems and warnings. Errors mean generation would fail or the colony would break: Start should be disabled.</summary>
        List<SetupProblem> Validate(ColonySetup setup);

        /// <summary>Compact, versioned text code of the whole setup (copy/paste).</summary>
        string ToCode(ColonySetup setup);

        /// <summary>Accepts our codes and the game's own settings coordinate. The result is refreshed.</summary>
        bool TryParseCode(string text, out ColonySetup setup, out string error);

        /// <summary>Writes the game's settings, arms the generation patches with <paramref name="setup"/> and starts world generation. Duplicant selection follows as usual.</summary>
        void Start(ColonySetup setup);

        /// <summary>Opens the game's own new-game screens (mode, cluster category, destination).</summary>
        void UseGameScreens();

        /// <summary>The last setup started; kept when generation failed so the window can reopen on it.</summary>
        ColonySetup LastStarted { get; }

        /// <summary>The last Start did not reach a new colony (generation failed, e.g. "not all seeds germinate"): Open then receives LastStarted.</summary>
        bool LastStartFailed { get; }

        /// <summary>The game's reason when the last Start's generation reported an error; null when none was reported.</summary>
        string LastFailure { get; }
    }

    // ------------------------------------------------------------------------------------------------
    // Plain result types
    // ------------------------------------------------------------------------------------------------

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
        /// <summary>Stable key: "World", "Added", "Removed", "Radius", "Hex", "Traits", "Seasons", "Sunlight", "Radiation", "NorthernLights", "Size", "Geysers", "Landmarks", "Pois", "Stories", "Setting", "Mixing", "SetPiece".</summary>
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
        public float TemperatureC;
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
        /// <summary>A GravitasToolkit set-piece story (Geothermal Heat Pump, Demolior).</summary>
        public bool SetPiece;
        /// <summary>An asteroid of the cluster already brings this set-piece: shown as Keep/Off (ColonySetup.RemoveGeothermal / RemoveDemolior) instead of a tick.</summary>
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
