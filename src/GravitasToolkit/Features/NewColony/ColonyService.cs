using System;
using System.Collections.Generic;
using Klei.CustomSettings;
using ProcGen;

namespace GravitasToolkit.Features.NewColony
{
    using World = ProcGen.World;

    /// <summary>The IColonySetupService the window uses; a thin layer over the static parts.</summary>
    internal sealed class ColonyService : IColonySetupService
    {
        public ColonySetup CreateFromCurrentSettings() => ColonyReader.CreateFromCurrentSettings();

        public ColonySetup Create(string clusterId, int seed, ColonySetup settingsFrom) => ColonyReader.Create(clusterId, seed, settingsFrom);

        public void Refresh(ColonySetup setup) => ColonyReader.Refresh(setup);

        public ColonySetup Baseline(ColonySetup setup) => ColonyReader.Baseline(setup);

        public List<ChangeLine> Changes(ColonySetup setup) => ColonyReader.Changes(setup);

        public int ChangeCount(ColonySetup setup) => ColonyReader.Changes(setup).Count;

        public int RandomSeed(ColonySetup setup) => ColonyReader.RandomSeed(setup.ClusterId, new System.Random());

        public void SetSeed(ColonySetup setup, int seed)
        {
            setup.Seed = seed;
            ColonyReader.Refresh(setup);
        }

        public ColonySetup ChangeCluster(ColonySetup setup, string clusterId)
        {
            return ColonyReader.Create(clusterId, setup.Seed, setup);
        }

        public ColonySetup ResetAsteroids(ColonySetup setup)
        {
            ColonySetup fresh = ColonyReader.Create(setup.ClusterId, setup.Seed, setup);
            fresh.RemoveGeothermal = setup.RemoveGeothermal;
            fresh.RemoveDemolior = setup.RemoveDemolior;
            return fresh;
        }

        public void SetWorld(ColonySetup setup, int index, string world) => ColonyReader.SetWorld(setup, index, world);

        public bool RerollAsteroid(ColonySetup setup, int index, System.Random random) => ColonyReader.Reroll(setup, index, random);

        public int AddAsteroid(ColonySetup setup, string world, HexPos? at) => ColonyReader.Add(setup, world, at);

        public int AddRandomAsteroid(ColonySetup setup, System.Random random) => ColonyReader.AddRandom(setup, random);

        public void RemoveAsteroid(ColonySetup setup, int index, bool keepLandmarks) => ColonyReader.Remove(setup, index, keepLandmarks);

        public void NewAsteroidSet(ColonySetup setup, System.Random random) => ColonyReader.NewSet(setup, random);

        public void RerollAll(ColonySetup setup, System.Random random) => ColonyReader.RerollAll(setup, random);

        public void SetAsteroidCount(ColonySetup setup, int count, System.Random random) => ColonyReader.SetAsteroidCount(setup, count, random);

        public void SetPoiCount(ColonySetup setup, int count, System.Random random) => ColonyReader.SetPoiCount(setup, count, random);

        public int MapPoiCount(ColonySetup setup) => ColonyReader.MapPoiCount(setup);

        public void CountRanges(ColonySetup setup, out int maxAsteroids, out int maxPois) => ColonyReader.CountRanges(setup, out maxAsteroids, out maxPois);

        public List<string> RandomTraits(ColonySetup setup, int index, System.Random random)
        {
            if (index < 0 || index >= setup.Asteroids.Count)
            {
                return new List<string>();
            }
            return ColonyCatalog.RollTraits(ColonyCatalog.WorldData(setup.Asteroids[index].World), random);
        }

        public void ResetAsteroid(ColonySetup setup, int index) => ColonyReader.ResetAsteroid(setup, index);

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
        }

        private string radiiKey;
        private List<int> radiiCache;

        /// <summary>One simulation per radius (each radius draws its own random sequence), so the last answer is kept.</summary>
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

        public string CanPlace(ColonySetup setup, HexPos hex, bool poi, int self) => ColonyReader.CanPlace(setup, hex, poi, self);

        public HexPos? NearestFreeHex(ColonySetup setup, HexPos hex) => ColonyStarmap.NearestFree(hex, setup.Radius, ColonyReader.Taken(setup, -1, -1));

        public int AddPoi(ColonySetup setup, string type, HexPos? at) => ColonyReader.AddPoi(setup, type, at);

        public void RemovePoi(ColonySetup setup, int index) => ColonyReader.RemovePoi(setup, index);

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

        public List<TraitInfo> Traits(ColonySetup setup, int index) => ColonyCatalog.Traits(AsteroidWorld(setup, index));

        public List<SeasonInfo> Seasons(ColonySetup setup, int index) => ColonyCatalog.Seasons(setup, AsteroidWorld(setup, index));

        public List<FixedLevelInfo> FixedLevels(string category) => ColonyCatalog.FixedLevels(category);

        public string FixedLevel(ColonySetup setup, int index, string category)
        {
            if (index < 0 || index >= setup.Asteroids.Count)
            {
                return null;
            }
            AsteroidSetup asteroid = setup.Asteroids[index];
            string chosen = category == ColonyCatalog.SunlightCategory ? asteroid.Sunlight : category == ColonyCatalog.RadiationCategory ? asteroid.Radiation : asteroid.NorthernLights;
            return chosen ?? ColonyCatalog.OwnFixed(AsteroidWorld(setup, index), category);
        }

        public List<GeyserTypeInfo> GeyserTypes(ColonySetup setup) => ColonyCatalog.GeyserTypes(setup);

        public GeyserSummary Geysers(ColonySetup setup, int index)
        {
            return index >= 0 && index < setup.Asteroids.Count ? ColonyGeysers.Summary(setup, index) : new GeyserSummary();
        }

        public List<LandmarkInfo> Landmarks() => ColonyLandmarks.Infos();

        public List<string> LandmarksOf(ColonySetup setup, int index)
        {
            return index >= 0 && index < setup.Asteroids.Count ? ColonyLandmarks.Effective(setup, index) : new List<string>();
        }

        public string LandmarkUnavailable(ColonySetup setup, int index, string landmarkId) => ColonyLandmarks.Unavailable(setup, index, landmarkId);

        public List<PoiTypeInfo> PoiTypes(ColonySetup setup) => ColonyCatalog.PoiTypes(setup);

        public PoiTypeInfo PoiType(string id) => ColonyCatalog.PoiType(id);

        public bool PoiRolls(ColonySetup setup, int poi, out float capacityKg, out float refillCycles) =>
            ColonyCatalog.PoiRolls(setup, poi, out capacityKg, out refillCycles);

        public List<StoryInfo> Stories(ColonySetup setup) => ColonyCatalog.Stories(setup);

        public List<SettingInfo> GameSettings(ColonySetup setup) => ColonyCatalog.GameSettings(setup);

        public List<SettingInfo> MixingSettings(ColonySetup setup) => ColonyCatalog.MixingSettings(setup);

        public string Preset(ColonySetup setup) => ColonyReader.Preset(setup);

        public void ApplyPreset(ColonySetup setup, string preset) => ColonyReader.ApplyPreset(setup, preset);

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

        public List<SetupProblem> Validate(ColonySetup setup) => ColonyValidation.Validate(setup);

        public string ToCode(ColonySetup setup) => ColonyCode.ToCode(setup);

        public bool TryParseCode(string text, out ColonySetup setup, out string error) => ColonyCode.TryParse(text, out setup, out error);

        public void Start(ColonySetup setup) => ColonyGeneration.Start(setup);

        public void UseGameScreens() => ColonyGeneration.UseGameScreens();

        public ColonySetup LastStarted => ColonyGeneration.LastStarted?.Clone();

        public bool LastStartFailed => ColonyGeneration.LastStartFailed;

        public string LastFailure => ColonyGeneration.LastFailure;

        private static World AsteroidWorld(ColonySetup setup, int index)
        {
            return index >= 0 && index < setup.Asteroids.Count ? ColonyCatalog.WorldData(setup.Asteroids[index].World) : null;
        }
    }
}
