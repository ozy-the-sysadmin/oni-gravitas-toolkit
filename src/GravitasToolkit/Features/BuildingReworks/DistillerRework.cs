using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.BuildingReworks
{
    /// <summary>
    /// The Algae Distiller gets an optional gas input. While it holds Carbon Dioxide it uses some with the Slime and makes
    /// more Algae and Polluted Water, mass for mass; without, it runs as in the base game.
    /// </summary>
    [FeatureInfo(FeatureCategory.Reworks, "building:AlgaeDistillery", Building = "AlgaeDistillery", Tags = FeatureTags.ChangesBalance, Stage = FeatureStage.Alpha)]
    internal sealed class DistillerRework : BuildingRework
    {
        private const float CarbonDioxideRate = 0.1f;
        private const float AlgaeWithGas = 0.24f;
        private const float PollutedWaterWithGas = 0.46f;

        /// <summary>Bottom left; power and the liquid output share the bottom right, the automation port is in the middle.</summary>
        private static readonly CellOffset PortOffset = new CellOffset(-1, 0);

        private static readonly Tag CarbonDioxide = SimHashes.CarbonDioxide.CreateTag();

        private static DistillerRework instance;

        public DistillerRework()
        {
            instance = this;
        }

        public override string Id => "BuildingReworksDistiller";

        public override string PrefabId => AlgaeDistilleryConfig.ID;

        public override bool IsWanted(Options options) => options.BuildingReworksDistiller;

        public override void Configure(BuildingDef def)
        {
            ElementConverter converter = def.BuildingComplete.GetComponent<ElementConverter>();
            converter.consumedElements = converter.consumedElements.Append(
                new ElementConverter.ConsumedElement(CarbonDioxide, CarbonDioxideRate, isActive: false));
            PipeIntake.AddTo<GasSupply>(def, new ConduitPortInfo(ConduitType.Gas, PortOffset));
        }

        /// <summary>
        /// The Carbon Dioxide side of one distiller. Nothing is saved: the recipe follows from the gas it holds, which
        /// stays in its store, sealed and passed over by the liquid output, when too little is left to use.
        /// </summary>
        [SkipSaveFileSerialization]
        public sealed class GasSupply : PipeIntake, IGameObjectEffectDescriptor
        {
            private const float BufferKg = 10f;
            private const float StartKg = 1f;

            /// <summary>More than the converter uses between two looks, so it never runs out of gas and stops.</summary>
            private const float StopKg = 0.25f;

            private static StatusItem wrongGasStatus;

            private ElementConverter converter;
            private bool withGas;

            protected override SimHashes Wanted => SimHashes.CarbonDioxide;

            protected override bool IsOn => instance.Active;

            protected override float Room => Mathf.Min(BufferKg - Held, storage.RemainingCapacity());

            protected override bool ShowEmptyPipe => !withGas;

            private float Held => storage.GetMassAvailable(CarbonDioxide);

            protected override StatusItem WrongElementStatus => wrongGasStatus ??= new StatusItem("GravitasToolkit_DistillerWrongGas",
                ReworkText.DistillerWrongGas, ReworkText.DistillerWrongGasTooltip, "", StatusItem.IconType.Exclamation,
                NotificationType.BadMinor, false, OverlayModes.GasConduits.ID);

            protected override void OnSpawn()
            {
                converter = GetComponent<ElementConverter>();
                base.OnSpawn();
            }

            protected override void Refresh()
            {
                bool now = IsOn && Held >= (withGas ? StopKg : StartKg);
                if (now == withGas)
                {
                    return;
                }
                withGas = now;
                Recipes.BeginSwitch(converter);
                Recipes.SetInput(converter, CarbonDioxide, withGas);
                Recipes.SetOutput(converter, SimHashes.Algae, withGas ? AlgaeWithGas : AlgaeDistilleryConfig.ALGAE_PER_SECOND);
                Recipes.SetOutput(converter, SimHashes.DirtyWater, withGas ? PollutedWaterWithGas : AlgaeDistilleryConfig.DIRTY_WATER_PER_SECOND);
                storage.Trigger((int)GameHashes.OnStorageChange, gameObject);
            }

            public List<Descriptor> GetDescriptors(GameObject go) => Recipes.Descriptors(this, go);

            public void CollectDescriptors(GameObject go, List<Descriptor> descriptors)
            {
                if (!withGas)
                {
                    string gas = Recipes.PerSecond(CarbonDioxideRate);
                    descriptors.Add(new Descriptor(string.Format(ReworkText.DistillerAlternative, gas),
                        string.Format(ReworkText.DistillerAlternativeTooltip, gas, Recipes.PerSecond(AlgaeWithGas), Recipes.PerSecond(PollutedWaterWithGas))));
                }
            }
        }
    }
}
