using System;
using GravitasToolkit.Core;
using HarmonyLib;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// "Telescope forecasts" (Spaced Out), for colonies with a sun. While the colony has a built telescope (either kind):
    /// - a comet is announced 10 cycles ahead instead of 2 (<see cref="SpaceComet"/>);
    /// - each planetoid's panel adds the two eclipses after the next one, and the next solar flare.
    /// Telescopes are counted on their workable's spawn and clean-up (ClusterTelescope.ClusterTelescopeWorkable), no scan.
    /// Lead times on schedules that already exist: nothing is saved or changed. Off: as without a telescope.
    /// </summary>
    [FeatureInfo(FeatureCategory.WorldGeneration, "building:ClusterTelescope", Dlc = FeatureDlc.SpacedOut,
        Summary = "Colonies with a sun: a telescope forecasts comets 10 cycles ahead and shows the coming eclipses and the next solar flare.")]
    internal sealed class SpaceForecasts : Feature
    {
        public const float LeadWithout = 2f;
        public const float LeadWith = 10f;

        private static SpaceForecasts instance;
        private static int telescopes;

        public SpaceForecasts()
        {
            instance = this;
        }

        public override string Id => "SpaceForecasts";

        public override bool IsWanted(Options options) => ExpandedStarmap.On(options) && options.SpaceForecasts;

        public static bool IsActive => instance != null && instance.Active;

        /// <summary>The colony has a built telescope and the feature is on.</summary>
        public static bool HasTelescope => IsActive && telescopes > 0;

        /// <summary>Cycles of warning before a comet arrives.</summary>
        public static float CometLead => HasTelescope ? LeadWith : LeadWithout;

        protected override void InstallPatches()
        {
            Type workable = typeof(ClusterTelescope.ClusterTelescopeWorkable);
            Postfix(AccessTools.Method(workable, "OnSpawn"), nameof(Telescope_OnSpawn_Postfix), "ClusterTelescope.ClusterTelescopeWorkable.OnSpawn");
            Postfix(AccessTools.Method(workable, "OnCleanUp"), nameof(Telescope_OnCleanUp_Postfix), "ClusterTelescope.ClusterTelescopeWorkable.OnCleanUp");
            Postfix(AccessTools.Method(typeof(SimpleInfoScreen), nameof(SimpleInfoScreen.RefreshWorldPanel)), nameof(RefreshWorldPanel_Postfix), "SimpleInfoScreen.RefreshWorldPanel");
            ForgetOnSceneLoad(() => telescopes = 0);
        }

        private static void Telescope_OnSpawn_Postfix() => telescopes++;

        private static void Telescope_OnCleanUp_Postfix() => telescopes = Math.Max(0, telescopes - 1);

        /// <summary>After the sky events' rows (registered later): the later eclipses and the next flare.</summary>
        private static void RefreshWorldPanel_Postfix(SimpleInfoScreen __instance)
        {
            try
            {
                SpaceColonyData data = SpaceColonyData.Instance;
                if (!HasTelescope || !SkyEvents.IsActive || !SpaceSun.InColony || !data.HazardsStarted)
                {
                    return;
                }
                WorldContainer world = __instance.selectedTarget != null ? __instance.selectedTarget.GetComponent<WorldContainer>() : null;
                int entry = world != null ? data.Entry(world.id) : -1;
                if (entry < 0)
                {
                    return;
                }
                float now = GameClock.Instance.GetTimeInCycles();
                if (data.HasEclipses(entry))
                {
                    float next = data.EclipseStartAtOrAfter(entry, now);
                    if (next >= 0f)
                    {
                        float period = data.EclipsePeriod(entry);
                        GameObject row = SkyEvents.Row(__instance, "sun", SpaceFieldsText.InfoLaterEclipses,
                            string.Format(SpaceFieldsText.LaterEclipsesFormat, next + period - now, next + 2f * period - now), SpaceFieldsText.TelescopeTooltip);
                        if (data.FlareLevel(entry) != SpaceRules.FlareNone)
                        {
                            // Under the next eclipse, above the solar flares row.
                            row.transform.SetSiblingIndex(row.transform.GetSiblingIndex() - 1);
                        }
                    }
                }
                float flare = data.FlareStartAtOrAfter(entry, now);
                if (flare > now)
                {
                    SkyEvents.Row(__instance, "overlay_radiation", SpaceFieldsText.InfoNextFlare, string.Format(SpaceFieldsText.NextFlareFormat, Mathf.Max(0f, flare - now)),
                        SpaceFieldsText.TelescopeTooltip);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Space.Forecasts", e);
            }
        }
    }
}
