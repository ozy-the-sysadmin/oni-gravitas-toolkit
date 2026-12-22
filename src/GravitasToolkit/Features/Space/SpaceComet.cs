using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using GravitasToolkit.Features.NewColony;
using HarmonyLib;
using KSerialization;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// "Comet pass" (Spaced Out), for colonies with a sun: now and then a comet, a harvestable field of ice, solid carbon
    /// dioxide and a little fullerene that never refills (<see cref="SpaceFieldsConfig.Comet"/>), stops on a free hex of the
    /// outer starmap for 10-20 cycles by default (<see cref="CometStay"/>), then leaves. The first one comes 30-60 cycles after sky events start (after the
    /// first launch by default), then one every 60-100 cycles by default
    /// (<see cref="CometInterval"/>); a notice announces it 2 cycles ahead, 10 with a telescope
    /// (<see cref="SpaceForecasts"/>). Its hex is revealed when it arrives. It leaves only when no rocket is on its hex.
    /// The schedule and the next hex are in <see cref="SpaceCometData"/>; the comet itself is a saved field, which the
    /// game skips without the mod. Checked every 4 s of game time (GameScheduler). Off: no new comet; one on the starmap
    /// leaves as soon as no rocket is on its hex.
    /// </summary>
    [FeatureInfo(FeatureCategory.WorldGeneration, "sprite:ic_artifacts|sprite:sun", Tags = FeatureTags.SavedWithColony | FeatureTags.AddsContent,
        Dlc = FeatureDlc.SpacedOut, Summary = "A comet passes now and then: a field to drill for a few cycles before it leaves.")]
    internal sealed class SpaceComet : Feature
    {
        private const float TickSeconds = 4f;
        private const float OuterShare = 0.6f;

        private static SpaceComet instance;
        private static CometGridEntity comet;
        private static Notification forecastNotice;
        private static Notification arrivedNotice;

        public SpaceComet()
        {
            instance = this;
        }

        public override string Id => "SpaceComet";

        public override bool IsWanted(Options options) => ExpandedStarmap.On(options) && options.SpaceComet;

        public static bool IsActive => instance != null && instance.Active;

        /// <summary>A comet is on the starmap now.</summary>
        public static bool Present => comet != null;

        protected override void InstallPatches()
        {
            PrefabComponents.KeepOnSaveGame<SpaceCometData>();
            Postfix(AccessTools.Method(typeof(Game), nameof(Game.OnSpawn)), nameof(Game_OnSpawn_Postfix), "Game.OnSpawn");
            ForgetOnSceneLoad(() =>
            {
                comet = null;
                forecastNotice = null;
                arrivedNotice = null;
            });
        }

        protected override void OnActiveChanged()
        {
            if (Game.Instance != null)
            {
                Tick();
            }
        }

        internal static void Spawned(CometGridEntity entity) => comet = entity;

        internal static void Removed(CometGridEntity entity)
        {
            if (comet == entity)
            {
                comet = null;
            }
        }

        private static void Game_OnSpawn_Postfix()
        {
            try
            {
                Schedule();
            }
            catch (Exception e)
            {
                Log.WarnOnce("Space.CometStart", e);
            }
        }

        private static void Schedule()
        {
            if (GameScheduler.Instance != null)
            {
                GameScheduler.Instance.Schedule("GravitasToolkit.SpaceComet", TickSeconds, _ =>
                {
                    Tick();
                    Schedule();
                });
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Schedule (all numbers repeatable from the colony's seed and the comet's number)
        // ------------------------------------------------------------------------------------------------

        private static float FirstDelay(int seed) => 30f + 30f * SpaceRules.Hash01(seed, 0, 7001);

        /// <summary>The shortest gap stays longer than the longest <see cref="Stay"/>: two comets never overlap.</summary>
        private static float Gap(int seed, int number)
        {
            float hash = SpaceRules.Hash01(seed, number, 7002);
            switch (Options.Instance.SpaceCometInterval)
            {
                case CometInterval.Rare: return 120f + 80f * hash;
                case CometInterval.Often: return 40f + 20f * hash;
                default: return 60f + 40f * hash;
            }
        }

        private static float Stay(int seed, int number)
        {
            float hash = SpaceRules.Hash01(seed, number, 7003);
            switch (Options.Instance.SpaceCometStay)
            {
                case CometStay.Short: return 5f + 5f * hash;
                case CometStay.Long: return 20f + 10f * hash;
                default: return 10f + 10f * hash;
            }
        }

        /// <summary>Every 4 s of game time, also while the option is off (a comet then leaves).</summary>
        public static void Tick()
        {
            try
            {
                if (SaveGame.Instance == null || GameClock.Instance == null || ClusterGrid.Instance == null)
                {
                    return;
                }
                SpaceColonyData sky = SpaceColonyData.Instance;
                SpaceCometData data = SaveGame.Instance.GetComponent<SpaceCometData>();
                float now = GameClock.Instance.GetTimeInCycles();
                if (!IsActive || !SpaceSun.InColony)
                {
                    Drop(ref forecastNotice);
                    if (comet != null && Safe(comet.Location))
                    {
                        Leave(false);
                    }
                    return;
                }
                if (!sky.HazardsStarted)
                {
                    return;
                }
                if (data == null)
                {
                    data = SaveGame.Instance.gameObject.AddOrGet<SpaceCometData>();
                }
                if (data.nextArrival < 0f)
                {
                    data.nextArrival = Mathf.Max(now, sky.hazardsFrom) + FirstDelay(sky.seed);
                }
                if (comet != null)
                {
                    if (data.fillPending)
                    {
                        Fill(data);
                    }
                    if (now >= data.departure && Safe(comet.Location))
                    {
                        Leave(true);
                    }
                    return;
                }
                if (now > data.nextArrival + 1f)
                {
                    // Missed while the option was off: the next one keeps to the usual rhythm from now.
                    data.nextArrival = now + Gap(sky.seed, data.count);
                    data.hasPending = false;
                }
                float lead = SpaceForecasts.CometLead;
                if (now >= data.nextArrival - lead && now < data.nextArrival)
                {
                    if (!data.hasPending || !Free(data.Pending))
                    {
                        data.hasPending = Pick(sky.seed, data.count, out AxialI hex);
                        data.Pending = hex;
                    }
                    if (data.hasPending && forecastNotice == null)
                    {
                        Forecast(data);
                    }
                }
                else
                {
                    // Out of the warning window again (the telescope was taken down).
                    Drop(ref forecastNotice);
                }
                if (now >= data.nextArrival)
                {
                    Arrive(data, sky, now);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Space.Comet", e);
            }
        }

        private static void Arrive(SpaceCometData data, SpaceColonyData sky, float now)
        {
            Drop(ref forecastNotice);
            AxialI hex = data.Pending;
            if ((!data.hasPending || !Free(hex)) && !Pick(sky.seed, data.count, out hex))
            {
                data.nextArrival = now + Gap(sky.seed, data.count);
                data.hasPending = false;
                return;
            }
            GameObject prefab = Assets.TryGetPrefab(SpaceFieldsConfig.CometPrefabId);
            if (prefab == null)
            {
                return;
            }
            GameObject go = Util.KInstantiate(prefab);
            CometGridEntity entity = go.GetComponent<CometGridEntity>();
            entity.Init(hex);
            go.SetActive(true);
            data.fillPending = true;
            Fill(data);
            ClusterGrid.Instance.GetFOWManager()?.RevealLocation(hex, 0, 0);
            data.departure = data.nextArrival + Stay(sky.seed, data.count);
            data.nextArrival += Gap(sky.seed, data.count + 1);
            data.count++;
            data.hasPending = false;
            Drop(ref arrivedNotice);
            float departure = data.departure;
            arrivedNotice = new Notification(SpaceFieldsText.CometArrived, NotificationType.Good,
                (list, d) => string.Format(SpaceFieldsText.CometArrivedTooltipFormat, Mathf.Max(0f, departure - GameClock.Instance.GetTimeInCycles())),
                expires: false, click_focus: go.transform);
            NotificationManager.Instance?.AddNotification(arrivedNotice);
        }

        /// <summary>The game starts a field at a random fill; a comet comes full (once its state machine runs).</summary>
        private static void Fill(SpaceCometData data)
        {
            HarvestablePOIStates.Instance smi = comet != null ? comet.GetSMI<HarvestablePOIStates.Instance>() : null;
            if (smi?.configuration != null)
            {
                smi.poiCapacity = smi.configuration.GetMaxCapacity();
                data.fillPending = false;
            }
        }

        private static void Leave(bool notify)
        {
            Drop(ref arrivedNotice);
            if (comet != null)
            {
                Util.KDestroyGameObject(comet.gameObject);
                comet = null;
            }
            if (notify && NotificationManager.Instance != null)
            {
                NotificationManager.Instance.AddNotification(new Notification(SpaceFieldsText.CometLeft, NotificationType.Neutral, (list, d) => SpaceFieldsText.CometLeftTooltip));
            }
        }

        private static void Forecast(SpaceCometData data)
        {
            AxialI hex = data.Pending;
            float arrival = data.nextArrival;
            float distance = SpaceRules.Distance(ColonyStarmap.ToHex(hex));
            forecastNotice = new Notification(SpaceFieldsText.CometForecast, NotificationType.Neutral,
                (list, d) => string.Format(SpaceFieldsText.CometForecastTooltipFormat, Mathf.Max(0f, arrival - GameClock.Instance.GetTimeInCycles()), distance),
                expires: false, custom_click_callback: _ =>
                {
                    if (ManagementMenu.Instance != null && ClusterMapScreen.Instance != null)
                    {
                        ManagementMenu.Instance.OpenClusterMap();
                        ClusterMapScreen.Instance.SetTargetFocusPosition(hex);
                    }
                });
            NotificationManager.Instance?.AddNotification(forecastNotice);
        }

        private static void Drop(ref Notification notice)
        {
            if (notice != null && NotificationManager.Instance != null)
            {
                NotificationManager.Instance.RemoveNotification(notice);
            }
            notice = null;
        }

        // ------------------------------------------------------------------------------------------------
        // Hexes
        // ------------------------------------------------------------------------------------------------

        /// <summary>No rocket on the hex: nothing is drilling there.</summary>
        private static bool Safe(AxialI hex)
        {
            if (!ClusterGrid.Instance.cellContents.TryGetValue(hex, out List<ClusterGridEntity> entities))
            {
                return true;
            }
            foreach (ClusterGridEntity entity in entities)
            {
                if (entity is Clustercraft)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>Empty and not next to an asteroid (the game's own rule for fields placed at run time).</summary>
        private static bool Free(AxialI hex) =>
            ClusterGrid.Instance.cellContents.TryGetValue(hex, out List<ClusterGridEntity> entities) && entities.Count == 0
            && ClusterGrid.Instance.GetVisibleEntityOfLayerAtAdjacentCell(hex, EntityLayer.Asteroid) == null;

        /// <summary>A free hex in the outer part of the starmap, drawn from the seed.</summary>
        private static bool Pick(int seed, int number, out AxialI hex)
        {
            int radius = ClusterGrid.Instance.numRings;
            List<AxialI> spots = new List<AxialI>();
            foreach (AxialI cell in AxialUtil.GetAllPointsWithinRadius(AxialI.ZERO, Math.Max(1, radius - 1)))
            {
                if (SpaceRules.AreaShare(ColonyStarmap.ToHex(cell), radius) >= OuterShare && Free(cell))
                {
                    spots.Add(cell);
                }
            }
            if (spots.Count == 0)
            {
                hex = AxialI.INVALID;
                return false;
            }
            hex = spots[Mathf.Min(spots.Count - 1, Mathf.FloorToInt(SpaceRules.Hash01(seed, number, 7004) * spots.Count))];
            return true;
        }
    }

    /// <summary>
    /// The comet schedule of one colony, on its SaveGame object: the next arrival (in cycles), how many came, when the one
    /// on the starmap leaves, and the hex picked for the next. Added when the first comet is scheduled; without the mod the
    /// game skips it.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    internal sealed class SpaceCometData : KMonoBehaviour
    {
        [Serialize] public float nextArrival = -1f;
        [Serialize] public float departure = -1f;
        [Serialize] public int count;
        [Serialize] public bool hasPending;
        [Serialize] public bool fillPending;
        [Serialize] public int pendingR;
        [Serialize] public int pendingQ;

        public AxialI Pending
        {
            get => new AxialI(pendingR, pendingQ);
            set
            {
                pendingR = value.r;
                pendingQ = value.q;
            }
        }
    }
}
