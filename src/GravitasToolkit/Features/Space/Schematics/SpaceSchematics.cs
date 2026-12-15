using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using HarmonyLib;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// "Recovered schematics" (Spaced Out, colonies with Space discoveries): six of the eleven Gravitas buildings and
    /// rocket parts (<see cref="SchematicPool"/>) are hidden in anomalies and derelicts, drawn once per colony. Claiming such
    /// a find unlocks its building at once, without a restart; a schematic already known gives data banks instead.
    /// - Find only: the defs are in no research (TechItems then has no item for them), and while not found they are
    ///   hidden from the build menu and the rocket module list; found ones count as researched.
    /// - The buildings (<see cref="SchematicBuildings"/>) and rocket parts (<see cref="RocketParts"/>) are registered at
    ///   every start; the menu entries only when the option is on at start (a restart to turn it on).
    /// - Saved: <see cref="SpaceSchematicsData"/> on the SaveGame object. Rocket parts are saved as the game's modules
    ///   (no crew trapped without the mod).
    /// Off: no new schematics; found ones stay buildable and built ones keep working. Without the mod the buildings are
    /// gone with their materials; the rocket parts load as the game's Drillcone, Solar Panel Module and Spacefarer
    /// Module. documentation/space.md.
    /// </summary>
    [FeatureInfo(FeatureCategory.Buildings, "building:" + SchematicPool.Habitat + "|building:HabitatModuleMedium",
        Tags = FeatureTags.AddsBuildings | FeatureTags.SavedWithColony, Dlc = FeatureDlc.SpacedOut,
        Summary = "Derelicts in space hold Gravitas schematics: buildings and rocket parts found nowhere else.")]
    internal sealed class SpaceSchematics : Feature
    {
        private static SpaceSchematics instance;

        private static readonly AccessTools.FieldRef<PlanBuildingToggle, BuildingDef> toggleDef =
            AccessTools.FieldRefAccess<PlanBuildingToggle, BuildingDef>("def");
        private static readonly AccessTools.FieldRef<PlanBuildingToggle, bool> toggleResearched =
            AccessTools.FieldRefAccess<PlanBuildingToggle, bool>("researchComplete");

        public SpaceSchematics()
        {
            instance = this;
        }

        public override string Id => "SpaceSchematics";

        public override bool IsWanted(Options options) => ExpandedStarmap.On(options) && options.SpaceSchematics;

        private static bool IsActive => instance != null && instance.Active;

        /// <summary>Schematics are on (for the discovery log's count).</summary>
        internal static bool On => IsActive;

        protected override void InstallPatches()
        {
            KeepWhileOff();
            Prefix(AccessTools.Method(typeof(GeneratedBuildings), nameof(GeneratedBuildings.LoadGeneratedBuildings)), nameof(LoadGeneratedBuildings_Prefix), "GeneratedBuildings.LoadGeneratedBuildings");
            Postfix(AccessTools.Method(typeof(Database.TechItems), nameof(Database.TechItems.IsTechItemComplete)), nameof(IsTechItemComplete_Postfix), "TechItems.IsTechItemComplete");
            Postfix(AccessTools.Method(typeof(PlanBuildingToggle), "CheckResearch"), nameof(CheckResearch_Postfix), "PlanBuildingToggle.CheckResearch");
            Prefix(AccessTools.Method(typeof(PlanScreen), nameof(PlanScreen.GetTooltipForRequirementsState)), nameof(GetTooltipForRequirementsState_Prefix), "PlanScreen.GetTooltipForRequirementsState");
            Postfix(AccessTools.Method(typeof(SelectModuleSideScreen), "UpdateBuildableStates"), nameof(UpdateBuildableStates_Postfix), "SelectModuleSideScreen.UpdateBuildableStates");
            Postfix(AccessTools.Method(typeof(ResearchCompleted), nameof(ResearchCompleted.EvaluateCondition)), nameof(EvaluateCondition_Postfix), "ResearchCompleted.EvaluateCondition");
            Postfix(AccessTools.Method(typeof(Game), nameof(Game.OnSpawn)), nameof(Game_OnSpawn_Postfix), "Game.OnSpawn");
            DiscoveryRewards.ExtraIcons += AddIcons;
            DiscoveryRewards.ExtraClaim += Claim;
            SpaceSchematicRewards.Grant = Grant;
            ForgetOnSceneLoad(SpaceSchematicsData.Forget);
        }

        /// <summary>What built schematics need whatever the option: their effect, the habitat's cabin, the drill and the globe, the save as game modules.</summary>
        protected override void KeepWhileOff()
        {
            PrefabComponents.KeepOnSaveGame<SpaceSchematicsData>();
            Postfix(AccessTools.Method(typeof(Db), nameof(Db.Initialize)), nameof(Db_Initialize_Postfix), "Db.Initialize");
            Postfix(AccessTools.Method(typeof(GeneratedBuildings), nameof(GeneratedBuildings.LoadGeneratedBuildings)), nameof(LoadGeneratedBuildings_Postfix), "GeneratedBuildings.LoadGeneratedBuildings");
            Prefix(AccessTools.Method(typeof(TemplateCache), nameof(TemplateCache.GetTemplate)), nameof(GetTemplate_Prefix), "TemplateCache.GetTemplate");
            Prefix(AccessTools.Method(typeof(ResourceHarvestModule.StatesInstance), nameof(ResourceHarvestModule.StatesInstance.HarvestFromPOI)), nameof(HarvestFromPOI_Prefix), "ResourceHarvestModule.StatesInstance.HarvestFromPOI");
            Prefix(AccessTools.Method(typeof(ResourceHarvestModule.StatesInstance), nameof(ResourceHarvestModule.StatesInstance.ConsumeDiamond)), nameof(ConsumeDiamond_Prefix), "ResourceHarvestModule.StatesInstance.ConsumeDiamond");
            Postfix(AccessTools.Method(typeof(ResourceHarvestModule.StatesInstance), nameof(ResourceHarvestModule.StatesInstance.GetMaxExtractKGFromDiamondAvailable)), nameof(GetMaxExtract_Postfix), "ResourceHarvestModule.StatesInstance.GetMaxExtractKGFromDiamondAvailable");
            Postfix(AccessTools.Method(typeof(ResourceHarvestModule.StatesInstance), nameof(ResourceHarvestModule.StatesInstance.HasAnyAmountOfDiamond)), nameof(HasAnyAmountOfDiamond_Postfix), "ResourceHarvestModule.StatesInstance.HasAnyAmountOfDiamond");
            Postfix(AccessTools.Method(typeof(HarvestModuleSideScreen), nameof(HarvestModuleSideScreen.SimEveryTick)), nameof(HarvestSideScreen_Postfix), "HarvestModuleSideScreen.SimEveryTick");
            Postfix(AccessTools.Method(typeof(Def), nameof(Def.GetUISprite), new[] { typeof(object), typeof(string), typeof(bool) }), nameof(GetUISprite_Postfix), "Def.GetUISprite");
            Postfix(AccessTools.Method(typeof(BuildingDef), nameof(BuildingDef.GetUISprite)), nameof(BuildingDefUISprite_Postfix), "BuildingDef.GetUISprite");
            Postfix(AccessTools.Method(typeof(ClusterTelescope.Instance), nameof(ClusterTelescope.Instance.CheckHasAnalyzeTarget)), nameof(CheckHasAnalyzeTarget_Postfix), "ClusterTelescope.Instance.CheckHasAnalyzeTarget");
            BracketSave(RocketParts.BeforeSave, RocketParts.AfterSave);
            ForgetOnSceneLoad(() =>
            {
                RocketParts.Forget();
                StarGlobe.Forget();
            });
        }

        protected override void OnActiveChanged()
        {
            Refresh();
        }

        // ------------------------------------------------------------------------------------------------
        // Drawing and finding
        // ------------------------------------------------------------------------------------------------

        private static void Game_OnSpawn_Postfix()
        {
            Refresh();
        }

        /// <summary>Deals the colony's schematics out the first time discoveries exist in it.</summary>
        public static void Refresh()
        {
            try
            {
                SpaceDiscoveriesData discoveries = SpaceDiscoveriesData.Instance;
                if (!IsActive || !SpaceDiscoveries.InColony || discoveries == null || !discoveries.placed || SaveGame.Instance == null)
                {
                    return;
                }
                SpaceSchematicsData data = SaveGame.Instance.gameObject.AddOrGet<SpaceSchematicsData>();
                if (!data.assigned)
                {
                    SchematicPool.Assign(data, discoveries.Records, SpaceColonyData.Instance.seed);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceSchematics.Refresh", e);
            }
        }

        /// <summary>The schematic dealt to a record (an anomaly placed after the deal draws now).</summary>
        private static string HeldBy(DiscoveryRecord record)
        {
            if (!IsActive)
            {
                return null;
            }
            Refresh();
            SpaceSchematicsData data = SpaceSchematicsData.Instance;
            if (data == null)
            {
                return null;
            }
            return data.SchematicOf(record.Id) ?? SchematicPool.DealLate(data, record, SpaceColonyData.Instance.seed);
        }

        /// <summary>
        /// An anomaly's schematic reward (SpaceSchematicRewards.Grant): unlocks it and returns its name;
        /// null when there is none or it is known already (the caller leaves data banks instead).
        /// </summary>
        private static string Grant(DiscoveryRecord record)
        {
            string id = HeldBy(record);
            BuildingDef def = Assets.GetBuildingDef(id ?? "");
            if (def == null || SpaceSchematicsData.IsUnlocked(id))
            {
                return null;
            }
            Unlock(def);
            return STRINGS.UI.StripLinkFormatting(def.Name);
        }

        private static void AddIcons(DiscoveryRecord record, EventInfoData.Option option)
        {
            try
            {
                BuildingDef def = Assets.GetBuildingDef(HeldBy(record) ?? "");
                if (def != null)
                {
                    option.AddPositiveIcon(def.GetUISprite(), string.Format(SpaceSchematicsText.SchematicIconFormat, def.Name));
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceSchematics.Icons", e);
            }
        }

        private static void Claim(DiscoveryRecord record, List<string> lines, List<RewardItem> left)
        {
            try
            {
                string id = HeldBy(record);
                BuildingDef def = Assets.GetBuildingDef(id ?? "");
                if (def == null)
                {
                    return;
                }
                string name = STRINGS.UI.StripLinkFormatting(def.Name);
                SpaceSchematicsData data = SpaceSchematicsData.Instance;
                if (data.unlocked.Contains(id))
                {
                    left.Add(new RewardItem { Tag = DatabankHelper.ID, Amount = SchematicPool.DatabanksForKnown });
                    lines.Add(string.Format(SpaceSchematicsText.KnownAlreadyFormat, name));
                    return;
                }
                Unlock(def);
                bool part = SchematicPool.Get(id)?.RocketPart ?? false;
                lines.Add(string.Format(part ? SpaceSchematicsText.RecoveredPartFormat : SpaceSchematicsText.RecoveredBuildingFormat, name));
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceSchematics.Claim", e);
            }
        }

        /// <summary>The building counts as researched from now on; the build menu updates as for a finished research.</summary>
        public static void Unlock(BuildingDef def)
        {
            SpaceSchematicsData data = SaveGame.Instance.gameObject.AddOrGet<SpaceSchematicsData>();
            if (data.unlocked.Contains(def.PrefabID))
            {
                return;
            }
            data.unlocked.Add(def.PrefabID);
            Game.Instance.Trigger((int)GameHashes.ResearchComplete, def);
            if (NotificationManager.Instance != null)
            {
                string name = STRINGS.UI.StripLinkFormatting(def.Name);
                NotificationManager.Instance.AddNotification(new Notification(string.Format(SpaceSchematicsText.NoticeFormat, name), NotificationType.Good,
                    (list, d) => SpaceSchematicsText.NoticeTooltip, expires: true));
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Menus: found only
        // ------------------------------------------------------------------------------------------------

        private static void LoadGeneratedBuildings_Prefix()
        {
            try
            {
                if (!IsActive || !DlcManager.IsExpansion1Active())
                {
                    return;
                }
                Dictionary<string, string> sorting = TUNING.BUILDINGS.PLANSUBCATEGORYSORTING;
                foreach (Schematic schematic in SchematicPool.All)
                {
                    if (schematic.RocketPart)
                    {
                        List<string> order = SelectModuleSideScreen.moduleButtonSortOrder;
                        if (!order.Contains(schematic.Id))
                        {
                            int at = order.IndexOf(schematic.Neighbour);
                            order.Insert(at < 0 ? order.Count : at + 1, schematic.Id);
                        }
                        continue;
                    }
                    if (!sorting.TryGetValue(schematic.Neighbour, out string subcategory))
                    {
                        subcategory = "uncategorized";
                    }
                    if (!sorting.ContainsKey(schematic.Id))
                    {
                        sorting.Add(schematic.Id, subcategory);
                    }
                    ModUtil.AddBuildingToPlanScreen(schematic.Category, schematic.Id, subcategory, schematic.Neighbour);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceSchematics.Menus", e);
            }
        }

        /// <summary>Our defs have no research item, so the game would call them researched: found ones only.</summary>
        private static void IsTechItemComplete_Postfix(string id, ref bool __result)
        {
            if (__result && SchematicPool.IsOurs(id))
            {
                __result = SpaceSchematicsData.IsUnlocked(id);
            }
        }

        /// <summary>The build menu shows a building whose research item is missing: hide ours until found.</summary>
        private static void CheckResearch_Postfix(PlanBuildingToggle __instance)
        {
            try
            {
                BuildingDef def = toggleDef(__instance);
                if (def != null && SchematicPool.IsOurs(def.PrefabID))
                {
                    toggleResearched(__instance) = SpaceSchematicsData.IsUnlocked(def.PrefabID);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceSchematics.Toggle", e);
            }
        }

        /// <summary>The game's "needs research" tooltip names the research item's tech, which ours do not have.</summary>
        private static bool GetTooltipForRequirementsState_Prefix(BuildingDef def, PlanScreen.RequirementsState state, ref string __result)
        {
            if (state == PlanScreen.RequirementsState.Tech && def != null && SchematicPool.IsOurs(def.PrefabID)
                && !Game.Instance.SandboxModeActive && !DebugHandler.InstantBuildMode)
            {
                __result = SpaceSchematicsText.NotResearched;
                return false;
            }
            return true;
        }

        /// <summary>The rocket module list shows every module without a research item: hide our rocket parts until found.</summary>
        private static void UpdateBuildableStates_Postfix(SelectModuleSideScreen __instance)
        {
            try
            {
                if (DebugHandler.InstantBuildMode || Game.Instance.SandboxModeActive)
                {
                    return;
                }
                foreach (KeyValuePair<BuildingDef, GameObject> button in __instance.buttons)
                {
                    if (button.Key != null && button.Value != null && SchematicPool.IsOurs(button.Key.PrefabID) && !SpaceSchematicsData.IsUnlocked(button.Key.PrefabID))
                    {
                        button.Value.SetActive(false);
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceSchematics.Modules", e);
            }
        }

        private static void EvaluateCondition_Postfix(BuildingDef selectedPart, ref bool __result)
        {
            if (__result && selectedPart != null && SchematicPool.IsOurs(selectedPart.PrefabID)
                && !DebugHandler.InstantBuildMode && !Game.Instance.SandboxModeActive)
            {
                __result = SpaceSchematicsData.IsUnlocked(selectedPart.PrefabID);
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Built schematics (whatever the option)
        // ------------------------------------------------------------------------------------------------

        private static void Db_Initialize_Postfix()
        {
            try
            {
                if (DlcManager.IsExpansion1Active())
                {
                    ShieldedSleepPodSchematicConfig.RegisterEffect();
                    RocketParts.ShowDrillSpeed();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceSchematics.Effect", e);
            }
        }

        private static void LoadGeneratedBuildings_Postfix()
        {
            try
            {
                if (DlcManager.IsExpansion1Active())
                {
                    RocketParts.KeepOnGameModules();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceSchematics.GameModules", e);
            }
        }

        private static bool GetTemplate_Prefix(string templatePath, ref TemplateContainer __result)
        {
            if (templatePath != RocketParts.HabitatTemplate)
            {
                return true;
            }
            try
            {
                __result = RocketParts.HabitatCabin();
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceSchematics.Cabin", e);
                return true;
            }
        }

        private static void HarvestFromPOI_Prefix(ResourceHarvestModule.StatesInstance __instance, ref float dt)
        {
            if (RocketParts.FastDrills.Count > 0 && __instance != null && RocketParts.FastDrills.Contains(__instance.gameObject))
            {
                dt *= RocketParts.DrillSpeed;
            }
        }

        private static bool ConsumeDiamond_Prefix(ResourceHarvestModule.StatesInstance __instance, float amount)
        {
            try
            {
                if (MethaneDrill.Is(__instance))
                {
                    MethaneDrill.Consume(__instance, amount);
                    return false;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceSchematics.Consume", e);
            }
            return true;
        }

        private static void GetMaxExtract_Postfix(ResourceHarvestModule.StatesInstance __instance, ref float __result)
        {
            try
            {
                if (MethaneDrill.Is(__instance))
                {
                    __result = MethaneDrill.Available(__instance) / MethaneDrill.UsePerKg;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceSchematics.MaxExtract", e);
            }
        }

        private static void HasAnyAmountOfDiamond_Postfix(ResourceHarvestModule.StatesInstance __instance, ref bool __result)
        {
            try
            {
                if (MethaneDrill.Is(__instance))
                {
                    __result = MethaneDrill.Available(__instance) > 0f;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceSchematics.HasDiamond", e);
            }
        }

        /// <summary>
        /// The Large Gravitas Habitat keeps the game habitat's kanim (for its door): its icon comes from our art instead,
        /// for the building, its prefab and a game habitat loaded as ours.
        /// </summary>
        private static void GetUISprite_Postfix(object item, string animName, bool centered, ref Tuple<Sprite, Color> __result)
        {
            try
            {
                if (animName == "ui" && item is GameObject go && go != null && IsHabitat(go))
                {
                    __result = new Tuple<Sprite, Color>(HabitatIcon(centered), Color.white);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceSchematics.HabitatIcon", e);
            }
        }

        private static void BuildingDefUISprite_Postfix(BuildingDef __instance, string animName, bool centered, ref Sprite __result)
        {
            try
            {
                if (animName == "ui" && __instance.PrefabID == SchematicPool.Habitat)
                {
                    __result = HabitatIcon(centered);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceSchematics.HabitatDefIcon", e);
            }
        }

        private static bool IsHabitat(GameObject go)
        {
            if (go.PrefabID() == SchematicPool.Habitat)
            {
                return true;
            }
            GravitasRocketPart part = go.GetComponent<GravitasRocketPart>();
            return part != null && part.part == RocketParts.HabitatPart;
        }

        private static Sprite HabitatIcon(bool centered) =>
            Def.GetUISpriteFromMultiObjectAnim(Assets.GetAnim(RocketParts.HabitatArt), "ui", centered);

        /// <summary>The drill panel's second bar names diamond: a Gravitas Drillcone's names its methane.</summary>
        private static void HarvestSideScreen_Postfix(HarvestModuleSideScreen __instance)
        {
            try
            {
                if (RocketParts.FastDrills.Count == 0 || __instance.targetCraft.IsNullOrDestroyed())
                {
                    return;
                }
                ResourceHarvestModule.StatesInstance drill = __instance.GetResourceHarvestModule(__instance.targetCraft);
                if (!MethaneDrill.Is(drill))
                {
                    return;
                }
                GenericUIProgressBar bar = __instance.GetComponent<HierarchyReferences>().GetReference<GenericUIProgressBar>("diamondProgressBar");
                bar.label.SetText(ElementLoader.FindElementByHash(SimHashes.LiquidMethane).name + ": " + GameUtil.GetFormattedMass(MethaneDrill.Available(drill)));
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceSchematics.HarvestSideScreen", e);
            }
        }

        private static void CheckHasAnalyzeTarget_Postfix(ClusterTelescope.Instance __instance, ref bool __result)
        {
            if (__result)
            {
                return;
            }
            try
            {
                __result = StarGlobe.LookFarther(__instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceSchematics.Globe", e);
            }
        }
    }
}
