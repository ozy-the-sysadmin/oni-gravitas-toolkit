using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// "Colony ark" (Spaced Out, colonies made with a sun, with Space discoveries on): one far discovery record of kind
    /// <see cref="Kind"/>, added to the colony's discoveries the first time this runs (an existing colony included). It
    /// holds seeds of up to 4 plant species and eggs of up to 2 critter species that no asteroid of the cluster has at
    /// that moment (base game and active DLCs only), rolled then and saved with the record. A crewed rocket with a solid
    /// cargo bay that stays parked there a cycle opens it; the seeds and eggs go into the hex for the cargo bay, as every
    /// discovery reward does. Few and capped, so the asteroids stay the main source of species. Eggs do not hatch while
    /// stored (IncubationMonitor suppresses them) and stay viable about 10 cycles. The rest of the discovery
    /// (signal, identification, event, "Leave for now") is Space discoveries' own. Off: the ark is hidden; its record
    /// stays and comes back. documentation/space.md.
    /// </summary>
    [FeatureInfo(FeatureCategory.WorldGeneration, "sprite:ic_rocket", Tags = FeatureTags.SavedWithColony | FeatureTags.AddsContent | FeatureTags.ChangesBalance,
        Dlc = FeatureDlc.SpacedOut, Summary = "A rare seed and egg vault far out on the starmap: species your asteroids do not have.")]
    internal sealed class SpaceArk : Feature
    {
        public const string Kind = "Ark";
        public const int MostPlants = 4;
        public const int MostCritters = 2;
        public const float SeedsEach = 3f;
        public const float EggsEach = 2f;
        public const float CyclesToPark = 1f;
        public const float DatabanksIfNothing = 50f;
        public const string Art = "cryofriend_kanim";

        private static SpaceArk instance;

        public SpaceArk()
        {
            instance = this;
        }

        public override string Id => "SpaceArk";

        public override bool IsWanted(Options options) => options.SpaceArk;

        public static bool IsActive => instance != null && instance.Active;

        protected override void InstallPatches()
        {
        }

        protected override void OnActiveChanged()
        {
            SpaceDiscoveries.Refresh();
        }

        // ------------------------------------------------------------------------------------------------
        // Placement: once per colony, on a far free hex
        // ------------------------------------------------------------------------------------------------

        /// <summary>Adds the colony's ark record if it has none yet (needs a free hex in the outer third).</summary>
        public static void EnsurePlaced(SpaceDiscoveriesData data)
        {
            if (!IsActive || data.Records.Exists(r => r.Kind == Kind))
            {
                return;
            }
            try
            {
                ClusterGrid grid = ClusterGrid.Instance;
                AxialI start = Wormholes.StartHex();
                List<AxialI> free = new List<AxialI>();
                foreach (KeyValuePair<AxialI, List<ClusterGridEntity>> cell in grid.cellContents)
                {
                    if (DiscoveryPlacement.IsFree(grid, cell.Key, start) && !data.Records.Exists(r => r.Hex == cell.Key))
                    {
                        free.Add(cell.Key);
                    }
                }
                free.Sort((a, b) =>
                {
                    int d = AxialUtil.GetDistance(a, start).CompareTo(AxialUtil.GetDistance(b, start));
                    return d != 0 ? d : a.r != b.r ? a.r.CompareTo(b.r) : a.q.CompareTo(b.q);
                });
                List<AxialI> taken = data.Records.ConvertAll(r => r.Hex);
                System.Random random = new System.Random(unchecked(SpaceColonyData.Instance.seed * 6151 + 911));
                AxialI? hex = DiscoveryPlacement.Pick(free, free.Count * 2 / 3, free.Count, taken, grid, random);
                if (hex == null)
                {
                    return;
                }
                int id = 1;
                foreach (DiscoveryRecord record in data.Records)
                {
                    id = Mathf.Max(id, record.Id + 1);
                }
                DiscoveryRecord ark = new DiscoveryRecord
                {
                    Id = id,
                    Kind = Kind,
                    R = hex.Value.r,
                    Q = hex.Value.q,
                    Tier = 3,
                    ReqKind = ParkWithBay,
                    ReqAmount = CyclesToPark,
                };
                RollContents(ark, random);
                data.Records.Add(ark);
                Log.Info("Colony ark at " + hex.Value + ": " + string.Join(", ", ark.Items.ConvertAll(i => i.Tag + " x" + i.Amount)));
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceArk.Place", e);
            }
        }

        /// <summary>Seeds and eggs of species the cluster lacks right now, picked with <paramref name="random"/>.</summary>
        private static void RollContents(DiscoveryRecord ark, System.Random random)
        {
            HashSet<Tag> present = new HashSet<Tag>();
            foreach (Uprootable plant in Components.Uprootables.Items)
            {
                if (plant != null)
                {
                    present.Add(plant.PrefabID());
                }
            }
            foreach (Crop crop in Components.Crops.Items)
            {
                if (crop != null)
                {
                    present.Add(crop.PrefabID());
                }
            }
            foreach (Brain brain in Components.Brains.Items)
            {
                if (brain == null || !brain.HasTag(GameTags.Creature))
                {
                    continue;
                }
                present.Add(brain.PrefabID());
                BabyMonitor.Def baby = brain.GetDef<BabyMonitor.Def>();
                if (baby != null)
                {
                    present.Add(baby.adultPrefab);
                }
            }
            foreach (Pickupable item in Components.Pickupables.Items)
            {
                if (item == null)
                {
                    continue;
                }
                PlantableSeed seed = item.GetComponent<PlantableSeed>();
                if (seed != null)
                {
                    present.Add(seed.PlantID);
                }
                IncubationMonitor.Def egg = item.HasTag(GameTags.Egg) ? item.GetDef<IncubationMonitor.Def>() : null;
                if (egg != null)
                {
                    present.Add(egg.spawnedCreature);
                }
            }

            List<string> seeds = new List<string>();
            foreach (GameObject prefab in Assets.GetPrefabsWithComponent<PlantableSeed>())
            {
                PlantableSeed seed = prefab.GetComponent<PlantableSeed>();
                if (Allowed(prefab) && Allowed(Assets.TryGetPrefab(seed.PlantID)) && !present.Contains(seed.PlantID))
                {
                    seeds.Add(prefab.PrefabID().Name);
                }
            }
            List<string> eggs = new List<string>();
            foreach (GameObject prefab in Assets.GetPrefabsWithTag(GameTags.Egg))
            {
                IncubationMonitor.Def egg = prefab.GetDef<IncubationMonitor.Def>();
                GameObject babyPrefab = egg != null ? Assets.TryGetPrefab(egg.spawnedCreature) : null;
                if (babyPrefab == null || !Allowed(prefab) || !Allowed(babyPrefab) || present.Contains(egg.spawnedCreature))
                {
                    continue;
                }
                BabyMonitor.Def baby = babyPrefab.GetDef<BabyMonitor.Def>();
                if (baby != null && present.Contains(baby.adultPrefab))
                {
                    continue;
                }
                eggs.Add(prefab.PrefabID().Name);
            }
            seeds.Sort(StringComparer.Ordinal);
            eggs.Sort(StringComparer.Ordinal);
            foreach (string id in Take(seeds, MostPlants, random))
            {
                ark.Items.Add(new RewardItem { Tag = id, Amount = SeedsEach });
            }
            foreach (string id in Take(eggs, MostCritters, random))
            {
                ark.Items.Add(new RewardItem { Tag = id, Amount = EggsEach });
            }
            if (ark.Items.Count == 0)
            {
                ark.Items.Add(new RewardItem { Tag = DatabankHelper.ID, Amount = DatabanksIfNothing });
            }
        }

        private static bool Allowed(GameObject prefab)
        {
            KPrefabID id = prefab != null ? prefab.GetComponent<KPrefabID>() : null;
            return id != null && Game.IsCorrectDlcActiveForCurrentSave(id);
        }

        private static List<string> Take(List<string> from, int count, System.Random random)
        {
            List<string> pool = new List<string>(from);
            List<string> result = new List<string>();
            while (result.Count < count && pool.Count > 0)
            {
                int i = random.Next(pool.Count);
                result.Add(pool[i]);
                pool.RemoveAt(i);
            }
            return result;
        }

        // ------------------------------------------------------------------------------------------------
        // The requirement: a solid cargo bay aboard, and a rocket parked here a cycle
        // ------------------------------------------------------------------------------------------------

        public const string ParkWithBay = "ParkWithBay";

        public static bool HasSolidBay(Clustercraft craft)
        {
            foreach (CargoBayCluster bay in craft.GetAllCargoBays())
            {
                if (bay != null && bay.storageType == CargoBay.CargoType.Solids)
                {
                    return true;
                }
            }
            return false;
        }

        public static DiscoveryEvents.Status Check(DiscoveryRecord record, Clustercraft craft)
        {
            DiscoveryEvents.Status status = default;
            bool bay = HasSolidBay(craft);
            float cycles = record.ParkedSeconds / DiscoveryEvents.SecondsPerCycle;
            bool parked = cycles >= record.ReqAmount;
            status.Met = bay && parked;
            string need = string.Format(SpaceArkText.NeedsFormat, SpaceDiscoveriesText.Cycles(record.ReqAmount));
            string state = status.Met ? (string)SpaceDiscoveriesText.Met
                : !bay ? (string)SpaceArkText.NoBay
                : string.Format(SpaceDiscoveriesText.ParkedSoFarFormat, Mathf.Min(cycles, record.ReqAmount));
            status.Line = string.Format(SpaceDiscoveriesText.NeedsFormat, need + " (" + state + ")");
            status.Missing = !bay ? (string)SpaceArkText.MissingBay : string.Format(SpaceDiscoveriesText.MissingParkFormat, SpaceDiscoveriesText.Cycles(Mathf.Max(0.1f, record.ReqAmount - cycles), "0.0"));
            return status;
        }

        public static ClusterGridEntity.AnimConfig MarkerAnim() => new ClusterGridEntity.AnimConfig
        {
            animFile = Assets.GetAnim("harvestable_space_poi_kanim"),
            initialAnim = "organic_mass_field",
            playMode = KAnim.PlayMode.Loop,
        };

        // ------------------------------------------------------------------------------------------------
        // Claiming
        // ------------------------------------------------------------------------------------------------

        /// <summary>The event text after the requirement line: what is inside, and how long eggs keep.</summary>
        public static string Contents(DiscoveryRecord record) =>
            string.Format(SpaceArkText.InsideFormat, DiscoveryRewards.Describe(record.Items)) + "\n" + SpaceArkText.EggNote;

        public static void Claim(DiscoveryRecord record, Clustercraft craft)
        {
            DiscoveryRewards.LeaveInHex(record.Hex, record.Items);
            SpaceDiscoveries.MarkClaimed(record);
            EventInfoData result = new EventInfoData(SpaceArkText.OpenedTitle,
                string.Format(SpaceDiscoveriesText.ItemsLeftFormat, DiscoveryRewards.Describe(record.Items)) + "\n\n" + SpaceArkText.EggNote, Art);
            result.location = craft.Name;
            EventInfoScreen.ShowPopup(result);
        }
    }

    /// <summary>Player-facing texts of the colony ark.</summary>
    internal static class SpaceArkText
    {
        public static LocString Name = "Colony ark";
        public static LocString Desc = "A Gravitas seed and egg vault, still cold. Its racks hold species no asteroid here has.";
        public static LocString Title = "Colony ark";
        public static LocString Flavour = "A Gravitas vault drifts here, its racks still frosted. Seeds and eggs sleep inside, labelled for a colony that never came.";
        /// <summary>{0}: a duration (SpaceDiscoveriesText.Cycles).</summary>
        public static LocString NeedsFormat = "a solid cargo bay aboard, and a rocket parked here for {0}";
        public static LocString NoBay = "no solid cargo bay";
        public static LocString MissingBay = "This rocket has no solid cargo bay.";
        /// <summary>{0}: the seeds and eggs.</summary>
        public static LocString InsideFormat = "Inside: {0}.";
        public static LocString EggNote = "Eggs do not hatch in a cargo bay, and keep only about 10 cycles there.";
        public static LocString OpenButton = "Load the racks";
        public static LocString OpenedTitle = "Ark unloaded";
    }
}
