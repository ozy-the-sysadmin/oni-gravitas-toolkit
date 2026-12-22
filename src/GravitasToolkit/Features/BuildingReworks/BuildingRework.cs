using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using HarmonyLib;

namespace GravitasToolkit.Features.BuildingReworks
{
    /// <summary>
    /// A feature that gives one base-game building a job of its own. Ports, materials and recipes are set on the building
    /// def while it is registered, so its switch needs a restart; buildings already in a colony follow their def.
    /// </summary>
    internal abstract class BuildingRework : Feature
    {
        private static readonly Dictionary<string, BuildingRework> byPrefab = new Dictionary<string, BuildingRework>();

        /// <summary>One postfix serves every rework.</summary>
        private static bool registrationPatched;

        /// <summary>The building it changes.</summary>
        public abstract string PrefabId { get; }

        /// <summary>Changes the def and its prefabs, once at start-up.</summary>
        public virtual void Configure(BuildingDef def)
        {
        }

        /// <summary>While off: declares the saved components a colony may already have (<see cref="PrefabComponents.KeepIfSaved{T}"/>).</summary>
        public virtual void KeepSavedData(BuildingDef def)
        {
        }

        protected override void InstallPatches()
        {
            FollowRegistration();
        }

        protected override void KeepWhileOff()
        {
            FollowRegistration();
        }

        private void FollowRegistration()
        {
            byPrefab[PrefabId] = this;
            registrationPatched = registrationPatched || PatchShared(typeof(BuildingRework),
                AccessTools.Method(typeof(BuildingConfigManager), nameof(BuildingConfigManager.RegisterBuilding)),
                "BuildingConfigManager.RegisterBuilding", postfix: nameof(RegisterBuilding_Postfix));
        }

        // Runs once per building config at start-up, after its three prefabs exist.
        private static void RegisterBuilding_Postfix(BuildingConfigManager __instance, IBuildingConfig config)
        {
            if (!__instance.configTable.TryGetValue(config, out BuildingDef def) || def == null || def.BuildingComplete == null
                || !byPrefab.TryGetValue(def.PrefabID, out BuildingRework rework))
            {
                return;
            }
            try
            {
                if (rework.Active)
                {
                    rework.Configure(def);
                }
                else
                {
                    rework.KeepSavedData(def);
                }
            }
            catch (Exception e)
            {
                rework.MarkBroken("configuring " + def.PrefabID + " threw: " + e);
            }
        }
    }
}
