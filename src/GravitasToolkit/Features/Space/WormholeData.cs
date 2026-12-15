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
        internal const int ClearOfRare = 2;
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
            SpaceMap map = SpaceMap.Live();
            if (map == null || pairs <= 0)
            {
                return;
            }
            List<AxialI> entries = new List<AxialI>();
            List<AxialI> exits = new List<AxialI>();
            Roll(map, SpaceDiscoveriesData.Instance?.Records, seed, pairs, entries, exits);
            for (int i = 0; i < entries.Count; i++)
            {
                inR.Add(entries[i].r);
                inQ.Add(entries[i].q);
                outR.Add(exits[i].r);
                outQ.Add(exits[i].q);
                known.Add(false);
            }
            Log.Info("Wormholes: " + Count + " of " + pairs + " pairs placed (" + map.Rings + " rings)");
        }

        /// <summary>The pairs this map, its discoveries and the seed give (New colony draws them from its setup's map).</summary>
        public static void Roll(SpaceMap map, List<DiscoveryRecord> records, int seed, int pairs, List<AxialI> entries, List<AxialI> exits)
        {
            AxialI start = map.Start;
            int rings = map.Rings;
            HashSet<AxialI> taken = new HashSet<AxialI>();
            List<AxialI> rare = new List<AxialI>(map.Rare);
            if (records != null)
            {
                foreach (DiscoveryRecord record in records)
                {
                    taken.Add(record.Hex);
                    if (record.Tier >= 3 || record.Kind == DiscoveryKind.Vault)
                    {
                        rare.Add(record.Hex);
                    }
                }
            }
            List<AxialI> free = new List<AxialI>();
            foreach (AxialI cell in map.Cells)
            {
                if (!taken.Contains(cell) && map.IsFree(cell))
                {
                    free.Add(cell);
                }
            }
            // A full order: the dictionary's order is not part of the seed.
            free.Sort((a, b) => a.r != b.r ? a.r.CompareTo(b.r) : a.q.CompareTo(b.q));
            System.Random random = new System.Random(unchecked(seed * 31337 + 2027));
            List<AxialI> mouths = new List<AxialI>();
            for (int pair = 0; pair < pairs; pair++)
            {
                List<AxialI> candidates = free.FindAll(h => AxialUtil.GetDistance(h, start) >= EntryFromStart && Clear(h, mouths, PairSpacing));
                bool done = false;
                for (int attempt = 0; attempt < Tries && candidates.Count > 0 && !done; attempt++)
                {
                    AxialI entry = candidates[random.Next(candidates.Count)];
                    int entryFromStart = AxialUtil.GetDistance(entry, start);
                    List<AxialI> exitChoices = free.FindAll(h =>
                    {
                        int fromStart = AxialUtil.GetDistance(h, start);
                        return h != entry && AxialUtil.GetDistance(h, entry) >= rings / 2 && fromStart > entryFromStart && fromStart <= rings - 1
                            && Clear(h, rare, ClearOfRare) && Clear(h, mouths, PairSpacing) && AxialUtil.GetDistance(h, entry) >= PairSpacing;
                    });
                    if (exitChoices.Count == 0)
                    {
                        candidates.Remove(entry);
                        continue;
                    }
                    AxialI exit = exitChoices[random.Next(exitChoices.Count)];
                    entries.Add(entry);
                    exits.Add(exit);
                    mouths.Add(entry);
                    mouths.Add(exit);
                    done = true;
                }
            }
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
    }
}
