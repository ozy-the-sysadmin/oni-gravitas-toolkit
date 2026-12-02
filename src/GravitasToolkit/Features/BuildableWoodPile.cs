using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Lets the player build the Wood Pile (<see cref="WoodStorageConfig"/>), the Frosty Planet storage for Wood that
    /// the game only places in world generation: the def exists with <c>ShowInBuildMenu = false</c> and is in no
    /// research. This feature adds it to the Base menu, after the Storage Bin, researched with Refined Renovations
    /// (with the Fabricated Wood Maker). The building is the game's own, unchanged: 20 t of Wood, built from 400 kg
    /// of Wood.
    ///
    /// Saves: built Wood Piles are the game's prefab and stay, with or without the mod. With the option off at start-up
    /// nothing is added; turned off in game the def is hidden again and built ones keep working.
    /// The game registers the def only with Frosty Planet enabled, so nothing is added without it (the build menu
    /// would fail on an id with no def); in a save without Frosty Planet the build menu hides it like other DLC buildings.
    /// </summary>
    [FeatureInfo(FeatureCategory.Buildings, "building:WoodStorage", Tags = FeatureTags.AddsBuildings, Dlc = FeatureDlc.FrostyPlanet,
        IdeaBy = "DarkRoku12", IdeaMod = "Wood Pile Reconstructible")]
    internal sealed class BuildableWoodPile : Feature
    {
        private const string PlanCategory = "Base";
        private const string PlanNeighbour = "StorageLocker";
        private const string PlanSubcategoryFallback = "storage";

        private const string TechId = "RefinedObjects";
        private const string TechFallbackItem = "FabricatedWoodMaker";

        private static BuildableWoodPile instance;

        public BuildableWoodPile()
        {
            instance = this;
        }

        public override string Id => "BuildableWoodPile";

        public override bool IsWanted(Options options) => options.BuildableWoodPile;

        public override string[] ConflictingMods => new[] { "3535712801" };

        protected override void InstallPatches()
        {
            Prefix(AccessTools.Method(typeof(GeneratedBuildings), nameof(GeneratedBuildings.LoadGeneratedBuildings)),
                nameof(LoadGeneratedBuildings_Prefix), "GeneratedBuildings.LoadGeneratedBuildings");
            Postfix(AccessTools.Method(typeof(Db), nameof(Db.Initialize)),
                nameof(Db_Initialize_Postfix), "Db.Initialize");
            Postfix(AccessTools.Method(typeof(WoodStorageConfig), nameof(WoodStorageConfig.CreateBuildingDef)),
                nameof(CreateBuildingDef_Postfix), "WoodStorageConfig.CreateBuildingDef");
        }

        protected override void OnActiveChanged()
        {
            BuildingDef def = Assets.GetBuildingDef(WoodStorageConfig.ID);
            if (def != null)
            {
                def.ShowInBuildMenu = ShowInBuildMenu;
            }
        }

        /// <summary>Whether the menu entry and the research item were added at start-up (the option was on then).</summary>
        private static bool addedAtStart;

        private static bool ShowInBuildMenu => instance != null && instance.Active && addedAtStart;

        private static void CreateBuildingDef_Postfix(BuildingDef __result)
        {
            try
            {
                if (__result != null && ShowInBuildMenu)
                {
                    __result.ShowInBuildMenu = true;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("BuildableWoodPile.Def", e);
            }
        }

        private static void LoadGeneratedBuildings_Prefix()
        {
            try
            {
                if (instance == null || !instance.Active || !DlcManager.IsContentSubscribed(DlcManager.DLC2_ID))
                {
                    return;
                }
                addedAtStart = true;
                foreach (PlanScreen.PlanInfo info in TUNING.BUILDINGS.PLANORDER)
                {
                    if (info.buildingAndSubcategoryData.Exists(kv => kv.Key == WoodStorageConfig.ID))
                    {
                        return;
                    }
                }
                Dictionary<string, string> sorting = TUNING.BUILDINGS.PLANSUBCATEGORYSORTING;
                if (!sorting.TryGetValue(PlanNeighbour, out string subcategory))
                {
                    subcategory = PlanSubcategoryFallback;
                }
                if (!sorting.ContainsKey(WoodStorageConfig.ID))
                {
                    sorting.Add(WoodStorageConfig.ID, subcategory);
                }
                ModUtil.AddBuildingToPlanScreen(PlanCategory, WoodStorageConfig.ID, subcategory, PlanNeighbour);
            }
            catch (Exception e)
            {
                Log.WarnOnce("BuildableWoodPile.PlanScreen", e);
            }
        }

        private static void Db_Initialize_Postfix()
        {
            try
            {
                if (instance == null || !instance.Active || !DlcManager.IsContentSubscribed(DlcManager.DLC2_ID))
                {
                    return;
                }
                Tech tech = Db.Get().Techs.TryGet(TechId);
                if (tech == null)
                {
                    foreach (Tech candidate in Db.Get().Techs.resources)
                    {
                        if (candidate.unlockedItemIDs.Contains(TechFallbackItem))
                        {
                            tech = candidate;
                            break;
                        }
                    }
                }
                if (tech != null && !tech.unlockedItemIDs.Contains(WoodStorageConfig.ID))
                {
                    tech.unlockedItemIDs.Add(WoodStorageConfig.ID);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("BuildableWoodPile.Tech", e);
            }
        }
    }
}
