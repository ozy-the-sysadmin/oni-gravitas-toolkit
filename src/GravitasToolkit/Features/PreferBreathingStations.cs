using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using KSerialization;
using GravitasToolkit.Core;
using TUNING;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Duplicants low on breath in a liquid go to a Breathing Station rather than to open air a little closer. A station
    /// fills the breath in about 7 seconds, open air in about 30. The game compares the two paths and adds 15 to the
    /// one to the air (about two tiles); for a station whose <see cref="BreathingStationPreference"/> is ticked this adds
    /// <see cref="PreferredCost"/> instead, well under the time saved.
    /// A use also takes only the oxygen the Duplicant would have breathed to get the same breath back in open air, where the
    /// game takes a full charge of 10 kg however little was missing.
    /// </summary>
    [FeatureInfo(FeatureCategory.Buildings, "building:UnderwaterBreathingStation", Tags = FeatureTags.SavedWithColony, Dlc = FeatureDlc.AquaticPlanet)]
    internal sealed class PreferBreathingStations : Feature
    {
        /// <summary>Path cost: swimming one tile costs 8 to 10.</summary>
        private const int PreferredCost = 150;

        /// <summary>A station farther than this, about 30 tiles, is no longer preferred.</summary>
        private const int FarthestCost = 300;

        internal static LocString Title = "Breathing Station";
        internal static LocString Label = "Preferred over open air";
        internal static LocString Tooltip = "Duplicants low on breath in liquid come here even if open air is closer, by up to about 15 tiles: the station fills their breath in about 7 seconds instead of 30";

        private static PreferBreathingStations instance;

        private static int gameCost;

        public PreferBreathingStations()
        {
            instance = this;
        }

        public override string Id => "PreferBreathingStations";

        public override bool IsWanted(Options options) => options.PreferBreathingStations;

        protected override void InstallPatches()
        {
            gameCost = BreathMonitor.breathableStationPreferenceCost;
            Postfix(AccessTools.Method(typeof(BreathMonitor), nameof(BreathMonitor.FindNearestReachableStation)), nameof(FindNearestReachableStation_Postfix), "BreathMonitor.FindNearestReachableStation");
            Postfix(AccessTools.Method(typeof(UnderwaterBreathingStationConfig), nameof(UnderwaterBreathingStationConfig.DoPostConfigureComplete)), nameof(DoPostConfigureComplete_Postfix), "UnderwaterBreathingStationConfig.DoPostConfigureComplete");
            Postfix(AccessTools.Method(typeof(SingleCheckboxSideScreen), nameof(SingleCheckboxSideScreen.IsValidForTarget)), nameof(IsValidForTarget_Postfix), "SingleCheckboxSideScreen.IsValidForTarget");
            Transpiler(AccessTools.Method(typeof(UnderwaterBreathingLocationWorkable), nameof(UnderwaterBreathingLocationWorkable.OnCompleteWork)), nameof(OnCompleteWork_Transpiler), "UnderwaterBreathingLocationWorkable.OnCompleteWork");
        }

        protected override void OnActiveChanged()
        {
            if (Active)
            {
                PrefabComponents.Attach(new Tag[] { UnderwaterBreathingStationConfig.ID }, go => go.AddOrGet<BreathingStationPreference>());
            }
            else
            {
                BreathMonitor.breathableStationPreferenceCost = gameCost;
            }
        }

        /// <summary>What the path to the air is charged against a ticked station at <paramref name="stationCost"/>.</summary>
        internal static int CostFor(int stationCost) => stationCost <= FarthestCost ? PreferredCost : gameCost;

        /// <summary>The caller adds the cost to the path to the air right after this returns the station it compares.</summary>
        private static void FindNearestReachableStation_Postfix(Navigator navigator, UnderwaterBreathingLocation __result)
        {
            if (instance.Active)
            {
                BreathMonitor.breathableStationPreferenceCost = __result != null && __result.TryGetComponent(out BreathingStationPreference station) && station.preferred
                    ? CostFor(navigator.GetNavigationCost(__result.breathableCell)) : gameCost;
            }
        }

        /// <summary>Passes the charge the game is about to take through <see cref="OxygenFor"/>.</summary>
        private static IEnumerable<CodeInstruction> OnCompleteWork_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            int found = 0;
            foreach (CodeInstruction instruction in instructions)
            {
                yield return instruction;
                if (instruction.LoadsConstant(UnderwaterBreathingStationConfig.OXYGEN_PER_CHARGE))
                {
                    found++;
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PreferBreathingStations), nameof(OxygenFor)));
                }
            }
            if (found != 1)
            {
                throw new InvalidOperationException("the charge is read " + found + " times in UnderwaterBreathingLocationWorkable.OnCompleteWork");
            }
        }

        /// <summary>Called before the breath is filled. Never more than the game's own charge.</summary>
        private static float OxygenFor(float charge, UnderwaterBreathingLocationWorkable station)
        {
            if (!instance.Active || station.breather == null)
            {
                return charge;
            }
            float missing = station.breath.GetMax() - station.breath.value;
            float breathPerSecond = DUPLICANTSTATS.STANDARD.BaseStats.RECOVER_BREATH_DELTA + DUPLICANTSTATS.STANDARD.Breath.BREATH_RATE;
            return Mathf.Min(charge, missing / breathPerSecond * station.breather.ConsumptionRate);
        }

        private static void DoPostConfigureComplete_Postfix(GameObject go)
        {
            try
            {
                PrefabComponents.AddOrKeep<BreathingStationPreference>(go, instance.Active);
            }
            catch (Exception e)
            {
                Log.WarnOnce("PreferBreathingStations.Prefab", e);
            }
        }

        /// <summary>Turned off, a station keeps its setting but shows no checkbox.</summary>
        private static void IsValidForTarget_Postfix(GameObject target, ref bool __result)
        {
            if (__result && !instance.Active && target.TryGetComponent(out BreathingStationPreference _))
            {
                __result = false;
            }
        }
    }

    /// <summary>A Breathing Station's checkbox.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class BreathingStationPreference : KMonoBehaviour, ICheckboxControl
    {
        [Serialize]
        internal bool preferred = true;

        public string CheckboxTitleKey => PreferBreathingStations.Title.key.String;

        public string CheckboxLabel => PreferBreathingStations.Label;

        public string CheckboxTooltip => PreferBreathingStations.Tooltip;

        public bool GetCheckboxValue() => preferred;

        public void SetCheckboxValue(bool value) => preferred = value;
    }
}
