using System;
using System.Collections.Generic;
using System.Linq;
using Database;
using Klei.CustomSettings;
using ProcGen;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features.NewColony
{
    using World = ProcGen.World;

    /// <summary>
    /// Builds setups from the game's data and keeps them consistent: Create (a cluster as the game makes it
    /// for a seed), Refresh (everything that follows the seed), and the composition operations.
    /// </summary>
    internal static class ColonyReader
    {
        /// <summary>Settings the session started with (what "no change" means for settings, stories and mixing).</summary>
        private static ColonySetup sessionStart;

        // ------------------------------------------------------------------------------------------------
        // Creating
        // ------------------------------------------------------------------------------------------------

        /// <summary>A new game's starting point: the remembered cluster (or the default), a random seed, Survival settings, the game's random story pick, the current mixing, a random star when the sun is offered.</summary>
        public static ColonySetup CreateFromCurrentSettings()
        {
            CustomGameSettings settings = CustomGameSettings.Instance;
            ColonySetup template = new ColonySetup();
            string clusterId = null;
            if (settings != null)
            {
                ColonyCatalog.EnsureClusterLevels();
                clusterId = settings.GetCurrentQualitySetting(CustomGameSettingConfigs.ClusterLayout)?.id;
                foreach (KeyValuePair<string, SettingConfig> entry in settings.QualitySettings)
                {
                    if (entry.Key != CustomGameSettingConfigs.ClusterLayout.id && entry.Key != CustomGameSettingConfigs.WorldgenSeed.id)
                    {
                        // The game's mode screen starts every new game from a preset; Survival is its first choice.
                        template.GameSettings[entry.Key] = entry.Value.GetDefaultLevelId();
                    }
                }
                if (SaveLoader.GetCloudSavesAvailable())
                {
                    template.GameSettings[CustomGameSettingConfigs.SaveToCloud.id] = SaveLoader.GetCloudSavesDefaultPref();
                }
                foreach (KeyValuePair<string, SettingConfig> entry in settings.MixingSettings)
                {
                    template.Mixing[entry.Key] = settings.GetCurrentMixingSettingLevel(entry.Key).id;
                }
            }
            template.Stories.UnionWith(RandomStories(new System.Random()));
            ClusterLayout layout = ColonyCatalog.Layout(clusterId);
            if (layout == null || layout.skip != ClusterLayout.Skip.Never || !DlcManager.IsCorrectDlcSubscribed(layout))
            {
                clusterId = DefaultCluster();
            }
            template.ClusterId = clusterId;
            if (Space.SpaceSun.Offered)
            {
                template.Space.Star = (StarClass)new System.Random().Next((int)StarClass.Red, (int)StarClass.Blue + 1);
            }
            ColonySetup setup = Create(clusterId, RandomSeed(clusterId, new System.Random()), template);
            sessionStart = setup.Clone();
            return setup;
        }

        private static string DefaultCluster()
        {
            ClusterLayout fallback = null;
            foreach (ClusterLayout layout in ColonyCatalog.AvailableLayouts())
            {
                if (layout.filePath == WorldGenSettings.ClusterDefaultName)
                {
                    return layout.filePath;
                }
                if (fallback == null || layout.menuOrder < fallback.menuOrder)
                {
                    fallback = layout;
                }
            }
            return fallback?.filePath;
        }

        /// <summary>Five of the game's own stories at random, always with the Printerceptor, as the destination screen picks them.</summary>
        public static List<string> RandomStories(System.Random random)
        {
            List<string> ids = new List<string>();
            List<Story> pool = new List<Story>();
            foreach (Story story in Db.Get().Stories.resources)
            {
                if (story.kleiUseOnlyCoordinateOrder >= 0)
                {
                    pool.Add(story);
                }
            }
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                Story swap = pool[i];
                pool[i] = pool[j];
                pool[j] = swap;
            }
            for (int i = 0; i < 5 && i < pool.Count; i++)
            {
                ids.Add(pool[i].Id);
            }
            string printerceptor = Db.Get().Stories.HijackedHeadquarters?.Id;
            if (printerceptor != null && !ids.Contains(printerceptor) && ids.Count > 0)
            {
                ids.RemoveAt(0);
                ids.Add(printerceptor);
            }
            return ids;
        }

        public static int RandomSeed(string clusterId, System.Random random)
        {
            ClusterLayout layout = ColonyCatalog.Layout(clusterId);
            if (layout != null && layout.fixedCoordinate != -1)
            {
                return layout.fixedCoordinate;
            }
            return random.Next();
        }

        /// <summary>The cluster's own asteroids and points of interest for this seed; settings, stories, mixing and space from <paramref name="settingsFrom"/>.</summary>
        public static ColonySetup Create(string clusterId, int seed, ColonySetup settingsFrom)
        {
            ColonySetup setup = new ColonySetup { ClusterId = clusterId, Seed = seed };
            ColonySetup from = settingsFrom ?? sessionStart;
            if (from != null)
            {
                setup.GameSettings = new Dictionary<string, string>(from.GameSettings);
                setup.Mixing = new Dictionary<string, string>(from.Mixing);
                setup.Stories = new HashSet<string>(from.Stories);
                setup.Space = from.Space.Clone();
            }
            ClusterLayout layout = ColonyCatalog.Layout(clusterId);
            if (layout == null)
            {
                return setup;
            }
            if (layout.fixedCoordinate != -1)
            {
                setup.Seed = layout.fixedCoordinate;
            }
            setup.Radius = Math.Max(1, layout.numRings);
            List<WorldPlacement> slots = ColonyStarmap.BasePlacements(setup);
            for (int i = 0; i < slots.Count; i++)
            {
                setup.Asteroids.Add(new AsteroidSetup { World = slots[i].world, Source = i, IsStart = i == layout.startWorldIndex });
            }
            if (setup.StartIndex < 0 && setup.Asteroids.Count > 0)
            {
                setup.Asteroids[0].IsStart = true;
            }
            Space.SpaceRules.FitRadius(setup);
            Refresh(setup);
            return setup;
        }

        public static ColonySetup Baseline(ColonySetup setup)
        {
            return Create(setup.ClusterId, setup.Seed, sessionStart ?? setup);
        }

        // ------------------------------------------------------------------------------------------------
        // Refresh
        // ------------------------------------------------------------------------------------------------

        public static void Refresh(ColonySetup setup)
        {
            ClusterLayout layout = ColonyCatalog.Layout(setup.ClusterId);
            if (layout == null)
            {
                return;
            }
            if (layout.fixedCoordinate != -1)
            {
                setup.Seed = layout.fixedCoordinate;
            }
            if (setup.Radius <= 0)
            {
                setup.Radius = Math.Max(1, layout.numRings);
            }
            List<WorldPlacement> slots = ColonyStarmap.BasePlacements(setup);
            foreach (AsteroidSetup asteroid in setup.Asteroids)
            {
                if (asteroid.Source >= slots.Count)
                {
                    asteroid.Source = -1;
                    asteroid.WorldChosen = true;
                }
                if (asteroid.Source >= 0 && !asteroid.WorldChosen)
                {
                    asteroid.World = slots[asteroid.Source].world;
                }
            }
            ColonyStarmap.Prediction prediction = ColonyStarmap.Predict(setup, setup.Radius);
            bool sun = Space.SpaceSun.InSetup(setup);
            if (sun)
            {
                Space.SpaceRules.Place(setup, prediction);
                Space.SkyVariety.Apply(setup, prediction);
            }
            ColonyStarmap.Resolve(setup, prediction, sun);
            for (int i = 0; i < setup.Asteroids.Count; i++)
            {
                AsteroidSetup asteroid = setup.Asteroids[i];
                if (!asteroid.TraitsChosen)
                {
                    asteroid.Traits = ColonyCatalog.SeedTraits(setup.Seed, i, ColonyCatalog.WorldData(asteroid.World));
                }
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Composition
        // ------------------------------------------------------------------------------------------------

        private static string SlotWorld(ColonySetup setup, AsteroidSetup asteroid)
        {
            List<WorldPlacement> slots = ColonyStarmap.BasePlacements(setup);
            return asteroid.Source >= 0 && asteroid.Source < slots.Count ? slots[asteroid.Source].world : null;
        }

        private static void ResetChoices(AsteroidSetup asteroid)
        {
            asteroid.TraitsChosen = false;
            asteroid.Seasons = null;
            asteroid.Sunlight = null;
            asteroid.Radiation = null;
            asteroid.NorthernLights = null;
            asteroid.Flares = null;
            asteroid.SizePercent = 100;
            asteroid.Geysers = new GeyserSetup();
        }

        public static void SetWorld(ColonySetup setup, int index, string world)
        {
            if (index < 0 || index >= setup.Asteroids.Count || ColonyCatalog.WorldData(world) == null)
            {
                return;
            }
            AsteroidSetup asteroid = setup.Asteroids[index];
            asteroid.World = world;
            asteroid.WorldChosen = world != SlotWorld(setup, asteroid) || asteroid.Source < 0;
            ResetChoices(asteroid);
            // Landmarks stay with the slot; one the new world cannot carry goes to the nearest asteroid that can.
            List<string> carried = ColonyLandmarks.Effective(setup, index);
            List<string> misfits = carried.FindAll(id => ColonyLandmarks.Unavailable(setup, index, id) != null);
            if (misfits.Count > 0)
            {
                carried.RemoveAll(misfits.Contains);
                asteroid.Landmarks = carried;
                Rehome(setup, misfits, asteroid.Hex);
            }
            Refresh(setup);
        }

        public static void ResetAsteroid(ColonySetup setup, int index)
        {
            if (index < 0 || index >= setup.Asteroids.Count)
            {
                return;
            }
            AsteroidSetup asteroid = setup.Asteroids[index];
            ResetChoices(asteroid);
            asteroid.Landmarks = null;
            Refresh(setup);
        }

        /// <summary>Worlds a random pick may put in a slot: start worlds for the start, otherwise any asteroid a cluster places as an outer one, or a remix asteroid.</summary>
        private static List<string> Pool(ColonySetup setup, bool start)
        {
            HashSet<string> dlcs = ColonyCatalog.ColonyDlcs(setup);
            List<string> pool = new List<string>();
            HashSet<string> outer = new HashSet<string>();
            foreach (ClusterLayout layout in ColonyCatalog.AvailableLayouts())
            {
                for (int i = 0; i < layout.worldPlacements.Count; i++)
                {
                    if (i != layout.startWorldIndex)
                    {
                        outer.Add(layout.worldPlacements[i].world);
                    }
                }
            }
            foreach (WorldMixingSettings mixing in SettingsCache.worldMixingSettings.Values)
            {
                if (mixing?.world != null)
                {
                    outer.Add(mixing.world);
                }
            }
            foreach (string path in ColonyCatalog.AllWorldPaths())
            {
                World world = ColonyCatalog.WorldData(path);
                if (ColonyCatalog.DlcReason(world, dlcs) != null)
                {
                    continue;
                }
                if (start ? ColonyCatalog.IsStartWorld(path) : outer.Contains(path) && !ColonyCatalog.IsStartWorld(path))
                {
                    pool.Add(path);
                }
            }
            return pool;
        }

        /// <summary>Prefers worlds not yet in the cluster; repeats one only when all are in.</summary>
        private static string Pick(ColonySetup setup, List<string> pool, System.Random random, string except)
        {
            HashSet<string> present = new HashSet<string>();
            foreach (AsteroidSetup asteroid in setup.Asteroids)
            {
                present.Add(asteroid.World);
            }
            List<string> fresh = pool.FindAll(p => !present.Contains(p) && p != except);
            List<string> from = fresh.Count > 0 ? fresh : pool.FindAll(p => p != except);
            return from.Count > 0 ? from[random.Next(from.Count)] : null;
        }

        public static bool Reroll(ColonySetup setup, int index, System.Random random)
        {
            if (index < 0 || index >= setup.Asteroids.Count)
            {
                return false;
            }
            AsteroidSetup asteroid = setup.Asteroids[index];
            List<string> pool = Pool(setup, asteroid.IsStart);
            if (KeepsTeleporterHere(setup, index))
            {
                // The teleporter's asteroid with no other one to take it natively: a world that places it by itself.
                List<string> warp = pool.FindAll(PlacesTeleporter);
                if (warp.Exists(w => w != asteroid.World))
                {
                    pool = warp;
                }
            }
            string world = Pick(setup, pool, random, asteroid.World);
            if (world == null)
            {
                return false;
            }
            SetWorld(setup, index, world);
            PreferNativeTeleporter(setup);
            return true;
        }

        private static bool KeepsTeleporterHere(ColonySetup setup, int index)
        {
            if (!ColonyLandmarks.Effective(setup, index).Contains(ColonyLandmarks.Teleporter))
            {
                return false;
            }
            for (int j = 0; j < setup.Asteroids.Count; j++)
            {
                if (j != index && !setup.Asteroids[j].IsStart && PlacesTeleporter(setup.Asteroids[j].World))
                {
                    return false;
                }
            }
            return true;
        }

        private static bool PlacesTeleporter(string world) => ColonyLandmarks.OwnLandmarks(ColonyCatalog.WorldData(world)).Contains(ColonyLandmarks.Teleporter);

        /// <summary>
        /// After a random draw: a teleporter far end on an asteroid that would need a moved copy (which may not fit) goes
        /// to an asteroid of the set that places one by itself, when there is one.
        /// </summary>
        private static void PreferNativeTeleporter(ColonySetup setup)
        {
            for (int i = 0; i < setup.Asteroids.Count; i++)
            {
                List<string> held = ColonyLandmarks.Effective(setup, i);
                if (!held.Contains(ColonyLandmarks.Teleporter) || ColonyLandmarks.Native(setup, i).Contains(ColonyLandmarks.Teleporter))
                {
                    continue;
                }
                for (int j = 0; j < setup.Asteroids.Count; j++)
                {
                    if (j == i || setup.Asteroids[j].IsStart || !ColonyLandmarks.Native(setup, j).Contains(ColonyLandmarks.Teleporter)
                        || ColonyLandmarks.Unavailable(setup, j, ColonyLandmarks.Teleporter) != null)
                    {
                        continue;
                    }
                    List<string> target = ColonyLandmarks.Effective(setup, j);
                    if (target.Contains(ColonyLandmarks.Teleporter))
                    {
                        continue;
                    }
                    held.Remove(ColonyLandmarks.Teleporter);
                    setup.Asteroids[i].Landmarks = held;
                    target.Add(ColonyLandmarks.Teleporter);
                    setup.Asteroids[j].Landmarks = target;
                    break;
                }
            }
        }

        public static int Add(ColonySetup setup, string world, HexPos? at)
        {
            if (ColonyCatalog.WorldData(world) == null)
            {
                return -1;
            }
            AsteroidSetup asteroid = new AsteroidSetup { World = world, Source = -1, WorldChosen = true };
            if (at.HasValue)
            {
                asteroid.Hex = at.Value;
                asteroid.Pinned = true;
            }
            setup.Asteroids.Add(asteroid);
            Refresh(setup);
            return setup.Asteroids.IndexOf(asteroid);
        }

        public static int AddRandom(ColonySetup setup, System.Random random)
        {
            string world = Pick(setup, Pool(setup, false), random, null);
            return world == null ? -1 : Add(setup, world, null);
        }

        public static void Remove(ColonySetup setup, int index, bool keepLandmarks)
        {
            if (index < 0 || index >= setup.Asteroids.Count || setup.Asteroids[index].IsStart)
            {
                return;
            }
            List<string> carried = keepLandmarks ? ColonyLandmarks.Effective(setup, index) : new List<string>();
            HexPos from = setup.Asteroids[index].Hex;
            setup.Asteroids.RemoveAt(index);
            Rehome(setup, carried, from);
            Refresh(setup);
        }

        /// <summary>Gives landmarks of a removed asteroid to the nearest remaining asteroid that can carry each.</summary>
        private static void Rehome(ColonySetup setup, List<string> landmarks, HexPos from)
        {
            foreach (string id in landmarks)
            {
                int best = -1;
                int bestDistance = int.MaxValue;
                for (int i = 0; i < setup.Asteroids.Count; i++)
                {
                    int distance = setup.Asteroids[i].Hex.DistanceTo(from);
                    if (distance < bestDistance && ColonyLandmarks.Unavailable(setup, i, id) == null && !ColonyLandmarks.Effective(setup, i).Contains(id))
                    {
                        best = i;
                        bestDistance = distance;
                    }
                }
                if (best < 0)
                {
                    Log.Info("NewColony: no remaining asteroid can carry landmark " + id + "; it is left out.");
                    continue;
                }
                List<string> list = ColonyLandmarks.Effective(setup, best);
                list.Add(id);
                setup.Asteroids[best].Landmarks = list;
            }
            PreferNativeTeleporter(setup);
        }

        /// <summary>
        /// The toolbar's Reroll: a new seed, new outer asteroids and new points of interest around the same starting asteroid,
        /// at the same radius and the same counts. The start keeps what the player set on it; settings, stories and content stay.
        /// </summary>
        public static void RerollAll(ColonySetup setup, System.Random random)
        {
            int asteroids = setup.Asteroids.Count;
            int pois = MapPoiCount(setup);
            setup.Seed = RandomSeed(setup.ClusterId, random);
            // The new seed's own points of interest, then as many as before.
            setup.Pois = new List<PoiSetup>();
            setup.RemovedPois.Clear();
            Refresh(setup);
            if (DlcManager.FeatureClusterSpaceEnabled())
            {
                NewSet(setup, random, asteroids - 1);
                if (setup.Asteroids.Count != asteroids)
                {
                    SetAsteroidCount(setup, asteroids, random);
                }
            }
            SetPoiCount(setup, pois, random);
        }

        /// <summary>
        /// Keeps the start; the outer asteroids become a random set of <paramref name="outer"/> (default: the cluster's own
        /// outer count scaled by hex area, radius vs own radius), lowered until the game's own rules give each a hex.
        /// Drawn asteroids take the cluster's own outer slots first (their rings), extras are added.
        /// </summary>
        public static void NewSet(ColonySetup setup, System.Random random, int outer = -1)
        {
            ClusterLayout layout = ColonyCatalog.Layout(setup.ClusterId);
            if (layout == null || setup.StartIndex < 0)
            {
                return;
            }
            List<string> pool = Pool(setup, false);
            if (pool.Count == 0)
            {
                return;
            }
            List<int> ownOuter = new List<int>();
            for (int i = 0; i < layout.worldPlacements.Count; i++)
            {
                if (i != layout.startWorldIndex)
                {
                    ownOuter.Add(i);
                }
            }
            int ownRadius = Math.Max(1, layout.numRings);
            int wanted = outer >= 0 ? outer : (int)Math.Round(ownOuter.Count * (double)ColonyStarmap.HexCount(setup.Radius) / ColonyStarmap.HexCount(ownRadius));
            wanted = Math.Max(0, Math.Min(wanted, ColonyCatalog.MaxAsteroids - 1));
            // Shuffled rounds over the pool: every asteroid once before any repeats.
            List<string> drawn = new List<string>();
            List<string> round = new List<string>();
            while (drawn.Count < wanted)
            {
                if (round.Count == 0)
                {
                    round.AddRange(pool);
                }
                int k = random.Next(round.Count);
                drawn.Add(round[k]);
                round.RemoveAt(k);
            }
            if (Space.SpaceSun.InSetup(setup))
            {
                Space.SpaceRules.KeepRequired(drawn, random);
            }
            List<WorldPlacement> slots = ColonyStarmap.BasePlacements(setup);
            // A set that keeps the teleporter draws a world that places it by itself (as every shipped cluster does), in the
            // teleporter's own slot when the set reaches it: a moved far end may not fit.
            if (drawn.Count > 0 && HadTeleporter(setup) && !drawn.Exists(PlacesTeleporter))
            {
                List<string> warp = pool.FindAll(PlacesTeleporter);
                if (warp.Count > 0)
                {
                    int at = ownOuter.FindIndex(s => s < slots.Count && ColonyLandmarks.SlotLandmarks(slots[s]).Contains(ColonyLandmarks.Teleporter));
                    drawn[at >= 0 && at < drawn.Count ? at : 0] = warp[random.Next(warp.Count)];
                }
            }
            AsteroidSetup start = setup.Asteroids[setup.StartIndex];
            for (int count = drawn.Count; count >= 0; count--)
            {
                ColonySetup trial = setup.Clone();
                AsteroidSetup trialStart = trial.Asteroids[setup.StartIndex];
                List<AsteroidSetup> asteroids = new List<AsteroidSetup> { trialStart };
                for (int k = 0; k < count; k++)
                {
                    int source = k < ownOuter.Count ? ownOuter[k] : -1;
                    asteroids.Add(new AsteroidSetup
                    {
                        World = drawn[k],
                        Source = source,
                        WorldChosen = source < 0 || source >= slots.Count || slots[source].world != drawn[k],
                    });
                }
                // Generation order: the cluster's own slots in their order (stable), added ones after.
                trial.Asteroids = asteroids.OrderBy(a => a.Source >= 0 ? a.Source : int.MaxValue).ToList();
                Refresh(trial);
                if (count > 0 && trial.Asteroids.Exists(a => a.OutsideOwnRings))
                {
                    continue;
                }
                // Landmarks stay with their slots; those of slots the set leaves out, or that a drawn world cannot carry, move.
                List<string> carried = new List<string>();
                for (int k = count; k < ownOuter.Count; k++)
                {
                    if (ownOuter[k] < slots.Count)
                    {
                        carried.AddRange(ColonyLandmarks.SlotLandmarks(slots[ownOuter[k]]));
                    }
                }
                for (int i = 0; i < trial.Asteroids.Count; i++)
                {
                    List<string> own = ColonyLandmarks.Effective(trial, i);
                    List<string> misfits = own.FindAll(id => ColonyLandmarks.Unavailable(trial, i, id) != null);
                    if (misfits.Count > 0)
                    {
                        own.RemoveAll(misfits.Contains);
                        trial.Asteroids[i].Landmarks = own;
                        carried.AddRange(misfits);
                    }
                }
                // The teleporter is one pair: keep it when the setup had one and the set lost it.
                carried.RemoveAll(id => id == ColonyLandmarks.Teleporter);
                if (HadTeleporter(setup) && !HadTeleporter(trial))
                {
                    carried.Add(ColonyLandmarks.Teleporter);
                }
                Rehome(trial, carried, start.Hex);
                PreferNativeTeleporter(trial);
                Refresh(trial);
                setup.Asteroids = trial.Asteroids;
                setup.Pois = trial.Pois;
                return;
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Counts (the toolbar's sliders)
        // ------------------------------------------------------------------------------------------------

        /// <summary>Points of interest that stay starmap objects (Russell's Teapot turns into its artifact at the start).</summary>
        public static int MapPoiCount(ColonySetup setup)
        {
            int n = 0;
            foreach (PoiSetup poi in setup.Pois)
            {
                if (ColonyCatalog.PoiType(poi.Type)?.BecomesArtifact == null)
                {
                    n++;
                }
            }
            return n;
        }

        /// <summary>The most asteroids and map points of interest the starmap holds: one hex each, asteroids within the game's limit.</summary>
        public static void CountRanges(ColonySetup setup, out int maxAsteroids, out int maxPois)
        {
            int hexes = ColonyStarmap.HexCount(setup.Radius);
            int pois = setup.Pois.Count;
            maxAsteroids = Math.Max(1, Math.Min(ColonyCatalog.MaxAsteroids, hexes - pois));
            maxPois = Math.Max(0, hexes - setup.Asteroids.Count - (pois - MapPoiCount(setup)));
        }

        private static bool Edited(AsteroidSetup a) =>
            a.Pinned || a.TraitsChosen || a.SizePercent != 100 || a.Seasons != null || a.Sunlight != null || a.Radiation != null
            || a.NorthernLights != null || a.Flares != null || !a.Geysers.IsEmpty;

        private static bool Edited(PoiSetup p) => p.Pinned || p.CapacityKg != null || p.RefillCycles != null || (p.Source >= 0 && p.TypeChosen);

        /// <summary>
        /// Adds random asteroids (worlds not yet in the cluster first) or removes asteroids until the setup has
        /// <paramref name="count"/>. Removal takes the outer rings first, those the player edited last, never the start;
        /// the landmarks of removed asteroids move to the nearest one that can carry them.
        /// </summary>
        public static void SetAsteroidCount(ColonySetup setup, int count, System.Random random)
        {
            if (setup.StartIndex < 0)
            {
                return;
            }
            count = Math.Max(1, Math.Min(count, ColonyCatalog.MaxAsteroids));
            List<string> pool = Pool(setup, false);
            while (setup.Asteroids.Count < count && pool.Count > 0)
            {
                setup.Asteroids.Add(new AsteroidSetup { World = Pick(setup, pool, random, null), Source = -1, WorldChosen = true });
            }
            int extra = setup.Asteroids.Count - count;
            if (extra > 0)
            {
                List<int> order = new List<int>();
                for (int i = 0; i < setup.Asteroids.Count; i++)
                {
                    if (!setup.Asteroids[i].IsStart)
                    {
                        order.Add(i);
                    }
                }
                order.Sort((a, b) =>
                {
                    AsteroidSetup x = setup.Asteroids[a], y = setup.Asteroids[b];
                    int c = Edited(x).CompareTo(Edited(y));
                    if (c == 0)
                    {
                        c = y.Hex.Ring.CompareTo(x.Hex.Ring);
                    }
                    return c != 0 ? c : b.CompareTo(a);
                });
                List<int> gone = order.GetRange(0, Math.Min(extra, order.Count));
                gone.Sort();
                List<KeyValuePair<string, HexPos>> carried = new List<KeyValuePair<string, HexPos>>();
                foreach (int i in gone)
                {
                    foreach (string id in ColonyLandmarks.Effective(setup, i))
                    {
                        carried.Add(new KeyValuePair<string, HexPos>(id, setup.Asteroids[i].Hex));
                    }
                }
                for (int k = gone.Count - 1; k >= 0; k--)
                {
                    setup.Asteroids.RemoveAt(gone[k]);
                }
                foreach (KeyValuePair<string, HexPos> landmark in carried)
                {
                    // The teleporter is one pair: it moves once, whatever the number of far ends removed.
                    if (landmark.Key != ColonyLandmarks.Teleporter || !HadLandmark(setup, landmark.Key))
                    {
                        Rehome(setup, new List<string> { landmark.Key }, landmark.Value);
                    }
                }
            }
            Refresh(setup);
        }

        private static bool HadLandmark(ColonySetup setup, string id)
        {
            for (int i = 0; i < setup.Asteroids.Count; i++)
            {
                if (ColonyLandmarks.Effective(setup, i).Contains(id))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Adds or removes map points of interest until the setup has <paramref name="count"/>. Adding brings back the
        /// seed's removed ones first, then random types (those not yet on the map first) on random free hexes. Removal
        /// takes the farthest first, those the player edited and Temporal Tears last.
        /// </summary>
        public static void SetPoiCount(ColonySetup setup, int count, System.Random random)
        {
            count = Math.Max(0, count);
            if (MapPoiCount(setup) < count && setup.RemovedPois.Count > 0)
            {
                List<int> removed = new List<int>(setup.RemovedPois);
                removed.Sort();
                for (int k = 0; k < removed.Count && k < count - MapPoiCount(setup); k++)
                {
                    setup.RemovedPois.Remove(removed[k]);
                }
                Refresh(setup);
            }
            int missing = count - MapPoiCount(setup);
            if (missing > 0)
            {
                List<PoiTypeInfo> types = ColonyCatalog.PoiTypes(setup).FindAll(t => !t.IsTear && t.BecomesArtifact == null);
                HashSet<HexPos> taken = Taken(setup, -1, -1);
                List<HexPos> free = new List<HexPos>();
                for (int q = -(setup.Radius - 1); q <= setup.Radius - 1; q++)
                {
                    for (int r = -(setup.Radius - 1); r <= setup.Radius - 1; r++)
                    {
                        HexPos hex = new HexPos(q, r);
                        if (ColonyStarmap.OnMap(hex, setup.Radius) && !taken.Contains(hex))
                        {
                            free.Add(hex);
                        }
                    }
                }
                HashSet<string> present = new HashSet<string>();
                foreach (PoiSetup poi in setup.Pois)
                {
                    present.Add(poi.Type);
                }
                for (int k = 0; k < missing && free.Count > 0 && types.Count > 0; k++)
                {
                    List<PoiTypeInfo> fresh = types.FindAll(t => !present.Contains(t.Id));
                    // Artifact points of interest are one of a kind in the game's clusters: only fields repeat.
                    List<PoiTypeInfo> from = fresh.Count > 0 ? fresh : types.FindAll(t => t.IsHarvestable);
                    if (from.Count == 0)
                    {
                        break;
                    }
                    PoiTypeInfo type = from[random.Next(from.Count)];
                    int at = random.Next(free.Count);
                    setup.Pois.Add(new PoiSetup { Type = type.Id, Hex = free[at], Source = -1, TypeChosen = true });
                    free[at] = free[free.Count - 1];
                    free.RemoveAt(free.Count - 1);
                    present.Add(type.Id);
                }
            }
            int extra = MapPoiCount(setup) - count;
            if (extra > 0)
            {
                List<int> order = new List<int>();
                for (int i = 0; i < setup.Pois.Count; i++)
                {
                    if (ColonyCatalog.PoiType(setup.Pois[i].Type)?.BecomesArtifact == null)
                    {
                        order.Add(i);
                    }
                }
                int Rank(PoiSetup p) => (p.Type == ColonyCatalog.TearPrefab ? 2 : 0) + (Edited(p) ? 1 : 0);
                order.Sort((a, b) =>
                {
                    PoiSetup x = setup.Pois[a], y = setup.Pois[b];
                    int c = Rank(x).CompareTo(Rank(y));
                    if (c == 0)
                    {
                        c = y.Hex.Ring.CompareTo(x.Hex.Ring);
                    }
                    return c != 0 ? c : b.CompareTo(a);
                });
                List<int> gone = order.GetRange(0, Math.Min(extra, order.Count));
                gone.Sort();
                for (int k = gone.Count - 1; k >= 0; k--)
                {
                    PoiSetup poi = setup.Pois[gone[k]];
                    if (poi.Source >= 0)
                    {
                        setup.RemovedPois.Add(poi.Source);
                    }
                    setup.Pois.RemoveAt(gone[k]);
                }
            }
            Refresh(setup);
        }

        private static bool HadTeleporter(ColonySetup setup)
        {
            for (int i = 0; i < setup.Asteroids.Count; i++)
            {
                if (ColonyLandmarks.Effective(setup, i).Contains(ColonyLandmarks.Teleporter))
                {
                    return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------------------------------------
        // Points of interest
        // ------------------------------------------------------------------------------------------------

        public static int AddPoi(ColonySetup setup, string type, HexPos? at)
        {
            if (ColonyCatalog.PoiType(type) == null)
            {
                return -1;
            }
            PoiSetup poi = new PoiSetup { Type = type, Source = -1, TypeChosen = true };
            if (at.HasValue)
            {
                poi.Hex = at.Value;
                poi.Pinned = true;
            }
            else
            {
                HexPos? free = ColonyStarmap.NearestFree(new HexPos(setup.Radius / 2, 0), setup.Radius, Taken(setup, -1, -1));
                poi.Hex = free ?? new HexPos(0, 0);
            }
            setup.Pois.Add(poi);
            Refresh(setup);
            return setup.Pois.IndexOf(poi);
        }

        public static void RemovePoi(ColonySetup setup, int index)
        {
            if (index < 0 || index >= setup.Pois.Count)
            {
                return;
            }
            PoiSetup poi = setup.Pois[index];
            if (poi.Source >= 0)
            {
                setup.RemovedPois.Add(poi.Source);
            }
            setup.Pois.RemoveAt(index);
            Refresh(setup);
        }

        /// <summary>
        /// Another map type for a point of interest, on its hex: types not yet on the map first, else another field (artifact
        /// points of interest are one of a kind). Its capacity and refill go back to the game's roll.
        /// </summary>
        public static bool RerollPoi(ColonySetup setup, int index, System.Random random)
        {
            if (index < 0 || index >= setup.Pois.Count)
            {
                return false;
            }
            PoiSetup poi = setup.Pois[index];
            List<PoiTypeInfo> types = ColonyCatalog.PoiTypes(setup).FindAll(t => !t.IsTear && t.BecomesArtifact == null && t.Id != poi.Type);
            HashSet<string> present = new HashSet<string>();
            foreach (PoiSetup p in setup.Pois)
            {
                present.Add(p.Type);
            }
            List<PoiTypeInfo> from = types.FindAll(t => !present.Contains(t.Id));
            if (from.Count == 0)
            {
                from = types.FindAll(t => t.IsHarvestable);
            }
            if (from.Count == 0)
            {
                return false;
            }
            poi.Type = from[random.Next(from.Count)].Id;
            poi.TypeChosen = true;
            poi.CapacityKg = null;
            poi.RefillCycles = null;
            Refresh(setup);
            return true;
        }

        public static HashSet<HexPos> Taken(ColonySetup setup, int exceptAsteroid, int exceptPoi)
        {
            HashSet<HexPos> taken = new HashSet<HexPos>();
            for (int i = 0; i < setup.Asteroids.Count; i++)
            {
                if (i != exceptAsteroid)
                {
                    taken.Add(setup.Asteroids[i].Hex);
                }
            }
            for (int i = 0; i < setup.Pois.Count; i++)
            {
                if (i != exceptPoi)
                {
                    taken.Add(setup.Pois[i].Hex);
                }
            }
            if (Space.SpaceSun.InSetup(setup))
            {
                taken.Add(Space.SpaceRules.Centre);
            }
            return taken;
        }

        public static string CanPlace(ColonySetup setup, HexPos hex, bool poi, int self)
        {
            if (!ColonyStarmap.OnMap(hex, setup.Radius))
            {
                return ColonyText.HexOffMap;
            }
            if (hex == Space.SpaceRules.Centre && Space.SpaceSun.InSetup(setup))
            {
                return Space.SpaceText.HexIsSun;
            }
            for (int i = 0; i < setup.Asteroids.Count; i++)
            {
                if ((poi || i != self) && setup.Asteroids[i].Hex == hex)
                {
                    return string.Format(ColonyText.HexHasFormat, ColonyCatalog.WorldName(setup.Asteroids[i].World));
                }
            }
            for (int i = 0; i < setup.Pois.Count; i++)
            {
                if ((!poi || i != self) && setup.Pois[i].Hex == hex)
                {
                    return string.Format(ColonyText.HexHasFormat, ColonyCatalog.PoiType(setup.Pois[i].Type)?.Name ?? setup.Pois[i].Type);
                }
            }
            return null;
        }

        // ------------------------------------------------------------------------------------------------
        // Settings helpers
        // ------------------------------------------------------------------------------------------------

        public const string DemoliorCustomPrefix = "GravitasToolkit_Cycles_";

        private static readonly KeyValuePair<string, int>[] DemoliorPresets =
        {
            new KeyValuePair<string, int>("VeryEasy", 500),
            new KeyValuePair<string, int>("Easy", 300),
            new KeyValuePair<string, int>("Default", 200),
            new KeyValuePair<string, int>("Hard", 150),
            new KeyValuePair<string, int>("VeryHard", 100),
        };

        /// <summary>Cycles for a Demolior level id (0 = Off, -1 = unknown).</summary>
        public static int DemoliorCycles(string level)
        {
            if (level == null || level == "Default")
            {
                return 200;
            }
            if (level == "Off")
            {
                return 0;
            }
            foreach (KeyValuePair<string, int> preset in DemoliorPresets)
            {
                if (preset.Key == level)
                {
                    return preset.Value;
                }
            }
            if (level.StartsWith(DemoliorCustomPrefix, StringComparison.Ordinal) && int.TryParse(level.Substring(DemoliorCustomPrefix.Length), out int cycles) && cycles > 0)
            {
                return cycles;
            }
            return -1;
        }

        public static string DemoliorLevel(int cycles)
        {
            if (cycles <= 0)
            {
                return "Off";
            }
            foreach (KeyValuePair<string, int> preset in DemoliorPresets)
            {
                if (preset.Value == cycles)
                {
                    return preset.Key;
                }
            }
            return DemoliorCustomPrefix + cycles;
        }

        public static string Preset(ColonySetup setup)
        {
            CustomGameSettings settings = CustomGameSettings.Instance;
            if (settings == null)
            {
                return "Custom";
            }
            bool survival = true;
            bool noSweat = true;
            foreach (KeyValuePair<string, SettingConfig> entry in settings.QualitySettings)
            {
                if (!entry.Value.triggers_custom_game || !setup.GameSettings.TryGetValue(entry.Key, out string level))
                {
                    continue;
                }
                survival &= level == entry.Value.GetDefaultLevelId();
                noSweat &= level == entry.Value.GetNoSweatDefaultLevelId();
            }
            return survival ? "Survival" : noSweat ? "NoSweat" : "Custom";
        }

        public static void ApplyPreset(ColonySetup setup, string preset)
        {
            CustomGameSettings settings = CustomGameSettings.Instance;
            if (settings == null || (preset != "Survival" && preset != "NoSweat"))
            {
                return;
            }
            foreach (KeyValuePair<string, SettingConfig> entry in settings.QualitySettings)
            {
                if (entry.Key == CustomGameSettingConfigs.ClusterLayout.id || entry.Key == CustomGameSettingConfigs.WorldgenSeed.id
                    || entry.Key == CustomGameSettingConfigs.SaveToCloud.id || !entry.Value.triggers_custom_game)
                {
                    continue;
                }
                setup.GameSettings[entry.Key] = preset == "Survival" ? entry.Value.GetDefaultLevelId() : entry.Value.GetNoSweatDefaultLevelId();
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Changes
        // ------------------------------------------------------------------------------------------------

        public static List<ChangeLine> Changes(ColonySetup setup)
        {
            List<ChangeLine> lines = new List<ChangeLine>();
            ClusterLayout layout = ColonyCatalog.Layout(setup.ClusterId);
            if (layout == null)
            {
                return lines;
            }
            HashSet<int> sources = new HashSet<int>();
            foreach (AsteroidSetup asteroid in setup.Asteroids)
            {
                if (asteroid.Source >= 0)
                {
                    sources.Add(asteroid.Source);
                }
            }
            List<WorldPlacement> slots = ColonyStarmap.BasePlacements(setup);
            for (int i = 0; i < slots.Count; i++)
            {
                if (!sources.Contains(i))
                {
                    lines.Add(new ChangeLine { Scope = ChangeScope.Cluster, Kind = "Removed", Text = string.Format(ColonyText.ChangeRemovedFormat, ColonyCatalog.WorldName(slots[i].world)) });
                }
            }
            if (setup.Radius != Math.Max(1, layout.numRings))
            {
                lines.Add(new ChangeLine { Scope = ChangeScope.Cluster, Kind = "Radius", Text = string.Format(ColonyText.ChangeRadiusFormat, setup.Radius, layout.numRings) });
            }
            int poiChanges = setup.RemovedPois.Count;
            foreach (PoiSetup poi in setup.Pois)
            {
                if (poi.Source < 0 || poi.Pinned || poi.TypeChosen || poi.CapacityKg != null || poi.RefillCycles != null)
                {
                    poiChanges++;
                }
            }
            if (poiChanges > 0)
            {
                lines.Add(new ChangeLine { Scope = ChangeScope.Cluster, Kind = "Pois", Text = string.Format(ColonyText.ChangePoisFormat, poiChanges) });
            }
            if (Space.SpaceSun.InSetup(setup))
            {
                lines.Add(new ChangeLine { Scope = ChangeScope.Cluster, Kind = "Space", Text = string.Format(Space.SpaceText.ChangeFormat, Space.SpaceArt.StarName(setup.Space.Star)) });
            }
            if (Space.SkyVariety.InSetup(setup))
            {
                lines.Add(new ChangeLine { Scope = ChangeScope.Cluster, Kind = "Space", Text = string.Format(Space.SpaceFieldsText.ChangeFormat, Space.SkyVariety.Label(setup.Space.SkyVariety)) });
            }
            if (setup.RemoveGeothermal)
            {
                lines.Add(new ChangeLine { Scope = ChangeScope.Cluster, Kind = "SetPiece", Text = ColonyText.ChangeGeothermal });
            }
            if (setup.RemoveDemolior)
            {
                lines.Add(new ChangeLine { Scope = ChangeScope.Cluster, Kind = "SetPiece", Text = ColonyText.ChangeDemolior });
            }
            if (sessionStart != null)
            {
                if (!sessionStart.Stories.SetEquals(setup.Stories))
                {
                    lines.Add(new ChangeLine { Scope = ChangeScope.Settings, Kind = "Stories", Text = ColonyText.ChangeStories });
                }
                SettingChanges(lines, setup.GameSettings, sessionStart.GameSettings, "Setting", CustomGameSettings.Instance?.QualitySettings);
                SettingChanges(lines, setup.Mixing, sessionStart.Mixing, "Mixing", CustomGameSettings.Instance?.MixingSettings);
            }
            for (int i = 0; i < setup.Asteroids.Count; i++)
            {
                AsteroidChanges(setup, i, lines);
            }
            return lines;
        }

        private static void SettingChanges(List<ChangeLine> lines, Dictionary<string, string> now, Dictionary<string, string> before, string kind, Dictionary<string, SettingConfig> configs)
        {
            foreach (KeyValuePair<string, string> entry in now)
            {
                if (before.TryGetValue(entry.Key, out string old) && old == entry.Value)
                {
                    continue;
                }
                SettingConfig config = null;
                configs?.TryGetValue(entry.Key, out config);
                string level = config?.GetLevel(entry.Value)?.label ?? entry.Value;
                if (entry.Key == CustomGameSettingConfigs.DemoliorDifficulty.id && entry.Value.StartsWith(DemoliorCustomPrefix, StringComparison.Ordinal))
                {
                    level = string.Format(ColonyText.DemoliorCyclesFormat, DemoliorCycles(entry.Value));
                }
                lines.Add(new ChangeLine { Scope = ChangeScope.Settings, Kind = kind, Text = string.Format(ColonyText.ChangeSettingFormat, config?.label ?? entry.Key, level) });
            }
        }

        private static void AsteroidChanges(ColonySetup setup, int i, List<ChangeLine> lines)
        {
            AsteroidSetup asteroid = setup.Asteroids[i];
            string name = ColonyCatalog.WorldName(asteroid.World);
            void Add(string kind, string text) => lines.Add(new ChangeLine { Scope = ChangeScope.Asteroid, Asteroid = i, Kind = kind, Text = text });
            if (asteroid.Source < 0)
            {
                Add("Added", string.Format(ColonyText.ChangeAddedFormat, name));
            }
            else if (asteroid.WorldChosen)
            {
                Add("World", string.Format(ColonyText.ChangeWorldFormat, name, ColonyCatalog.WorldName(SlotWorld(setup, asteroid))));
            }
            if (asteroid.Pinned)
            {
                Add("Hex", string.Format(ColonyText.ChangeMovedFormat, name));
            }
            if (asteroid.TraitsChosen)
            {
                Add("Traits", ColonyText.ChangeTraits);
            }
            if (asteroid.Seasons != null)
            {
                Add("Seasons", ColonyText.ChangeSeasons);
            }
            if (asteroid.Sunlight != null)
            {
                Add("Sunlight", ColonyText.ChangeSunlight);
            }
            if (asteroid.Radiation != null)
            {
                Add("Radiation", ColonyText.ChangeRadiation);
            }
            if (asteroid.NorthernLights != null)
            {
                Add("NorthernLights", ColonyText.ChangeNorthernLights);
            }
            if (asteroid.Flares != null && Space.SpaceSun.InSetup(setup))
            {
                Add("Flares", Space.SpaceText.SolarFlares);
            }
            if (asteroid.SizePercent != 100)
            {
                Add("Size", string.Format(ColonyText.ChangeSizeFormat, asteroid.SizePercent));
            }
            if (!asteroid.Geysers.IsEmpty)
            {
                Add("Geysers", ColonyText.ChangeGeysers);
            }
            if (asteroid.IsStart)
            {
                List<SubWorld.ZoneType> minnow = ColonyValidation.MinnowBiomesAdded(setup);
                if (minnow.Count > 0 && MinnowStoryTrait.HasRemixSlots(ColonyCatalog.WorldData(asteroid.World)))
                {
                    Add("Biomes", string.Format(ColonyText.ChangeMinnowBiomesFormat, Ui.NcBiomes.List(minnow)));
                }
            }
            if (asteroid.Landmarks != null)
            {
                List<string> own = new List<string>();
                List<WorldPlacement> slots = ColonyStarmap.BasePlacements(setup);
                if (asteroid.Source >= 0 && asteroid.Source < slots.Count)
                {
                    own = ColonyLandmarks.SlotLandmarks(slots[asteroid.Source]);
                    if (asteroid.IsStart)
                    {
                        own.Remove(ColonyLandmarks.Teleporter);
                    }
                }
                if (own.Count != asteroid.Landmarks.Count || !own.TrueForAll(asteroid.Landmarks.Contains))
                {
                    Add("Landmarks", ColonyText.ChangeLandmarks);
                }
            }
        }
    }
}
