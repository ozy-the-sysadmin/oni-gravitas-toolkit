using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using KSerialization;
using UnityEngine;

namespace GravitasToolkit.Features.BuildingReworks
{
    /// <summary>More radiation, light along the beam, and a choice of fuel per lamp.</summary>
    [FeatureInfo(FeatureCategory.Reworks, "building:RadiationLight", Building = "RadiationLight", Tags = FeatureTags.ChangesBalance | FeatureTags.SavedWithColony, Dlc = FeatureDlc.SpacedOut, Stage = FeatureStage.Alpha)]
    internal sealed class RadiationLampRework : BuildingRework
    {
        internal static float OreRads => Options.Instance.BuildingReworksRadiationLampOreRads;
        internal static float EnrichedRads => Options.Instance.BuildingReworksRadiationLampEnrichedRads;
        internal const float EnrichedPerSecond = 5f / 600f;
        internal const float EnrichedWastePerSecond = 4f / 600f;

        /// <summary>
        /// Five cycles of fuel, as the base game's 50 kg of ore; the other half of the store stays free for ore, so the
        /// lamp still works when the save is loaded without the rework.
        /// </summary>
        internal const float EnrichedCapacity = 25f;
        internal const float EnrichedRefill = 2.5f;

        private const int Lux = 1000;
        private const int BeamLength = 16;
        private const int BeamWidth = 7;

        internal static readonly Tag Ore = SimHashes.UraniumOre.CreateTag();
        internal static readonly Tag Enriched = SimHashes.EnrichedUranium.CreateTag();

        private static RadiationLampRework instance;

        public RadiationLampRework()
        {
            instance = this;
        }

        internal static bool On => instance.Active;

        internal static bool GivesLight => On && Options.Instance.BuildingReworksRadiationLampLight;

        public override string Id => "BuildingReworksRadiationLamp";

        public override string PrefabId => RadiationLightConfig.ID;

        public override bool IsWanted(Options options) => options.BuildingReworksRadiationLamp;

        public override void Configure(BuildingDef def)
        {
            GameObject prefab = def.BuildingComplete;
            Light2D light = prefab.AddOrGet<RadiationLampLight>();
            light.autoRespondToOperational = false;
            light.shape = LightShape.Quad;
            light.Width = BeamWidth;
            light.Range = BeamLength;
            light.Lux = Lux;
            // Low enough that the last tile of the beam is as bright as the first.
            light.FalloffRate = 1f / BeamLength;
            light.Color = TUNING.LIGHT2D.LIGHT_YELLOW;
            light.overlayColour = TUNING.LIGHT2D.LIGHT_OVERLAY;
            light.Angle = 2.6f;
            light.drawOverlay = true;
            light.enabled = false;
            prefab.AddOrGet<RadiationLampFuel>();
            prefab.AddOrGet<RadiationLampPanel>();
            prefab.AddOrGet<CopyBuildingSettings>();
        }

        public override void KeepSavedData(BuildingDef def)
        {
            PrefabComponents.KeepIfSaved<RadiationLampFuel>(def.BuildingComplete);
        }
    }

    /// <summary>The lamp's light, which names itself in the building's panel only while the lamp may shine.</summary>
    [SkipSaveFileSerialization]
    public sealed class RadiationLampLight : Light2D
    {
        public override void CollectDescriptors(GameObject go, List<Descriptor> descriptors)
        {
            if (RadiationLampRework.GivesLight)
            {
                base.CollectDescriptors(go, descriptors);
            }
        }
    }

    /// <summary>
    /// The fuel one Radiation Lamp burns. With the rework off it only hands back the Enriched Uranium still stored, and
    /// keeps the choice. Top-level class: the save file names it, so its name and its field names must not change.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class RadiationLampFuel : KMonoBehaviour, ISim1000ms
    {
        [Serialize]
        public bool enriched;

#pragma warning disable CS0649 // Filled in by the game when the component spawns.
        [MyCmpGet]
        private Operational operational;

        [MyCmpGet]
        private Storage storage;

        [MyCmpGet]
        private ManualDeliveryKG delivery;

        [MyCmpGet]
        private ElementConverter converter;

        [MyCmpGet]
        private RadiationEmitter emitter;

        [MyCmpGet]
        private Rotatable rotatable;

        [MyCmpGet]
        private Light2D beam;
#pragma warning restore CS0649

        private float baseRads;
        private float baseCapacity;
        private float baseRefill;
        private float baseStorage;
        private float baseUse;
        private float baseWaste;

        private bool appliedOn;
        private bool appliedEnriched;

        private static readonly Action<object, object> OnActiveChangedDelegate = (component, data) => ((RadiationLampFuel)component).RefreshLight();
        private static readonly Action<object, object> OnCopySettingsDelegate = (component, data) => ((RadiationLampFuel)component).OnCopySettings(data);

        protected override void OnSpawn()
        {
            base.OnSpawn();
            try
            {
                baseRads = emitter.emitRads;
                baseCapacity = delivery.capacity;
                baseRefill = delivery.refillMass;
                baseStorage = storage.capacityKg;
                baseUse = converter.consumedElements[0].MassConsumptionRate;
                baseWaste = converter.outputElements[0].massGenerationRate;
                Subscribe((int)GameHashes.ActiveChanged, OnActiveChangedDelegate, this);
                Subscribe((int)GameHashes.CopySettings, OnCopySettingsDelegate, this);
                if (beam != null)
                {
                    bool left = rotatable != null && rotatable.IsRotated;
                    beam.LightDirection = left ? DiscreteShadowCaster.Direction.West : DiscreteShadowCaster.Direction.East;
                    beam.Direction = left ? Vector2.left : Vector2.right;
                    beam.Offset = new Vector2(left ? -1f : 1f, 0.5f);
                }
                if (RadiationLampRework.On)
                {
                    Apply();
                }
                else
                {
                    DropFuel(RadiationLampRework.Enriched);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RadiationLampRework.Spawn", e);
            }
        }

        public void Sim1000ms(float dt)
        {
            if (appliedOn != RadiationLampRework.On || emitter.emitRads != Rads)
            {
                Apply();
            }
            else
            {
                RefreshLight();
            }
        }

        private float Rads => !RadiationLampRework.On ? baseRads : enriched ? RadiationLampRework.EnrichedRads : RadiationLampRework.OreRads;

        internal void SetFuel(bool burnEnriched)
        {
            enriched = burnEnriched;
            if (isSpawned)
            {
                Apply();
            }
        }

        private void OnCopySettings(object data)
        {
            GameObject source = data as GameObject;
            RadiationLampFuel other = source != null ? source.GetComponent<RadiationLampFuel>() : null;
            if (other != null && RadiationLampRework.On)
            {
                SetFuel(other.enriched);
            }
        }

        private void Apply()
        {
            try
            {
                bool on = RadiationLampRework.On;
                bool burnEnriched = on && enriched;
                // Dropped before the converter changes: the lamp goes out by itself and takes its status lines with it.
                DropFuel(burnEnriched ? RadiationLampRework.Ore : RadiationLampRework.Enriched);
                if (burnEnriched != appliedEnriched)
                {
                    SetConverter(burnEnriched);
                    delivery.capacity = burnEnriched ? RadiationLampRework.EnrichedCapacity : baseCapacity;
                    delivery.refillMass = burnEnriched ? RadiationLampRework.EnrichedRefill : baseRefill;
                    delivery.RequestedItemTag = burnEnriched ? RadiationLampRework.Enriched : RadiationLampRework.Ore;
                    storage.capacityKg = burnEnriched ? RadiationLampRework.EnrichedCapacity : baseStorage;
                }
                appliedOn = on;
                appliedEnriched = burnEnriched;
                emitter.emitRads = Rads;
                // Refresh switches a dark emitter on.
                if (operational.IsActive)
                {
                    emitter.Refresh();
                }
                RefreshLight();
                storage.Trigger((int)GameHashes.OnStorageChange, gameObject);
            }
            catch (Exception e)
            {
                Log.WarnOnce("RadiationLampRework.Apply", e);
            }
        }

        /// <summary>Changes the fuel in this lamp's converter, keeping the flow meters it registered with the game.</summary>
        private void SetConverter(bool burnEnriched)
        {
            ElementConverter.ConsumedElement used = converter.consumedElements[0];
            used.Tag = burnEnriched ? RadiationLampRework.Enriched : RadiationLampRework.Ore;
            used.MassConsumptionRate = burnEnriched ? RadiationLampRework.EnrichedPerSecond : baseUse;
            converter.consumedElements = new[] { used };
            ElementConverter.OutputElement waste = converter.outputElements[0];
            waste.massGenerationRate = burnEnriched ? RadiationLampRework.EnrichedWastePerSecond : baseWaste;
            converter.outputElements = new[] { waste };
        }

        private void DropFuel(Tag fuel)
        {
            if (storage.GetMassAvailable(fuel) > 0f)
            {
                storage.Drop(fuel);
            }
        }

        private void RefreshLight()
        {
            if (beam != null)
            {
                beam.enabled = RadiationLampRework.GivesLight && operational.IsActive;
            }
        }
    }

    /// <summary>The fuel choice in the lamp's side panel (the game's own option list) and its lines in the building's panel.</summary>
    [SkipSaveFileSerialization]
    public sealed class RadiationLampPanel : KMonoBehaviour, FewOptionSideScreen.IFewOptionSideScreen, IGameObjectEffectDescriptor
    {
#pragma warning disable CS0649 // Filled in by the game when the component spawns.
        [MyCmpGet]
        private RadiationLampFuel fuel;
#pragma warning restore CS0649

        public FewOptionSideScreen.IFewOptionSideScreen.Option[] GetOptions()
        {
            return new[]
            {
                MakeOption(RadiationLampRework.Ore, 10f, RadiationLampRework.OreRads),
                MakeOption(RadiationLampRework.Enriched, RadiationLampRework.EnrichedPerSecond * 600f, RadiationLampRework.EnrichedRads),
            };
        }

        private static FewOptionSideScreen.IFewOptionSideScreen.Option MakeOption(Tag element, float perCycle, float rads)
        {
            string tooltip = string.Format(ReworkText.LampFuelTooltip, GameUtil.GetFormattedRads(rads),
                GameUtil.GetFormattedMass(perCycle, GameUtil.TimeSlice.PerCycle));
            return new FewOptionSideScreen.IFewOptionSideScreen.Option(element, ElementLoader.GetElement(element).name, Def.GetUISprite(element), tooltip);
        }

        public void OnOptionSelected(FewOptionSideScreen.IFewOptionSideScreen.Option option)
        {
            fuel.SetFuel(option.tag == RadiationLampRework.Enriched);
        }

        public Tag GetSelectedOption()
        {
            return fuel.enriched ? RadiationLampRework.Enriched : RadiationLampRework.Ore;
        }

        public List<Descriptor> GetDescriptors(GameObject go)
        {
            List<Descriptor> list = new List<Descriptor>();
            CollectDescriptors(go, list);
            return list;
        }

        public void CollectDescriptors(GameObject go, List<Descriptor> descriptors)
        {
            if (!RadiationLampRework.On)
            {
                return;
            }
            RadiationLampFuel burns = go.GetComponent<RadiationLampFuel>();
            string rads = GameUtil.GetFormattedRads(burns != null && burns.enriched ? RadiationLampRework.EnrichedRads : RadiationLampRework.OreRads);
            descriptors.Add(new Descriptor(string.Format(ReworkText.LampRads, rads), string.Format(ReworkText.LampRadsTooltip,
                GameUtil.GetFormattedRads(RadiationLampRework.OreRads), GameUtil.GetFormattedRads(RadiationLampRework.EnrichedRads))));
        }
    }
}
