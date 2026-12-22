using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// "Eclipses and solar flares" (Spaced Out), for a colony with a star (SpaceColonyData):
    /// - eclipses: per planetoid, on a schedule that follows from the seed (shown in the planetoid's starmap panel); no
    ///   sunlight while one lasts, radiation stays. The game's own TimeOfDay.SetEclipse darkens every world, so the darkness
    ///   is a per-world factor here;
    /// - solar flares: a per-asteroid trait set in New colony; each flare multiplies light and radiation for a quarter cycle,
    ///   then repeats. Nothing breaks.
    /// Each has its own switch, read in SpaceColonyData.HasEclipses and FlareLevel, so every reader of the schedule follows it.
    /// Both start after the first rocket launch by default. Run-time factors on TimeOfDay.UpdateSunlightIntensity's
    /// per-world values only: nothing is written to the worlds or the save, and off they are all 1 within a frame.
    /// </summary>
    [FeatureInfo(FeatureCategory.WorldGeneration, "sprite:sun|sprite:overlay_radiation", Tags = FeatureTags.SavedWithColony | FeatureTags.AddsContent | FeatureTags.ChangesBalance,
        Dlc = FeatureDlc.SpacedOut, Summary = "Adds eclipses and solar flares to colonies with a sun.")]
    internal sealed class SkyEvents : Feature
    {
        private static SkyEvents instance;

        /// <summary>Per world id: light and radiation factors (1 = as generated), and what each world had at the last tick.</summary>
        private static float[] lightFactor = Array.Empty<float>();
        private static float[] radFactor = Array.Empty<float>();
        private static byte[] lastState = Array.Empty<byte>();
        /// <summary>The notices of events running now, per world id (eclipse, flare); they stay up while the event lasts.</summary>
        private static Notification[] eclipseNotice = Array.Empty<Notification>();
        private static Notification[] flareNotice = Array.Empty<Notification>();
        private static bool primed;

        private const byte StateEclipse = 1;
        private const byte StateFlare = 2;

        public SkyEvents()
        {
            instance = this;
        }

        public override string Id => "SkyEvents";

        public override bool IsWanted(Options options) => ExpandedStarmap.On(options) && options.SkyEvents;

        public static bool IsActive => instance != null && instance.Active;

        protected override void InstallPatches()
        {
            PrefabComponents.KeepOnSaveGame<SpaceColonyData>();
            Postfix(AccessTools.Method(typeof(TimeOfDay), nameof(TimeOfDay.UpdateSunlightIntensity)), nameof(UpdateSunlightIntensity_Postfix), "TimeOfDay.UpdateSunlightIntensity");
            Postfix(AccessTools.Method(typeof(TimeOfDay), nameof(TimeOfDay.UpdateVisuals)), nameof(UpdateVisuals_Postfix), "TimeOfDay.UpdateVisuals");
            Postfix(AccessTools.Method(typeof(SimpleInfoScreen), nameof(SimpleInfoScreen.RefreshWorldPanel)), nameof(RefreshWorldPanel_Postfix), "SimpleInfoScreen.RefreshWorldPanel");
            ForgetOnSceneLoad(Clear);
        }

        protected override void OnActiveChanged()
        {
            Refresh();
        }

        public override void OnOptionsChanged()
        {
            if (!Active)
            {
                return;
            }
            if (!Options.Instance.SkyEventsNotices)
            {
                DropNotices();
            }
            if (SpaceColonyData.Instance != null)
            {
                Tick(SpaceColonyData.Instance);
            }
        }

        private static void Clear()
        {
            lightFactor = Array.Empty<float>();
            radFactor = Array.Empty<float>();
            lastState = Array.Empty<byte>();
            DropNotices();
            primed = false;
        }

        private static void DropNotices()
        {
            for (int i = 0; i < eclipseNotice.Length; i++)
            {
                Drop(ref eclipseNotice[i]);
                Drop(ref flareNotice[i]);
            }
        }

        private static void Drop(ref Notification notice)
        {
            if (notice != null && NotificationManager.Instance != null)
            {
                NotificationManager.Instance.RemoveNotification(notice);
            }
            notice = null;
        }

        /// <summary>Recomputes the factors now, without notices (colony loaded, option toggled).</summary>
        public static void Refresh()
        {
            primed = false;
            SpaceColonyData data = SpaceColonyData.Instance;
            if (data != null)
            {
                Tick(data);
            }
            else
            {
                Clear();
            }
        }

        /// <summary>The light and radiation factors of a world now (1 when no event runs).</summary>
        public static void Factors(int worldId, out float light, out float rads)
        {
            light = worldId >= 0 && worldId < lightFactor.Length ? lightFactor[worldId] : 1f;
            rads = worldId >= 0 && worldId < radFactor.Length ? radFactor[worldId] : 1f;
        }

        /// <summary>Every 4 s (SpaceColonyData.Sim4000ms): the factors of every world; a notice when an event starts.</summary>
        public static void Tick(SpaceColonyData data)
        {
            if (ClusterManager.Instance == null || GameClock.Instance == null)
            {
                return;
            }
            List<WorldContainer> worlds = ClusterManager.Instance.WorldContainers;
            int size = 0;
            foreach (WorldContainer world in worlds)
            {
                size = Math.Max(size, world.id + 1);
            }
            if (lightFactor.Length < size)
            {
                Array.Resize(ref lightFactor, size);
                Array.Resize(ref radFactor, size);
                Array.Resize(ref lastState, size);
                Array.Resize(ref eclipseNotice, size);
                Array.Resize(ref flareNotice, size);
            }
            bool on = IsActive && data.HasStar && SpaceSun.IsActive;
            float now = GameClock.Instance.GetTimeInCycles();
            foreach (WorldContainer world in worlds)
            {
                int id = world.id;
                byte state = 0;
                float light = 1f;
                float rads = 1f;
                int entry = on ? data.Entry(id) : -1;
                if (entry >= 0)
                {
                    if (data.InEclipse(entry, now))
                    {
                        state = StateEclipse;
                        light = 0f;
                    }
                    if (data.InFlare(entry, now))
                    {
                        float boost = data.FlareBoost(entry);
                        state |= StateFlare;
                        rads = boost;
                        if (light > 0f)
                        {
                            light = boost;
                        }
                    }
                }
                byte before = lastState[id];
                lightFactor[id] = light;
                radFactor[id] = rads;
                lastState[id] = state;
                if (state != before)
                {
                    SpaceSun.RefreshLabel(world);
                    if ((state & StateEclipse) == 0)
                    {
                        Drop(ref eclipseNotice[id]);
                    }
                    if ((state & StateFlare) == 0)
                    {
                        Drop(ref flareNotice[id]);
                    }
                    if (primed)
                    {
                        Notify(world, data, entry, (state & StateEclipse) != 0 && (before & StateEclipse) == 0, (state & StateFlare) != 0 && (before & StateFlare) == 0);
                    }
                }
            }
            primed = true;
        }

        private static void Notify(WorldContainer world, SpaceColonyData data, int entry, bool eclipse, bool flare)
        {
            if ((!eclipse && !flare) || !Options.Instance.SkyEventsNotices || NotificationManager.Instance == null || Components.LiveMinionIdentities.GetWorldItems(world.id).Count == 0)
            {
                return;
            }
            string name = world.GetProperName();
            int id = world.id;
            if (eclipse)
            {
                string length = GameUtil.GetFormattedCycles(data.EclipseDuration * 600f);
                Drop(ref eclipseNotice[id]);
                eclipseNotice[id] = new Notification(string.Format(SpaceText.EclipseNotificationFormat, name), NotificationType.Neutral,
                    (list, d) => string.Format(SpaceText.EclipseNotificationTooltipFormat, name, length), expires: false);
                NotificationManager.Instance.AddNotification(eclipseNotice[id]);
            }
            if (flare)
            {
                float boost = data.FlareBoost(entry);
                string length = GameUtil.GetFormattedCycles(0.25f * 600f);
                Drop(ref flareNotice[id]);
                flareNotice[id] = new Notification(string.Format(SpaceText.FlareNotificationFormat, name), NotificationType.Neutral,
                    (list, d) => string.Format(SpaceText.FlareNotificationTooltipFormat, name, boost, length), expires: false);
                NotificationManager.Instance.AddNotification(flareNotice[id]);
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Patches
        // ------------------------------------------------------------------------------------------------

        private static void UpdateSunlightIntensity_Postfix()
        {
            float[] light = lightFactor;
            if (light.Length == 0 || !IsActive || ClusterManager.Instance == null)
            {
                return;
            }
            try
            {
                float[] rads = radFactor;
                List<WorldContainer> worlds = ClusterManager.Instance.WorldContainers;
                for (int i = 0; i < worlds.Count; i++)
                {
                    WorldContainer world = worlds[i];
                    int id = world.id;
                    if (id < light.Length)
                    {
                        world.currentSunlightIntensity *= light[id];
                        world.currentCosmicIntensity *= rads[id];
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Space.Sunlight", e);
            }
        }

        /// <summary>The sky tint (_TimeOfDay.y, the day curve) of the world being looked at follows its light factor.</summary>
        private static void UpdateVisuals_Postfix(TimeOfDay __instance)
        {
            if (lightFactor.Length == 0 || !IsActive || ClusterManager.Instance == null)
            {
                return;
            }
            int id = ClusterManager.Instance.activeWorldId;
            if (id < 0 || id >= lightFactor.Length || lightFactor[id] >= 1f)
            {
                return;
            }
            Vector4 value = Shader.GetGlobalVector("_TimeOfDay");
            value.y *= lightFactor[id];
            Shader.SetGlobalVector("_TimeOfDay", value);
        }

        /// <summary>Under the planetoid's light and radiation rows: its eclipse schedule and solar flares (always shown, no hover).</summary>
        private static void RefreshWorldPanel_Postfix(SimpleInfoScreen __instance)
        {
            try
            {
                SpaceColonyData data = SpaceColonyData.Instance;
                if (!IsActive || !SpaceSun.IsActive || data == null || !data.HasStar || __instance.surfaceConditionRows.Count < 2)
                {
                    return;
                }
                WorldContainer world = __instance.selectedTarget != null ? __instance.selectedTarget.GetComponent<WorldContainer>() : null;
                if (world == null)
                {
                    return;
                }
                int entry = data.Entry(world.id);
                if (entry < 0)
                {
                    return;
                }
                float now = GameClock.Instance.GetTimeInCycles();
                Factors(world.id, out float light, out float rads);
                if (light != 1f)
                {
                    Value(__instance.surfaceConditionRows[0]).SetText(light <= 0f ? (string)SpaceText.EclipseLabel : GameUtil.GetFormattedLux(Mathf.RoundToInt(world.sunlight * light)));
                }
                if (rads != 1f)
                {
                    Value(__instance.surfaceConditionRows[1]).SetText(GameUtil.GetFormattedRads(world.cosmicRadiation * rads));
                }
                string eclipseTip = string.Format(SpaceText.EclipseTooltipFormat, GameUtil.GetFormattedCycles(data.EclipseDuration * 600f));
                if (data.HasEclipses(entry))
                {
                    Row(__instance, "sun", SpaceText.InfoEclipses, string.Format(SpaceText.EveryFormat, data.EclipsePeriod(entry)), eclipseTip);
                    string next;
                    if (!data.HazardsStarted)
                    {
                        next = SpaceText.AfterFirstLaunch;
                    }
                    else if (data.InEclipse(entry, now))
                    {
                        next = SpaceText.EclipseNow;
                    }
                    else
                    {
                        float start = data.EclipseStartAtOrAfter(entry, now);
                        next = string.Format(SpaceText.EclipseInFormat, start - now, Mathf.FloorToInt(start) + 1);
                    }
                    Row(__instance, "sun", SpaceText.InfoNextEclipse, next, eclipseTip);
                }
                int level = data.FlareLevel(entry);
                if (level != SpaceRules.FlareNone)
                {
                    string value = data.InFlare(entry, now) && data.HazardsStarted
                        ? string.Format(SpaceText.FlareNowFormat, data.FlareBoost(entry))
                        : string.Format(SpaceText.FlaresEveryFormat, level == SpaceRules.FlareStrong ? (string)SpaceText.FlareStrong : (string)SpaceText.FlareMild, data.FlarePeriod(entry));
                    Row(__instance, "overlay_radiation", SpaceText.InfoFlares, value, level == SpaceRules.FlareStrong ? (string)SpaceText.FlareStrongHelp : (string)SpaceText.FlareMildHelp);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Space.InfoPanel", e);
            }
        }

        private static LocText Value(GameObject row) => row.GetComponent<HierarchyReferences>().GetReference<LocText>("ValueLabel");

        /// <summary>A row like the game's light row; kept in surfaceConditionRows so the next refresh removes it with them.</summary>
        internal static GameObject Row(SimpleInfoScreen screen, string icon, string name, string value, string tooltip)
        {
            GameObject row = Util.KInstantiateUI(screen.iconLabelRow, screen.worldTraitsPanel.Content.gameObject, force_active: true);
            HierarchyReferences refs = row.GetComponent<HierarchyReferences>();
            refs.GetReference<Image>("Icon").sprite = Assets.GetSprite(icon);
            refs.GetReference<LocText>("NameLabel").SetText(name);
            LocText valueLabel = refs.GetReference<LocText>("ValueLabel");
            valueLabel.SetText(value);
            valueLabel.alignment = TextAlignmentOptions.MidlineRight;
            row.AddOrGet<ToolTip>().SetSimpleTooltip(tooltip);
            screen.surfaceConditionRows.Add(row);
            return row;
        }
    }
}
