using System;
using GravitasToolkit.Core;
using HarmonyLib;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// "Sky variety and new fields" (Spaced Out), for colonies with a sun:
    /// - New colony's Space sheet gets a Sky variety row (Vanilla / Varied / Wild, <see cref="SkyVariety"/>);
    /// - the new fields (<see cref="SpaceFieldsConfig"/>, registered whatever this option) are placed by it;
    /// - gas anomalies refill three times as fast while a comet is on the starmap or the nearest planetoid is in eclipse
    ///   (prefix on HarvestablePOIStates.Instance.RechargePOI, called once per field per cycle).
    /// Off: no row, the sky is Vanilla for new colonies; fields already on a starmap stay and refill at their own pace.
    /// </summary>
    [FeatureInfo(FeatureCategory.WorldGeneration, "sprite:ic_artifacts|sprite:sun", Tags = FeatureTags.AddsContent | FeatureTags.ChangesBalance,
        Dlc = FeatureDlc.SpacedOut, Summary = "Sky variety in New colony's Space sheet: rare vanilla fields, small slow fields of lime, fossil, peat and abyssalite, gas anomalies.")]
    internal sealed class SpaceFields : Feature
    {
        private const float GasBoost = 3f;

        private static SpaceFields instance;

        public SpaceFields()
        {
            instance = this;
        }

        public override string Id => "SpaceFields";

        public override bool IsWanted(Options options) => ExpandedStarmap.On(options) && options.SpaceFields;

        public static bool IsActive => instance != null && instance.Active;

        protected override void InstallPatches()
        {
            Prefix(AccessTools.Method(typeof(HarvestablePOIStates.Instance), nameof(HarvestablePOIStates.Instance.RechargePOI)), nameof(RechargePOI_Prefix), "HarvestablePOIStates.Instance.RechargePOI");
        }

        private static void RechargePOI_Prefix(HarvestablePOIStates.Instance __instance, ref float dt)
        {
            if (!IsActive)
            {
                return;
            }
            try
            {
                SpaceFieldsConfig.Field field = __instance.configuration != null ? SpaceFieldsConfig.Find(__instance.configuration.typeId) : null;
                if (field == null || field.Kind != SpaceFieldsConfig.Kind.Gas)
                {
                    return;
                }
                ClusterGridEntity entity = __instance.GetComponent<ClusterGridEntity>();
                if (SpaceComet.Present || (entity != null && NearestInEclipse(entity.Location)))
                {
                    dt *= GasBoost;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Space.GasAnomaly", e);
            }
        }

        /// <summary>The planetoid nearest the hex is in eclipse now.</summary>
        private static bool NearestInEclipse(AxialI hex)
        {
            SpaceColonyData data = SpaceColonyData.Instance;
            if (data == null || !SkyEvents.IsActive || ClusterManager.Instance == null)
            {
                return false;
            }
            WorldContainer nearest = null;
            int best = int.MaxValue;
            foreach (WorldContainer world in ClusterManager.Instance.WorldContainers)
            {
                AsteroidGridEntity asteroid = world.IsModuleInterior ? null : world.GetComponent<AsteroidGridEntity>();
                if (asteroid == null)
                {
                    continue;
                }
                int distance = AxialUtil.GetDistance(asteroid.Location, hex);
                if (distance < best)
                {
                    best = distance;
                    nearest = world;
                }
            }
            return nearest != null && data.InEclipse(data.Entry(nearest.id), GameClock.Instance.GetTimeInCycles());
        }
    }
}
