using System.Collections.Generic;
using KSerialization;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// The wormholes of one colony, on its SaveGame object (PrefabComponents.KeepOnSaveGame): each pair's wormhole and
    /// white hole hexes and whether a rocket went through already. Rolled once from the colony's seed the first time the
    /// feature runs in a colony made with a sun (<see cref="Place"/>); a colony that never used it has none. Without the
    /// mod the game skips this component's data: no markers, and a rocket bound for a wormhole arrives at an empty hex.
    /// Also the feature's clock: queued trips go through on the next 200 ms tick, after the move that brought the rocket.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    internal sealed class WormholeData : KMonoBehaviour, ISim200ms
    {
        public static WormholeData Instance { get; private set; }

        [Serialize] public bool placed;
        [Serialize] public List<int> inR = new List<int>();
        [Serialize] public List<int> inQ = new List<int>();
        [Serialize] public List<int> outR = new List<int>();
        [Serialize] public List<int> outQ = new List<int>();
        [Serialize] public List<bool> known = new List<bool>();

        public int Count => Mathf.Min(Mathf.Min(inR.Count, inQ.Count), Mathf.Min(Mathf.Min(outR.Count, outQ.Count), known.Count));

        public AxialI Entry(int i) => new AxialI(inR[i], inQ[i]);

        public AxialI Exit(int i) => new AxialI(outR[i], outQ[i]);

        public static void Forget() => Instance = null;

        /// <summary>A wormhole or white hole of this colony lies within <paramref name="distance"/> - 1 hexes of <paramref name="hex"/> (0: none).</summary>
        public static bool NearMouth(AxialI hex, int distance)
        {
            WormholeData data = Instance;
            if (data == null || distance <= 0)
            {
                return false;
            }
            for (int i = 0; i < data.Count; i++)
            {
                if (AxialUtil.GetDistance(hex, data.Entry(i)) < distance || AxialUtil.GetDistance(hex, data.Exit(i)) < distance)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>A white hole lies within <see cref="ClearOfRare"/> - 1 hexes of <paramref name="hex"/>: where the vault may not go.</summary>
        public static bool NearExit(AxialI hex)
        {
            WormholeData data = Instance;
            if (data == null)
            {
                return false;
            }
            for (int i = 0; i < data.Count; i++)
            {
                if (AxialUtil.GetDistance(hex, data.Exit(i)) < ClearOfRare)
                {
                    return true;
                }
            }
            return false;
        }

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Instance = this;
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            Instance = this;
            Wormholes.Refresh();
        }

        protected override void OnCleanUp()
        {
            if (Instance == this)
            {
                Instance = null;
            }
            base.OnCleanUp();
        }

        public void Sim200ms(float dt) => Wormholes.Tick(dt);

        // ------------------------------------------------------------------------------------------------
        // Placement
        // ------------------------------------------------------------------------------------------------

        /// <summary>Hexes from the start the wormhole keeps at least.</summary>
        private const int EntryFromStart = 3;
        /// <summary>Hexes a white hole keeps from rare places (far discoveries, the Temporal Tear, rich fields).</summary>
        private const int ClearOfRare = 2;
        /// <summary>Hexes between the mouths of different pairs.</summary>
        private const int PairSpacing = 2;
        private const int Tries = 40;

        /// <summary>
        /// Rolls <paramref name="pairs"/> pairs on free hexes (nothing there, no asteroid next to them, not the sun or its
        /// neighbours, no discovery): the wormhole 3 or more hexes from the start; its white hole at least half the map's
        /// radius away from it, farther from the start than the wormhole but inside the map's radius of it, and 2 hexes
        /// clear of far discoveries, the Temporal Tear and radioactive or gilded fields.
        /// </summary>
        public void Place(int seed, int pairs)
        {
            placed = true;
            inR.Clear();
            inQ.Clear();
            outR.Clear();
            outQ.Clear();
            known.Clear();
            ClusterGrid grid = ClusterGrid.Instance;
            WorldContainer startWorld = ClusterManager.Instance?.GetStartWorld();
            AsteroidGridEntity startAsteroid = startWorld != null ? startWorld.GetComponent<AsteroidGridEntity>() : null;
            if (grid == null || startAsteroid == null || pairs <= 0)
            {
                return;
            }
            AxialI start = startAsteroid.Location;
            int rings = grid.numRings;
            HashSet<AxialI> taken = new HashSet<AxialI>();
            List<AxialI> rare = new List<AxialI>();
            SpaceDiscoveriesData discoveries = SpaceDiscoveriesData.Instance;
            if (discoveries != null)
            {
                foreach (DiscoveryRecord record in discoveries.Records)
                {
                    taken.Add(record.Hex);
                    if (record.Tier >= 3 || record.Kind == DiscoveryKind.Vault)
                    {
                        rare.Add(record.Hex);
                    }
                }
            }
            foreach (KeyValuePair<AxialI, List<ClusterGridEntity>> cell in grid.cellContents)
            {
                foreach (ClusterGridEntity entity in cell.Value)
                {
                    if (entity == null)
                    {
                        continue;
                    }
                    if (entity is TemporalTear || IsRareField(entity))
                    {
                        rare.Add(cell.Key);
                    }
                }
            }
            List<AxialI> free = new List<AxialI>();
            foreach (KeyValuePair<AxialI, List<ClusterGridEntity>> cell in grid.cellContents)
            {
                if (!taken.Contains(cell.Key) && IsFree(grid, cell.Key, start))
                {
                    free.Add(cell.Key);
                }
            }
            // A full order: the dictionary's order is not part of the seed.
            free.Sort((a, b) => a.r != b.r ? a.r.CompareTo(b.r) : a.q.CompareTo(b.q));
            System.Random random = new System.Random(unchecked(seed * 31337 + 2027));
            List<AxialI> mouths = new List<AxialI>();
            for (int pair = 0; pair < pairs; pair++)
            {
                List<AxialI> entries = free.FindAll(h => AxialUtil.GetDistance(h, start) >= EntryFromStart && Clear(h, mouths, PairSpacing));
                bool done = false;
                for (int attempt = 0; attempt < Tries && entries.Count > 0 && !done; attempt++)
                {
                    AxialI entry = entries[random.Next(entries.Count)];
                    int entryFromStart = AxialUtil.GetDistance(entry, start);
                    List<AxialI> exits = free.FindAll(h =>
                    {
                        int fromStart = AxialUtil.GetDistance(h, start);
                        return h != entry && AxialUtil.GetDistance(h, entry) >= rings / 2 && fromStart > entryFromStart && fromStart <= rings - 1
                            && Clear(h, rare, ClearOfRare) && Clear(h, mouths, PairSpacing) && AxialUtil.GetDistance(h, entry) >= PairSpacing;
                    });
                    if (exits.Count == 0)
                    {
                        entries.Remove(entry);
                        continue;
                    }
                    AxialI exit = exits[random.Next(exits.Count)];
                    inR.Add(entry.r);
                    inQ.Add(entry.q);
                    outR.Add(exit.r);
                    outQ.Add(exit.q);
                    known.Add(false);
                    mouths.Add(entry);
                    mouths.Add(exit);
                    done = true;
                }
            }
            Log.Info("Wormholes: " + Count + " of " + pairs + " pairs placed (" + rings + " rings)");
        }

        private static bool Clear(AxialI hex, List<AxialI> others, int distance)
        {
            foreach (AxialI other in others)
            {
                if (AxialUtil.GetDistance(hex, other) < distance)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>Radioactive or gilded fields: the rare harvests a white hole must not sit beside.</summary>
        private static bool IsRareField(ClusterGridEntity entity)
        {
            if (!(entity is HarvestablePOIClusterGridEntity))
            {
                return false;
            }
            string id = entity.PrefabID().Name;
            return id.Contains("Radioactive") || id.Contains("Gilded");
        }

        private static bool IsFree(ClusterGrid grid, AxialI hex, AxialI start)
        {
            if (hex == start || grid.cellContents[hex].Count != 0 || AxialUtil.GetDistance(hex, AxialI.ZERO) < SpaceRules.InnerDistance)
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
    }
}
