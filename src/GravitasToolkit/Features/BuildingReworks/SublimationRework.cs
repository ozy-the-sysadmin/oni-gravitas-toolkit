using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using KSerialization;
using UnityEngine;

namespace GravitasToolkit.Features.BuildingReworks
{
    /// <summary>
    /// The Sublimation Station can also take Polluted Mud, chosen in its side panel: the mud's Polluted Dirt becomes
    /// Polluted Oxygen at the station's usual rate and its Polluted Water spills on the floor.
    /// </summary>
    [FeatureInfo(FeatureCategory.Reworks, "building:SublimationStation", Building = "SublimationStation", Tags = FeatureTags.ChangesBalance | FeatureTags.SavedWithColony, Dlc = FeatureDlc.SpacedOut, Stage = FeatureStage.Alpha)]
    internal sealed class SublimationRework : BuildingRework
    {
        private const float DirtOxygen = 0.66f;
        private const float MudOxygen = 0.264f;
        private const float MudWater = 0.6f;

        private static readonly Tag Dirt = SimHashes.ToxicSand.CreateTag();
        private static readonly Tag Mud = SimHashes.ToxicMud.CreateTag();

        private static SublimationRework instance;

        public SublimationRework()
        {
            instance = this;
        }

        public override string Id => "BuildingReworksSublimation";

        public override string PrefabId => SublimationStationConfig.ID;

        public override bool IsWanted(Options options) => options.BuildingReworksSublimation;

        public override void Configure(BuildingDef def)
        {
            GameObject go = def.BuildingComplete;
            ElementConverter converter = go.GetComponent<ElementConverter>();
            converter.consumedElements = converter.consumedElements.Append(
                new ElementConverter.ConsumedElement(Mud, converter.consumedElements[0].MassConsumptionRate, isActive: false));
            ElementConverter.OutputElement gas = converter.outputElements[0];
            converter.outputElements = converter.outputElements.Append(new ElementConverter.OutputElement(MudWater, SimHashes.DirtyWater,
                gas.minOutputTemperature, useEntityTemperature: false, storeOutput: false, gas.outputElementOffset.x, gas.outputElementOffset.y,
                isActive: false));
            go.AddOrGet<StationMaterial>();
            go.AddOrGet<StationRecipe>();
            go.AddOrGet<CopyBuildingSettings>();
        }

        public override void KeepSavedData(BuildingDef def)
        {
            PrefabComponents.KeepIfSaved<StationMaterial>(def.BuildingComplete);
        }

        /// <summary>The material chosen for one station. Apart from the rest so that, loaded with the rework off, no side panel comes with it.</summary>
        [SerializationConfig(MemberSerialization.OptIn)]
        public sealed class StationMaterial : KMonoBehaviour
        {
            [Serialize]
            public bool mud;

            protected override void OnSpawn()
            {
                base.OnSpawn();
                try
                {
                    // Of no use to a station of the base game.
                    if (!instance.Active)
                    {
                        GetComponent<Storage>().Drop(Mud);
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("SublimationRework.StationMaterial", e);
                }
            }
        }

        /// <summary>
        /// Runs one station on its chosen material: recipe, deliveries, the choice in the side panel and Copy Settings.
        /// What it holds of the other material is dropped beside it.
        /// </summary>
        [SkipSaveFileSerialization]
        public sealed class StationRecipe : KMonoBehaviour, FewOptionSideScreen.IFewOptionSideScreen, IGameObjectEffectDescriptor
        {
            private static readonly Action<object, object> OnCopySettingsDelegate = (component, data) => ((StationRecipe)component).OnCopySettings(data);

            private StationMaterial material;
            private Storage storage;
            private ElementConverter converter;
            private ManualDeliveryKG delivery;

            protected override void OnSpawn()
            {
                base.OnSpawn();
                try
                {
                    material = GetComponent<StationMaterial>();
                    storage = GetComponent<Storage>();
                    converter = GetComponent<ElementConverter>();
                    delivery = GetComponent<ManualDeliveryKG>();
                    Subscribe((int)GameHashes.CopySettings, OnCopySettingsDelegate, this);
                    Apply();
                }
                catch (Exception e)
                {
                    Log.WarnOnce("SublimationRework.OnSpawn", e);
                }
            }

            private void Choose(bool mud)
            {
                if (mud != material.mud)
                {
                    material.mud = mud;
                    Apply();
                }
            }

            private void Apply()
            {
                bool mud = material.mud;
                Recipes.BeginSwitch(converter);
                Recipes.SetInput(converter, Dirt, !mud);
                Recipes.SetInput(converter, Mud, mud);
                Recipes.SetOutput(converter, SimHashes.ContaminatedOxygen, mud ? MudOxygen : DirtOxygen);
                Recipes.SetOutput(converter, SimHashes.DirtyWater, mud ? MudWater : 0f);
                // The converter shares the germs out over all its outputs, active or not: an unused one would lose its part.
                converter.totalDiseaseWeight = 0f;
                foreach (ElementConverter.OutputElement output in converter.outputElements)
                {
                    if (output.IsActive)
                    {
                        converter.totalDiseaseWeight += output.diseaseWeight;
                    }
                }
                Tag wanted = mud ? Mud : Dirt;
                if (delivery.RequestedItemTag != wanted)
                {
                    delivery.RequestedItemTag = wanted;
                }
                storage.Drop(mud ? Dirt : Mud);
                storage.Trigger((int)GameHashes.OnStorageChange, gameObject);
            }

            private void OnCopySettings(object data)
            {
                try
                {
                    if (data is GameObject source && source.TryGetComponent(out StationMaterial other))
                    {
                        Choose(other.mud);
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("SublimationRework.CopySettings", e);
                }
            }

            public FewOptionSideScreen.IFewOptionSideScreen.Option[] GetOptions()
            {
                return new[]
                {
                    Option(Dirt, string.Format(ReworkText.SublimationDirtTooltip, Recipes.PerSecond(DirtOxygen))),
                    Option(Mud, string.Format(ReworkText.SublimationMudTooltip, Recipes.PerSecond(MudOxygen), Recipes.PerSecond(MudWater))),
                };
            }

            private static FewOptionSideScreen.IFewOptionSideScreen.Option Option(Tag element, string tooltip)
            {
                return new FewOptionSideScreen.IFewOptionSideScreen.Option(element, ElementLoader.GetElement(element).name, Def.GetUISprite(element), tooltip);
            }

            public void OnOptionSelected(FewOptionSideScreen.IFewOptionSideScreen.Option option)
            {
                try
                {
                    Choose(option.tag == Mud);
                }
                catch (Exception e)
                {
                    Log.WarnOnce("SublimationRework.OnOptionSelected", e);
                }
            }

            public Tag GetSelectedOption()
            {
                return material.mud ? Mud : Dirt;
            }

            public List<Descriptor> GetDescriptors(GameObject go) => Recipes.Descriptors(this, go);

            public void CollectDescriptors(GameObject go, List<Descriptor> descriptors)
            {
                // The station's own lines are those of the chosen material; the build menu shows Polluted Dirt's.
                if (material == null || !material.mud)
                {
                    descriptors.Add(new Descriptor(ReworkText.SublimationAlternative,
                        string.Format(ReworkText.SublimationMudTooltip, Recipes.PerSecond(MudOxygen), Recipes.PerSecond(MudWater))));
                }
            }
        }
    }
}
