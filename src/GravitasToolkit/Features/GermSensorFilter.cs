using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;
using GravitasToolkit.Core.Ui;
using Klei.AI;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// A germ type list on the Germ Sensor and the liquid, gas and conveyor germ sensors: an unticked type reads as no
    /// germs, so the sensor reacts only to the types the player cares about. The list comes from Db.Get().Diseases when
    /// the sensor is selected, so a germ type added by another mod is listed and counted by default.
    ///
    /// Readings (no original is skipped):
    ///  - Germ Sensor (LogicDiseaseSensor): Sim200ms writes one sample of the cell's germ count per call and switches on
    ///    the mean of eight; a postfix zeroes the sample just written when the cell's germ type is ignored.
    ///  - Pipe and conveyor germ sensors (ConduitDiseaseSensor): a postfix on CurrentValue returns 0, and resets the
    ///    value the getter keeps for empty packets, when the contents' germ type is ignored.
    /// The threshold side screen reads the same values, so its "current" number is the filtered one.
    /// Saved per building by <see cref="GermSensorExclusions"/> (ignored germ ids). Off: sensors read every germ again;
    /// the lists stay in the save, unused, and apply again when the option is back on.
    /// </summary>
    [FeatureInfo(FeatureCategory.Automation, "building:LogicDiseaseSensor|building:LiquidConduitDiseaseSensor", Tags = FeatureTags.SavedWithColony)]
    internal sealed class GermSensorFilter : Feature
    {
        internal static LocString ListTitle = "Germ Types";
        internal static LocString ListHeader = "Germ Types {0}/{1}";
        internal static LocString RowReading = "{0}  <b>{1}</b>";
        internal static LocString CountedTooltip = "Counted by this sensor";
        internal static LocString IgnoredTooltip = "Ignored by this sensor";

        private const int SampleCount = 8;

        private static GermSensorFilter instance;

        /// <summary>Germ sensor prefabs, recorded as they are registered.</summary>
        private static readonly List<Tag> sensorPrefabs = new List<Tag>();

        public GermSensorFilter()
        {
            instance = this;
        }

        public override string Id => "GermSensorFilter";

        public override bool IsWanted(Options options) => options.GermSensorFilter;

        internal static bool IsActive => instance != null && instance.Active;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(BuildingConfigManager), nameof(BuildingConfigManager.RegisterBuilding)),
                nameof(RegisterBuilding_Postfix), "BuildingConfigManager.RegisterBuilding");
            var sim200ms = AccessTools.Method(typeof(LogicDiseaseSensor), nameof(LogicDiseaseSensor.Sim200ms));
            Prefix(sim200ms, nameof(Sim200ms_Prefix), "LogicDiseaseSensor.Sim200ms");
            Postfix(sim200ms, nameof(Sim200ms_Postfix), "LogicDiseaseSensor.Sim200ms");
            Postfix(AccessTools.PropertyGetter(typeof(ConduitDiseaseSensor), nameof(ConduitDiseaseSensor.CurrentValue)),
                nameof(CurrentValue_Postfix), "ConduitDiseaseSensor.CurrentValue");
            Postfix(AccessTools.Method(typeof(DetailsScreen), nameof(DetailsScreen.OnPrefabInit)),
                nameof(DetailsScreen_OnPrefabInit_Postfix), "DetailsScreen.OnPrefabInit");
        }

        protected override void OnActiveChanged()
        {
            if (Active)
            {
                PrefabComponents.Attach(sensorPrefabs, go => go.AddOrGet<GermSensorExclusions>());
            }
            GermSensorSideScreen.RefreshDetails();
        }

        // ---- Germ types for display -------------------------------------------------------------

        /// <summary>The germ's name, or its id when it has no name string.</summary>
        internal static string GermName(Disease disease)
        {
            string name = disease.Name;
            return string.IsNullOrEmpty(name) || name.StartsWith("MISSING.", StringComparison.Ordinal) ? disease.Id : name;
        }

        /// <summary>The germ's overlay colour, or a neutral grey for a germ with no visual entry.</summary>
        internal static Color GermColour(Disease disease)
        {
            ColorSet colours = GlobalAssets.Instance != null ? GlobalAssets.Instance.colorSet : null;
            if (colours == null || string.IsNullOrEmpty(disease.overlayColourName))
            {
                return UiPalette.Dim;
            }
            colours.Init();
            return colours.namedLookup.TryGetValue(disease.overlayColourName, out Color32 colour) ? (Color)colour : UiPalette.Dim;
        }

        /// <summary>The germs at the sensor now, before filtering: index 255 when there are none.</summary>
        internal static void Reading(GameObject sensor, out int diseaseIdx, out int count)
        {
            diseaseIdx = Sim.InvalidDiseaseIdx;
            count = 0;
            ConduitDiseaseSensor pipe = sensor.GetComponent<ConduitDiseaseSensor>();
            if (pipe != null)
            {
                pipe.GetContentsDisease(out int idx, out int n, out bool hasMass);
                if (hasMass)
                {
                    diseaseIdx = idx;
                    count = n;
                }
                return;
            }
            int cell = Grid.PosToCell(sensor);
            if (Grid.IsValidCell(cell) && Grid.Mass[cell] > 0f)
            {
                diseaseIdx = Grid.DiseaseIdx[cell];
                count = Grid.DiseaseCount[cell];
            }
        }

        internal static bool IsGermSensor(GameObject go) =>
            go != null && (go.GetComponent<LogicDiseaseSensor>() != null || go.GetComponent<ConduitDiseaseSensor>() != null);

        // ---- Patches ----------------------------------------------------------------------------

        // The component is on the sensor prefabs only while the option is on; off, only sensors loaded with a saved list
        // keep it, unused. Turned on later, OnActiveChanged adds it to the prefabs and the sensors already built.
        private static void RegisterBuilding_Postfix(BuildingConfigManager __instance, IBuildingConfig config)
        {
            try
            {
                if (config == null || !__instance.configTable.TryGetValue(config, out BuildingDef def)
                    || def == null || def.BuildingComplete == null || !IsGermSensor(def.BuildingComplete))
                {
                    return;
                }
                Tag id = def.BuildingComplete.PrefabID();
                if (!sensorPrefabs.Contains(id))
                {
                    sensorPrefabs.Add(id);
                }
                PrefabComponents.AddOrKeep<GermSensorExclusions>(def.BuildingComplete, instance.Active);
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermSensorFilter.RegisterBuilding", e);
            }
        }

        private static void Sim200ms_Prefix(LogicDiseaseSensor __instance, out int __state)
        {
            __state = __instance.sampleIdx;
        }

        // A sample was written this call when the index moved on by one from below the window size.
        private static void Sim200ms_Postfix(LogicDiseaseSensor __instance, int __state)
        {
            try
            {
                if (!instance.Active || __state >= SampleCount || __instance.sampleIdx != __state + 1)
                {
                    return;
                }
                byte diseaseIdx = Grid.DiseaseIdx[Grid.PosToCell(__instance)];
                if (diseaseIdx == Sim.InvalidDiseaseIdx)
                {
                    return;
                }
                GermSensorExclusions exclusions = __instance.GetComponent<GermSensorExclusions>();
                if (exclusions != null && exclusions.ExcludesIndex(diseaseIdx))
                {
                    __instance.samples[__state] = 0;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermSensorFilter.Sim200ms", e);
            }
        }

        private static void CurrentValue_Postfix(ConduitDiseaseSensor __instance, ref float __result)
        {
            try
            {
                if (!instance.Active)
                {
                    return;
                }
                GermSensorExclusions exclusions = __instance.GetComponent<GermSensorExclusions>();
                if (exclusions == null || exclusions.IsEmpty)
                {
                    return;
                }
                __instance.GetContentsDisease(out int diseaseIdx, out _, out bool hasMass);
                if (hasMass && exclusions.ExcludesIndex(diseaseIdx))
                {
                    __result = 0f;
                    __instance.lastValue = 0f;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermSensorFilter.CurrentValue", e);
            }
        }

        private static void DetailsScreen_OnPrefabInit_Postfix(DetailsScreen __instance)
        {
            try
            {
                GermSensorSideScreen.AddTo(__instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermSensorFilter.DetailsScreen", e);
            }
        }
    }
}
