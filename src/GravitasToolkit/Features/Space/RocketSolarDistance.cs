using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using GravitasToolkit.Core;
using GravitasToolkit.Features.NewColony;
using HarmonyLib;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// "Rocket solar panels by distance" (Spaced Out), for colonies with a sun. In flight a rocket's Solar Panel Module
    /// makes a flat 60 W (ModuleSolarPanel.EnergySim200ms); here it follows the light of the rocket's hex instead:
    /// 60 W × clamp(lux / 40,000, 0.25, 1.25), so 15 W at the rim and 75 W beside the sun (40,000 lux is the game's
    /// Spaced Out default sunlight). A transpiler turns the method's three 60 W constants (the in-flight value, the cap
    /// and the meter's scale) into <see cref="Watts"/>, which gives 60 when landed, off, or without a sun. Nothing saved.
    /// </summary>
    [FeatureInfo(FeatureCategory.WorldGeneration, "building:SolarPanelModule", Tags = FeatureTags.ChangesBalance, Dlc = FeatureDlc.SpacedOut,
        Summary = "Colonies with a sun: rocket solar panels make 15 W at the edge of the starmap and up to 75 W beside the sun.")]
    internal sealed class RocketSolarDistance : Feature
    {
        private const float VanillaWatts = 60f;
        private const float ReferenceLux = 40000f;
        private const float MinFactor = 0.25f;
        private const float MaxFactor = 1.25f;

        private static RocketSolarDistance instance;

        public RocketSolarDistance()
        {
            instance = this;
        }

        public override string Id => "RocketSolarDistance";

        public override bool IsWanted(Options options) => ExpandedStarmap.On(options) && options.RocketSolarDistance;

        public static bool IsActive => instance != null && instance.Active;

        protected override void InstallPatches()
        {
            Transpiler(AccessTools.Method(typeof(ModuleSolarPanel), nameof(ModuleSolarPanel.EnergySim200ms)), nameof(EnergySim200ms_Transpiler), "ModuleSolarPanel.EnergySim200ms");
        }

        private static IEnumerable<CodeInstruction> EnergySim200ms_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> codes = new List<CodeInstruction>(instructions);
            int replaced = 0;
            for (int i = 0; i < codes.Count; i++)
            {
                if (codes[i].opcode == OpCodes.Ldc_R4 && codes[i].operand is float value && value == VanillaWatts)
                {
                    CodeInstruction load = new CodeInstruction(OpCodes.Ldarg_0);
                    load.labels.AddRange(codes[i].labels);
                    load.blocks.AddRange(codes[i].blocks);
                    codes[i] = load;
                    codes.Insert(i + 1, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(RocketSolarDistance), nameof(Watts))));
                    i++;
                    replaced++;
                }
            }
            if (replaced != 3)
            {
                throw new InvalidOperationException("ModuleSolarPanel.EnergySim200ms: expected three 60 W constants, found " + replaced);
            }
            return codes;
        }

        /// <summary>The panel's full output now: 60 W unless it is in flight in a colony with a sun.</summary>
        public static float Watts(ModuleSolarPanel panel)
        {
            if (!IsActive || !SpaceSun.InColony || panel == null)
            {
                return VanillaWatts;
            }
            try
            {
                int cell = Grid.PosToCell(panel);
                if (Grid.IsValidCell(cell) && Grid.WorldIdx[cell] != byte.MaxValue)
                {
                    return VanillaWatts;
                }
                RocketModuleCluster module = panel.GetComponent<RocketModuleCluster>();
                Clustercraft craft = module != null && module.CraftInterface != null ? module.CraftInterface.GetComponent<Clustercraft>() : null;
                if (craft == null || ClusterGrid.Instance == null)
                {
                    return VanillaWatts;
                }
                return WattsAt(craft.Location);
            }
            catch (Exception e)
            {
                Log.WarnOnce("Space.RocketSolar", e);
                return VanillaWatts;
            }
        }

        /// <summary>In-flight output at a starmap hex, from the light the sun gives there.</summary>
        public static float WattsAt(AxialI hex)
        {
            float u = SpaceRules.AreaShare(ColonyStarmap.ToHex(hex), ClusterGrid.Instance.numRings);
            float lux = SpaceRules.LuxRaw(u, SpaceColonyData.Instance.Star);
            return VanillaWatts * Mathf.Clamp(lux / ReferenceLux, MinFactor, MaxFactor);
        }
    }
}
