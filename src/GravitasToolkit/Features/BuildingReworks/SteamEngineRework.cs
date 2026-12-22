using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using KSerialization;
using UnityEngine;

namespace GravitasToolkit.Features.BuildingReworks
{
    /// <summary>The hotter the steam aboard at launch, the more power the engine has for that flight.</summary>
    [FeatureInfo(FeatureCategory.Reworks, "building:SteamEngineCluster", Building = "SteamEngineCluster", Tags = FeatureTags.ChangesBalance | FeatureTags.SavedWithColony, Dlc = FeatureDlc.SpacedOut, Stage = FeatureStage.Alpha)]
    internal sealed class SteamEngineRework : BuildingRework
    {
        internal const float ColdSteam = 423.15f;
        internal static float DegreesPerPower => Options.Instance.BuildingReworksSteamEngineDegrees;
        internal const float MostBonus = 13f;

        private static SteamEngineRework instance;

        public SteamEngineRework()
        {
            instance = this;
        }

        internal static bool On => instance.Active;

        public override string Id => "BuildingReworksSteamEngine";

        public override string PrefabId => SteamEngineClusterConfig.ID;

        public override bool IsWanted(Options options) => options.BuildingReworksSteamEngine;

        public override void Configure(BuildingDef def)
        {
            def.BuildingComplete.AddOrGet<SteamEnginePower>();
        }

        public override void KeepSavedData(BuildingDef def)
        {
            PrefabComponents.KeepIfSaved<SteamEnginePower>(def.BuildingComplete);
        }

        /// <summary>To one decimal: the game's rocket panels print the number as it is.</summary>
        internal static float Bonus(float temperature)
        {
            return Mathf.Round(Mathf.Clamp((temperature - ColdSteam) / DegreesPerPower, 0f, MostBonus) * 10f) / 10f;
        }
    }

    /// <summary>
    /// The power of one Steam Engine. On the ground it follows the steam aboard; a launch fixes it until the landing,
    /// because the tank empties on the way. Written to the engine's own copy of its performance figures, which every
    /// speed and power reading of the game goes through. Top-level class: the save file names it, so its name and its
    /// field names must not change.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class SteamEnginePower : KMonoBehaviour, ISim1000ms, IGameObjectEffectDescriptor
    {
        /// <summary>Power added for the flight under way; 0 on the ground, and for a rocket launched without the rework.</summary>
        [Serialize]
        public float flightBonus;

#pragma warning disable CS0649 // Filled in by the game when the component spawns.
        [MyCmpGet]
        private RocketModuleCluster module;

        [MyCmpGet]
        private FuelTank tank;
#pragma warning restore CS0649

        private float basePower;

        private static readonly Action<object, object> OnLaunchDelegate = (component, data) => ((SteamEnginePower)component).OnLaunch();

        protected override void OnSpawn()
        {
            base.OnSpawn();
            basePower = module.performanceStats.EnginePower;
            // Sent before the first hex's fuel is burnt.
            Subscribe((int)GameHashes.DoLaunchRocket, OnLaunchDelegate, this);
            Refresh();
        }

        public void Sim1000ms(float dt)
        {
            Refresh();
        }

        private void OnLaunch()
        {
            try
            {
                flightBonus = SteamEngineRework.On ? SteamBonus() : 0f;
                Refresh();
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteamEngineRework.Launch", e);
            }
        }

        private void Refresh()
        {
            try
            {
                bool grounded = this.HasTag(GameTags.RocketOnGround);
                if (grounded)
                {
                    flightBonus = 0f;
                }
                float power = basePower + (!SteamEngineRework.On ? 0f : grounded ? SteamBonus() : flightBonus);
                RocketModulePerformance stats = module.performanceStats;
                if (stats.EnginePower != power)
                {
                    module.performanceStats = new RocketModulePerformance(stats.Burden, stats.FuelKilogramPerDistance, power);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteamEngineRework.Refresh", e);
            }
        }

        /// <summary>From the average temperature of the steam aboard, by mass.</summary>
        private float SteamBonus()
        {
            float mass = 0f;
            float heat = 0f;
            foreach (GameObject item in tank.storage.items)
            {
                if (item != null && item.HasTag(tank.FuelType))
                {
                    PrimaryElement steam = item.GetComponent<PrimaryElement>();
                    mass += steam.Mass;
                    heat += steam.Mass * steam.Temperature;
                }
            }
            return mass > 0f ? SteamEngineRework.Bonus(heat / mass) : 0f;
        }

        public List<Descriptor> GetDescriptors(GameObject go)
        {
            List<Descriptor> list = new List<Descriptor>();
            CollectDescriptors(go, list);
            return list;
        }

        public void CollectDescriptors(GameObject go, List<Descriptor> descriptors)
        {
            if (!SteamEngineRework.On)
            {
                return;
            }
            string step = GameUtil.GetFormattedTemperature(SteamEngineRework.DegreesPerPower, interpretation: GameUtil.TemperatureInterpretation.Relative);
            string cold = GameUtil.GetFormattedTemperature(SteamEngineRework.ColdSteam);
            string hot = GameUtil.GetFormattedTemperature(SteamEngineRework.ColdSteam + SteamEngineRework.DegreesPerPower * SteamEngineRework.MostBonus);
            descriptors.Add(new Descriptor(string.Format(ReworkText.SteamPower, step, cold),
                string.Format(ReworkText.SteamPowerTooltip, SteamEngineRework.MostBonus, hot)));
        }
    }
}
