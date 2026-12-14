using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// Rolls a colony's discoveries the first time the feature runs in it (a new colony or an existing save), from the
    /// colony's seed, so the result is the same whenever it is rolled and saved once:
    /// - free hexes only: nothing on them, no asteroid next to them, not the sun or its neighbours, not the start;
    /// - tier by distance from the starting asteroid (nearest third tier 1, farthest third tier 3), hexes not yet
    ///   revealed preferred, picks spread at least two hexes apart;
    /// - Few / Normal / Many = 4 / 7 / 10 on a radius-12 starmap, scaled by its area; one cryo pod (two on Many), the rest
    ///   derelicts; one Vacillator Recharge (two on Many) on far derelicts.
    /// </summary>
    internal static class DiscoveryPlacement
    {
        private static readonly int[] BaseCount = { 4, 7, 10 };
        private const int ReferenceRings = 12;
        private const int MinSpacing = 2;

        public const float SteelToBring = 500f;
        public const string RepairSkill = "Building2";
        public const float CyclesToPark = 2f;
        public const string WakeSkill = "Medicine1";
        public const int StationLooks = 7;

        private static readonly SimHashes[] RefinedMetals = { SimHashes.Copper, SimHashes.Iron, SimHashes.Gold };

        public static void Place(SpaceDiscoveriesData data, int seed, DiscoveryAmount amount)
        {
            ClusterGrid grid = ClusterGrid.Instance;
            WorldContainer startWorld = ClusterManager.Instance?.GetStartWorld();
            AsteroidGridEntity startAsteroid = startWorld != null ? startWorld.GetComponent<AsteroidGridEntity>() : null;
            if (grid == null || startAsteroid == null)
            {
                return;
            }
            AxialI start = startAsteroid.Location;
            System.Random random = new System.Random(unchecked(seed * 7919 + 104729));

            List<AxialI> free = FreeHexes(grid, start, null);
            if (free.Count == 0)
            {
                data.placed = true;
                return;
            }

            float scale = (float)grid.numRings * grid.numRings / (ReferenceRings * ReferenceRings);
            int total = Mathf.Clamp(Mathf.RoundToInt(BaseCount[(int)amount] * scale), 3, free.Count);
            int cryoPods = amount == DiscoveryAmount.Many ? 2 : 1;
            int recharges = amount == DiscoveryAmount.Many ? 2 : 1;

            // Tier 1 gets the remainder last: the far rings matter more.
            int[] perTier = { total / 3, total / 3, total / 3 };
            for (int i = 0; i < total % 3; i++)
            {
                perTier[2 - i]++;
            }
            List<AxialI> taken = new List<AxialI>();
            List<DiscoveryRecord> records = new List<DiscoveryRecord>();
            for (int tier = 1; tier <= 3; tier++)
            {
                int from = free.Count * (tier - 1) / 3;
                int to = free.Count * tier / 3;
                for (int n = 0; n < perTier[tier - 1]; n++)
                {
                    AxialI? hex = Pick(free, from, to, taken, grid, random);
                    if (hex == null)
                    {
                        break;
                    }
                    taken.Add(hex.Value);
                    records.Add(new DiscoveryRecord { Id = records.Count + 1, R = hex.Value.r, Q = hex.Value.q, Tier = tier, Kind = DiscoveryKind.Derelict });
                }
            }

            // Cryo pods on the middle and far tiers, recharges on the farthest remaining derelicts.
            List<DiscoveryRecord> far = records.FindAll(r => r.Tier >= 2);
            Shuffle(far, random);
            for (int i = 0; i < cryoPods && i < far.Count; i++)
            {
                far[i].Kind = DiscoveryKind.CryoPod;
                far[i].Look = i;
            }
            foreach (DiscoveryRecord record in records)
            {
                if (record.Kind == DiscoveryKind.Derelict)
                {
                    RollDerelict(record, random);
                }
                else
                {
                    record.ReqKind = RequirementKind.Skill;
                    record.ReqSkill = WakeSkill;
                    record.TraitId = SpaceTraits.All[random.Next(SpaceTraits.All.Length)];
                }
            }
            List<DiscoveryRecord> derelicts = records.FindAll(r => r.Kind == DiscoveryKind.Derelict);
            DealLooks(derelicts, random);
            derelicts.Sort((a, b) => b.Tier.CompareTo(a.Tier));
            for (int i = 0; i < recharges && i < derelicts.Count; i++)
            {
                derelicts[i].Extra = ExtraReward.Recharge;
                derelicts[i].TraitId = null;
            }
            data.Records.Clear();
            data.Records.AddRange(records);
            data.placed = true;
            Log.Info("Space discoveries: " + records.Count + " placed (" + amount + ", " + grid.numRings + " rings)");
        }

        /// <summary>
        /// The free hexes (see <see cref="IsFree"/>) minus <paramref name="taken"/> (records whose hidden hexes still look
        /// empty), nearest the start first, in a full order (distance, then position): the dictionary's order is not part
        /// of the seed.
        /// </summary>
        public static List<AxialI> FreeHexes(ClusterGrid grid, AxialI start, ICollection<AxialI> taken)
        {
            List<AxialI> free = new List<AxialI>();
            foreach (KeyValuePair<AxialI, List<ClusterGridEntity>> cell in grid.cellContents)
            {
                if ((taken == null || !taken.Contains(cell.Key)) && IsFree(grid, cell.Key, start))
                {
                    free.Add(cell.Key);
                }
            }
            free.Sort((a, b) =>
            {
                int d = AxialUtil.GetDistance(a, start).CompareTo(AxialUtil.GetDistance(b, start));
                return d != 0 ? d : a.r != b.r ? a.r.CompareTo(b.r) : a.q.CompareTo(b.q);
            });
            return free;
        }

        /// <summary>The starting asteroid's hex, or null before the cluster exists.</summary>
        public static AxialI? StartHex()
        {
            WorldContainer startWorld = ClusterManager.Instance?.GetStartWorld();
            AsteroidGridEntity startAsteroid = startWorld != null ? startWorld.GetComponent<AsteroidGridEntity>() : null;
            return startAsteroid != null ? startAsteroid.Location : (AxialI?)null;
        }

        /// <summary>
        /// Nothing on it (markers of hidden records are not there yet), no asteroid next to it, not the sun or its
        /// neighbours, not the start, not a wormhole or white hole (rolled before or after the discoveries).
        /// </summary>
        internal static bool IsFree(ClusterGrid grid, AxialI hex, AxialI start)
        {
            if (hex == start || grid.cellContents[hex].Count != 0 || AxialUtil.GetDistance(hex, AxialI.ZERO) < SpaceRules.InnerDistance
                || WormholeData.NearMouth(hex, 1))
            {
                return false;
            }
            foreach (AxialI direction in AxialI.DIRECTIONS)
            {
                if (grid.cellContents.TryGetValue(hex + direction, out List<ClusterGridEntity> next))
                {
                    foreach (ClusterGridEntity entity in next)
                    {
                        if (entity != null && entity.Layer == EntityLayer.Asteroid)
                        {
                            return false;
                        }
                    }
                }
            }
            return true;
        }

        /// <summary>A random hex of the band, unrevealed first, at least <see cref="MinSpacing"/> from those taken (closer only if nothing else is left).</summary>
        public static AxialI? Pick(List<AxialI> free, int from, int to, List<AxialI> taken, ClusterGrid grid, System.Random random)
        {
            for (int pass = 0; pass < 3; pass++)
            {
                List<AxialI> options = new List<AxialI>();
                for (int i = from; i < to; i++)
                {
                    AxialI hex = free[i];
                    if (taken.Contains(hex) || (pass == 0 && grid.IsCellVisible(hex)))
                    {
                        continue;
                    }
                    if (pass < 2 && taken.Exists(t => AxialUtil.GetDistance(t, hex) < MinSpacing))
                    {
                        continue;
                    }
                    options.Add(hex);
                }
                if (options.Count > 0)
                {
                    return options[random.Next(options.Count)];
                }
            }
            return null;
        }

        /// <summary>Gives each derelict a different picture; only a map with more derelicts than pictures repeats one.</summary>
        private static void DealLooks(List<DiscoveryRecord> derelicts, System.Random random)
        {
            List<int> deck = new List<int>();
            foreach (DiscoveryRecord record in derelicts)
            {
                if (deck.Count == 0)
                {
                    for (int i = 0; i < StationLooks; i++)
                    {
                        deck.Add(i);
                    }
                    Shuffle(deck, random);
                }
                record.Look = deck[deck.Count - 1];
                deck.RemoveAt(deck.Count - 1);
            }
        }

        /// <summary>A derelict's stash by tier, one requirement, and one extra reward.</summary>
        private static void RollDerelict(DiscoveryRecord record, System.Random random)
        {
            string databanks = DatabankHelper.ID;
            switch (record.Tier)
            {
                case 1:
                    Add(record, SimHashes.Steel.CreateTag().Name, 1000f);
                    Add(record, databanks, 20f);
                    break;
                default:
                    Add(record, RefinedMetals[random.Next(RefinedMetals.Length)].CreateTag().Name, 2000f);
                    Add(record, SimHashes.Polypropylene.CreateTag().Name, 500f);
                    Add(record, databanks, 50f);
                    if (record.Tier >= 3)
                    {
                        if (random.Next(2) == 0)
                        {
                            Add(record, SimHashes.Fullerene.CreateTag().Name, 200f);
                        }
                        else
                        {
                            Add(record, SimHashes.Niobium.CreateTag().Name, 500f);
                        }
                    }
                    break;
            }
            switch (random.Next(3))
            {
                case 0:
                    record.ReqKind = RequirementKind.Bring;
                    record.ReqTag = SimHashes.Steel.CreateTag().Name;
                    record.ReqAmount = SteelToBring;
                    break;
                case 1:
                    record.ReqKind = RequirementKind.Skill;
                    record.ReqSkill = RepairSkill;
                    break;
                default:
                    record.ReqKind = RequirementKind.Park;
                    record.ReqAmount = CyclesToPark;
                    break;
            }
            int roll = random.Next(100);
            record.Extra = roll < 40 ? ExtraReward.FlightLog : roll < 75 ? ExtraReward.Trait : ExtraReward.Bonus;
            record.TraitId = SpaceTraits.All[random.Next(SpaceTraits.All.Length)];
        }

        private static void Add(DiscoveryRecord record, string tag, float amount)
        {
            record.Items.Add(new RewardItem { Tag = tag, Amount = amount });
        }

        private static void Shuffle<T>(List<T> list, System.Random random)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                T t = list[i];
                list[i] = list[j];
                list[j] = t;
            }
        }
    }
}
