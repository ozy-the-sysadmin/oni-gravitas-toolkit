using System;
using System.Collections.Generic;
using GravitasToolkit.Features.NewColony;
using ProcGen;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// The rules of a starmap with a sun on its centre hex (documentation/space.md):
    /// - distance: u is the share of the map's area inside an asteroid's distance from the sun (0 next to the sun, 1 at the
    ///   rim), so the values scale with the starmap's radius;
    /// - light and radiation: geometric from 100,000 lux and 400 rads at u = 0 down to 10,000 lux and 62 rads at u = 1,
    ///   times the star class (a yellow star's asteroids, spread evenly over u, average about the base game's: 40,000 lux,
    ///   180 rads), snapped to the game's fixed-trait steps (radiation at most 500);
    /// - placement: random spots spread over the whole map, one per equal-area band, the hottest world on the spot nearest
    ///   the sun; points of interest spread over the free hexes after the worlds, the Temporal Tear in the outer quarter.
    /// Pure functions of the setup and its seed: the window and the generation get the same answer.
    /// </summary>
    internal static class SpaceRules
    {
        /// <summary>Hexes nearer the sun than this stay empty (the sun's neighbours).</summary>
        public const float InnerDistance = 2f;

        /// <summary>Clusters with this many asteroids need at least <see cref="MinRadiusMany"/> with a star (room around the sun).</summary>
        public const int ManyWorlds = 10;
        public const int MinRadiusMany = 8;

        /// <summary>The smallest radius the sun leaves this setup (room around it with many asteroids); 0 without a star.</summary>
        public static int MinRadius(ColonySetup setup) => SpaceSun.InSetup(setup) && setup.Asteroids.Count >= ManyWorlds ? MinRadiusMany : 0;

        /// <summary>Grows the setup's radius to <see cref="MinRadius"/>; true when it grew.</summary>
        public static bool FitRadius(ColonySetup setup)
        {
            int min = MinRadius(setup);
            if (setup.Radius >= min)
            {
                return false;
            }
            setup.Radius = min;
            return true;
        }

        private const float LuxMax = 100000f;
        private const float LuxMin = 10000f;
        private const float RadMax = 400f;
        private const float RadMin = 62f;

        /// <summary>The sunlight steps above none (ColonyCatalog.SunlightLevels[i + 1]).</summary>
        public static readonly int[] LuxSteps = { 10000, 20000, 30000, 35000, 40000, 50000, 60000, 80000, 100000, 120000 };

        /// <summary>The radiation steps above none up to 500 rads (ColonyCatalog.RadiationLevels[i + 1]).</summary>
        public static readonly int[] RadSteps = { 62, 125, 187, 218, 250, 312, 375, 500 };

        public const int FlareNone = 0;
        public const int FlareMild = 1;
        public const int FlareStrong = 2;

        public static readonly HexPos Centre = new HexPos(0, 0);

        public static float StarFactor(StarClass star)
        {
            switch (star)
            {
                case StarClass.Red: return 0.75f;
                case StarClass.Blue: return 1.25f;
                default: return 1f;
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Distance, light and radiation
        // ------------------------------------------------------------------------------------------------

        /// <summary>Distance from the sun in whole hexes: the ring the hex is on.</summary>
        public static float Distance(HexPos hex) => hex.Ring;

        /// <summary>Share of the map's area inside the hex's distance from the sun, 0 to 1 (radius = the setup's Radius).</summary>
        public static float AreaShare(HexPos hex, int radius)
        {
            float rim = Math.Max(1, radius - 1);
            float d = Distance(hex);
            if (rim <= InnerDistance)
            {
                return Mathf.Clamp01(d / rim);
            }
            return Mathf.Clamp01((d * d - InnerDistance * InnerDistance) / (rim * rim - InnerDistance * InnerDistance));
        }

        public static float LuxRaw(float u, StarClass star) => LuxMax * Mathf.Pow(LuxMin / LuxMax, u) * StarFactor(star);

        public static float RadRaw(float u, StarClass star) => RadMax * Mathf.Pow(RadMin / RadMax, u) * StarFactor(star);

        public static int LuxIndex(float u, StarClass star) => Snap(LuxSteps, LuxRaw(u, star));

        public static int RadIndex(float u, StarClass star) => Snap(RadSteps, RadRaw(u, star));

        public static int Lux(float u, StarClass star) => LuxSteps[LuxIndex(u, star)];

        public static int Rads(float u, StarClass star) => RadSteps[RadIndex(u, star)];

        /// <summary>The fixed trait id (TUNING.FIXEDTRAITS name) for a sunlight or radiation step index.</summary>
        public static string SunlightTrait(int index) => ColonyCatalog.SunlightLevels[index + 1];

        public static string RadiationTrait(int index) => ColonyCatalog.RadiationLevels[index + 1];

        /// <summary>Nearest step on a log scale.</summary>
        private static int Snap(int[] steps, float value)
        {
            int best = 0;
            float bestDiff = float.MaxValue;
            float log = Mathf.Log(Mathf.Max(1f, value));
            for (int i = 0; i < steps.Length; i++)
            {
                float diff = Mathf.Abs(log - Mathf.Log(steps[i]));
                if (diff < bestDiff)
                {
                    bestDiff = diff;
                    best = i;
                }
            }
            return best;
        }

        // ------------------------------------------------------------------------------------------------
        // Heat (space-climate-table.md, v2: biome temperature plus lava and magma inside the playable area)
        // ------------------------------------------------------------------------------------------------

        private static readonly Dictionary<string, float> HeatTable = new Dictionary<string, float>
        {
            { "MiniBadlands", .97f }, { "MiniShatteredGeoAsteroid", .95f }, { "MiniBadlandsStart", .95f }, { "MiniBadlandsWarp", .95f },
            { "NiobiumMoonlet", .95f }, { "WaterMoonlet", .92f }, { "StrangeAsteroidKleiFest2023Cluster", .91f }, { "VanillaVolcanic", .90f },
            { "MixingAquaticAsteroid", .87f }, { "MarshyMoonlet", .86f }, { "MiniFlippedStart", .83f }, { "MiniFlippedWarp", .83f },
            { "RegolithMoonlet", .81f }, { "MiniRegolithMoonlet", .81f }, { "MiniFlipped", .81f }, { "VanillaOasis", .80f },
            { "MediumSwampy", .78f }, { "VanillaAridio", .78f }, { "OilRichWarpTarget", .72f }, { "VanillaSandstoneDefault", .71f },
            { "VanillaOceania", .71f }, { "PrehistoricClassicAsteroid", .70f }, { "PrehistoricShatteredClassicAsteroid", .70f },
            { "AquaticSpacedOutAsteroid", .70f }, { "AquaticClassicAsteroid", .69f }, { "CeresClassicShatteredAsteroid", .69f },
            { "VanillaBadlands", .68f }, { "SwampMoonlet", .68f }, { "WarpOilySandySwamp", .68f }, { "MiniMetallicSwampy", .68f },
            { "MiniMetallicSwampyStart", .67f }, { "VanillaForestDefault", .67f }, { "MetalHeavyLandingSite", .66f }, { "SwampyLandingSite", .66f },
            { "MixingPrehistoricAsteroid", .66f }, { "MediumSandyRadioactiveVanillaWarpPlanet", .65f }, { "VanillaArboria", .65f },
            { "VanillaSwampDefault", .64f }, { "TerraMoonlet", .62f }, { "PrehistoricSpacedOutAsteroid", .60f }, { "ForestMoonlet", .59f },
            { "IdealLandingSite", .59f }, { "WarpOilySwamp", .58f }, { "MiniRadioactiveOceanWarp", .57f }, { "MiniRadioactiveOceanStart", .57f },
            { "MediumSandySwamp", .56f }, { "MediumForestyWasteland", .55f }, { "MediumForestyRadioactiveVanillaWarpPlanet", .53f },
            { "MediumRadioactiveVanillaWarpPlanet", .52f }, { "MiniRadioactiveOcean", .48f }, { "CeresClassicAsteroid", .45f },
            { "MiniForestFrozen", .23f }, { "CeresSpacedOutAsteroid", .20f }, { "MiniShatteredStartAsteroid", .16f }, { "VanillaSandstoneFrozen", .14f },
            { "MixingCeresAsteroid", .14f }, { "MiniForestFrozenStart", .13f }, { "MiniForestFrozenWarp", .13f }, { "MooMoonlet", .13f },
            { "MiniShatteredWarpAsteroid", .08f }, { "TundraMoonlet", 0f },
        };

        /// <summary>A world not in the table (another mod's) counts as temperate.</summary>
        private const float DefaultHeat = 0.6f;

        public static string ShortName(string path) => path == null ? "" : path.Substring(path.LastIndexOf('/') + 1);

        /// <summary>0 for the coldest world (Tundra) to 1 for the hottest.</summary>
        public static float Heat(string worldPath) => HeatTable.TryGetValue(ShortName(worldPath), out float heat) ? heat : DefaultHeat;

        /// <summary>A frozen world close to the sun or a hot one at the rim (a check for tests: placement should never do it).</summary>
        public static bool AgainstClimate(string worldPath, float u, out bool cold)
        {
            float heat = Heat(worldPath);
            cold = heat <= 0.25f;
            return (cold && u < 0.3f) || (heat >= 0.85f && u > 0.7f);
        }

        // ------------------------------------------------------------------------------------------------
        // Placement
        // ------------------------------------------------------------------------------------------------

        /// <summary>
        /// <paramref name="n"/> spots spread over the map: each is the best of <paramref name="k"/> random free hexes, the
        /// one farthest from everything taken (the sun counts). With <paramref name="bands"/>, spot i is drawn from the i-th of
        /// n equal-area bands from the sun to the rim (the first and last a quarter wide, so the hottest world gets the top
        /// value and the coldest the bottom one).
        /// </summary>
        public static List<HexPos> Spots(int n, int radius, ICollection<HexPos> taken, System.Random random, Func<HexPos, bool> allow = null, bool bands = false, int k = 16)
        {
            int rim = Math.Max(1, radius - 1);
            List<HexPos> cells = new List<HexPos>();
            foreach (AxialI axial in AxialUtil.GetAllPointsWithinRadius(AxialI.ZERO, rim))
            {
                HexPos hex = new HexPos(axial.r, axial.q);
                if (Distance(hex) >= InnerDistance - 0.01f && !taken.Contains(hex) && (allow == null || allow(hex)))
                {
                    cells.Add(hex);
                }
            }
            HashSet<HexPos> used = new HashSet<HexPos>(taken) { Centre };
            List<HexPos> usedList = new List<HexPos>(used);
            List<HexPos> result = new List<HexPos>();
            List<HexPos> free = new List<HexPos>();
            List<HexPos> band = new List<HexPos>();
            for (int i = 0; i < n; i++)
            {
                free.Clear();
                foreach (HexPos cell in cells)
                {
                    if (!used.Contains(cell))
                    {
                        free.Add(cell);
                    }
                }
                if (free.Count == 0)
                {
                    break;
                }
                List<HexPos> pool = free;
                if (bands && n > 1)
                {
                    float lo = i == n - 1 ? 1f - 0.25f / (n - 1f) : (i - 0.5f) / (n - 1f);
                    float hi = i == 0 ? 0.25f / (n - 1f) : i == n - 1 ? 2f : (i + 0.5f) / (n - 1f);
                    band.Clear();
                    foreach (HexPos cell in free)
                    {
                        float u = AreaShare(cell, radius);
                        if (u >= lo && u < hi)
                        {
                            band.Add(cell);
                        }
                    }
                    if (band.Count > 0)
                    {
                        pool = band;
                    }
                }
                HexPos best = pool[0];
                float bestScore = -1f;
                for (int j = 0; j < k; j++)
                {
                    HexPos c = pool[random.Next(pool.Count)];
                    int nearest = int.MaxValue;
                    foreach (HexPos p in usedList)
                    {
                        nearest = Math.Min(nearest, p.DistanceTo(c));
                    }
                    float score = nearest + (float)random.NextDouble() * 0.5f;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = c;
                    }
                }
                used.Add(best);
                usedList.Add(best);
                result.Add(best);
            }
            return result;
        }

        /// <summary>
        /// The cluster's inner asteroids sit at their own distance from the start wherever the start is (the game places them
        /// in rings around a start at the centre); among those hexes, the one nearest the sun distance its heat gave it.
        /// </summary>
        private static void KeepCompanions(ColonySetup setup, ColonyStarmap.Prediction prediction, HashSet<HexPos> taken, System.Random random)
        {
            int start = setup.StartIndex;
            if (start < 0)
            {
                return;
            }
            int radius = setup.Radius;
            HexPos startHex = setup.Asteroids[start].Pinned ? setup.Asteroids[start].Hex : prediction.Asteroids[start] ?? setup.Asteroids[start].Hex;
            List<WorldPlacement> placements = ColonyStarmap.Placements(setup, radius);
            int rim = Math.Max(1, radius - 1);
            for (int i = 0; i < setup.Asteroids.Count && i < placements.Count; i++)
            {
                if (i == start || setup.Asteroids[i].Pinned || placements[i].locationType != WorldPlacement.LocationType.InnerCluster)
                {
                    continue;
                }
                HexPos? old = prediction.Asteroids[i];
                if (old.HasValue)
                {
                    taken.Remove(old.Value);
                }
                float want = old.HasValue ? Distance(old.Value) : Distance(startHex);
                MinMaxI rings = placements[i].allowedRings;
                HexPos? best = null;
                float bestScore = float.MaxValue;
                for (int widen = 0; widen <= 3 && best == null; widen++)
                {
                    foreach (AxialI axial in AxialUtil.GetAllPointsWithinRadius(AxialI.ZERO, rim))
                    {
                        HexPos hex = new HexPos(axial.r, axial.q);
                        int fromStart = hex.DistanceTo(startHex);
                        if (fromStart < Math.Max(2, rings.min - widen) || fromStart > rings.max + widen || Distance(hex) < InnerDistance
                            || taken.Contains(hex) || NearAsteroid(prediction, setup, i, hex))
                        {
                            continue;
                        }
                        float score = Math.Abs(Distance(hex) - want) + (float)random.NextDouble() * 0.5f;
                        if (score < bestScore)
                        {
                            bestScore = score;
                            best = hex;
                        }
                    }
                }
                HexPos chosen = best ?? old ?? setup.Asteroids[i].Hex;
                prediction.Asteroids[i] = chosen;
                taken.Add(chosen);
            }
        }

        /// <summary>An asteroid the spread put beside another (a pinned one takes any hex) moves to the nearest hex with room.</summary>
        private static void SpreadOut(ColonySetup setup, ColonyStarmap.Prediction prediction, HashSet<HexPos> taken)
        {
            int rim = Math.Max(1, setup.Radius - 1);
            for (int i = 0; i < setup.Asteroids.Count; i++)
            {
                HexPos? at = prediction.Asteroids[i];
                if (setup.Asteroids[i].Pinned || at == null || !NearAsteroid(prediction, setup, i, at.Value))
                {
                    continue;
                }
                HexPos? best = null;
                int bestDistance = int.MaxValue;
                foreach (AxialI axial in AxialUtil.GetAllPointsWithinRadius(AxialI.ZERO, rim))
                {
                    HexPos hex = new HexPos(axial.r, axial.q);
                    int distance = hex.DistanceTo(at.Value);
                    if (distance < bestDistance && Distance(hex) >= InnerDistance && !taken.Contains(hex) && !NearAsteroid(prediction, setup, i, hex))
                    {
                        bestDistance = distance;
                        best = hex;
                    }
                }
                if (best != null)
                {
                    taken.Remove(at.Value);
                    taken.Add(best.Value);
                    prediction.Asteroids[i] = best;
                }
            }
        }

                private static bool NearAsteroid(ColonyStarmap.Prediction prediction, ColonySetup setup, int self, HexPos hex)
        {
            for (int j = 0; j < setup.Asteroids.Count; j++)
            {
                if (j == self)
                {
                    continue;
                }
                HexPos? other = setup.Asteroids[j].Pinned ? setup.Asteroids[j].Hex : prediction.Asteroids[j];
                if (other.HasValue && other.Value.DistanceTo(hex) < 2)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Replaces the game's placement in <paramref name="prediction"/> by the sun's: every asteroid the player did not
        /// place goes on a spread spot by heat (hottest nearest), every seeded point of interest on a spread free hex.
        /// Pinned asteroids keep their hex and take the spot whose distance is closest to theirs. The start's companions
        /// (the cluster's inner asteroids: the rocket and teleporter destinations) stay at their distance from the start.
        /// </summary>
        public static void Place(ColonySetup setup, ColonyStarmap.Prediction prediction)
        {
            int radius = setup.Radius;
            System.Random random = new System.Random(unchecked(setup.Seed * 7919 + radius * 31 + 17));
            int n = setup.Asteroids.Count;
            List<HexPos> spots = Spots(n, radius, Array.Empty<HexPos>(), random, bands: true);
            spots.Sort((a, b) => Distance(a).CompareTo(Distance(b)));
            HashSet<HexPos> taken = new HashSet<HexPos>();
            foreach (AsteroidSetup pinned in setup.Asteroids)
            {
                if (!pinned.Pinned || spots.Count == 0)
                {
                    continue;
                }
                float u = AreaShare(pinned.Hex, radius);
                int closest = 0;
                for (int s = 1; s < spots.Count; s++)
                {
                    if (Mathf.Abs(AreaShare(spots[s], radius) - u) < Mathf.Abs(AreaShare(spots[closest], radius) - u))
                    {
                        closest = s;
                    }
                }
                spots.RemoveAt(closest);
                taken.Add(pinned.Hex);
            }
            List<int> order = new List<int>();
            for (int i = 0; i < n; i++)
            {
                if (!setup.Asteroids[i].Pinned)
                {
                    order.Add(i);
                }
            }
            order.Sort((a, b) =>
            {
                int byHeat = Heat(setup.Asteroids[b].World).CompareTo(Heat(setup.Asteroids[a].World));
                return byHeat != 0 ? byHeat : a.CompareTo(b);
            });
            while (prediction.Asteroids.Count < n)
            {
                prediction.Asteroids.Add(null);
            }
            for (int k = 0; k < order.Count; k++)
            {
                if (k >= spots.Count)
                {
                    break;
                }
                prediction.Asteroids[order[k]] = spots[k];
                taken.Add(spots[k]);
            }
            KeepCompanions(setup, prediction, taken, random);
            SpreadOut(setup, prediction, taken);

            // Points of interest after the worlds: those the player placed keep their hex.
            HashSet<int> pinnedPois = new HashSet<int>();
            foreach (PoiSetup poi in setup.Pois)
            {
                if (poi.Pinned)
                {
                    taken.Add(poi.Hex);
                    if (poi.Source >= 0)
                    {
                        pinnedPois.Add(poi.Source);
                    }
                }
            }
            List<ColonyStarmap.PredictedPoi> tears = new List<ColonyStarmap.PredictedPoi>();
            List<ColonyStarmap.PredictedPoi> rest = new List<ColonyStarmap.PredictedPoi>();
            foreach (ColonyStarmap.PredictedPoi poi in prediction.Pois)
            {
                if (setup.RemovedPois.Contains(poi.Source) || pinnedPois.Contains(poi.Source))
                {
                    continue;
                }
                (poi.Type == TemporalTearConfig.ID ? tears : rest).Add(poi);
            }
            foreach (ColonyStarmap.PredictedPoi tear in tears)
            {
                List<HexPos> outer = Spots(1, radius, taken, random, hex => AreaShare(hex, radius) >= 0.75f);
                if (outer.Count > 0)
                {
                    tear.Hex = outer[0];
                    taken.Add(outer[0]);
                }
            }
            List<HexPos> poiSpots = Spots(rest.Count, radius, taken, random);
            for (int i = 0; i < rest.Count && i < poiSpots.Count; i++)
            {
                rest[i].Hex = poiSpots[i];
            }
        }

        /// <summary>
        /// Moves (and pins) an asteroid to the free hex nearest its own whose distance gives this sunlight (or radiation) step.
        /// False when no hex of the map gives it.
        /// </summary>
        public static bool MoveToStep(ColonySetup setup, int index, bool radiation, int step)
        {
            AsteroidSetup asteroid = setup.Asteroids[index];
            StarClass star = setup.Space.Star;
            HashSet<HexPos> objects = new HashSet<HexPos>();
            for (int i = 0; i < setup.Pois.Count; i++)
            {
                objects.Add(setup.Pois[i].Hex);
            }
            int rim = Math.Max(1, setup.Radius - 1);
            HexPos? best = null;
            int bestDistance = int.MaxValue;
            foreach (AxialI axial in AxialUtil.GetAllPointsWithinRadius(AxialI.ZERO, rim))
            {
                HexPos hex = new HexPos(axial.r, axial.q);
                if (Distance(hex) < InnerDistance - 0.01f || objects.Contains(hex))
                {
                    continue;
                }
                float u = AreaShare(hex, setup.Radius);
                if ((radiation ? RadIndex(u, star) : LuxIndex(u, star)) != step)
                {
                    continue;
                }
                bool crowded = false;
                for (int i = 0; i < setup.Asteroids.Count && !crowded; i++)
                {
                    crowded = i != index && setup.Asteroids[i].Hex.DistanceTo(hex) < 2;
                }
                int distance = hex.DistanceTo(asteroid.Hex);
                if (!crowded && distance < bestDistance)
                {
                    bestDistance = distance;
                    best = hex;
                }
            }
            if (best == null)
            {
                return false;
            }
            asteroid.Hex = best.Value;
            asteroid.Pinned = true;
            return true;
        }

        // ------------------------------------------------------------------------------------------------
        // Solar flares
        // ------------------------------------------------------------------------------------------------

        /// <summary>The flare level an asteroid gets unless the player sets one: nearer the sun, more often and stronger.</summary>
        public static int RolledFlare(int seed, int index, float u)
        {
            float roll = Hash01(seed, index, 101);
            float chance = Mathf.Lerp(0.85f, 0.15f, u);
            if (roll >= chance)
            {
                return FlareNone;
            }
            return u < 0.35f && Hash01(seed, index, 202) < 0.6f ? FlareStrong : FlareMild;
        }

        /// <summary>A repeatable number in [0, 1) from three integers.</summary>
        public static float Hash01(int a, int b, int c)
        {
            unchecked
            {
                uint h = (uint)a * 0x9E3779B1u;
                h ^= (uint)b * 0x85EBCA77u + (h << 6) + (h >> 2);
                h ^= (uint)c * 0xC2B2AE3Du + (h << 6) + (h >> 2);
                h ^= h >> 15;
                h *= 0x2C1B3C6Du;
                h ^= h >> 12;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Required worlds
        // ------------------------------------------------------------------------------------------------

        /// <summary>Always part of a colony with a sun: graphite, the niobium volcano, Experiment 52B, the Temporal Tear Opener.</summary>
        public static readonly string[] RequiredWorlds =
        {
            "expansion1::worlds/WaterMoonlet",
            "expansion1::worlds/NiobiumMoonlet",
            "expansion1::worlds/MarshyMoonlet",
            "expansion1::worlds/TundraMoonlet",
        };

        /// <summary>Required worlds the setup lacks (a remixed slot that held one counts as having it).</summary>
        public static List<string> MissingWorlds(ColonySetup setup)
        {
            List<string> missing = new List<string>();
            List<WorldPlacement> slots = ColonyStarmap.BasePlacements(setup);
            foreach (string path in RequiredWorlds)
            {
                if (ColonyCatalog.WorldData(path) == null)
                {
                    continue;
                }
                bool found = false;
                foreach (AsteroidSetup asteroid in setup.Asteroids)
                {
                    if (asteroid.World == path)
                    {
                        found = true;
                        break;
                    }
                    if (asteroid.Source >= 0 && asteroid.Source < slots.Count && slots[asteroid.Source].world == asteroid.World
                        && slots[asteroid.Source].worldMixing.previousWorld == path)
                    {
                        found = true;
                        break;
                    }
                }
                if (!found)
                {
                    missing.Add(path);
                }
            }
            return missing;
        }

        /// <summary>A random set keeps the required worlds: each missing one takes the place of a drawn world that is not required.</summary>
        public static void KeepRequired(List<string> drawn, System.Random random)
        {
            foreach (string path in RequiredWorlds)
            {
                if (drawn.Contains(path) || ColonyCatalog.WorldData(path) == null)
                {
                    continue;
                }
                List<int> replaceable = new List<int>();
                for (int i = 0; i < drawn.Count; i++)
                {
                    if (Array.IndexOf(RequiredWorlds, drawn[i]) < 0)
                    {
                        replaceable.Add(i);
                    }
                }
                if (replaceable.Count == 0)
                {
                    drawn.Add(path);
                }
                else
                {
                    drawn[replaceable[random.Next(replaceable.Count)]] = path;
                }
            }
        }
    }
}
