using System.Collections.Generic;
using GravitasToolkit.Features.NewColony;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// What the space placements (discoveries, anomalies, the vault, the ark, wormholes) read of a starmap: its rings, the
    /// start, the hexes holding something, those holding an asteroid, the rare ones (the Temporal Tear, radioactive or
    /// gilded fields), the revealed ones and the wormhole mouths placed so far. Made from the live grid, or from a New colony
    /// setup: New colony draws what the placements give on it, and the colony keeps that map
    /// (<see cref="SpaceColonyData"/>) so the game places everything on the hexes New colony showed.
    /// </summary>
    internal sealed class SpaceMap
    {
        public int Rings;
        public AxialI Start;
        /// <summary>Every hex of the map, nearest the centre first (the grid's own cells).</summary>
        public readonly List<AxialI> Cells = new List<AxialI>();
        public readonly HashSet<AxialI> Occupied = new HashSet<AxialI>();
        public readonly HashSet<AxialI> Asteroids = new HashSet<AxialI>();
        public readonly HashSet<AxialI> Rare = new HashSet<AxialI>();
        /// <summary>Revealed hexes; null: those within one hex of the start (what a new colony has revealed).</summary>
        public HashSet<AxialI> Visible;
        public readonly List<AxialI> Entries = new List<AxialI>();
        public readonly List<AxialI> Exits = new List<AxialI>();

        public bool IsVisible(AxialI hex) => Visible != null ? Visible.Contains(hex) : AxialUtil.GetDistance(hex, Start) <= 1;

        /// <summary>A wormhole or white hole lies within <paramref name="distance"/> - 1 hexes.</summary>
        public bool NearMouth(AxialI hex, int distance)
        {
            return Near(hex, Entries, distance) || Near(hex, Exits, distance);
        }

        public bool NearExit(AxialI hex, int distance) => Near(hex, Exits, distance);

        private static bool Near(AxialI hex, List<AxialI> list, int distance)
        {
            foreach (AxialI other in list)
            {
                if (AxialUtil.GetDistance(hex, other) < distance)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Nothing on it, no asteroid next to it, not the sun or its neighbours, not the start.</summary>
        public bool IsFree(AxialI hex)
        {
            if (hex == Start || Occupied.Contains(hex) || AxialUtil.GetDistance(hex, AxialI.ZERO) < SpaceRules.InnerDistance)
            {
                return false;
            }
            foreach (AxialI direction in AxialI.DIRECTIONS)
            {
                if (Asteroids.Contains(hex + direction))
                {
                    return false;
                }
            }
            return true;
        }

        private void AddCells()
        {
            for (int ring = 0; ring < Rings; ring++)
            {
                Cells.AddRange(AxialUtil.GetRing(AxialI.ZERO, ring));
            }
        }

        private void AddMouths()
        {
            WormholeData data = WormholeData.Instance;
            if (data == null)
            {
                return;
            }
            for (int i = 0; i < data.Count; i++)
            {
                Entries.Add(data.Entry(i));
                Exits.Add(data.Exit(i));
            }
        }

        /// <summary>The live starmap: the colony's kept map when New colony made it, else the grid as it is.</summary>
        public static SpaceMap Live()
        {
            SpaceMap kept = SpaceColonyData.Instance?.KeptMap();
            if (kept != null)
            {
                kept.AddMouths();
                return kept;
            }
            ClusterGrid grid = ClusterGrid.Instance;
            AxialI? start = DiscoveryPlacement.StartHex();
            if (grid == null || start == null)
            {
                return null;
            }
            var map = new SpaceMap { Rings = grid.numRings, Start = start.Value, Visible = new HashSet<AxialI>() };
            foreach (KeyValuePair<AxialI, List<ClusterGridEntity>> cell in grid.cellContents)
            {
                map.Cells.Add(cell.Key);
                if (grid.IsCellVisible(cell.Key))
                {
                    map.Visible.Add(cell.Key);
                }
                if (cell.Value.Count != 0)
                {
                    map.Occupied.Add(cell.Key);
                }
                foreach (ClusterGridEntity entity in cell.Value)
                {
                    if (entity == null)
                    {
                        continue;
                    }
                    if (entity.Layer == EntityLayer.Asteroid)
                    {
                        map.Asteroids.Add(cell.Key);
                    }
                    if (entity is TemporalTear || (entity is HarvestablePOIClusterGridEntity && IsRareField(entity.PrefabID().Name)))
                    {
                        map.Rare.Add(cell.Key);
                    }
                }
            }
            map.AddMouths();
            return map;
        }

        /// <summary>The starmap a New colony setup will make (no wormholes yet: they are placed after the discoveries).</summary>
        public static SpaceMap FromSetup(ColonySetup setup)
        {
            AsteroidSetup start = setup.Asteroids.Find(a => a.IsStart);
            if (start == null)
            {
                return null;
            }
            var map = new SpaceMap { Rings = Mathf.Max(1, setup.Radius), Start = Axial(start.Hex) };
            map.AddCells();
            foreach (AsteroidSetup asteroid in setup.Asteroids)
            {
                map.Occupied.Add(Axial(asteroid.Hex));
                map.Asteroids.Add(Axial(asteroid.Hex));
            }
            foreach (PoiSetup poi in setup.Pois)
            {
                if (!ColonyStarmap.OnMap(poi.Hex, setup.Radius))
                {
                    continue;
                }
                AxialI hex = Axial(poi.Hex);
                map.Occupied.Add(hex);
                PoiTypeInfo info = ColonyCatalog.PoiType(poi.Type);
                if ((info != null && info.IsTear) || (IsRareField(poi.Type) && IsHarvestable(poi.Type)))
                {
                    map.Rare.Add(hex);
                }
            }
            return map;
        }

        /// <summary>Radioactive or gilded fields: the rare harvests a white hole must not sit beside.</summary>
        public static bool IsRareField(string prefabId) => prefabId != null && (prefabId.Contains("Radioactive") || prefabId.Contains("Gilded"));

        private static bool IsHarvestable(string prefabId)
        {
            GameObject prefab = Assets.TryGetPrefab(prefabId);
            return prefab != null && prefab.GetComponent<HarvestablePOIClusterGridEntity>() != null;
        }

        public static AxialI Axial(HexPos hex) => new AxialI(hex.R, hex.Q);

        // ------------------------------------------------------------------------------------------------
        // Kept with the colony: rings, start, then (r, q) pairs of each set
        // ------------------------------------------------------------------------------------------------

        public void Save(List<int> occupied, List<int> asteroids, List<int> rare)
        {
            Flatten(Occupied, occupied);
            Flatten(Asteroids, asteroids);
            Flatten(Rare, rare);
        }

        public static SpaceMap Load(int rings, AxialI start, List<int> occupied, List<int> asteroids, List<int> rare)
        {
            var map = new SpaceMap { Rings = rings, Start = start };
            map.AddCells();
            Unflatten(occupied, map.Occupied);
            Unflatten(asteroids, map.Asteroids);
            Unflatten(rare, map.Rare);
            return map;
        }

        private static void Flatten(HashSet<AxialI> set, List<int> into)
        {
            into.Clear();
            var sorted = new List<AxialI>(set);
            sorted.Sort((a, b) => a.r != b.r ? a.r.CompareTo(b.r) : a.q.CompareTo(b.q));
            foreach (AxialI hex in sorted)
            {
                into.Add(hex.r);
                into.Add(hex.q);
            }
        }

        private static void Unflatten(List<int> from, HashSet<AxialI> into)
        {
            for (int i = 0; from != null && i + 1 < from.Count; i += 2)
            {
                into.Add(new AxialI(from[i], from[i + 1]));
            }
        }
    }
}
