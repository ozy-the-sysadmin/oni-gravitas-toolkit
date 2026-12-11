using System.Collections.Generic;

namespace GravitasToolkit.Features.Space
{
    /// <summary>One schematic of the pool: its building, how far out it is found, where it goes in the build menu.</summary>
    internal sealed class Schematic
    {
        public string Id;
        /// <summary>1 near the start, 3 far.</summary>
        public int Tier;
        /// <summary>A rocket module (chosen on a Rocket Platform, not in the build menu).</summary>
        public bool RocketPart;
        /// <summary>Build menu category and the building it sits next to (buildings only).</summary>
        public string Category;
        public string Neighbour;
    }

    /// <summary>
    /// The schematics a colony can find and how they are dealt out. At most six per colony, drawn once from the
    /// colony's seed and given to the anomalies whose reward is a schematic, then to derelicts, by tier (props near the
    /// start, rocket parts and the big pieces far out): at least one of the Deep-Field Telescope and the Shielded Sleep
    /// Pod when a far find exists, at most two rocket parts. The vault's Stellar Collector is outside the deal. Saved
    /// ids: never rename.
    /// </summary>
    internal static class SchematicPool
    {
        public const string Container = "GravitasToolkit_GravitasContainer";
        public const string Fridge = "GravitasToolkit_GravitasFridge";
        public const string UvLight = "GravitasToolkit_UvLabLight";
        public const string Chandelier = "GravitasToolkit_GravitasChandelier";
        public const string Globe = "GravitasToolkit_StarGlobe";
        public const string Bench = "GravitasToolkit_XenologyBench";
        public const string Pod = "GravitasToolkit_ShieldedSleepPod";
        public const string Telescope = "GravitasToolkit_DeepFieldTelescope";
        public const string Nosecone = "GravitasToolkit_NoseconeHarvest";
        public const string Collector = "GravitasToolkit_RadiationCollector";
        public const string Habitat = "GravitasToolkit_HabitatLarge";
        /// <summary>The vault's schematic (outside the deal and the six): the array module and its receiver.</summary>
        public const string StellarArray = "GravitasToolkit_StellarCollectorArray";
        public const string StellarReceiver = "GravitasToolkit_StellarRelayReceiver";

        public const int MostPerColony = 6;
        private const int MostRocketParts = 2;
        public const float DatabanksForKnown = 20f;

        public static readonly Schematic[] All =
        {
            new Schematic { Id = Container, Tier = 1, Category = "Base", Neighbour = "StorageLockerSmart" },
            new Schematic { Id = Fridge, Tier = 1, Category = "Food", Neighbour = "Refrigerator" },
            new Schematic { Id = UvLight, Tier = 1, Category = "Furniture", Neighbour = "CeilingLight" },
            new Schematic { Id = Chandelier, Tier = 2, Category = "Furniture", Neighbour = "CeilingLight" },
            new Schematic { Id = Globe, Tier = 2, Category = "Rocketry", Neighbour = "ClusterTelescopeEnclosed" },
            new Schematic { Id = Bench, Tier = 2, Category = "Equipment", Neighbour = "DLC1CosmicResearchCenter" },
            new Schematic { Id = Nosecone, Tier = 2, RocketPart = true, Neighbour = "NoseconeHarvest" },
            new Schematic { Id = Collector, Tier = 2, RocketPart = true, Neighbour = "SolarPanelModule" },
            new Schematic { Id = Pod, Tier = 3, Category = "Furniture", Neighbour = "Bed" },
            new Schematic { Id = Telescope, Tier = 3, Category = "Rocketry", Neighbour = "ClusterTelescopeEnclosed" },
            new Schematic { Id = Habitat, Tier = 3, RocketPart = true, Neighbour = "HabitatModuleMedium" },
        };

        /// <summary>The vault's Stellar Collector: never dealt, both unlocked together.</summary>
        public static readonly Schematic[] Vault =
        {
            new Schematic { Id = StellarArray, Tier = 3, RocketPart = true, Neighbour = "SolarPanelModule" },
            new Schematic { Id = StellarReceiver, Tier = 3, Category = "Power", Neighbour = "SolarPanel" },
        };

        /// <summary>Every schematic: the deal's and the vault's.</summary>
        public static IEnumerable<Schematic> Everything()
        {
            foreach (Schematic schematic in All)
            {
                yield return schematic;
            }
            foreach (Schematic schematic in Vault)
            {
                yield return schematic;
            }
        }

        private static readonly HashSet<string> ids = new HashSet<string>();

        public static bool IsOurs(string id)
        {
            if (ids.Count == 0)
            {
                foreach (Schematic schematic in All)
                {
                    ids.Add(schematic.Id);
                }
                foreach (Schematic schematic in Vault)
                {
                    ids.Add(schematic.Id);
                }
            }
            return id != null && ids.Contains(id);
        }

        public static Schematic Get(string id)
        {
            foreach (Schematic schematic in Everything())
            {
                if (schematic.Id == id)
                {
                    return schematic;
                }
            }
            return null;
        }

        /// <summary>
        /// Deals up to six schematics, from the colony's seed (the same answer whenever it runs): first to the anomalies
        /// whose reward is a schematic, then to derelicts not yet claimed, farthest first, one tier at a time.
        /// </summary>
        public static void Assign(SpaceSchematicsData data, List<DiscoveryRecord> records, int seed)
        {
            System.Random random = new System.Random(unchecked(seed * 31 + 7177));
            List<DiscoveryRecord> derelicts = records.FindAll(r => r.Kind == DiscoveryKind.Derelict && r.State != DiscoveryState.Claimed);
            derelicts.Sort((a, b) => a.Id.CompareTo(b.Id));
            Shuffle(derelicts, random);

            List<DiscoveryRecord> chosen = records.FindAll(r => HoldsDealt(r) && r.State != DiscoveryState.Claimed);
            chosen.Sort((a, b) => a.Id.CompareTo(b.Id));
            if (chosen.Count > MostPerColony)
            {
                chosen.RemoveRange(MostPerColony, chosen.Count - MostPerColony);
            }
            for (int round = 0; chosen.Count < MostPerColony; round++)
            {
                bool any = false;
                for (int tier = 3; tier >= 1 && chosen.Count < MostPerColony; tier--)
                {
                    DiscoveryRecord next = derelicts.Find(r => r.Tier == tier && !chosen.Contains(r));
                    if (next != null)
                    {
                        chosen.Add(next);
                        any = true;
                    }
                }
                if (!any)
                {
                    break;
                }
            }

            List<Schematic> left = new List<Schematic>(All);
            data.recordIds.Clear();
            data.recordSchematics.Clear();
            foreach (DiscoveryRecord record in chosen)
            {
                Schematic pick = Pick(data, left, record.Tier, random);
                if (pick == null)
                {
                    break;
                }
                left.Remove(pick);
                data.recordIds.Add(record.Id);
                data.recordSchematics.Add(pick.Id);
            }
            data.assigned = true;
            Log.Info("Space schematics: " + data.recordIds.Count + " dealt out (" + string.Join(", ", data.recordSchematics) + ")");
        }

        /// <summary>An anomaly whose reward is a schematic from the deal (not a fixed one such as the vault's).</summary>
        private static bool HoldsDealt(DiscoveryRecord record) =>
            record.Kind != DiscoveryKind.Derelict && record.Extra == ExtraReward.Schematic && string.IsNullOrEmpty(record.SchematicId);

        /// <summary>
        /// A schematic for an anomaly placed after the deal (its option turned on later): drawn from what the deal left,
        /// within the six. The schematic's id, or null when the six are dealt.
        /// </summary>
        public static string DealLate(SpaceSchematicsData data, DiscoveryRecord record, int seed)
        {
            if (!HoldsDealt(record) || data.recordIds.Count >= MostPerColony)
            {
                return null;
            }
            List<Schematic> left = new List<Schematic>(All);
            left.RemoveAll(s => data.recordSchematics.Contains(s.Id));
            Schematic pick = Pick(data, left, record.Tier, new System.Random(unchecked(seed * 31 + record.Id * 977)));
            if (pick == null)
            {
                return null;
            }
            data.recordIds.Add(record.Id);
            data.recordSchematics.Add(pick.Id);
            return pick.Id;
        }

        /// <summary>
        /// The tier's schematic, or the nearest tier's: a Deep-Field Telescope or Shielded Sleep Pod for the first far one
        /// while neither is dealt, at most two rocket parts.
        /// </summary>
        private static Schematic Pick(SpaceSchematicsData data, List<Schematic> left, int tier, System.Random random)
        {
            int rocketParts = 0;
            bool farPieceDealt = false;
            foreach (string id in data.recordSchematics)
            {
                rocketParts += Get(id)?.RocketPart == true ? 1 : 0;
                farPieceDealt |= id == Telescope || id == Pod;
            }
            Schematic pick = null;
            if (!farPieceDealt && tier == 3)
            {
                pick = PickFrom(left, s => s.Id == Telescope || s.Id == Pod, random);
            }
            for (int spread = 0; pick == null && spread <= 2; spread++)
            {
                pick = PickFrom(left, s => System.Math.Abs(s.Tier - tier) == spread && (!s.RocketPart || rocketParts < MostRocketParts), random);
            }
            return pick;
        }

        private static Schematic PickFrom(List<Schematic> pool, System.Predicate<Schematic> allowed, System.Random random)
        {
            List<Schematic> options = pool.FindAll(allowed);
            return options.Count == 0 ? null : options[random.Next(options.Count)];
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
