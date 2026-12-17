using System;
using System.Collections.Generic;
using Klei.CustomSettings;
using ProcGen;

namespace GravitasToolkit.Features.NewColony
{
    using World = ProcGen.World;

    /// <summary>
    /// What the New colony window uses to read, edit, check and start a <see cref="ColonySetup"/>; a thin layer over the
    /// static parts. The catalog lists only content of owned and enabled DLC ("Unavailable" texts explain colony-level
    /// gaps). Main thread only; nothing here changes game state except <see cref="Start"/> and <see cref="UseGameScreens"/>.
    /// </summary>
    internal sealed class ColonyService
    {
        /// <summary>The game's current new-game settings (cluster, seed, settings, stories, mixing) as a model; asteroids as the game would make them.</summary>
        public ColonySetup CreateFromCurrentSettings() => ColonyReader.CreateFromCurrentSettings();

        /// <summary>The cluster's own asteroids for this seed, keeping the settings, stories and mixing of <paramref name="settingsFrom"/> (null: current ones).</summary>
        public ColonySetup Create(string clusterId, int seed, ColonySetup settingsFrom) => ColonyReader.Create(clusterId, seed, settingsFrom);

        /// <summary>Recomputes everything that follows the seed: remix slots, hexes of unpinned objects, the seed's traits, seeded points of interest. Call after any edit.</summary>
        public void Refresh(ColonySetup setup) => ColonyReader.Refresh(setup);

        /// <summary>What "nothing changed" means for this setup: the cluster's own asteroids with this seed and the settings the session started with.</summary>
        public ColonySetup Baseline(ColonySetup setup) => ColonyReader.Baseline(setup);

        /// <summary>Differences from Baseline, cluster-wide lines first, then per asteroid.</summary>
        public List<ChangeLine> Changes(ColonySetup setup) => ColonyReader.Changes(setup);

        public int ChangeCount(ColonySetup setup) => ColonyReader.Changes(setup).Count;

        /// <summary>A random seed (the cluster's fixed coordinate when it has one: then the seed cannot change).</summary>
        public int RandomSeed(ColonySetup setup) => ColonyReader.RandomSeed(setup.ClusterId, new System.Random());

        /// <summary>Sets the seed and refreshes (unpinned hexes, seed traits and remixes follow).</summary>
        public void SetSeed(ColonySetup setup, int seed)
        {
            setup.Seed = seed;
            ColonyReader.Refresh(setup);
        }

        /// <summary>
        /// Switches to another cluster (a new start): this seed (or its fixed one), same settings. With a starmap, the
        /// radius and the numbers of asteroids and points of interest stay as they were, around a random set drawn for the
        /// new start.
        /// </summary>
        public ColonySetup ChangeCluster(ColonySetup setup, string clusterId)
        {
            ColonySetup fresh = ColonyReader.Create(clusterId, setup.Seed, setup);
            if (DlcManager.FeatureClusterSpaceEnabled() && fresh.StartIndex >= 0)
            {
                System.Random random = new System.Random(fresh.Seed);
                int asteroids = setup.Asteroids.Count;
                int pois = MapPoiCount(setup);
                fresh.Radius = setup.Radius;
                RadiusRange(fresh, out int min, out int max);
                fresh.Radius = Math.Max(min, Math.Min(max, fresh.Radius));
                ColonyReader.Refresh(fresh);
                ColonyReader.NewSet(fresh, random, asteroids - 1);
                if (fresh.Asteroids.Count != asteroids)
                {
                    SetAsteroidCount(fresh, asteroids, random);
                }
                SetPoiCount(fresh, pois, random);
            }
            return fresh;
        }

        /// <summary>Same seed, the cluster's own asteroids and points of interest, same game settings, stories and mixing.</summary>
        public ColonySetup ResetAsteroids(ColonySetup setup)
        {
            ColonySetup fresh = ColonyReader.Create(setup.ClusterId, setup.Seed, setup);
            fresh.RemoveGeothermal = setup.RemoveGeothermal;
            fresh.RemoveDemolior = setup.RemoveDemolior;
            return fresh;
        }

        /// <summary>Puts <paramref name="world"/> in slot <paramref name="index"/> (start or not). Per-asteroid choices of the slot are reset; landmarks stay with the slot.</summary>
        public void SetWorld(ColonySetup setup, int index, string world) => ColonyReader.SetWorld(setup, index, world);

        /// <summary>A different random asteroid in this slot (prefers asteroids not yet in the cluster). False when there is none.</summary>
        public bool RerollAsteroid(ColonySetup setup, int index, System.Random random) => ColonyReader.Reroll(setup, index, random);

        /// <summary>Adds an asteroid (pinned on <paramref name="at"/> when given). Returns its index.</summary>
        public int AddAsteroid(ColonySetup setup, string world, HexPos? at) => ColonyReader.Add(setup, world, at);

        /// <summary>Adds a random addable asteroid; -1 when none. </summary>
        public int AddRandomAsteroid(ColonySetup setup, System.Random random) => ColonyReader.AddRandom(setup, random);

        /// <summary>Removes a non-start asteroid. Landmarks it carried move to the nearest remaining asteroid when <paramref name="keepLandmarks"/>.</summary>
        public void RemoveAsteroid(ColonySetup setup, int index, bool keepLandmarks) => ColonyReader.Remove(setup, index, keepLandmarks);

        /// <summary>Keeps the start; replaces the outer asteroids by a random set sized to the radius (count scaled by hex area).</summary>
        public void NewAsteroidSet(ColonySetup setup, System.Random random) => ColonyReader.NewSet(setup, random);

        /// <summary>A new seed, new outer asteroids and new points of interest around the same start, at the same radius and counts.</summary>
        public void RerollAll(ColonySetup setup, System.Random random) => ColonyReader.RerollAll(setup, random);

        /// <summary>Adds random asteroids or removes some (outer rings first, edited ones last, never the start) to reach <paramref name="count"/>.</summary>
        public void SetAsteroidCount(ColonySetup setup, int count, System.Random random) => ColonyReader.SetAsteroidCount(setup, count, random);

        /// <summary>Adds points of interest (the seed's removed ones first, then random) or removes some (farthest first, edited ones and Tears last).</summary>
        public void SetPoiCount(ColonySetup setup, int count, System.Random random) => ColonyReader.SetPoiCount(setup, count, random);

        /// <summary>Points of interest that stay starmap objects (not those that become an artifact at the start).</summary>
        public int MapPoiCount(ColonySetup setup) => ColonyReader.MapPoiCount(setup);

        /// <summary>The most asteroids and map points of interest the starmap holds at the setup's radius.</summary>
        public void CountRanges(ColonySetup setup, out int maxAsteroids, out int maxPois) => ColonyReader.CountRanges(setup, out maxAsteroids, out maxPois);

        /// <summary>A trait set drawn by the game's rules for this asteroid with <paramref name="random"/> (for "reroll traits"); not applied.</summary>
        public List<string> RandomTraits(ColonySetup setup, int index, System.Random random)
        {
            if (index < 0 || index >= setup.Asteroids.Count)
            {
                return new List<string>();
            }
            return ColonyCatalog.RollTraits(ColonyCatalog.WorldData(setup.Asteroids[index].World), random);
        }

        /// <summary>Back to the asteroid's own settings (traits from the seed, showers, light, size, geysers, landmarks).</summary>
        public void ResetAsteroid(ColonySetup setup, int index) => ColonyReader.ResetAsteroid(setup, index);

        /// <summary>Radius bounds the window offers (technical: every object needs its own hex; see Validate).</summary>
        public void RadiusRange(ColonySetup setup, out int min, out int max)
        {
            min = ColonyStarmap.MinRadius;
            max = ColonyStarmap.MaxRadius;
            // Every object needs a hex of its own.
            int objects = setup.Asteroids.Count + setup.Pois.Count;
            while (min < max && ColonyStarmap.HexCount(min) < objects)
            {
                min++;
            }
            min = Math.Max(min, Space.SpaceRules.MinRadius(setup));
        }

        private string radiiKey;
        private List<int> radiiCache;

        /// <summary>Radii at which the game's own placement rules give every asteroid a hex with this seed (nothing moved to a
        /// nearest free hex). One simulation per radius (each radius draws its own random sequence), so the last answer is kept.</summary>
        public List<int> NaturalRadii(ColonySetup setup)
        {
            RadiusRange(setup, out int min, out int max);
            System.Text.StringBuilder key = new System.Text.StringBuilder(setup.ClusterId).Append('|').Append(setup.Seed).Append('|').Append(min);
            foreach (KeyValuePair<string, string> entry in setup.Mixing)
            {
                key.Append('|').Append(entry.Key).Append(entry.Value);
            }
            foreach (AsteroidSetup asteroid in setup.Asteroids)
            {
                key.Append('|').Append(asteroid.Source).Append(asteroid.World).Append(asteroid.IsStart ? "*" : "");
            }
            string text = key.ToString();
            if (text != radiiKey || radiiCache == null)
            {
                radiiCache = ColonyStarmap.NaturalRadii(setup, min, max);
                radiiKey = text;
            }
            return new List<int>(radiiCache);
        }

        /// <summary>Null when an asteroid (poi = false) or point of interest may be dropped on <paramref name="hex"/>; else the reason. <paramref name="self"/> is the moved object's index (-1 for a new one).</summary>
        public string CanPlace(ColonySetup setup, HexPos hex, bool poi, int self) => ColonyReader.CanPlace(setup, hex, poi, self);

        /// <summary>The nearest free hex to <paramref name="hex"/> (inside the radius), or null when the map is full.</summary>
        public HexPos? NearestFreeHex(ColonySetup setup, HexPos hex) => ColonyStarmap.NearestFree(hex, setup.Radius, ColonyReader.Taken(setup, -1, -1));

        /// <summary>Adds a point of interest (pinned on <paramref name="at"/> when given, else on a free hex). Returns its index.</summary>
        public int AddPoi(ColonySetup setup, string type, HexPos? at) => ColonyReader.AddPoi(setup, type, at);

        public void RemovePoi(ColonySetup setup, int index) => ColonyReader.RemovePoi(setup, index);

        /// <summary>Another random map type for a point of interest, on its hex (types not yet on the map first). False when there is none.</summary>
        public bool RerollPoi(ColonySetup setup, int index, System.Random random) => ColonyReader.RerollPoi(setup, index, random);

        public List<ClusterInfo> Clusters()
        {
            List<ClusterInfo> result = new List<ClusterInfo>();
            foreach (ClusterLayout layout in ColonyCatalog.AvailableLayouts())
            {
                result.Add(ColonyCatalog.ClusterInfo(layout));
            }
            result.Sort((a, b) => a.Category != b.Category ? a.Category.CompareTo(b.Category) : a.MenuOrder.CompareTo(b.MenuOrder));
            return result;
        }

        public ClusterInfo Cluster(string id) => ColonyCatalog.ClusterInfo(ColonyCatalog.Layout(id));

        public WorldInfo World(string path) => ColonyCatalog.WorldInfo(path);

        /// <summary>Asteroids for slot <paramref name="index"/> (-1: adding). Start slot: asteroids with a Printing Pod start.</summary>
        public List<WorldChoice> WorldChoices(ColonySetup setup, int index)
        {
            bool start = index >= 0 && index < setup.Asteroids.Count && setup.Asteroids[index].IsStart;
            HashSet<string> dlcs = ColonyCatalog.ColonyDlcs(setup);
            HashSet<string> present = new HashSet<string>();
            foreach (AsteroidSetup asteroid in setup.Asteroids)
            {
                present.Add(asteroid.World);
            }
            string current = index >= 0 && index < setup.Asteroids.Count ? setup.Asteroids[index].World : null;
            string own = null;
            if (current != null)
            {
                List<WorldPlacement> slots = ColonyStarmap.BasePlacements(setup);
                int source = setup.Asteroids[index].Source;
                own = source >= 0 && source < slots.Count ? slots[source].world : null;
            }
            List<WorldChoice> result = new List<WorldChoice>();
            foreach (string path in ColonyCatalog.AllWorldPaths())
            {
                WorldInfo info = ColonyCatalog.WorldInfo(path);
                if (info == null || (start && !info.CanStart))
                {
                    continue;
                }
                result.Add(new WorldChoice
                {
                    World = info,
                    Unavailable = ColonyCatalog.DlcReason(ColonyCatalog.WorldData(path), dlcs),
                    InCluster = present.Contains(path),
                    IsOwn = path == own,
                    IsCurrent = path == current,
                });
            }
            // The current one first, then usable ones, unusable ones last (dimmed by the window).
            result.Sort((a, b) =>
            {
                if (a.IsCurrent != b.IsCurrent)
                {
                    return a.IsCurrent ? -1 : 1;
                }
                if ((a.Unavailable == null) != (b.Unavailable == null))
                {
                    return a.Unavailable == null ? -1 : 1;
                }
                return string.Compare(a.World.Name, b.World.Name, StringComparison.CurrentCultureIgnoreCase);
            });
            return result;
        }

        /// <summary>Every world trait; the ones the asteroid's own rules can roll first.</summary>
        public List<TraitInfo> Traits(ColonySetup setup, int index) => ColonyCatalog.Traits(AsteroidWorld(setup, index));

        public List<SeasonInfo> Seasons(ColonySetup setup, int index) => ColonyCatalog.Seasons(setup, AsteroidWorld(setup, index));

        /// <summary>Levels of "sunlight", "cosmicRadiation" or "northernLights", darkest/lowest first.</summary>
        public List<FixedLevelInfo> FixedLevels(string category) => ColonyCatalog.FixedLevels(category);

        /// <summary>The level an asteroid has: its choice or its own (category as in FixedLevels).</summary>
        public string FixedLevel(ColonySetup setup, int index, string category)
        {
            if (index < 0 || index >= setup.Asteroids.Count)
            {
                return null;
            }
            AsteroidSetup asteroid = setup.Asteroids[index];
            if (Space.SpaceSun.InSetup(setup) && category != ColonyCatalog.NorthernLightsCategory)
            {
                // With a sun the distance decides.
                float u = Space.SpaceRules.AreaShare(asteroid.Hex, setup.Radius);
                return category == ColonyCatalog.SunlightCategory
                    ? Space.SpaceRules.SunlightTrait(Space.SpaceRules.LuxIndex(u, setup.Space.Star))
                    : Space.SpaceRules.RadiationTrait(Space.SpaceRules.RadIndex(u, setup.Space.Star));
            }
            string chosen = category == ColonyCatalog.SunlightCategory ? asteroid.Sunlight : category == ColonyCatalog.RadiationCategory ? asteroid.Radiation : asteroid.NorthernLights;
            return chosen ?? ColonyCatalog.OwnFixed(AsteroidWorld(setup, index), category);
        }

        public List<GeyserTypeInfo> GeyserTypes(ColonySetup setup) => ColonyCatalog.GeyserTypes(setup);

        public GeyserSummary Geysers(ColonySetup setup, int index)
        {
            return index >= 0 && index < setup.Asteroids.Count ? ColonyGeysers.Summary(setup, index) : new GeyserSummary();
        }

        public List<LandmarkInfo> Landmarks() => ColonyLandmarks.Infos();

        /// <summary>Landmark ids the asteroid will carry (its choice or its own).</summary>
        public List<string> LandmarksOf(ColonySetup setup, int index)
        {
            return index >= 0 && index < setup.Asteroids.Count ? ColonyLandmarks.Effective(setup, index) : new List<string>();
        }

        /// <summary>Null when the landmark can go on this asteroid; else the technical reason.</summary>
        public string LandmarkUnavailable(ColonySetup setup, int index, string landmarkId) => ColonyLandmarks.Unavailable(setup, index, landmarkId);

        public List<PoiTypeInfo> PoiTypes(ColonySetup setup) => ColonyCatalog.PoiTypes(setup);

        public PoiTypeInfo PoiType(string id) => ColonyCatalog.PoiType(id);

        /// <summary>
        /// The capacity (kg) and refill time (cycles) the game will give a harvestable field left to the seed, on its current
        /// hex; false when it is not a harvestable field.
        /// </summary>
        public bool PoiRolls(ColonySetup setup, int poi, out float capacityKg, out float refillCycles) =>
            ColonyCatalog.PoiRolls(setup, poi, out capacityKg, out refillCycles);

        public List<StoryInfo> Stories(ColonySetup setup) => ColonyCatalog.Stories(setup);

        /// <summary>The game's custom settings (Survival defaults etc.), in the game's order; hidden and debug ones left out.</summary>
        public List<SettingInfo> GameSettings(ColonySetup setup) => ColonyCatalog.GameSettings(setup);

        /// <summary>Content packs, asteroid remixes and biome remixes.</summary>
        public List<SettingInfo> MixingSettings(ColonySetup setup) => ColonyCatalog.MixingSettings(setup);

        /// <summary>"Survival", "NoSweat" or "Custom", derived as the game derives it.</summary>
        public string Preset(ColonySetup setup) => ColonyReader.Preset(setup);

        public void ApplyPreset(ColonySetup setup, string preset) => ColonyReader.ApplyPreset(setup, preset);

        /// <summary>Demolior impact in cycles (0 = Off). Any number; the five game presets map to the game's own levels.</summary>
        public int DemoliorCycles(ColonySetup setup)
        {
            setup.GameSettings.TryGetValue(CustomGameSettingConfigs.DemoliorDifficulty.id, out string level);
            int cycles = ColonyReader.DemoliorCycles(level);
            return cycles < 0 ? 200 : cycles;
        }

        public void SetDemoliorCycles(ColonySetup setup, int cycles)
        {
            setup.GameSettings[CustomGameSettingConfigs.DemoliorDifficulty.id] = ColonyReader.DemoliorLevel(cycles);
        }

        /// <summary>Technical problems and warnings. Errors mean generation would fail or the colony would break: Start should be disabled.</summary>
        public List<SetupProblem> Validate(ColonySetup setup) => ColonyValidation.Validate(setup);

        /// <summary>Compact, versioned text code of the whole setup (copy/paste).</summary>
        public string ToCode(ColonySetup setup) => ColonyCode.ToCode(setup);

        /// <summary>Accepts our codes and the game's own settings coordinate. The result is refreshed.</summary>
        public bool TryParseCode(string text, out ColonySetup setup, out string error) => ColonyCode.TryParse(text, out setup, out error);

        /// <summary>Writes the game's settings, arms the generation patches with <paramref name="setup"/> and starts world generation. Duplicant selection follows as usual.</summary>
        public void Start(ColonySetup setup) => ColonyGeneration.Start(setup);

        /// <summary>Opens the game's own new-game screens (mode, cluster category, destination).</summary>
        public void UseGameScreens() => ColonyGeneration.UseGameScreens();

        /// <summary>The last setup started; kept when generation failed so the window can reopen on it.</summary>
        public ColonySetup LastStarted => ColonyGeneration.LastStarted?.Clone();

        /// <summary>The last Start did not reach a new colony (generation failed, e.g. "not all seeds germinate"): Open then receives LastStarted.</summary>
        public bool LastStartFailed => ColonyGeneration.LastStartFailed;

        /// <summary>The game's reason when the last Start's generation reported an error; null when none was reported.</summary>
        public string LastFailure => ColonyGeneration.LastFailure;

        private static World AsteroidWorld(ColonySetup setup, int index)
        {
            return index >= 0 && index < setup.Asteroids.Count ? ColonyCatalog.WorldData(setup.Asteroids[index].World) : null;
        }
    }
}
