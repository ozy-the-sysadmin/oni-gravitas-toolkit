using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>The patches behind the space traits and colony bonuses that are not plain attributes. Each runs only while the option is on.</summary>
    internal sealed partial class SpaceTraits
    {
        public const float SteadyHandsRate = 1.2f;
        public const float NavigatorTelescope = 1.5f;
        private const int PeekRadius = 2;

        private static readonly List<MinionIdentity> crewScratch = new List<MinionIdentity>();

        private void InstallTraitPatches()
        {
            Prefix(AccessTools.Method(typeof(ResourceHarvestModule.StatesInstance), nameof(ResourceHarvestModule.StatesInstance.HarvestFromPOI)),
                nameof(HarvestFromPOI_Prefix), "ResourceHarvestModule.StatesInstance.HarvestFromPOI");
            Postfix(AccessTools.Method(typeof(ClusterTelescope.ClusterTelescopeWorkable), nameof(ClusterTelescope.ClusterTelescopeWorkable.GetEfficiencyMultiplier)),
                nameof(TelescopeEfficiency_Postfix), "ClusterTelescope.ClusterTelescopeWorkable.GetEfficiencyMultiplier");
            Prefix(AccessTools.Method(typeof(ClusterTraveler), nameof(ClusterTraveler.AdvancePathOneStep)),
                nameof(AdvancePathOneStep_Prefix), "ClusterTraveler.AdvancePathOneStep");
            Postfix(AccessTools.Method(typeof(LightMonitor), "CheckLightLevel"), nameof(CheckLightLevel_Postfix), "LightMonitor.CheckLightLevel");
            Prefix(AccessTools.Method(typeof(HarvestablePOIStates.Instance), nameof(HarvestablePOIStates.Instance.RechargePOI)),
                nameof(RechargePOI_Prefix), "HarvestablePOIStates.Instance.RechargePOI");
            // The getter is a one-line field read the JIT may inline, so its callers read it through FuelPerDistance instead.
            Transpiler(AccessTools.Method(typeof(Clustercraft), "BurnFromTank"), nameof(Fuel_Transpiler), "Clustercraft.BurnFromTank");
            Transpiler(AccessTools.PropertyGetter(typeof(CraftModuleInterface), nameof(CraftModuleInterface.Range)), nameof(Fuel_Transpiler), "CraftModuleInterface.Range");
            Transpiler(AccessTools.PropertyGetter(typeof(CraftModuleInterface), nameof(CraftModuleInterface.FuelPerHex)), nameof(Fuel_Transpiler), "CraftModuleInterface.FuelPerHex");
            Transpiler(AccessTools.PropertyGetter(typeof(CraftModuleInterface), nameof(CraftModuleInterface.MaxRange)), nameof(Fuel_Transpiler), "CraftModuleInterface.MaxRange");
            Postfix(AccessTools.Method(typeof(Game), nameof(Game.OnSpawn)), nameof(Game_OnSpawn_Postfix), "Game.OnSpawn");
            ForgetOnSceneLoad(SpaceBonuses.ResetSurvey);
        }

        private static void Game_OnSpawn_Postfix()
        {
            try
            {
                SpaceBonuses.ApplySurvey();
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceTraits.GameSpawn", e);
            }
        }

        /// <summary>Drillcone: Steady Hands aboard ×1.2, Harvest techniques ×1.1, together at most ×1.25.</summary>
        private static void HarvestFromPOI_Prefix(ResourceHarvestModule.StatesInstance __instance, ref float dt)
        {
            try
            {
                dt *= HarvestRate(__instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceTraits.Harvest", e);
            }
        }

        /// <summary>The traits' and bonuses' drilling factor for one drillcone (1 while the option is off).</summary>
        public static float HarvestRate(ResourceHarvestModule.StatesInstance drill)
        {
            if (!IsActive || drill == null)
            {
                return 1f;
            }
            float rate = SpaceBonuses.Has(SpaceBonuses.HarvestTechniques) ? SpaceBonuses.HarvestTechniquesRate : 1f;
            Clustercraft craft = drill.GetComponent<RocketModuleCluster>()?.CraftInterface?.GetComponent<Clustercraft>();
            if (craft != null && SpaceCrew.AnyoneTagged(craft, SteadyHandsTag, crewScratch))
            {
                rate *= SteadyHandsRate;
            }
            return Mathf.Min(rate, SpaceBonuses.HarvestCap);
        }

        private static void TelescopeEfficiency_Postfix(WorkerBase worker, ref float __result)
        {
            if (IsActive && worker != null && worker.gameObject.HasTag(NavigatorTag))
            {
                __result *= NavigatorTelescope;
            }
        }

        /// <summary>A rocket reveals the hexes it flies through and peeks around them: one ring more with a Navigator aboard.</summary>
        private static void AdvancePathOneStep_Prefix(ClusterTraveler __instance)
        {
            try
            {
                if (__instance.peekRadius != PeekRadius && __instance.peekRadius != PeekRadius + 1)
                {
                    return;
                }
                Clustercraft craft = __instance.GetComponent<Clustercraft>();
                if (craft == null)
                {
                    return;
                }
                __instance.peekRadius = IsActive && SpaceCrew.AnyoneTagged(craft, NavigatorTag, crewScratch) ? PeekRadius + 1 : PeekRadius;
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceTraits.Peek", e);
            }
        }

        /// <summary>Sun-Hardened: the light it feels never reaches sunburn level (it keeps the "pleasant light" bonus).</summary>
        private static void CheckLightLevel_Postfix(LightMonitor.Instance smi)
        {
            try
            {
                if (!IsActive || !smi.gameObject.HasTag(SunHardenedTag))
                {
                    return;
                }
                float limit = TUNING.DUPLICANTSTATS.STANDARD.Light.LUX_SUNBURN - 1f;
                if (smi.sm.lightLevel.Get(smi) > limit)
                {
                    smi.sm.lightLevel.Set(limit, smi);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceTraits.Sunburn", e);
            }
        }

        private static void RechargePOI_Prefix(ref float dt)
        {
            if (IsActive && SpaceBonuses.Has(SpaceBonuses.FieldResonance))
            {
                dt *= SpaceBonuses.FieldResonanceRate;
            }
        }

        /// <summary>Fuel per distance of an engine, with Star charts.</summary>
        public static float FuelPerDistance(RocketModulePerformance performance)
        {
            float fuel = performance.fuelKilogramPerDistance;
            return IsActive && SpaceBonuses.Has(SpaceBonuses.StarCharts) ? fuel * SpaceBonuses.StarChartsFuel : fuel;
        }

        private static IEnumerable<CodeInstruction> Fuel_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo getter = AccessTools.PropertyGetter(typeof(RocketModulePerformance), nameof(RocketModulePerformance.FuelKilogramPerDistance));
            MethodInfo ours = AccessTools.Method(typeof(SpaceTraits), nameof(FuelPerDistance));
            int found = 0;
            foreach (CodeInstruction instruction in instructions)
            {
                if ((instruction.opcode == OpCodes.Callvirt || instruction.opcode == OpCodes.Call) && instruction.operand as MethodInfo == getter)
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = ours;
                    found++;
                }
                yield return instruction;
            }
            if (found == 0)
            {
                throw new InvalidOperationException("RocketModulePerformance.FuelKilogramPerDistance not read here");
            }
        }
    }
}
