using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;
using TUNING;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Lets the player build natural backwall: the background rock the game already has (it can be
    /// dug, plants can grow on it, it seals a room from space), but which in the base game only comes
    /// from world generation.
    ///
    /// The backwall is not an object: it is per-cell data in the simulation (element, mass,
    /// temperature), read through BackwallManager and written with SimMessages.SetBackwallData, the
    /// call the sandbox brush uses. So the buildable thing is only a construction order. Duplicants
    /// deliver the chosen solid material and build it like any wall; the moment it is finished it
    /// writes that material into the cell's backwall and removes itself. What remains is ordinary
    /// natural backwall, drawn with the material's own terrain texture.
    ///
    /// Saves: finished backwall is the game's own data and stays if the mod is removed. Only orders
    /// not yet built carry the mod's building id; without the mod the game skips them on load.
    /// With the option off the building stays registered but hidden (no menu entry, no research item),
    /// so existing orders still load and finish; a colony without any sees nothing of it.
    /// </summary>
    [FeatureInfo(FeatureCategory.Buildings, "sprite:icon_category_base", Tags = FeatureTags.AddsBuildings, IdeaBy = "Bossie5000", IdeaMod = "Natural Backwall")]
    internal sealed class BuildableBackwall : Feature
    {
        private static LocString NameText = "Natural Backwall";
        private static LocString DescText = "Fills the background of a cell with the chosen material, like the rock left behind by nature.";
        private static LocString EffectText = "Becomes natural backwall when built: it can be dug out again, and some plants grow on it.";

        private static BuildableBackwall instance;

        public BuildableBackwall()
        {
            instance = this;
        }

        public override string Id => "BuildableBackwall";

        public override string[] ConflictingMods => new[] { "NaturalBackwallPlacer" };

        public override bool IsWanted(Options options) => options.BuildableBackwall;

        /// <summary>Called by the config before the game reads the building's names. Whatever the option: orders may exist.</summary>
        internal static void AddStrings()
        {
            string key = "STRINGS.BUILDINGS.PREFABS." + NaturalBackwallConfig.ID.ToUpperInvariant();
            Strings.Add(key + ".NAME", NameText);
            Strings.Add(key + ".DESC", DescText);
            Strings.Add(key + ".EFFECT", EffectText);
        }

        protected override void InstallPatches()
        {
            Prefix(AccessTools.Method(typeof(GeneratedBuildings), nameof(GeneratedBuildings.LoadGeneratedBuildings)),
                nameof(LoadGeneratedBuildings_Prefix), "GeneratedBuildings.LoadGeneratedBuildings");
            Postfix(AccessTools.Method(typeof(Db), nameof(Db.Initialize)),
                nameof(Db_Initialize_Postfix), "Db.Initialize");

            // Its own icon instead of Drywall's. Every building icon (build menu, search, research
            // tree, codex, details-screen header) comes from BuildingDef.GetUISprite; lookups by
            // prefab or tag go through Def.GetUISprite, which reads the anim file directly.
            Prefix(AccessTools.Method(typeof(BuildingDef), nameof(BuildingDef.GetUISprite), new[] { typeof(string), typeof(bool) }),
                nameof(BuildingDef_GetUISprite_Prefix), "BuildingDef.GetUISprite");
            Postfix(AccessTools.Method(typeof(Def), nameof(Def.GetUISprite), new[] { typeof(object), typeof(string), typeof(bool) }),
                nameof(Def_GetUISprite_Postfix), "Def.GetUISprite");
        }

        protected override void OnActiveChanged()
        {
            BuildingDef def = Assets.GetBuildingDef(NaturalBackwallConfig.ID);
            if (def != null)
            {
                def.ShowInBuildMenu = ShowInBuildMenu;
            }
        }

        /// <summary>Whether the menu entry and the research item were added at start-up (the option was on then).</summary>
        private static bool addedAtStart;

        /// <summary>Read by the building config when the game registers it.</summary>
        internal static bool ShowInBuildMenu => instance != null && instance.Active && addedAtStart;

        private static void LoadGeneratedBuildings_Prefix()
        {
            try
            {
                if (instance == null || !instance.Active)
                {
                    return;
                }
                addedAtStart = true;
                // In the Base menu, right after Drywall and in its subcategory. The build menu toggle
                // looks the subcategory up in PLANSUBCATEGORYSORTING and warns when a building is missing.
                Dictionary<string, string> sorting = TUNING.BUILDINGS.PLANSUBCATEGORYSORTING;
                if (!sorting.TryGetValue(ExteriorWallConfig.ID, out string subcategory))
                {
                    subcategory = "tiles";
                }
                if (!sorting.ContainsKey(NaturalBackwallConfig.ID))
                {
                    sorting.Add(NaturalBackwallConfig.ID, subcategory);
                }
                ModUtil.AddBuildingToPlanScreen("Base", NaturalBackwallConfig.ID, subcategory, ExteriorWallConfig.ID);
            }
            catch (Exception e)
            {
                Log.WarnOnce("BuildableBackwall.PlanScreen", e);
            }
        }

        // The icon patches work whether or not the option is on: unbuilt orders from an earlier
        // session can exist with the option off, and they should still show their own icon.
        private static bool BuildingDef_GetUISprite_Prefix(BuildingDef __instance, string animName, bool centered, ref Sprite __result)
        {
            try
            {
                if (__instance.PrefabID != NaturalBackwallConfig.ID || animName != "ui")
                {
                    return true;
                }
                Sprite sprite = BuildableBackwallIcon.Get(centered);
                if (sprite == null)
                {
                    return true;
                }
                __result = sprite;
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("BuildableBackwall.IconDef", e);
                return true;
            }
        }

        private static readonly Tag CompleteTag = new Tag(NaturalBackwallConfig.ID);
        private static readonly Tag UnderConstructionTag = new Tag(NaturalBackwallConfig.ID + "UnderConstruction");
        private static readonly Tag PreviewTag = new Tag(NaturalBackwallConfig.ID + "Preview");

        private static void Def_GetUISprite_Postfix(object item, string animName, bool centered, ref global::Tuple<Sprite, Color> __result)
        {
            try
            {
                if (!(item is GameObject go) || animName != "ui")
                {
                    return;
                }
                KPrefabID id = go.GetComponent<KPrefabID>();
                if (id == null)
                {
                    return;
                }
                Tag tag = id.PrefabTag;
                if (tag != CompleteTag && tag != UnderConstructionTag && tag != PreviewTag)
                {
                    return;
                }
                Sprite sprite = BuildableBackwallIcon.Get(centered);
                if (sprite != null)
                {
                    __result = new global::Tuple<Sprite, Color>(sprite, Color.white);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("BuildableBackwall.IconPrefab", e);
            }
        }

        private static void Db_Initialize_Postfix()
        {
            try
            {
                if (instance == null || !instance.Active)
                {
                    return;
                }
                // Researched together with Drywall, whichever tech that is in the current tech tree.
                foreach (Tech tech in Db.Get().Techs.resources)
                {
                    if (tech.unlockedItemIDs.Contains(ExteriorWallConfig.ID))
                    {
                        if (!tech.unlockedItemIDs.Contains(NaturalBackwallConfig.ID))
                        {
                            tech.unlockedItemIDs.Add(NaturalBackwallConfig.ID);
                        }
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("BuildableBackwall.Tech", e);
            }
        }
    }

    /// <summary>The construction order for natural backwall. Found by the game like any building config.</summary>
    public sealed class NaturalBackwallConfig : IBuildingConfig
    {
        /// <summary>Saved in construction orders: never rename.</summary>
        public const string ID = "GravitasToolkit_NaturalBackwall";

        /// <summary>
        /// Registered whatever the option, so orders a colony already has still load and finish. Off at start-up it is
        /// only hidden: not in the build menu, the research tree or the codex (all three list only shown buildings).
        /// </summary>
        public override BuildingDef CreateBuildingDef()
        {
            BuildableBackwall.AddStrings();
            // Modelled on Drywall: a background building that needs no floor. The wall animation is
            // only seen while the order is waiting to be built.
            BuildingDef def = BuildingTemplates.CreateBuildingDef(ID, 1, 1, "walls_kanim", 30, 3f,
                TUNING.BUILDINGS.CONSTRUCTION_MASS_KG.TIER2, MATERIALS.ANY_BUILDABLE, 1600f, BuildLocationRule.Anywhere,
                TUNING.BUILDINGS.DECOR.NONE, NOISE_POLLUTION.NONE);
            def.Entombable = false;
            def.Floodable = false;
            def.Overheatable = false;
            def.AudioCategory = "Metal";
            def.AudioSize = "small";
            def.BaseTimeUntilRepair = -1f;
            def.DefaultAnimState = "off";
            def.ObjectLayer = ObjectLayer.Backwall;
            def.SceneLayer = Grid.SceneLayer.Backwall;
            def.ShowInBuildMenu = BuildableBackwall.ShowInBuildMenu;
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            GeneratedBuildings.MakeBuildingAlwaysOperational(go);
            BuildingConfigManager.Instance.IgnoreDefaultKComponent(typeof(RequiresFoundation), prefab_tag);
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<NaturalBackwallBuilder>();
        }
    }

    /// <summary>On the finished building: turns it into natural backwall and removes it.</summary>
    [SkipSaveFileSerialization]
    public sealed class NaturalBackwallBuilder : KMonoBehaviour
    {
        protected override void OnSpawn()
        {
            base.OnSpawn();
            try
            {
                int cell = Grid.PosToCell(this);
                PrimaryElement material = GetComponent<PrimaryElement>();
                if (Grid.IsValidCell(cell) && material != null && material.Element != null && material.Element.IsSolid)
                {
                    if (BackwallManager.HasBackwall(cell))
                    {
                        // Already backed by something: give the material back rather than overwrite it.
                        material.Element.substance.SpawnResource(Grid.CellToPosCCC(cell, Grid.SceneLayer.Ore),
                            material.Mass, material.Temperature, material.DiseaseIdx, material.DiseaseCount);
                    }
                    else
                    {
                        SimMessages.SetBackwallData(cell, material.Element.idx, material.Mass, material.Temperature);
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("BuildableBackwall.Builder", e);
            }
            Util.KDestroyGameObject(gameObject);
        }
    }
}
