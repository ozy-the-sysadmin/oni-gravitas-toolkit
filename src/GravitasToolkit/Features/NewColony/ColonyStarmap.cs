using System;
using System.Collections.Generic;
using System.Text;
using Klei.CustomSettings;
using ObjectCloner;
using ProcGen;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.NewColony
{
    using World = ProcGen.World;

    /// <summary>
    /// The starmap: the cluster's own layout after the seed's asteroid remix, the placement rules of each
    /// asteroid of a setup, a step-by-step replay of Cluster.AssignClusterLocations (the hex the game would
    /// give every asteroid and point of interest), and the merge with the player's pinned objects.
    /// </summary>
    internal static class ColonyStarmap
    {
        /// <summary>Cluster.AssignClusterLocations keeps two hexes between asteroids, so nothing but the start fits on rings 1-2.</summary>
        private const int MinWorldRing = 3;

        public const int MinRadius = 2;
        public const int MaxRadius = 40;

        // ------------------------------------------------------------------------------------------------
        // The cluster's own layout, remixed for this seed and these mixing settings
        // ------------------------------------------------------------------------------------------------

        private static string baseKey;
        private static List<WorldPlacement> basePlacements;
        private static List<string> baseShortfall = new List<string>();

        /// <summary>Guaranteed asteroid remixes the cluster had no slot for (they are generated as "likely" instead).</summary>
        public static List<string> MixingShortfall(ColonySetup setup)
        {
            BasePlacements(setup);
            return new List<string>(baseShortfall);
        }

        /// <summary>
        /// The cluster's placements as WorldgenMixing.DoWorldMixing remixes them for this seed and the setup's
        /// mixing levels (the game's own function, run with the setup's levels written in for the call).
        /// Shared, cached objects: never change them.
        /// </summary>
        public static List<WorldPlacement> BasePlacements(ColonySetup setup)
        {
            ClusterLayout layout = ColonyCatalog.Layout(setup.ClusterId);
            if (layout == null)
            {
                return new List<WorldPlacement>();
            }
            string key = BaseKey(setup);
            if (key == baseKey && basePlacements != null)
            {
                return basePlacements;
            }
            List<string> shortfall = new List<string>();
            MutatedClusterLayout mixed = Remix(layout, setup, false, shortfall);
            if (mixed == null)
            {
                // A guaranteed remix found no slot: the game would fail generation. Show it as "likely".
                mixed = Remix(layout, setup, true, shortfall);
            }
            basePlacements = mixed != null ? mixed.layout.worldPlacements : SerializingCloner.Copy(layout).worldPlacements;
            baseShortfall = shortfall;
            baseKey = key;
            return basePlacements;
        }

        private static string BaseKey(ColonySetup setup)
        {
            StringBuilder key = new StringBuilder(setup.ClusterId).Append('|').Append(setup.Seed);
            List<string> ids = new List<string>(setup.Mixing.Keys);
            ids.Sort(StringComparer.Ordinal);
            foreach (string id in ids)
            {
                key.Append('|').Append(id).Append('=').Append(setup.Mixing[id]);
            }
            return key.ToString();
        }

        private static MutatedClusterLayout Remix(ClusterLayout layout, ColonySetup setup, bool downgradeGuarantees, List<string> shortfall)
        {
            CustomGameSettings settings = CustomGameSettings.Instance;
            if (settings == null || !ColonyCatalog.SpacedOut)
            {
                return new MutatedClusterLayout(layout);
            }
            Dictionary<string, string> levels = settings.CurrentMixingLevelsBySetting;
            Dictionary<string, string> saved = new Dictionary<string, string>(levels);
            try
            {
                HashSet<string> dlcs = ColonyCatalog.ColonyDlcs(setup);
                foreach (KeyValuePair<string, SettingConfig> entry in settings.MixingSettings)
                {
                    string level = setup.Mixing.TryGetValue(entry.Key, out string chosen) ? chosen : entry.Value.GetDefaultLevelId();
                    // RemoveInvalidMixingSettings: a remix whose content is not in the colony or that the cluster forbids is off.
                    if (entry.Value is MixingSettingConfig mixing && !(entry.Value is DlcMixingSettingConfig)
                        && (!ColonyCatalog.RemixLoaded(mixing, mixing is WorldMixingSettingConfig) || !RequiredContentIn(entry.Value.required_content, dlcs)
                            || layout.HasAnyTags(mixing.forbiddenClusterTags)))
                    {
                        level = ColonyCatalog.Disabled;
                    }
                    if (downgradeGuarantees && level == WorldMixingSettingConfig.GuaranteeMixingLevelId && entry.Value is WorldMixingSettingConfig)
                    {
                        shortfall.Add(entry.Key);
                        level = WorldMixingSettingConfig.TryMixingLevelId;
                    }
                    levels[entry.Key] = level;
                }
                return ProcGenGame.WorldgenMixing.DoWorldMixing(layout, setup.Seed, isRunningWorldgenDebug: true, muteErrors: true);
            }
            catch (Exception e)
            {
                Log.WarnOnce("NewColony.Remix", e);
                return null;
            }
            finally
            {
                levels.Clear();
                foreach (KeyValuePair<string, string> entry in saved)
                {
                    levels[entry.Key] = entry.Value;
                }
            }
        }

        private static bool RequiredContentIn(string[] required, HashSet<string> dlcs)
        {
            if (required == null)
            {
                return true;
            }
            foreach (string id in required)
            {
                if (!string.IsNullOrEmpty(id) && !dlcs.Contains(id))
                {
                    return false;
                }
            }
            return true;
        }

        // ------------------------------------------------------------------------------------------------
        // Placement rules of a setup
        // ------------------------------------------------------------------------------------------------

        /// <summary>The placement each asteroid of the setup is generated with (rings scaled to the radius), in setup order.</summary>
        public static List<WorldPlacement> Placements(ColonySetup setup, int radius)
        {
            ClusterLayout layout = ColonyCatalog.Layout(setup.ClusterId);
            List<WorldPlacement> slots = BasePlacements(setup);
            List<WorldPlacement> result = new List<WorldPlacement>(setup.Asteroids.Count);
            int own = layout != null ? Math.Max(1, layout.numRings) : radius;
            foreach (AsteroidSetup asteroid in setup.Asteroids)
            {
                WorldPlacement placement;
                if (asteroid.Source >= 0 && asteroid.Source < slots.Count)
                {
                    WorldPlacement slot = slots[asteroid.Source];
                    placement = new WorldPlacement
                    {
                        world = asteroid.World,
                        allowedRings = slot.allowedRings,
                        buffer = slot.buffer,
                        locationType = slot.locationType,
                    };
                }
                else
                {
                    WorldPlacement reference = SimilarPlacement(slots, layout, Area(asteroid.World));
                    placement = new WorldPlacement
                    {
                        world = asteroid.World,
                        allowedRings = reference != null ? reference.allowedRings : new MinMaxI(Math.Max(MinWorldRing, own / 2), Math.Max(MinWorldRing, own - 1)),
                        buffer = reference != null ? reference.buffer : 2,
                        locationType = WorldPlacement.LocationType.Cluster,
                    };
                }
                if (asteroid.IsStart)
                {
                    placement.locationType = WorldPlacement.LocationType.Startworld;
                }
                result.Add(placement);
            }
            if (radius != own)
            {
                ScaleRings(result, null, own, radius);
            }
            return result;
        }

        /// <summary>The points of interest the generation places: the cluster's own (rings scaled) and those of the enabled content packs.</summary>
        public static List<SpaceMapPOIPlacement> PoiPlacements(ColonySetup setup, int radius)
        {
            ClusterLayout layout = ColonyCatalog.Layout(setup.ClusterId);
            List<SpaceMapPOIPlacement> result = new List<SpaceMapPOIPlacement>();
            if (layout?.poiPlacements == null || !ColonyCatalog.SpacedOut)
            {
                return result;
            }
            foreach (SpaceMapPOIPlacement poi in layout.poiPlacements)
            {
                result.Add(SerializingCloner.Copy(poi));
            }
            int own = Math.Max(1, layout.numRings);
            if (radius != own)
            {
                ScaleRings(null, result, own, radius);
            }
            foreach (string id in ColonyCatalog.EnabledContentPacks(setup))
            {
                DlcMixingSettings mixing = SettingsCache.GetCachedDlcMixingSettings(id);
                if (mixing?.spacePois != null)
                {
                    result.AddRange(mixing.spacePois);
                }
            }
            return result;
        }

        private static long Area(string path)
        {
            World world = ColonyCatalog.WorldData(path);
            return world != null ? (long)world.worldsize.x * world.worldsize.y : 0L;
        }

        /// <summary>The cluster's outer placement nearest in area (outer rings preferred over the scripted inner ones).</summary>
        private static WorldPlacement SimilarPlacement(List<WorldPlacement> slots, ClusterLayout layout, long area)
        {
            WorldPlacement best = null;
            long bestDiff = long.MaxValue;
            for (int i = 0; i < slots.Count; i++)
            {
                WorldPlacement placement = slots[i];
                if ((layout != null && i == layout.startWorldIndex) || placement.locationType == WorldPlacement.LocationType.Startworld)
                {
                    continue;
                }
                long diff = Math.Abs(Area(placement.world) - area);
                if (placement.locationType != WorldPlacement.LocationType.Cluster)
                {
                    diff += 1L << 40;
                }
                if (diff < bestDiff)
                {
                    bestDiff = diff;
                    best = placement;
                }
            }
            return best;
        }

        private static void ScaleRings(List<WorldPlacement> worlds, List<SpaceMapPOIPlacement> pois, int from, int to)
        {
            float factor = to / (float)from;
            int last = to - 1;
            if (worlds != null)
            {
                foreach (WorldPlacement placement in worlds)
                {
                    if (placement.locationType == WorldPlacement.LocationType.Startworld || placement.allowedRings.max <= 0)
                    {
                        continue;
                    }
                    MinMaxI scaled = Scale(placement.allowedRings, factor, last);
                    int floor = Math.Min(placement.allowedRings.min, MinWorldRing);
                    if (scaled.min < floor)
                    {
                        scaled = new MinMaxI(floor, Math.Max(floor, scaled.max));
                    }
                    placement.allowedRings = scaled;
                }
            }
            if (pois != null)
            {
                foreach (SpaceMapPOIPlacement poi in pois)
                {
                    poi.allowedRings = Scale(poi.allowedRings, factor, last);
                }
            }
        }

        private static MinMaxI Scale(MinMaxI range, float factor, int last)
        {
            int min = Mathf.Clamp(Mathf.RoundToInt(range.min * factor), range.min > 0 ? 1 : 0, Math.Max(0, last));
            int max = range.max >= 9999 ? range.max : Mathf.Clamp(Mathf.RoundToInt(range.max * factor), min, Math.Max(min, last));
            return new MinMaxI(min, max);
        }

        // ------------------------------------------------------------------------------------------------
        // Replay of Cluster.AssignClusterLocations
        // ------------------------------------------------------------------------------------------------

        public sealed class PredictedPoi
        {
            public int Source;
            public string Type;
            public HexPos Hex;
        }

        public sealed class Prediction
        {
            /// <summary>Per asteroid, the hex the game's rules give it, or null when they find none.</summary>
            public List<HexPos?> Asteroids = new List<HexPos?>();
            public List<PredictedPoi> Pois = new List<PredictedPoi>();
            /// <summary>Point of interest rolls the game would leave out for lack of room.</summary>
            public int PoiMisses;
        }

        public static AxialI ToAxial(HexPos hex) => new AxialI(hex.R, hex.Q);

        public static HexPos ToHex(AxialI axial) => new HexPos(axial.r, axial.q);

        /// <summary>
        /// Cluster.AssignClusterLocations step by step (same rules, same SeededRandom sequence, same ring
        /// order). Where the game would give up on an asteroid (failed generation), this records null and goes on.
        /// </summary>
        public static Prediction Simulate(List<WorldPlacement> placements, List<SpaceMapPOIPlacement> pois, int seed, int numRings)
        {
            Prediction result = new Prediction();
            SeededRandom random = new SeededRandom(seed);
            HashSet<AxialI> assigned = new HashSet<AxialI>();
            HashSet<AxialI> forbidden = new HashSet<AxialI>();
            HashSet<AxialI> poiWorldAvoidance = new HashSet<AxialI>();
            foreach (WorldPlacement placement in placements)
            {
                HashSet<AxialI> antiBuffer = new HashSet<AxialI>();
                foreach (AxialI location in assigned)
                {
                    antiBuffer.UnionWith(AxialUtil.GetRings(location, 1, placement.buffer));
                }
                int max = Math.Min(placement.allowedRings.max, numRings - 1);
                List<AxialI> spots = AxialUtil.GetRings(AxialI.ZERO, placement.allowedRings.min, max)
                    .FindAll(l => !assigned.Contains(l) && !forbidden.Contains(l) && !antiBuffer.Contains(l));
                if (spots.Count == 0)
                {
                    HashSet<AxialI> minBuffers = new HashSet<AxialI>();
                    foreach (AxialI location in assigned)
                    {
                        minBuffers.UnionWith(AxialUtil.GetRings(location, 1, 2));
                    }
                    spots = AxialUtil.GetRings(AxialI.ZERO, placement.allowedRings.min, max)
                        .FindAll(l => !assigned.Contains(l) && !minBuffers.Contains(l));
                }
                if (spots.Count == 0)
                {
                    result.Asteroids.Add(null);
                    continue;
                }
                AxialI pick = spots[random.RandomRange(0, spots.Count)];
                result.Asteroids.Add(ToHex(pick));
                assigned.Add(pick);
                forbidden.UnionWith(AxialUtil.GetRings(pick, 1, placement.buffer));
                poiWorldAvoidance.UnionWith(AxialUtil.GetRings(pick, 1, 2));
            }
            if (!ColonyCatalog.SpacedOut || pois == null)
            {
                return result;
            }
            HashSet<AxialI> clump = new HashSet<AxialI>();
            HashSet<AxialI> poiForbidden = new HashSet<AxialI>();
            int clumped = 0;
            int source = 0;
            foreach (SpaceMapPOIPlacement poi in pois)
            {
                if (poi?.pois == null)
                {
                    continue;
                }
                List<string> names = new List<string>(poi.pois);
                int max = Math.Min(poi.allowedRings.max, numRings - 1);
                for (int j = 0; j < poi.numToSpawn; j++)
                {
                    bool tryClump = random.RandomRange(0f, 1f) <= 0.5f;
                    List<AxialI> spots = null;
                    if (tryClump && clumped < 3 && !poi.avoidClumping)
                    {
                        clumped++;
                        spots = AxialUtil.GetRings(AxialI.ZERO, poi.allowedRings.min, max)
                            .FindAll(l => !assigned.Contains(l) && clump.Contains(l) && !poiWorldAvoidance.Contains(l));
                    }
                    if (spots == null || spots.Count <= 0)
                    {
                        clumped = 0;
                        clump.Clear();
                        spots = AxialUtil.GetRings(AxialI.ZERO, poi.allowedRings.min, max)
                            .FindAll(l => !assigned.Contains(l) && !poiWorldAvoidance.Contains(l) && !poiForbidden.Contains(l));
                    }
                    if (poi.guarantee && spots.Count <= 0)
                    {
                        clumped = 0;
                        clump.Clear();
                        spots = AxialUtil.GetRings(AxialI.ZERO, poi.allowedRings.min, max)
                            .FindAll(l => !assigned.Contains(l) && !poiWorldAvoidance.Contains(l));
                    }
                    if (spots.Count > 0)
                    {
                        AxialI pick = spots[random.RandomRange(0, spots.Count)];
                        string name = names[random.RandomRange(0, names.Count)];
                        if (!poi.canSpawnDuplicates)
                        {
                            names.Remove(name);
                        }
                        poiForbidden.UnionWith(AxialUtil.GetRings(pick, 1, 3));
                        clump.UnionWith(AxialUtil.GetRings(pick, 1, 1));
                        assigned.Add(pick);
                        result.Pois.Add(new PredictedPoi { Source = source, Type = name, Hex = ToHex(pick) });
                    }
                    else
                    {
                        result.PoiMisses++;
                    }
                    source++;
                }
            }
            return result;
        }

        public static Prediction Predict(ColonySetup setup, int radius)
        {
            return Simulate(Placements(setup, radius), PoiPlacements(setup, radius), setup.Seed, radius);
        }

        // ------------------------------------------------------------------------------------------------
        // Hexes
        // ------------------------------------------------------------------------------------------------

        public static bool OnMap(HexPos hex, int radius) => hex.Ring <= radius - 1;

        /// <summary>Number of hexes of a starmap of this radius.</summary>
        public static int HexCount(int radius) => radius <= 0 ? 0 : 3 * radius * (radius - 1) + 1;

        public static HexPos? NearestFree(HexPos from, int radius, HashSet<HexPos> taken)
        {
            if (radius <= 0)
            {
                return null;
            }
            AxialI start = OnMap(from, radius) ? ToAxial(from) : AxialI.ZERO;
            foreach (AxialI hex in AxialUtil.SpiralOut(start, 2 * radius))
            {
                HexPos pos = ToHex(hex);
                if (OnMap(pos, radius) && !taken.Contains(pos))
                {
                    return pos;
                }
            }
            return null;
        }

        /// <summary>
        /// With <paramref name="reserveCentre"/> nothing may stay on the centre hex (the sun).
        /// Puts the prediction and the player's pins together: pinned objects keep their hex (one that is
        /// off the map or doubly taken is unpinned), everything else takes the seed's hex, and whatever lands
        /// on a taken hex moves to the nearest free one.
        /// </summary>
        public static void Resolve(ColonySetup setup, Prediction prediction, bool reserveCentre = false)
        {
            int radius = setup.Radius;
            HashSet<HexPos> taken = new HashSet<HexPos>();
            if (reserveCentre)
            {
                // The sun's hex.
                taken.Add(new HexPos(0, 0));
            }
            for (int i = 0; i < setup.Asteroids.Count; i++)
            {
                AsteroidSetup asteroid = setup.Asteroids[i];
                if (asteroid.Pinned && (!OnMap(asteroid.Hex, radius) || !taken.Add(asteroid.Hex)))
                {
                    asteroid.Pinned = false;
                }
            }
            MergePois(setup, prediction);
            foreach (PoiSetup poi in setup.Pois)
            {
                if (poi.Pinned && (!OnMap(poi.Hex, radius) || !taken.Add(poi.Hex)))
                {
                    poi.Pinned = false;
                }
            }
            for (int i = 0; i < setup.Asteroids.Count; i++)
            {
                AsteroidSetup asteroid = setup.Asteroids[i];
                HexPos? predicted = i < prediction.Asteroids.Count ? prediction.Asteroids[i] : null;
                asteroid.OutsideOwnRings = predicted == null && !asteroid.Pinned;
                if (asteroid.Pinned)
                {
                    continue;
                }
                HexPos want = predicted ?? asteroid.Hex;
                if (!OnMap(want, radius) || taken.Contains(want))
                {
                    HexPos? free = NearestFree(want, radius, taken);
                    if (free == null)
                    {
                        continue;
                    }
                    want = free.Value;
                }
                asteroid.Hex = want;
                taken.Add(want);
            }
            foreach (PoiSetup poi in setup.Pois)
            {
                if (poi.Pinned)
                {
                    continue;
                }
                HexPos want = poi.Hex;
                if (!OnMap(want, radius) || taken.Contains(want))
                {
                    HexPos? free = NearestFree(want, radius, taken);
                    if (free == null)
                    {
                        continue;
                    }
                    want = free.Value;
                }
                poi.Hex = want;
                taken.Add(want);
            }
        }

        /// <summary>Seeded points of interest follow the prediction (type unless chosen, hex unless pinned); removed ones stay out; added ones stay.</summary>
        private static void MergePois(ColonySetup setup, Prediction prediction)
        {
            Dictionary<int, PoiSetup> bySource = new Dictionary<int, PoiSetup>();
            List<PoiSetup> added = new List<PoiSetup>();
            foreach (PoiSetup poi in setup.Pois)
            {
                if (poi.Source >= 0 && !bySource.ContainsKey(poi.Source))
                {
                    bySource[poi.Source] = poi;
                }
                else if (poi.Source < 0)
                {
                    added.Add(poi);
                }
            }
            List<PoiSetup> merged = new List<PoiSetup>();
            HashSet<int> predicted = new HashSet<int>();
            foreach (PredictedPoi seeded in prediction.Pois)
            {
                predicted.Add(seeded.Source);
                if (setup.RemovedPois.Contains(seeded.Source))
                {
                    continue;
                }
                if (!bySource.TryGetValue(seeded.Source, out PoiSetup poi))
                {
                    poi = new PoiSetup { Source = seeded.Source };
                }
                if (!poi.TypeChosen)
                {
                    poi.Type = seeded.Type;
                }
                if (!poi.Pinned)
                {
                    poi.Hex = seeded.Hex;
                }
                merged.Add(poi);
            }
            // A seeded object the seed no longer places stays only where the player made it theirs.
            foreach (KeyValuePair<int, PoiSetup> entry in bySource)
            {
                if (!predicted.Contains(entry.Key) && (entry.Value.Pinned || entry.Value.TypeChosen || entry.Value.CapacityKg != null || entry.Value.RefillCycles != null))
                {
                    entry.Value.Source = -1;
                    entry.Value.TypeChosen = true;
                    merged.Add(entry.Value);
                }
            }
            merged.AddRange(added);
            setup.Pois = merged;
        }

        /// <summary>Radii in the range at which the game's own rules give every asteroid a hex with this seed.</summary>
        public static List<int> NaturalRadii(ColonySetup setup, int min, int max)
        {
            List<int> radii = new List<int>();
            for (int radius = min; radius <= max; radius++)
            {
                Prediction prediction = Simulate(Placements(setup, radius), null, setup.Seed, radius);
                if (!prediction.Asteroids.Contains(null))
                {
                    radii.Add(radius);
                }
            }
            return radii;
        }
    }
}
