using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using GravitasToolkit.Features.NewColony;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// "The sun" (Spaced Out): New colony's Space sheet offers a star for the starmap's centre hex. With one, every asteroid
    /// is placed by its climate (hottest nearest) and takes its light and radiation from its distance, written into the
    /// world at generation (SpaceRules; New colony carries it out). In game, for a colony with a star (SpaceColonyData):
    /// - the sun stands on hex (0,0) (<see cref="SunEntity"/>, never saved), revealed from the start;
    /// - rockets path around it and cannot target it (ClusterGrid.HasVisibleAsteroidAtCell, ClusterGrid.GetPath);
    /// - each planetoid's starmap label carries its light and radiation on a second line, also zoomed out.
    /// Off: no sun, labels as the game's; the worlds keep their generated light. documentation/space.md.
    /// </summary>
    [FeatureInfo(FeatureCategory.WorldGeneration, "sprite:sun|sprite:overlay_lights", Tags = FeatureTags.SavedWithColony | FeatureTags.AddsContent | FeatureTags.ChangesBalance,
        Dlc = FeatureDlc.SpacedOut, Summary = "Puts a star at the centre of the starmap, chosen in New colony.")]
    internal sealed class SpaceSun : Feature
    {
        private const string LineName = "GravitasToolkitLight";
        private static readonly Color Warm = new Color(1f, 0.86f, 0.45f);
        private static readonly Color Plain = new Color(0.92f, 0.92f, 0.92f);
        private static readonly Color Dim = new Color(0.62f, 0.66f, 0.78f);

        private static SpaceSun instance;
        private static SunEntity sun;

        /// <summary>The sun stands in this colony: rockets avoid its hex.</summary>
        private static bool sunUp;

        public SpaceSun()
        {
            instance = this;
        }

        public override string Id => "SpaceSun";

        public override bool IsWanted(Options options) => ExpandedStarmap.On(options) && options.SpaceSun;

        public static bool IsActive => instance != null && instance.Active;

        /// <summary>New colony offers the Space sheet.</summary>
        public static bool Offered => IsActive && DlcManager.FeatureClusterSpaceEnabled();

        /// <summary>The setup has a star and the feature is on: placement and light follow the sun.</summary>
        public static bool InSetup(ColonySetup setup) => Offered && setup?.Space != null && setup.Space.HasStar;

        /// <summary>The loaded colony has a star and the feature is on.</summary>
        public static bool InColony => IsActive && SpaceColonyData.Instance != null && SpaceColonyData.Instance.HasStar;

        protected override void InstallPatches()
        {
            PrefabComponents.KeepOnSaveGame<SpaceColonyData>();
            Postfix(AccessTools.Method(typeof(ClusterGrid), nameof(ClusterGrid.HasVisibleAsteroidAtCell)), nameof(HasVisibleAsteroidAtCell_Postfix), "ClusterGrid.HasVisibleAsteroidAtCell");
            Prefix(AccessTools.Method(typeof(ClusterGrid), nameof(ClusterGrid.GetPath),
                new[] { typeof(AxialI), typeof(AxialI), typeof(ClusterDestinationSelector), typeof(string).MakeByRefType(), typeof(bool) }),
                nameof(GetPath_Prefix), "ClusterGrid.GetPath");
            Postfix(AccessTools.Method(typeof(ClusterNameDisplayScreen), nameof(ClusterNameDisplayScreen.UpdateName)), nameof(UpdateName_Postfix), "ClusterNameDisplayScreen.UpdateName");
            Postfix(AccessTools.Method(typeof(ClusterMapScreen), nameof(ClusterMapScreen.GetGridEntityNameTarget)), nameof(GetGridEntityNameTarget_Postfix), "ClusterMapScreen.GetGridEntityNameTarget");
            Postfix(AccessTools.Method(typeof(Game), nameof(Game.OnSpawn)), nameof(Game_OnSpawn_Postfix), "Game.OnSpawn");
            Postfix(AccessTools.Method(typeof(ClusterMapScreen), "OnShow"), nameof(ClusterMapScreen_OnShow_Postfix), "ClusterMapScreen.OnShow");
            ForgetOnSceneLoad(() =>
            {
                sun = null;
                sunUp = false;
                centred = false;
                SpaceColonyData.Forget();
            });
        }

        protected override void OnActiveChanged()
        {
            Refresh();
            RefreshLabels();
        }

        // ------------------------------------------------------------------------------------------------
        // The sun
        // ------------------------------------------------------------------------------------------------

        /// <summary>Puts the sun up or takes it down to match the option and the colony.</summary>
        public static void Refresh()
        {
            bool want = InColony && ClusterGrid.Instance != null;
            sunUp = want;
            if (!want)
            {
                if (sun != null)
                {
                    StarmapEntities.Destroy(sun);
                    sun = null;
                }
                return;
            }
            StarClass star = SpaceColonyData.Instance.Star;
            if (sun == null)
            {
                GameObject go = new GameObject("GravitasToolkitSunEntity");
                go.SetActive(false);
                go.AddComponent<KPrefabID>().PrefabTag = new Tag("GravitasToolkitSun");
                // Named on the starmap's hover, but not selectable: it has no details to show.
                go.AddComponent<KSelectable>().IsSelectable = false;
                sun = go.AddComponent<SunEntity>();
                sun.Star = star;
                go.SetActive(true);
            }
            sun.Star = star;
            // Telescopes would otherwise aim at the hidden centre hex; revealing it is harmless without the mod.
            ClusterGridEntity start = ClusterManager.Instance?.GetStartWorld()?.GetComponent<ClusterGridEntity>();
            ClusterFogOfWarManager.Instance fow = ClusterGrid.Instance.GetFOWManager();
            fow?.RevealLocation(AxialI.ZERO, 0, 0);
            // The game reveals the start's neighbours at generation; done again here for colonies made before this fix.
            if (start != null)
            {
                fow?.RevealLocation(start.Location, 1);
            }
        }

        /// <summary>The starmap was centred on the Duplicants' asteroid since the colony loaded.</summary>
        private static bool centred;

        /// <summary>
        /// The game opens the starmap on its centre hex, where the base game puts the start; with a sun there, the first
        /// opening after a load is centred on the asteroid being viewed instead.
        /// </summary>
        private static void ClusterMapScreen_OnShow_Postfix(ClusterMapScreen __instance, bool show)
        {
            try
            {
                if (!show || centred || !sunUp || __instance.mapScrollRect == null)
                {
                    return;
                }
                ClusterGridEntity world = ClusterManager.Instance?.activeWorld?.GetComponent<ClusterGridEntity>();
                if (world == null)
                {
                    return;
                }
                centred = true;
                Vector3 at = AxialUtil.AxialToWorld(world.Location.r, world.Location.q);
                RectTransform content = __instance.mapScrollRect.content;
                content.localPosition = new Vector3(-at.x * content.localScale.x, -at.y * content.localScale.y, content.localPosition.z);
            }
            catch (Exception e)
            {
                Log.WarnOnce("Space.StarmapCentre", e);
            }
        }

        private static void Game_OnSpawn_Postfix()
        {
            try
            {
                Refresh();
            }
            catch (Exception e)
            {
                Log.WarnOnce("Space.GameSpawn", e);
            }
        }

        private static void HasVisibleAsteroidAtCell_Postfix(AxialI cell, ref bool __result)
        {
            if (sunUp && !__result && cell == AxialI.ZERO)
            {
                __result = true;
            }
        }

        private static bool GetPath_Prefix(AxialI end, ref string fail_reason, ref List<AxialI> __result)
        {
            if (!sunUp || end != AxialI.ZERO)
            {
                return true;
            }
            fail_reason = SpaceText.SunPathBlocked;
            __result = null;
            return false;
        }

        // ------------------------------------------------------------------------------------------------
        // Starmap labels: a second line with light and radiation, kept when zoomed out
        // ------------------------------------------------------------------------------------------------

        private static void GetGridEntityNameTarget_Postfix(ClusterMapScreen __instance, ClusterGridEntity entity, ref Transform __result)
        {
            try
            {
                if (__result == null && sunUp && entity is AsteroidGridEntity && __instance.m_gridEntityVis.TryGetValue(entity, out ClusterMapVisualizer vis))
                {
                    __result = vis.nameTarget;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Space.NameTarget", e);
            }
        }

        public static void RefreshLabels()
        {
            ClusterNameDisplayScreen screen = ClusterNameDisplayScreen.Instance;
            if (screen == null || ClusterManager.Instance == null)
            {
                return;
            }
            foreach (WorldContainer world in ClusterManager.Instance.WorldContainers)
            {
                AsteroidGridEntity asteroid = world.GetComponent<AsteroidGridEntity>();
                if (asteroid != null && !world.IsModuleInterior)
                {
                    screen.UpdateName(asteroid);
                }
            }
        }

        public static void RefreshLabel(WorldContainer world)
        {
            AsteroidGridEntity asteroid = world != null ? world.GetComponent<AsteroidGridEntity>() : null;
            if (asteroid != null && ClusterNameDisplayScreen.Instance != null)
            {
                ClusterNameDisplayScreen.Instance.UpdateName(asteroid);
            }
        }

        private static void UpdateName_Postfix(ClusterNameDisplayScreen __instance, ClusterGridEntity representedObject)
        {
            try
            {
                if (!(representedObject is AsteroidGridEntity))
                {
                    return;
                }
                ClusterNameDisplayScreen.Entry entry = __instance.GetEntry(representedObject);
                if (entry?.display_go == null)
                {
                    return;
                }
                Transform line = LineParent(entry.display_go.transform)?.Find(LineName);
                WorldContainer world = representedObject.GetComponent<WorldContainer>();
                if (!InColony || world == null)
                {
                    if (line != null)
                    {
                        line.gameObject.SetActive(false);
                    }
                    return;
                }
                if (line == null)
                {
                    line = MakeLine(entry.display_go.transform);
                    if (line == null)
                    {
                        return;
                    }
                }
                line.gameObject.SetActive(true);
                WriteSky(world, line.Find("Lux").GetComponent<LocText>(), line.Find("Rads").GetComponent<LocText>());
            }
            catch (Exception e)
            {
                Log.WarnOnce("Space.Label", e);
            }
        }

        /// <summary>The asteroid's light and radiation now, as its label on the starmap says them.</summary>
        internal static void WriteSky(WorldContainer world, LocText lux, LocText rads)
        {
            SkyEvents.Factors(world.id, out float lightFactor, out float radFactor);
            if (lightFactor <= 0f)
            {
                lux.text = SpaceText.EclipseLabel;
                lux.color = Dim;
            }
            else
            {
                lux.text = string.Format(SpaceText.LuxShortFormat, SpaceArt.Short(world.sunlight * lightFactor));
                lux.color = lightFactor > 1.001f ? Warm : Plain;
            }
            rads.text = string.Format(SpaceText.RadsShortFormat, SpaceArt.Short(world.cosmicRadiation * radFactor));
            rads.color = radFactor > 1.001f ? Warm : Plain;
        }

        /// <summary>The name text the line hangs under, so it follows the name wherever the label's layout puts it (the
        /// "Name" row is shorter than its text).</summary>
        private static RectTransform LineParent(Transform root)
        {
            LocText name = root.GetComponentInChildren<LocText>(true);
            return name != null ? name.rectTransform : null;
        }

        /// <summary>The line under the name: light icon and value, radiation icon and value; it does not take part in the label's layout.</summary>
        private static Transform MakeLine(Transform root)
        {
            LocText name = root.GetComponentInChildren<LocText>(true);
            RectTransform parent = LineParent(root);
            if (name == null || parent == null)
            {
                return null;
            }
            GameObject go = new GameObject(LineName, typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            go.AddComponent<LayoutElement>().ignoreLayout = true;
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(320f, 30f);
            rt.anchoredPosition = Vector2.zero;
            HorizontalLayoutGroup row = go.AddComponent<HorizontalLayoutGroup>();
            row.childAlignment = TextAnchor.MiddleCenter;
            row.spacing = 3f;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;
            row.childControlWidth = true;
            row.childControlHeight = true;
            Part(rt, name, Assets.GetSprite("overlay_lights"), "Lux");
            GameObject gap = new GameObject("Gap", typeof(RectTransform), typeof(LayoutElement));
            gap.transform.SetParent(rt, false);
            gap.GetComponent<LayoutElement>().preferredWidth = 8f;
            Part(rt, name, Assets.GetSprite("overlay_radiation"), "Rads");
            return rt;
        }

        private static void Part(Transform parent, LocText like, Sprite icon, string name)
        {
            GameObject iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            iconGo.transform.SetParent(parent, false);
            Image image = iconGo.GetComponent<Image>();
            image.sprite = icon;
            image.preserveAspect = true;
            image.raycastTarget = false;
            LayoutElement element = iconGo.GetComponent<LayoutElement>();
            element.preferredWidth = 26f;
            element.preferredHeight = 26f;
            LocText text = UnityEngine.Object.Instantiate(like, parent, false);
            text.name = name;
            foreach (Transform child in text.transform)
            {
                UnityEngine.Object.Destroy(child.gameObject);
            }
            text.key = "";
            ContentSizeFitter fitter = text.GetComponent<ContentSizeFitter>();
            if (fitter != null)
            {
                UnityEngine.Object.DestroyImmediate(fitter);
            }
            text.fontSize = like.fontSize;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.raycastTarget = false;
            text.gameObject.AddComponent<LayoutElement>().preferredHeight = 26f;
        }
    }
}
