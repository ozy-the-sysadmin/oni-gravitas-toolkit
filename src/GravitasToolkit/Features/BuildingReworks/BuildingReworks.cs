using System;
using GravitasToolkit.Core;
using HarmonyLib;

namespace GravitasToolkit.Features.BuildingReworks
{
    /// <summary>
    /// Gives nine base-game buildings that are rarely worth building a job of their own. Each building is one
    /// <see cref="BuildingRework"/> with its own switch, all on by default; a part that is off, or that fails on this
    /// game build, leaves its building as the game made it. Ports, materials and recipes are set on the building defs
    /// while they are registered, so every switch needs a restart; buildings already in a colony follow their def.
    /// </summary>
    [FeatureInfo(FeatureCategory.Buildings, "building:AlgaeHabitat|building:IceCooledFan", Tags = FeatureTags.ChangesBalance | FeatureTags.SavedWithColony,
        Stage = FeatureStage.Alpha)]
    internal sealed class BuildingReworks : Feature
    {
        private static BuildingReworks instance;

        private static readonly BuildingRework[] parts =
        {
            new TerrariumRework(),
            new IceFanRework(),
            new DistillerRework(),
            new HydrofanRework(),
            new OreScrubberRework(),
            new IncubatorRework(),
            new SublimationRework(),
            new SteamEngineRework(),
            new RadiationLampRework(),
        };

        public BuildingReworks()
        {
            instance = this;
        }

        public override string Id => "BuildingReworks";

        public override bool IsWanted(Options options) => options.BuildingReworks;

        internal static bool IsOn => instance.Active;

        protected override void InstallPatches()
        {
            PatchRegistration();
            foreach (BuildingRework part in parts)
            {
                part.Install(this, part.IsWanted(Options.Instance));
            }
        }

        protected override void KeepWhileOff()
        {
            PatchRegistration();
        }

        private void PatchRegistration()
        {
            Postfix(AccessTools.Method(typeof(BuildingConfigManager), nameof(BuildingConfigManager.RegisterBuilding)),
                nameof(RegisterBuilding_Postfix), "BuildingConfigManager.RegisterBuilding");
        }

        // Runs once per building config at start-up, after its three prefabs exist.
        private static void RegisterBuilding_Postfix(BuildingConfigManager __instance, IBuildingConfig config)
        {
            if (!__instance.configTable.TryGetValue(config, out BuildingDef def) || def == null || def.BuildingComplete == null)
            {
                return;
            }
            foreach (BuildingRework part in parts)
            {
                if (part.PrefabId != def.PrefabID)
                {
                    continue;
                }
                try
                {
                    if (part.Active)
                    {
                        part.Configure(def);
                    }
                    else
                    {
                        part.KeepSavedData(def);
                    }
                }
                catch (Exception e)
                {
                    part.MarkBroken("configuring " + def.PrefabID + " threw: " + e);
                }
            }
        }
    }
}
