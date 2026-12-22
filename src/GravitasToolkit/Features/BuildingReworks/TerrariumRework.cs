using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using HarmonyLib;
using UnityEngine;

namespace GravitasToolkit.Features.BuildingReworks
{
    /// <summary>
    /// The Algae Terrarium also runs on Polluted Water, from a liquid pipe or from the pool its bottom tile stands in,
    /// and then makes no waste; it absorbs more Carbon Dioxide. <see cref="Tank"/> picks the recipe of each terrarium.
    /// The terrarium's state machine asks for Water by name and waits for its waste to be emptied: the two patches
    /// answer for the recipe in use.
    /// </summary>
    [FeatureInfo(FeatureCategory.Reworks, "building:AlgaeHabitat", Building = "AlgaeHabitat", Tags = FeatureTags.ChangesBalance, Stage = FeatureStage.Alpha)]
    internal sealed class TerrariumRework : BuildingRework
    {
        private const float PollutedWaterRate = 0.01f;

        /// <summary>
        /// Polluted Water kept as input. Small, because it is of no use to a terrarium of the base game and stays in it
        /// when the option is turned off.
        /// </summary>
        private const float BufferKg = 12f;

        private const float PoolRate = 1.2f;

        private static readonly CellOffset PortOffset = new CellOffset(0, 0);
        private static readonly Tag PollutedWater = SimHashes.DirtyWater.CreateTag();

        private static TerrariumRework instance;

        /// <summary>The prefab's Carbon Dioxide intake; every terrarium follows its rate.</summary>
        private static ElementConsumer prefabIntake;
        private static float baseIntakeRate;

        public TerrariumRework()
        {
            instance = this;
        }

        public override string Id => "BuildingReworksTerrarium";

        public override string PrefabId => AlgaeHabitatConfig.ID;

        public override bool IsWanted(Options options) => options.BuildingReworksTerrarium;

        protected override void InstallPatches()
        {
            base.InstallPatches();
            Postfix(AccessTools.Method(typeof(AlgaeHabitat.SMInstance), nameof(AlgaeHabitat.SMInstance.HasEnoughMass)),
                nameof(HasEnoughMass_Postfix), "AlgaeHabitat.SMInstance.HasEnoughMass");
            Postfix(AccessTools.Method(typeof(AlgaeHabitat.SMInstance), nameof(AlgaeHabitat.SMInstance.NeedsEmptying)),
                nameof(NeedsEmptying_Postfix), "AlgaeHabitat.SMInstance.NeedsEmptying");
        }

        public override void Configure(BuildingDef def)
        {
            GameObject go = def.BuildingComplete;
            ElementConverter converter = go.GetComponent<ElementConverter>();
            converter.consumedElements = converter.consumedElements.Append(
                new ElementConverter.ConsumedElement(PollutedWater, PollutedWaterRate, isActive: false));

            foreach (ElementConsumer consumer in go.GetComponents<ElementConsumer>())
            {
                if (consumer.elementToConsume == SimHashes.CarbonDioxide)
                {
                    prefabIntake = consumer;
                    baseIntakeRate = consumer.consumptionRate;
                    SetIntakeRate();
                }
            }

            // Polluted Water gives off gas from a store that is not sealed.
            go.GetComponent<Storage>().SetDefaultStoredItemModifiers(Storage.StandardSealedStorage);

            PassiveElementConsumer pool = go.AddComponent<PassiveElementConsumer>();
            pool.elementToConsume = SimHashes.DirtyWater;
            pool.consumptionRate = PoolRate;
            pool.consumptionRadius = 1;
            pool.capacityKG = BufferKg;
            pool.storeOnConsume = true;
            pool.showDescriptor = false;
            pool.showInStatusPanel = false;
            pool.isRequired = false;
            // The tank turns it on and off, not the building's activity.
            pool.ignoreActiveChanged = true;

            PipeIntake.AddTo<Tank>(def, new ConduitPortInfo(ConduitType.Liquid, PortOffset));
        }

        public override void OnOptionsChanged()
        {
            if (prefabIntake != null)
            {
                SetIntakeRate();
            }
        }

        private static void SetIntakeRate()
        {
            prefabIntake.consumptionRate = baseIntakeRate * (1f + Options.Instance.BuildingReworksTerrariumCarbonDioxide / 100f);
        }

        private static bool RunsOnPollutedWater(ElementConverter converter)
        {
            foreach (ElementConverter.ConsumedElement consumed in converter.consumedElements)
            {
                if (consumed.Tag == PollutedWater)
                {
                    return consumed.IsActive;
                }
            }
            return false;
        }

        private static void HasEnoughMass_Postfix(AlgaeHabitat.SMInstance __instance, Tag tag, ref bool __result)
        {
            if (!instance.Active || __result || tag != GameTags.Water)
            {
                return;
            }
            try
            {
                __result = __instance.converter.HasEnoughMass(PollutedWater);
            }
            catch (Exception e)
            {
                Log.WarnOnce("TerrariumRework.HasEnoughMass", e);
            }
        }

        private static void NeedsEmptying_Postfix(AlgaeHabitat.SMInstance __instance, ref bool __result)
        {
            if (!instance.Active || !__result)
            {
                return;
            }
            try
            {
                __result = !RunsOnPollutedWater(__instance.converter);
            }
            catch (Exception e)
            {
                Log.WarnOnce("TerrariumRework.NeedsEmptying", e);
            }
        }

        /// <summary>
        /// The Polluted Water side of one terrarium. It runs on Polluted Water as long as it holds some, on Water
        /// otherwise, never on both; Water left in the tank waits until the Polluted Water is gone. While a pipe ends at
        /// the port or the tank stands in Polluted Water, nobody carries Water to it, and the Polluted Water an earlier
        /// run on Water left to be emptied is used first. Nothing is saved: the recipe follows from the contents.
        /// </summary>
        [SkipSaveFileSerialization]
        public sealed class Tank : PipeIntake, IGameObjectEffectDescriptor
        {
            private const string PauseReason = "Polluted Water is supplied";

            /// <summary>To leave Water for Polluted Water the tank waits for this much, so a trickle does not switch it back and forth.</summary>
            private const float SwitchKg = 1f;

            private const float StartKg = 0.1f;

            /// <summary>A few seconds of use: the recipe changes before the converter runs dry and the tank stops.</summary>
            private const float StopKg = 0.03f;

            private static StatusItem wrongLiquidStatus;

            private Storage waste;
            private ElementConverter oxygen;
            private ElementConverter wasteMaker;
            private ManualDeliveryKG waterDelivery;
            private PassiveElementConsumer pool;
            private ElementConsumer intake;
            private bool polluted;
            private bool usingWaste;

            protected override SimHashes Wanted => SimHashes.DirtyWater;

            protected override bool IsOn => instance.Active;

            protected override float Room => usingWaste ? 0f : BufferKg - Held;

            protected override bool ShowEmptyPipe => Held < StopKg;

            private float Held => storage.GetMassAvailable(PollutedWater);

            protected override StatusItem WrongElementStatus => wrongLiquidStatus ??= new StatusItem("GravitasToolkit_TerrariumWrongLiquid",
                ReworkText.TerrariumWrongLiquid, ReworkText.TerrariumWrongLiquidTooltip, "", StatusItem.IconType.Exclamation,
                NotificationType.BadMinor, false, OverlayModes.LiquidConduits.ID);

            protected override void OnSpawn()
            {
                ElementConverter[] converters = GetComponents<ElementConverter>();
                oxygen = converters[0];
                wasteMaker = converters[1];
                waste = GetComponent<AlgaeHabitat>().pollutedWaterStorage;
                foreach (ManualDeliveryKG delivery in GetComponents<ManualDeliveryKG>())
                {
                    if (delivery.RequestedItemTag == GameTags.Water)
                    {
                        waterDelivery = delivery;
                    }
                }
                foreach (ElementConsumer consumer in GetComponents<ElementConsumer>())
                {
                    if (consumer.elementToConsume == SimHashes.DirtyWater)
                    {
                        pool = (PassiveElementConsumer)consumer;
                    }
                    else if (consumer.elementToConsume == SimHashes.CarbonDioxide)
                    {
                        intake = consumer;
                    }
                }
                base.OnSpawn();
            }

            protected override void Refresh()
            {
                if (intake.consumptionRate != prefabIntake.consumptionRate)
                {
                    intake.consumptionRate = prefabIntake.consumptionRate;
                    intake.RefreshConsumptionRate();
                }

                bool on = IsOn;
                bool supplied = on && (Attached || Grid.Element[Grid.PosToCell(this)].id == SimHashes.DirtyWater);
                waterDelivery.Pause(supplied, PauseReason);

                float needed = polluted ? StopKg : oxygen.HasEnoughMass(GameTags.Water) ? SwitchKg : StartKg;
                bool nowPolluted = on && Held >= needed;
                if (nowPolluted != polluted)
                {
                    polluted = nowPolluted;
                    ApplyRecipe();
                }

                float waiting = polluted && supplied ? waste.GetMassAvailable(PollutedWater) : 0f;
                usingWaste = waiting > 0f;
                pool.EnableConsumption(on && !usingWaste);
                float held = Held;
                if (usingWaste && held < BufferKg / 2f)
                {
                    waste.Transfer(storage, PollutedWater, BufferKg - held, hide_popups: true);
                }
            }

            private void ApplyRecipe()
            {
                Recipes.BeginSwitch(oxygen);
                Recipes.BeginSwitch(wasteMaker);
                Recipes.SetInput(oxygen, GameTags.Water, !polluted);
                Recipes.SetInput(oxygen, PollutedWater, polluted);
                wasteMaker.outputElements[0].IsActive = !polluted;
                // The terrarium's state machine looks at its supplies only on this event.
                storage.Trigger((int)GameHashes.OnStorageChange, gameObject);
            }

            public List<Descriptor> GetDescriptors(GameObject go) => Recipes.Descriptors(this, go);

            public void CollectDescriptors(GameObject go, List<Descriptor> descriptors)
            {
                if (!polluted)
                {
                    string rate = Recipes.PerSecond(PollutedWaterRate);
                    descriptors.Add(new Descriptor(string.Format(ReworkText.TerrariumAlternative, rate),
                        string.Format(ReworkText.TerrariumAlternativeTooltip, rate)));
                }
            }
        }
    }
}
