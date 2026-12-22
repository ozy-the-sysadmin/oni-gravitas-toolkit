using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;
using TUNING;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Adds the Steel Ladder: the Gravitas ladder seen in the game's ruins (<c>ladder_poi_kanim</c>,
    /// <see cref="LadderPOIConfig"/>) as a building. Its default climbing speed (×1.5) and decor (+5, radius 1) are the
    /// ruin ladder's own; the Plastic Ladder climbs at ×1.2 and gives -5 decor. Built from 50 kg of Steel, researched with
    /// the Plastic Ladder (Home Luxuries), in the Base menu after it.
    ///
    /// It is a ladder made with BuildingTemplates.CreateLadderDef, so it replaces other ladders in place and
    /// Transit tube crossings accept it.
    ///
    /// Saves: the def is always registered; with the option off it is hidden (no menu entry, no research item) and
    /// built ladders keep working. Without the mod the game skips the unknown prefab on load: built Steel Ladders
    /// disappear with their steel.
    /// </summary>
    [FeatureInfo(FeatureCategory.Buildings, "building:" + SteelLadderConfig.ID + "|building:LadderFast", Tags = FeatureTags.AddsBuildings | FeatureTags.ChangesBalance,
        IdeaBy = "Cairath", IdeaMod = "Steel Ladder", Summary = "Adds a fast Steel Ladder in the look of the Gravitas ruins.")]
    internal sealed class SteelLadder : Feature
    {
        private static LocString NameText = "Steel Ladder";
        private static LocString DescText = "Steel ladders are sturdy, fast to climb and pleasant to look at.";
        private static LocString EffectText = "Greatly increases Duplicant climbing speed.";

        private const string PlanCategory = "Base";
        private const string PlanNeighbour = LadderFastConfig.ID;
        private const string PlanSubcategoryFallback = "ladders";

        private static SteelLadder instance;

        public SteelLadder()
        {
            instance = this;
        }

        public override string Id => "SteelLadder";

        public override string[] ConflictingMods => new[] { "Cairath.SteelLadder" };

        public override bool IsWanted(Options options) => options.SteelLadder;

        protected override void InstallPatches()
        {
            Prefix(AccessTools.Method(typeof(GeneratedBuildings), nameof(GeneratedBuildings.LoadGeneratedBuildings)),
                nameof(LoadGeneratedBuildings_Prefix), "GeneratedBuildings.LoadGeneratedBuildings");
            Postfix(AccessTools.Method(typeof(Db), nameof(Db.Initialize)),
                nameof(Db_Initialize_Postfix), "Db.Initialize");
        }

        protected override void OnActiveChanged()
        {
            BuildingDef def = Assets.GetBuildingDef(SteelLadderConfig.ID);
            if (def != null)
            {
                def.ShowInBuildMenu = ShowInBuildMenu;
            }
        }

        /// <summary>The climbing speed, on the prefab and every built Steel Ladder; also while the feature is off, as built ones keep working.</summary>
        public override void OnOptionsChanged()
        {
            BuildingDef def = Assets.GetBuildingDef(SteelLadderConfig.ID);
            if (def == null || !SteelLadderConfig.ApplySpeed(def.BuildingComplete.GetComponent<Ladder>()))
            {
                return;
            }
            foreach (Ladder ladder in Components.Ladders.Items)
            {
                if (ladder != null && ladder.PrefabID() == def.Tag)
                {
                    SteelLadderConfig.ApplySpeed(ladder);
                }
            }
        }

        /// <summary>Whether the menu entry and the research item were added at start-up (the option was on then).</summary>
        private static bool addedAtStart;

        /// <summary>Read by the building config when the game registers it.</summary>
        internal static bool ShowInBuildMenu => instance != null && instance.Active && addedAtStart;

        /// <summary>Called by the config before the game reads the building's names. Whatever the option: ladders may exist.</summary>
        internal static void AddStrings()
        {
            string key = "STRINGS.BUILDINGS.PREFABS." + SteelLadderConfig.ID.ToUpperInvariant();
            Strings.Add(key + ".NAME", STRINGS.UI.FormatAsLink(NameText, SteelLadderConfig.ID));
            Strings.Add(key + ".DESC", DescText);
            Strings.Add(key + ".EFFECT", EffectText);
        }

        private static void LoadGeneratedBuildings_Prefix()
        {
            try
            {
                if (instance == null || !instance.Active)
                {
                    return;
                }
                addedAtStart = true;
                Dictionary<string, string> sorting = TUNING.BUILDINGS.PLANSUBCATEGORYSORTING;
                if (!sorting.TryGetValue(PlanNeighbour, out string subcategory))
                {
                    subcategory = PlanSubcategoryFallback;
                }
                if (!sorting.ContainsKey(SteelLadderConfig.ID))
                {
                    sorting.Add(SteelLadderConfig.ID, subcategory);
                }
                ModUtil.AddBuildingToPlanScreen(PlanCategory, SteelLadderConfig.ID, subcategory, PlanNeighbour);
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteelLadder.PlanScreen", e);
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
                // With the Plastic Ladder, whichever tech has it in the current tree (Home Luxuries in both).
                foreach (Tech tech in Db.Get().Techs.resources)
                {
                    if (tech.unlockedItemIDs.Contains(LadderFastConfig.ID))
                    {
                        if (!tech.unlockedItemIDs.Contains(SteelLadderConfig.ID))
                        {
                            tech.unlockedItemIDs.Add(SteelLadderConfig.ID);
                        }
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteelLadder.Tech", e);
            }
        }
    }

    /// <summary>The Steel Ladder building. Found by the game like any building config.</summary>
    public sealed class SteelLadderConfig : IBuildingConfig
    {
        /// <summary>Saved with built ladders: never rename.</summary>
        public const string ID = "GravitasToolkit_SteelLadder";

        /// <summary>Gives the ladder the climbing speed set in the options; false when it already has it.</summary>
        internal static bool ApplySpeed(Ladder ladder)
        {
            float speed = Options.Instance.SteelLadderSpeed;
            if (ladder.upwardsMovementSpeedMultiplier == speed)
            {
                return false;
            }
            ladder.upwardsMovementSpeedMultiplier = speed;
            ladder.downwardsMovementSpeedMultiplier = speed;
            return true;
        }

        /// <summary>Registered whatever the option, so ladders a colony already has still load; off at start-up it is only hidden.</summary>
        public override BuildingDef CreateBuildingDef()
        {
            SteelLadder.AddStrings();
            BuildingDef def = BuildingTemplates.CreateBuildingDef(ID, 1, 1, "ladder_poi_kanim", 10, 10f,
                TUNING.BUILDINGS.CONSTRUCTION_MASS_KG.TIER1, new[] { SimHashes.Steel.ToString() }, 1600f, BuildLocationRule.Anywhere,
                TUNING.BUILDINGS.DECOR.BONUS.TIER0, NOISE_POLLUTION.NONE);
            BuildingTemplates.CreateLadderDef(def);
            def.Floodable = false;
            def.Overheatable = false;
            def.Entombable = false;
            def.AudioCategory = "Metal";
            def.AudioSize = "small";
            def.BaseTimeUntilRepair = -1f;
            def.DragBuild = true;
            def.ShowInBuildMenu = SteelLadder.ShowInBuildMenu;
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            GeneratedBuildings.MakeBuildingAlwaysOperational(go);
            ApplySpeed(go.AddOrGet<Ladder>());
            go.AddOrGet<AnimTileable>();
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
        }
    }
}
