using System.Collections.Generic;
using TUNING;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// The buildings a schematic unlocks. Each is a def of ours (never the game's Gravitas props, so ruins and saves stay
    /// the game's), using the prop's own art and, where a game building already does the job, that building's
    /// configuration. Registered at every start whatever the option (built ones keep loading); without the mod the game
    /// skips them on load, with their materials. Spaced Out only. Saved ids: <see cref="SchematicPool"/>.
    /// </summary>
    internal static class SchematicBuildings
    {
        /// <summary>A faint Gravitas violet over art borrowed from a game building, to tell them apart.</summary>
        public static readonly Color32 Tint = new Color32(226, 210, 255, 255);

        public static void AddStrings(string id, string name, string desc, string effect)
        {
            string key = "STRINGS.BUILDINGS.PREFABS." + id.ToUpperInvariant();
            Strings.Add(key + ".NAME", STRINGS.UI.FormatAsLink(name, id));
            Strings.Add(key + ".DESC", desc);
            Strings.Add(key + ".EFFECT", effect);
        }

        public static void TintPrefab(GameObject go)
        {
            KBatchedAnimController anim = go.GetComponent<KBatchedAnimController>();
            if (anim != null)
            {
                anim.TintColour = Tint;
            }
        }
    }

    /// <summary>Sealed Gravitas Container: a storage bin, sealed and insulated.</summary>
    public sealed class GravitasContainerSchematicConfig : IBuildingConfig
    {
        private static readonly float[] Masses = { 400f };

        public const float Capacity = 2000f;

        public override string[] GetRequiredDlcIds() => DlcManager.EXPANSION1;

        public override BuildingDef CreateBuildingDef()
        {
            SchematicBuildings.AddStrings(SchematicPool.Container, SpaceSchematicsText.ContainerName, SpaceSchematicsText.ContainerDesc, SpaceSchematicsText.ContainerEffect);
            BuildingDef def = BuildingTemplates.CreateBuildingDef(SchematicPool.Container, 2, 2, "gravitas_container_kanim", 30, 30f,
                Masses, MATERIALS.REFINED_METALS, 1600f, BuildLocationRule.OnFloor, BUILDINGS.DECOR.NONE, NOISE_POLLUTION.NONE);
            def.Floodable = false;
            def.Overheatable = false;
            def.AudioCategory = "Metal";
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            new StorageLockerConfig().ConfigureBuildingTemplate(go, prefab_tag);
            Storage storage = go.GetComponent<Storage>();
            storage.capacityKg = Capacity;
            storage.SetDefaultStoredItemModifiers(Storage.StandardInsulatedStorage);
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            new StorageLockerConfig().DoPostConfigureComplete(go);
        }
    }

    /// <summary>Gravitas Fridge: a refrigerator twice as big, on half the power, always deep-freezing.</summary>
    public sealed class GravitasFridgeSchematicConfig : IBuildingConfig
    {
        private static readonly float[] Masses = { 400f, 100f };

        private const float Capacity = 200f;
        private const float Watts = 60f;
        /// <summary>Below the game's deep-freeze line (255.15 K): food stops spoiling.</summary>
        private const float InsideKelvin = 250.15f;

        public override string[] GetRequiredDlcIds() => DlcManager.EXPANSION1;

        public override BuildingDef CreateBuildingDef()
        {
            SchematicBuildings.AddStrings(SchematicPool.Fridge, SpaceSchematicsText.FridgeName, SpaceSchematicsText.FridgeDesc, SpaceSchematicsText.FridgeEffect);
            BuildingDef def = BuildingTemplates.CreateBuildingDef(SchematicPool.Fridge, 2, 2, "gravitas_fridge_kanim", 30, 30f,
                Masses, new[] { MATERIALS.REFINED_METALS[0], MATERIALS.PLASTICS[0] }, 800f, BuildLocationRule.OnFloor,
                BUILDINGS.DECOR.BONUS.TIER1, NOISE_POLLUTION.NOISY.TIER0);
            def.RequiresPowerInput = true;
            def.AddLogicPowerPort = false;
            def.EnergyConsumptionWhenActive = Watts;
            def.SelfHeatKilowattsWhenActive = 0.125f;
            def.ExhaustKilowattsWhenActive = 0f;
            // The game's fridge sends its "full" signal through this port.
            def.LogicOutputPorts = new List<LogicPorts.Port>
            {
                LogicPorts.Port.OutputPort(FilteredStorage.FULL_PORT_ID, new CellOffset(0, 1), STRINGS.BUILDINGS.PREFABS.REFRIGERATOR.LOGIC_PORT,
                    STRINGS.BUILDINGS.PREFABS.REFRIGERATOR.LOGIC_PORT_ACTIVE, STRINGS.BUILDINGS.PREFABS.REFRIGERATOR.LOGIC_PORT_INACTIVE),
            };
            def.Floodable = false;
            def.ViewMode = OverlayModes.Power.ID;
            def.AudioCategory = "Metal";
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            new RefrigeratorConfig().ConfigureBuildingTemplate(go, prefab_tag);
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            new RefrigeratorConfig().DoPostConfigureComplete(go);
            go.GetComponent<Storage>().capacityKg = Capacity;
            go.GetDef<RefrigeratorController.Def>().simulatedInternalTemperature = InsideKelvin;
        }
    }

    /// <summary>UV Lab Light: a ceiling light whose lit cells lose their germs quickly (<see cref="UvGermKiller"/>).</summary>
    public sealed class UvLabLightSchematicConfig : IBuildingConfig
    {
        private static readonly float[] Masses = { 50f, 25f };

        public override string[] GetRequiredDlcIds() => DlcManager.EXPANSION1;

        public override BuildingDef CreateBuildingDef()
        {
            SchematicBuildings.AddStrings(SchematicPool.UvLight, SpaceSchematicsText.UvLightName, SpaceSchematicsText.UvLightDesc, SpaceSchematicsText.UvLightEffect);
            BuildingDef def = BuildingTemplates.CreateBuildingDef(SchematicPool.UvLight, 1, 1, "gravitas_lab_light_kanim", 10, 10f,
                Masses, new[] { MATERIALS.ALL_METALS[0], MATERIALS.GLASSES[0] }, 800f, BuildLocationRule.OnCeiling,
                BUILDINGS.DECOR.NONE, NOISE_POLLUTION.NONE);
            def.RequiresPowerInput = true;
            def.EnergyConsumptionWhenActive = 30f;
            def.SelfHeatKilowattsWhenActive = 0.5f;
            def.ViewMode = OverlayModes.Light.ID;
            def.AudioCategory = "Metal";
            return def;
        }

        public override void DoPostConfigurePreview(BuildingDef def, GameObject go)
        {
            LightShapePreview preview = go.AddComponent<LightShapePreview>();
            preview.lux = LIGHT2D.CEILINGLIGHT_LUX;
            preview.radius = LIGHT2D.CEILINGLIGHT_RANGE;
            preview.shape = LightShape.Cone;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            go.GetComponent<KPrefabID>().AddTag(GameTags.LightSource);
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<LoopingSounds>();
            Light2D light = go.AddOrGet<Light2D>();
            light.overlayColour = LIGHT2D.CEILINGLIGHT_OVERLAYCOLOR;
            light.Color = new Color(0.75f, 0.6f, 1f);
            light.Range = LIGHT2D.CEILINGLIGHT_RANGE;
            light.Angle = LIGHT2D.CEILINGLIGHT_ANGLE;
            light.Direction = LIGHT2D.CEILINGLIGHT_DIRECTION;
            light.Offset = LIGHT2D.CEILINGLIGHT_OFFSET;
            light.shape = LightShape.Cone;
            light.drawOverlay = true;
            light.Lux = LIGHT2D.CEILINGLIGHT_LUX;
            go.AddOrGetDef<LightController.Def>();
            go.AddOrGet<UvGermKiller>();
        }
    }

    /// <summary>Gravitas Chandelier: hangs from the ceiling, lights a wide circle, big decor.</summary>
    public sealed class GravitasChandelierSchematicConfig : IBuildingConfig
    {
        private static readonly float[] Masses = { 400f, 200f };

        private const float Range = 8f;

        public override string[] GetRequiredDlcIds() => DlcManager.EXPANSION1;

        public override BuildingDef CreateBuildingDef()
        {
            SchematicBuildings.AddStrings(SchematicPool.Chandelier, SpaceSchematicsText.ChandelierName, SpaceSchematicsText.ChandelierDesc, SpaceSchematicsText.ChandelierEffect);
            BuildingDef def = BuildingTemplates.CreateBuildingDef(SchematicPool.Chandelier, 5, 7, "gravitas_chandelier_kanim", 30, 60f,
                Masses, new[] { MATERIALS.REFINED_METALS[0], MATERIALS.GLASSES[0] }, 800f, BuildLocationRule.OnCeiling,
                new EffectorValues { amount = 30, radius = 8 }, NOISE_POLLUTION.NONE);
            def.RequiresPowerInput = true;
            def.EnergyConsumptionWhenActive = 20f;
            def.SelfHeatKilowattsWhenActive = 0.25f;
            def.ViewMode = OverlayModes.Light.ID;
            def.AudioCategory = "Metal";
            def.PermittedRotations = PermittedRotations.Unrotatable;
            return def;
        }

        public override void DoPostConfigurePreview(BuildingDef def, GameObject go)
        {
            LightShapePreview preview = go.AddComponent<LightShapePreview>();
            preview.lux = LIGHT2D.CEILINGLIGHT_LUX;
            preview.radius = Range;
            preview.shape = LightShape.Circle;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            go.GetComponent<KPrefabID>().AddTag(GameTags.LightSource);
            go.GetComponent<KPrefabID>().AddTag(RoomConstraints.ConstraintTags.Decoration);
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<LoopingSounds>();
            Light2D light = go.AddOrGet<Light2D>();
            light.overlayColour = LIGHT2D.CEILINGLIGHT_OVERLAYCOLOR;
            light.Color = LIGHT2D.CEILINGLIGHT_COLOR;
            light.Range = Range;
            light.Offset = new Vector2(0.05f, 1.5f);
            light.shape = LightShape.Circle;
            light.drawOverlay = true;
            light.Lux = LIGHT2D.CEILINGLIGHT_LUX;
            go.AddOrGetDef<LightController.Def>();
        }
    }

    /// <summary>Star Globe: decor, and telescopes near it reach one hex farther (<see cref="StarGlobe"/>).</summary>
    public sealed class StarGlobeSchematicConfig : IBuildingConfig
    {
        private static readonly float[] Masses = { 200f, 50f };

        public override string[] GetRequiredDlcIds() => DlcManager.EXPANSION1;

        public override BuildingDef CreateBuildingDef()
        {
            SchematicBuildings.AddStrings(SchematicPool.Globe, SpaceSchematicsText.GlobeName, SpaceSchematicsText.GlobeDesc, SpaceSchematicsText.GlobeEffect);
            BuildingDef def = BuildingTemplates.CreateBuildingDef(SchematicPool.Globe, 1, 3, "gravitas_globe_kanim", 30, 30f,
                Masses, new[] { MATERIALS.ALL_METALS[0], MATERIALS.GLASSES[0] }, 800f, BuildLocationRule.OnFloor,
                new EffectorValues { amount = 15, radius = 4 }, NOISE_POLLUTION.NONE);
            def.AudioCategory = "Metal";
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            go.GetComponent<KPrefabID>().AddTag(RoomConstraints.ConstraintTags.Decoration);
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<StarGlobe>();
        }
    }

    /// <summary>Xenology Bench: a researcher studies a space artifact for orbital research (<see cref="XenologyBench"/>).</summary>
    public sealed class XenologyBenchSchematicConfig : IBuildingConfig
    {
        private static readonly float[] Masses = { 400f, 100f };

        public override string[] GetRequiredDlcIds() => DlcManager.EXPANSION1;

        public override BuildingDef CreateBuildingDef()
        {
            SchematicBuildings.AddStrings(SchematicPool.Bench, SpaceSchematicsText.BenchName, SpaceSchematicsText.BenchDesc,
                string.Format(SpaceSchematicsText.BenchEffectFormat, XenologyBench.Points));
            BuildingDef def = BuildingTemplates.CreateBuildingDef(SchematicPool.Bench, 3, 2, "gravitas_lab_table_kanim", 30, 30f,
                Masses, new[] { MATERIALS.ALL_METALS[0], MATERIALS.GLASSES[0] }, 1600f, BuildLocationRule.OnFloor,
                BUILDINGS.DECOR.NONE, NOISE_POLLUTION.NONE);
            def.AudioCategory = "Metal";
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            go.GetComponent<KPrefabID>().AddTag(RoomConstraints.ConstraintTags.ScienceBuilding);
            Prioritizable.AddRef(go);
            Storage storage = go.AddOrGet<Storage>();
            storage.capacityKg = ArtifactConfig.ARTIFACT_MASS;
            storage.showInUI = true;
            storage.allowItemRemoval = true;
            ManualDeliveryKG delivery = go.AddOrGet<ManualDeliveryKG>();
            delivery.SetStorage(storage);
            delivery.RequestedItemTag = GameTags.Artifact;
            delivery.capacity = ArtifactConfig.ARTIFACT_MASS;
            delivery.refillMass = ArtifactConfig.ARTIFACT_MASS;
            delivery.MinimumMass = ArtifactConfig.ARTIFACT_MASS;
            delivery.choreTypeIDHash = Db.Get().ChoreTypes.ResearchFetch.IdHash;
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            XenologyBench bench = go.AddOrGet<XenologyBench>();
            bench.overrideAnims = new[] { Assets.GetAnim("anim_interacts_research_unlock_kanim") };
            bench.requiredSkillPerk = Db.Get().SkillPerks.CanStudyArtifact.Id;
        }
    }

    /// <summary>Shielded Sleep Pod: a cot whose sleeper takes in no radiation and recovers from it twice as fast.</summary>
    public sealed class ShieldedSleepPodSchematicConfig : IBuildingConfig
    {
        private static readonly float[] Masses = { 400f, 200f };

        public const string EffectId = "GravitasToolkit_ShieldedSleep";

        /// <summary>Rads shed per second asleep (as the Radiation Eater trait): a Duplicant's own recovery is 0 in the game.</summary>
        public const float RadsShedPerSecond = 0.25f;

        public override string[] GetRequiredDlcIds() => DlcManager.EXPANSION1;

        public override BuildingDef CreateBuildingDef()
        {
            SchematicBuildings.AddStrings(SchematicPool.Pod, SpaceSchematicsText.PodName, SpaceSchematicsText.PodDesc, SpaceSchematicsText.PodEffect);
            BuildingDef def = BuildingTemplates.CreateBuildingDef(SchematicPool.Pod, 2, 2, "bedlg_kanim", 30, 30f,
                Masses, new[] { MATERIALS.REFINED_METALS[0], SimHashes.Lead.ToString() }, 1600f, BuildLocationRule.OnFloor,
                BUILDINGS.DECOR.NONE, NOISE_POLLUTION.NONE);
            def.Overheatable = false;
            def.AudioCategory = "Metal";
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            new BedConfig().ConfigureBuildingTemplate(go, prefab_tag);
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            new BedConfig().DoPostConfigureComplete(go);
            Bed bed = go.GetComponent<Bed>();
            List<string> effects = new List<string>(bed.effects) { EffectId };
            bed.effects = effects.ToArray();
            SchematicBuildings.TintPrefab(go);
        }

        /// <summary>The sleep effect (data: the game skips an unknown effect on load). Registered with the database.</summary>
        public static void RegisterEffect()
        {
            if (Db.Get().effects.TryGet(EffectId) != null)
            {
                return;
            }
            Klei.AI.Effect effect = new Klei.AI.Effect(EffectId, SpaceSchematicsText.ShieldedSleepName, SpaceSchematicsText.ShieldedSleepDesc, 0f,
                show_in_ui: true, trigger_floating_text: false, is_bad: false);
            effect.Add(new Klei.AI.AttributeModifier(Db.Get().Attributes.RadiationResistance.Id, 1f, () => SpaceSchematicsText.ShieldedSleepName));
            effect.Add(new Klei.AI.AttributeModifier(Db.Get().Attributes.RadiationRecovery.Id, -RadsShedPerSecond, () => SpaceSchematicsText.ShieldedSleepName));
            Db.Get().effects.Add(effect);
        }
    }

    /// <summary>Deep-Field Telescope: the Enclosed Telescope with a reach of 5; it also names nearby signals' kind.</summary>
    public sealed class DeepFieldTelescopeSchematicConfig : IBuildingConfig
    {
        private static readonly float[] Masses = { 800f, 200f };

        public const int Radius = 5;

        public override string[] GetRequiredDlcIds() => DlcManager.EXPANSION1;

        public override BuildingDef CreateBuildingDef()
        {
            SchematicBuildings.AddStrings(SchematicPool.Telescope, SpaceSchematicsText.TelescopeName, SpaceSchematicsText.TelescopeDesc, SpaceSchematicsText.TelescopeEffect);
            BuildingDef def = BuildingTemplates.CreateBuildingDef(SchematicPool.Telescope, 4, 6, "telescope_kanim", 30, 60f,
                Masses, new[] { MATERIALS.REFINED_METALS[0], MATERIALS.GLASSES[0] }, 1600f, BuildLocationRule.OnFloor,
                BUILDINGS.DECOR.NONE, NOISE_POLLUTION.NOISY.TIER1);
            def.RequiresPowerInput = true;
            def.EnergyConsumptionWhenActive = 240f;
            def.ExhaustKilowattsWhenActive = 0.125f;
            def.SelfHeatKilowattsWhenActive = 0f;
            def.InputConduitType = ConduitType.Gas;
            def.UtilityInputOffset = new CellOffset(0, 0);
            def.ViewMode = OverlayModes.Power.ID;
            def.AudioCategory = "Metal";
            def.AudioSize = "large";
            def.RequiredSkillPerkID = Db.Get().SkillPerks.CanUseClusterTelescopeEnclosed.Id;
            return def;
        }

        /// <summary>The Enclosed Telescope's set-up (ClusterTelescopeEnclosedConfig), with our reach and without its codex line.</summary>
        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            go.GetComponent<KPrefabID>().AddTag(RoomConstraints.ConstraintTags.ScienceBuilding);
            go.AddOrGet<BuildingComplete>().isManuallyOperated = true;
            Prioritizable.AddRef(go);
            go.AddOrGetDef<PoweredController.Def>();
            ClusterTelescope.Def def = go.AddOrGetDef<ClusterTelescope.Def>();
            def.clearScanCellRadius = 4;
            def.analyzeClusterRadius = Radius;
            def.workableOverrideAnims = new[] { Assets.GetAnim("anim_interacts_telescope_kanim") };
            def.skyVisibilityInfo = ClusterTelescopeEnclosedConfig.SKY_VISIBILITY_INFO;
            def.providesOxygen = true;
            Storage storage = go.AddOrGet<Storage>();
            storage.capacityKg = 1000f;
            storage.showInUI = true;
            ConduitConsumer consumer = go.AddOrGet<ConduitConsumer>();
            consumer.conduitType = ConduitType.Gas;
            consumer.consumptionRate = 1f;
            consumer.capacityTag = ElementLoader.FindElementByHash(SimHashes.Oxygen).tag;
            consumer.wrongElementResult = ConduitConsumer.WrongElementResult.Dump;
            consumer.capacityKG = 10f;
            consumer.forceAlwaysSatisfied = true;
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            AddVisualizer(go);
            go.AddOrGet<DeepFieldTelescope>();
            SchematicBuildings.TintPrefab(go);
        }

        public override void DoPostConfigurePreview(BuildingDef def, GameObject go)
        {
            AddVisualizer(go);
        }

        public override void DoPostConfigureUnderConstruction(GameObject go)
        {
            AddVisualizer(go);
        }

        private static void AddVisualizer(GameObject prefab)
        {
            SkyVisibilityVisualizer visualizer = prefab.AddOrGet<SkyVisibilityVisualizer>();
            visualizer.OriginOffset.y = 3;
            visualizer.TwoWideOrgin = true;
            visualizer.RangeMin = -4;
            visualizer.RangeMax = 5;
            visualizer.SkipOnModuleInteriors = true;
        }
    }
}
