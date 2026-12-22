using System.Collections.Generic;
using GravitasToolkit.Core;
using GravitasToolkit.Features.NewColony;
using KSerialization;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// The Space settings of one colony, on its SaveGame object: the star, the event settings and each asteroid's flare
    /// level (by starmap hex, which never changes). Added when a colony with a star is generated; a colony without it is
    /// vanilla. Everything else is derived: the eclipse and flare schedules follow from the seed, the asteroid's hex and
    /// <see cref="hazardsFrom"/>, so a reload changes nothing and the schedule can be shown ahead. Without the mod the save
    /// skips this component; the worlds keep the light and radiation written at generation.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    internal sealed class SpaceColonyData : KMonoBehaviour, ISim4000ms
    {
        public static SpaceColonyData Instance { get; private set; }

        [Serialize] public int star;
        [Serialize] public int seed;
        [Serialize] public int eclipses;
        [Serialize] public int flares;
        [Serialize] public int hazardStart;
        [Serialize] public int hazardCycle;

        /// <summary>The cycle eclipses and flares count from; -1 while waiting for the first rocket launch.</summary>
        [Serialize] public int hazardsFrom = -1;

        [Serialize] public List<int> hexR = new List<int>();
        [Serialize] public List<int> hexQ = new List<int>();
        [Serialize] public List<int> flareLevel = new List<int>();

        /// <summary>Wormhole pairs chosen in the Space sheet (Wormholes); 0 for colonies made before.</summary>
        [Serialize] public int wormholePairs;

        /// <summary>The starmap New colony showed (<see cref="SpaceMap"/>), so space places what it drew; 0 rings: none.</summary>
        [Serialize] public int mapRings;
        [Serialize] public int mapStartR;
        [Serialize] public int mapStartQ;
        [Serialize] public List<int> mapOccupied = new List<int>();
        [Serialize] public List<int> mapAsteroids = new List<int>();
        [Serialize] public List<int> mapRare = new List<int>();

        public StarClass Star => (StarClass)star;

        /// <summary>Asteroid entries by world id (-1: none), rebuilt when the worlds change.</summary>
        private int[] entryByWorld = System.Array.Empty<int>();
        private int worldCountSeen = -1;

        private static readonly float[] EclipseBase = { 0f, 36f, 24f, 15f };
        private static readonly float[] EclipseLength = { 0f, 0.12f, 0.2f, 0.3f };
        private static readonly float[] FlarePeriodScale = { 0f, 1.5f, 1f, 0.6f };
        private static readonly float[] FlareBoostScale = { 0f, 0.75f, 1f, 1.4f };
        private const float EclipseStart = 0.3f;
        private const float FlareLength = 0.25f;

        public static void Create(ColonySetup setup)
        {
            if (SaveGame.Instance == null)
            {
                return;
            }
            SpaceColonyData data = SaveGame.Instance.gameObject.AddOrGet<SpaceColonyData>();
            data.star = (int)setup.Space.Star;
            data.seed = setup.Seed;
            data.eclipses = setup.Space.Eclipses;
            data.flares = setup.Space.Flares;
            data.hazardStart = setup.Space.HazardStart;
            data.hazardCycle = setup.Space.HazardCycle;
            data.hazardsFrom = setup.Space.HazardStart == 1 ? 0 : setup.Space.HazardStart == 2 ? Mathf.Max(0, setup.Space.HazardCycle) : -1;
            data.hexR.Clear();
            data.hexQ.Clear();
            data.flareLevel.Clear();
            for (int i = 0; i < setup.Asteroids.Count; i++)
            {
                AsteroidSetup asteroid = setup.Asteroids[i];
                data.hexR.Add(asteroid.Hex.R);
                data.hexQ.Add(asteroid.Hex.Q);
                data.flareLevel.Add(asteroid.Flares ?? SpaceRules.RolledFlare(setup.Seed, i, SpaceRules.AreaShare(asteroid.Hex, setup.Radius)));
            }
            data.worldCountSeen = -1;
            data.wormholePairs = setup.Space.Wormholes;
            SpaceMap map = SpaceMap.FromSetup(setup);
            data.mapRings = map != null ? map.Rings : 0;
            if (map != null)
            {
                data.mapStartR = map.Start.r;
                data.mapStartQ = map.Start.q;
                map.Save(data.mapOccupied, data.mapAsteroids, data.mapRare);
            }
        }

        /// <summary>The starmap New colony showed, or null (a colony made without it, or before this was kept).</summary>
        public SpaceMap KeptMap() => mapRings > 0 ? SpaceMap.Load(mapRings, new AxialI(mapStartR, mapStartQ), mapOccupied, mapAsteroids, mapRare) : null;

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Instance = this;
        }

        /// <summary>
        /// The starmap's points of interest are on their hexes: a new colony's are made during the load and only reach
        /// ClusterGrid.cellContents when they spawn, a frame or two later. Nothing is placed on the starmap before.
        /// </summary>
        public static bool StarmapReady { get; private set; }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            Instance = this;
            StarmapReady = false;
            SkyEvents.Refresh();
            SpaceSun.Refresh();
            SpaceDiscoveries.Refresh();
            Wormholes.Refresh();
            UIScheduler.Instance.ScheduleNextFrame("Space.Starmap", _ => UIScheduler.Instance.ScheduleNextFrame("Space.StarmapReady", __ => OnStarmapReady()));
        }

        private void OnStarmapReady()
        {
            if (Instance != this)
            {
                return;
            }
            StarmapReady = true;
            try
            {
                SpaceDiscoveries.Refresh();
                Wormholes.Refresh();
                SpaceSchematics.Refresh();
            }
            catch (System.Exception e)
            {
                Log.WarnOnce("Space.StarmapReady", e);
            }
        }

        protected override void OnCleanUp()
        {
            if (Instance == this)
            {
                Instance = null;
            }
            base.OnCleanUp();
        }

        public static void Forget()
        {
            Instance = null;
            StarmapReady = false;
        }

        public bool HasStar => star != (int)StarClass.None;

        public bool HazardsStarted => hazardsFrom >= 0;

        public void Sim4000ms(float dt)
        {
            if (!HazardsStarted && hazardStart == 0 && SkyEvents.IsActive)
            {
                foreach (Clustercraft craft in Components.Clustercrafts.Items)
                {
                    if (craft != null && craft.Status != Clustercraft.CraftStatus.Grounded)
                    {
                        hazardsFrom = GameClock.Instance.GetCycle();
                        break;
                    }
                }
            }
            SkyEvents.Tick(this);
        }

        // ------------------------------------------------------------------------------------------------
        // Worlds
        // ------------------------------------------------------------------------------------------------

        /// <summary>The entry (index into the hex lists) of a world, or -1 (a rocket interior, a world added later).</summary>
        public int Entry(int worldId)
        {
            List<WorldContainer> worlds = ClusterManager.Instance != null ? ClusterManager.Instance.WorldContainers : null;
            if (worlds == null)
            {
                return -1;
            }
            if (worlds.Count != worldCountSeen)
            {
                Rebuild(worlds);
            }
            return worldId >= 0 && worldId < entryByWorld.Length ? entryByWorld[worldId] : -1;
        }

        private void Rebuild(List<WorldContainer> worlds)
        {
            worldCountSeen = worlds.Count;
            int max = 0;
            foreach (WorldContainer world in worlds)
            {
                max = Mathf.Max(max, world.id + 1);
            }
            entryByWorld = new int[max];
            for (int i = 0; i < max; i++)
            {
                entryByWorld[i] = -1;
            }
            foreach (WorldContainer world in worlds)
            {
                if (world.IsModuleInterior)
                {
                    continue;
                }
                AsteroidGridEntity asteroid = world.GetComponent<AsteroidGridEntity>();
                if (asteroid == null)
                {
                    continue;
                }
                AxialI at = asteroid.Location;
                for (int j = 0; j < hexR.Count; j++)
                {
                    if (hexR[j] == at.r && hexQ[j] == at.q)
                    {
                        entryByWorld[world.id] = j;
                        break;
                    }
                }
            }
        }

        private int Key(int entry) => hexR[entry] * 1009 + hexQ[entry];

        // ------------------------------------------------------------------------------------------------
        // Eclipses: every P cycles from the world's phase, at 30 % of the day, for a set share of a cycle
        // ------------------------------------------------------------------------------------------------

        /// <summary>Eclipses turned off read as a colony made without them; the schedule follows from the seed, so nothing is lost.</summary>
        public bool HasEclipses(int entry) => Options.Instance.SkyEventsEclipses && entry >= 0 && eclipses > 0 && eclipses < EclipseBase.Length;

        public int EclipsePeriod(int entry) => Mathf.Max(4, Mathf.RoundToInt(EclipseBase[eclipses] * (0.8f + 0.4f * SpaceRules.Hash01(seed, Key(entry), 1))));

        public float EclipseDuration => eclipses > 0 && eclipses < EclipseLength.Length ? EclipseLength[eclipses] : 0f;

        private int EclipsePhase(int entry) => 1 + Mathf.FloorToInt(SpaceRules.Hash01(seed, Key(entry), 2) * EclipsePeriod(entry));

        /// <summary>The start (in cycles) of the eclipse running at <paramref name="now"/> or of the next one; -1 when there is none to come yet.</summary>
        public float EclipseStartAtOrAfter(int entry, float now)
        {
            if (!HasEclipses(entry) || !HazardsStarted)
            {
                return -1f;
            }
            int period = EclipsePeriod(entry);
            float first = hazardsFrom + EclipsePhase(entry) + EclipseStart;
            if (now < first)
            {
                return first;
            }
            float k = Mathf.Floor((now - first) / period);
            float start = first + k * period;
            return now < start + EclipseDuration ? start : start + period;
        }

        public bool InEclipse(int entry, float now)
        {
            float start = EclipseStartAtOrAfter(entry, now);
            return start >= 0f && now >= start && now < start + EclipseDuration;
        }

        // ------------------------------------------------------------------------------------------------
        // Solar flares: every P cycles from the world's phase, at a time of day of their own, for a quarter cycle
        // ------------------------------------------------------------------------------------------------

        /// <summary>The asteroid's flare level; none while flares are turned off.</summary>
        public int FlareLevel(int entry) =>
            Options.Instance.SkyEventsFlares && entry >= 0 && entry < flareLevel.Count && flares > 0 && flares < FlarePeriodScale.Length ? flareLevel[entry] : SpaceRules.FlareNone;

        public int FlarePeriod(int entry) =>
            Mathf.Max(3, Mathf.RoundToInt(TypicalFlarePeriod(FlareLevel(entry), flares) * (0.85f + 0.3f * SpaceRules.Hash01(seed, Key(entry), 3))));

        /// <summary>Cycles between flares before the per-asteroid spread (New colony's card shows it).</summary>
        public static float TypicalFlarePeriod(int level, int flares) =>
            (level == SpaceRules.FlareStrong ? 25f : 40f) * (flares > 0 && flares < FlarePeriodScale.Length ? FlarePeriodScale[flares] : 1f);

        /// <summary>Light and radiation are multiplied by this during a flare.</summary>
        public float FlareBoost(int entry)
        {
            float basic = FlareLevel(entry) == SpaceRules.FlareStrong ? 2f : 1.5f;
            return 1f + (basic - 1f) * FlareBoostScale[flares];
        }

        public bool InFlare(int entry, float now)
        {
            float start = FlareStartAtOrAfter(entry, now);
            return start >= 0f && now >= start && now < start + FlareLength;
        }

        /// <summary>The start (in cycles) of the flare running at <paramref name="now"/> or of the next one; -1 when there is none to come yet.</summary>
        public float FlareStartAtOrAfter(int entry, float now)
        {
            if (FlareLevel(entry) == SpaceRules.FlareNone || !HazardsStarted)
            {
                return -1f;
            }
            int period = FlarePeriod(entry);
            int first = hazardsFrom + 1 + Mathf.FloorToInt(SpaceRules.Hash01(seed, Key(entry), 4) * period);
            int k = now < first ? 0 : Mathf.FloorToInt((now - first) / period);
            float start = FlareStart(entry, first, period, k);
            return now < start + FlareLength ? start : FlareStart(entry, first, period, k + 1);
        }

        private float FlareStart(int entry, int first, int period, int k) => first + k * period + 0.1f + 0.5f * SpaceRules.Hash01(seed, Key(entry), 1000 + k);
    }
}
