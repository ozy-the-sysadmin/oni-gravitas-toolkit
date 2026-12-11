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
    /// colony's seed and given to six derelicts, by tier (props near the start, rocket parts and the big pieces far
    /// out): at least one of the Deep-Field Telescope and the Shielded Sleep Pod when a far derelict exists, at most two
    /// rocket parts. Saved ids: never rename.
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

        private static readonly HashSet<string> ids = new HashSet<string>();

        public static bool IsOurs(string id)
        {
            if (ids.Count == 0)
            {
                foreach (Schematic schematic in All)
                {
                    ids.Add(schematic.Id);
                }
            }
            return id != null && ids.Contains(id);
        }

        public static Schematic Get(string id)
        {
            foreach (Schematic schematic in All)
            {
                if (schematic.Id == id)
                {
                    return schematic;
                }
            }
            return null;
        }

        /// <summary>
        /// Gives up to six derelicts not yet claimed a schematic each, from the colony's seed (the same answer whenever it
        /// runs).
        /// </summary>
        public static void Assign(SpaceSchematicsData data, List<DiscoveryRecord> records, int seed)
        {
            System.Random random = new System.Random(unchecked(seed * 31 + 7177));
            List<DiscoveryRecord> derelicts = records.FindAll(r => r.Kind == DiscoveryKind.Derelict && r.State != DiscoveryState.Claimed);
            derelicts.Sort((a, b) => a.Id.CompareTo(b.Id));
            Shuffle(derelicts, random);

            // Farthest first, one tier at a time, so each tier gets its share before any tier gets a second.
            List<DiscoveryRecord> chosen = new List<DiscoveryRecord>();
            for (int round = 0; chosen.Count < MostPerColony && chosen.Count < derelicts.Count; round++)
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
            int rocketParts = 0;
            bool needFarPiece = true;
            data.recordIds.Clear();
            data.recordSchematics.Clear();
            foreach (DiscoveryRecord record in chosen)
            {
                Schematic pick = null;
                if (needFarPiece && record.Tier == 3)
                {
                    pick = PickFrom(left, s => s.Id == Telescope || s.Id == Pod, random);
                    needFarPiece = pick == null;
                }
                for (int spread = 0; pick == null && spread <= 2; spread++)
                {
                    int t = record.Tier;
                    pick = PickFrom(left, s => System.Math.Abs(s.Tier - t) == spread && (!s.RocketPart || rocketParts < MostRocketParts), random);
                }
                if (pick == null)
                {
                    break;
                }
                left.Remove(pick);
                if (pick.RocketPart)
                {
                    rocketParts++;
                }
                data.recordIds.Add(record.Id);
                data.recordSchematics.Add(pick.Id);
            }
            data.assigned = true;
            Log.Info("Space schematics: " + data.recordIds.Count + " dealt out (" + string.Join(", ", data.recordSchematics) + ")");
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
