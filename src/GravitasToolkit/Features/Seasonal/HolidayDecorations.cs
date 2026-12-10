using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using HarmonyLib;
using Klei.AI;
using TUNING;
using UnityEngine;

namespace GravitasToolkit.Features.Seasonal
{
    /// <summary>
    /// Holiday decorations (documentation/seasonal-content.md): seasonal decor buildings, skins and artworks, offered
    /// in their season (or all year with the season's option); what was built or skinned stays. The skins and
    /// artworks are <see cref="SeasonalSkins"/>, whose patches this feature installs. Christmas: the Holiday Tree, a snow-capped Arbor
    /// Tree in a Flower Pot with string lights, 2x3. Powered (10 W) it lights like a Floor Lamp (1000 lux, 4 tiles) and
    /// its bulbs twinkle; it is a gathering point like the Printing Pod's: up to four Duplicants chat beside it in
    /// downtime, and a conversation gives Festive Spirit, a copy of the Water Cooler's Socialized. Unpowered it is
    /// decoration only.
    ///
    /// In the build menu (Furniture, after the Floor Lamp, researched with it) only in season (1 Dec - 6 Jan) or with
    /// the "all year" option. Saves: the def and the effect are always registered, so built trees and Duplicants'
    /// Festive Spirit load with the option off; without the mod the game skips the unknown building.
    /// </summary>
    [FeatureInfo(FeatureCategory.Buildings, "building:" + HolidayTreeConfig.ID + "|building:FloorLamp", Tags = FeatureTags.AddsBuildings | FeatureTags.ChangesBalance | FeatureTags.AddsContent,
        Summary = "Christmas in season: a Holiday Tree where Duplicants gather, a gingerbread bed, a bauble light, snowman ice sculptures.")]
    internal sealed class HolidayDecorations : Feature
    {
        private static LocString TreeName = "Holiday Tree";
        private static LocString TreeDesc = "Duplicants gather around its twinkling lights to chat in their downtime.";
        private static LocString TreeEffect = "Provides light when powered, and a place where up to four Duplicants socialize during Downtime. Available in the Christmas season.";
        private static LocString SpiritName = "Festive Spirit";
        private static LocString SpiritTooltip = "This Duplicant had a nice chat by the Holiday Tree.";

        internal const string FestiveSpirit = "GravitasToolkit_FestiveSpirit";
        private const string SocializedEffect = "Socialized";
        private const string PlanCategory = "Furniture";
        private const string PlanNeighbour = FloorLampConfig.ID;
        private const string PlanSubcategoryFallback = "lights";

        private static HolidayDecorations instance;
        private static bool addedAtStart;

        public HolidayDecorations()
        {
            instance = this;
        }

        public override string Id => "HolidayDecorations";

        public override bool IsWanted(Options options) => options.HolidayDecorations;

        protected override void InstallPatches()
        {
            Prefix(AccessTools.Method(typeof(GeneratedBuildings), nameof(GeneratedBuildings.LoadGeneratedBuildings)),
                nameof(LoadGeneratedBuildings_Prefix), "GeneratedBuildings.LoadGeneratedBuildings");
            Postfix(AccessTools.Method(typeof(BuildingDef), nameof(BuildingDef.ShouldShowInBuildMenu)),
                nameof(ShouldShowInBuildMenu_Postfix), "BuildingDef.ShouldShowInBuildMenu");
            KeepWhileOff();
        }

        /// <summary>Whatever the option: a save may hold Duplicants' Festive Spirit, building skins and artworks.</summary>
        protected override void KeepWhileOff()
        {
            Postfix(AccessTools.Method(typeof(Db), nameof(Db.Initialize)), nameof(Db_Initialize_Postfix), "Db.Initialize");
            SeasonalSkins.Install(this);
        }

        /// <summary>Christmas content is offered now: the option is on and it is the season.</summary>
        internal static bool ChristmasOffered => instance != null && instance.Active && Seasons.Christmas;

        protected override void OnActiveChanged()
        {
            BuildingDef def = Assets.GetBuildingDef(HolidayTreeConfig.ID);
            if (def != null)
            {
                def.ShowInBuildMenu = ShowInBuildMenu;
            }
        }

        internal static bool ShowInBuildMenu => instance != null && instance.Active && addedAtStart;

        /// <summary>Called by the config before the game reads the building's names. Whatever the option: trees may exist.</summary>
        internal static void AddStrings()
        {
            string key = "STRINGS.BUILDINGS.PREFABS." + HolidayTreeConfig.ID.ToUpperInvariant();
            Strings.Add(key + ".NAME", STRINGS.UI.FormatAsLink(TreeName, HolidayTreeConfig.ID));
            Strings.Add(key + ".DESC", TreeDesc);
            Strings.Add(key + ".EFFECT", TreeEffect);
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
                if (!sorting.ContainsKey(HolidayTreeConfig.ID))
                {
                    sorting.Add(HolidayTreeConfig.ID, subcategory);
                }
                ModUtil.AddBuildingToPlanScreen(PlanCategory, HolidayTreeConfig.ID, subcategory, PlanNeighbour);
            }
            catch (Exception e)
            {
                Log.WarnOnce("HolidayDecorations.PlanScreen", e);
            }
        }

        private static void Db_Initialize_Postfix()
        {
            try
            {
                AddFestiveSpirit();
                if (instance == null || !instance.Active)
                {
                    return;
                }
                foreach (Tech tech in Db.Get().Techs.resources)
                {
                    if (tech.unlockedItemIDs.Contains(PlanNeighbour))
                    {
                        if (!tech.unlockedItemIDs.Contains(HolidayTreeConfig.ID))
                        {
                            tech.unlockedItemIDs.Add(HolidayTreeConfig.ID);
                        }
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("HolidayDecorations.Db", e);
            }
        }

        /// <summary>Festive Spirit: the Water Cooler's Socialized (duration and modifiers, read from the game) under our name.</summary>
        private static void AddFestiveSpirit()
        {
            ResourceSet<Effect> effects = Db.Get().effects;
            if (effects.Exists(FestiveSpirit))
            {
                return;
            }
            Effect socialized = effects.TryGet(SocializedEffect);
            if (socialized == null)
            {
                Log.Warn("HolidayDecorations: the game has no Socialized effect, Festive Spirit not added");
                return;
            }
            var spirit = new Effect(FestiveSpirit, SpiritName, SpiritTooltip, socialized.duration, socialized.showInUI,
                socialized.triggerFloatingText, socialized.isBad);
            foreach (AttributeModifier modifier in socialized.SelfModifiers)
            {
                spirit.Add(new AttributeModifier(modifier.AttributeId, modifier.Value, SpiritName, modifier.IsMultiplier));
            }
            effects.Add(spirit);
        }

        /// <summary>Off season the tree is not offered (built ones stay and work).</summary>
        private static void ShouldShowInBuildMenu_Postfix(BuildingDef __instance, ref bool __result)
        {
            try
            {
                if (__result && __instance.PrefabID == HolidayTreeConfig.ID && !Seasons.Christmas)
                {
                    __result = false;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("HolidayDecorations.ShowInMenu", e);
            }
        }
    }

    /// <summary>The Holiday Tree building. Found by the game like any building config.</summary>
    public sealed class HolidayTreeConfig : IBuildingConfig
    {
        /// <summary>Saved with built trees: never rename.</summary>
        public const string ID = "GravitasToolkit_HolidayTree";

        private const string Anim = "gt_holidaytree_kanim";
        private const float Watts = 10f;
        private const int Lux = 1000;
        private const float LightRange = 4f;
        private static readonly Vector2 LightOffset = new Vector2(0.5f, 1.5f);

        /// <summary>Registered whatever the option, so trees a colony already has still load; off at start-up it is only hidden.</summary>
        public override BuildingDef CreateBuildingDef()
        {
            HolidayDecorations.AddStrings();
            BuildingDef def = BuildingTemplates.CreateBuildingDef(ID, 2, 3, Anim, 30, 30f,
                TUNING.BUILDINGS.CONSTRUCTION_MASS_KG.TIER2, MATERIALS.ALL_METALS, 800f, BuildLocationRule.OnFloor,
                TUNING.BUILDINGS.DECOR.BONUS.TIER2, NOISE_POLLUTION.NONE);
            def.RequiresPowerInput = true;
            def.EnergyConsumptionWhenActive = Watts;
            def.SelfHeatKilowattsWhenActive = 0.5f;
            def.ViewMode = OverlayModes.Light.ID;
            def.AudioCategory = "Metal";
            def.ShowInBuildMenu = HolidayDecorations.ShowInBuildMenu;
            return def;
        }

        public override void DoPostConfigurePreview(BuildingDef def, GameObject go)
        {
            LightShapePreview preview = go.AddComponent<LightShapePreview>();
            preview.lux = Lux;
            preview.radius = LightRange;
            preview.shape = LightShape.Circle;
            preview.offset = new CellOffset((int)LightOffset.x, (int)LightOffset.y);
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            go.GetComponent<KPrefabID>().AddTag(GameTags.LightSource);
            SocialGatheringPoint point = go.AddOrGet<SocialGatheringPoint>();
            point.choreOffsets = new[] { new CellOffset(-1, 0), new CellOffset(2, 0), new CellOffset(-2, 0), new CellOffset(3, 0) };
            point.choreCount = 4;
            point.basePriority = RELAXATION.PRIORITY.TIER1;
            point.socialEffect = HolidayDecorations.FestiveSpirit;
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<EnergyConsumer>();
            go.AddOrGet<LoopingSounds>();
            Light2D light = go.AddOrGet<Light2D>();
            light.overlayColour = LIGHT2D.FLOORLAMP_OVERLAYCOLOR;
            light.Color = LIGHT2D.FLOORLAMP_COLOR;
            light.Range = LightRange;
            light.Angle = 0f;
            light.Direction = LIGHT2D.FLOORLAMP_DIRECTION;
            light.Offset = LightOffset;
            light.shape = LightShape.Circle;
            light.drawOverlay = true;
            light.Lux = Lux;
            go.AddOrGetDef<HolidayTreeLights.Def>();
        }
    }

    /// <summary>The Floor Lamp's light controller with a looping "on" anim (the bulbs twinkle) instead of a single frame.</summary>
    public sealed class HolidayTreeLights : GameStateMachine<HolidayTreeLights, HolidayTreeLights.Instance>
    {
        public sealed class Def : BaseDef
        {
        }

        public new sealed class Instance : GameInstance
        {
            public Instance(IStateMachineTarget master, Def def) : base(master, def)
            {
            }
        }

#pragma warning disable CS0649 // set by the state machine
        public State off;
        public State on;
#pragma warning restore CS0649

        public override void InitializeStates(out BaseState default_state)
        {
            default_state = off;
            off.PlayAnim("off").EventTransition(GameHashes.OperationalChanged, on, smi => smi.GetComponent<Operational>().IsOperational);
            on.PlayAnim("on", KAnim.PlayMode.Loop)
                .EventTransition(GameHashes.OperationalChanged, off, smi => !smi.GetComponent<Operational>().IsOperational)
                .ToggleStatusItem(Db.Get().BuildingStatusItems.EmittingLight)
                .Enter("SetActive", smi => smi.GetComponent<Operational>().SetActive(true));
        }
    }
}
