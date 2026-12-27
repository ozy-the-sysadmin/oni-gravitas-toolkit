using System;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Lets a threshold typed into a sensor's side screen exceed the vanilla maximum.
    ///
    /// Every threshold sensor shares one side screen (ThresholdSwitchSideScreen), which limits a value
    /// in two places: the number field's own maxValue, and a clamp to IThresholdSwitch.RangeMax in
    /// UpdateThresholdValue. The feature works on that screen rather than on each sensor's RangeMax
    /// getter, so the slider keeps its vanilla range for fine adjustment and only typed values (and the
    /// +/- buttons) can go past it. Sensors already store whatever threshold they are given.
    ///
    /// Temperature sensors are left alone: their vanilla limit (9999 K) already covers every
    /// temperature the simulation can hold.
    /// </summary>
    [FeatureInfo(FeatureCategory.Automation, "building:LogicTemperatureSensor|sprite:icon_category_automation", IdeaBy = "Peter Han", IdeaMod = "No Sensor Limits")]
    internal sealed class SensorLimits : Feature
    {
        private static SensorLimits instance;

        public SensorLimits()
        {
            instance = this;
        }

        public override string Id => "SensorLimits";

        public override string[] ConflictingMods => new[] { "PeterHan.NoSensorLimits" };

        public override bool IsWanted(Options options) => options.SensorLimits;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(ThresholdSwitchSideScreen), nameof(ThresholdSwitchSideScreen.SetTarget)),
                nameof(SetTarget_Postfix), "ThresholdSwitchSideScreen.SetTarget");
            var update = AccessTools.Method(typeof(ThresholdSwitchSideScreen), nameof(ThresholdSwitchSideScreen.UpdateThresholdValue));
            Prefix(update, nameof(UpdateThresholdValue_Prefix), "ThresholdSwitchSideScreen.UpdateThresholdValue");
            Postfix(update, nameof(UpdateThresholdValue_Postfix), "ThresholdSwitchSideScreen.UpdateThresholdValue");
        }

        private static bool Applies(IThresholdSwitch sensor)
        {
            return sensor != null
                && !(sensor is LogicTemperatureSensor)
                && !(sensor is ConduitTemperatureSensor)
                && !(sensor is TemperatureControlledSwitch);
        }

        /// <summary>The highest threshold the player may type for this sensor.</summary>
        internal static float Highest(IThresholdSwitch sensor)
        {
            return sensor.RangeMax * (instance != null && instance.Active && Applies(sensor) ? Options.Instance.SensorLimitFactor : 1f);
        }

        // The screen has just set the number field's limit from the sensor; widen it.
        private static void SetTarget_Postfix(ThresholdSwitchSideScreen __instance)
        {
            try
            {
                IThresholdSwitch sensor = __instance.thresholdSwitch;
                if (instance.Active && __instance.numberInput != null && Applies(sensor))
                {
                    __instance.numberInput.maxValue = sensor.GetRangeMaxInputField() * Options.Instance.SensorLimitFactor;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SensorLimits.SetTarget", e);
            }
        }

        // The original overwrites its argument when clamping, so keep what was asked for.
        private static void UpdateThresholdValue_Prefix(float newValue, out float __state)
        {
            __state = newValue;
        }

        // The original has clamped to the vanilla maximum. If more was asked for, store that instead.
        private static void UpdateThresholdValue_Postfix(ThresholdSwitchSideScreen __instance, float __state)
        {
            try
            {
                IThresholdSwitch sensor = __instance.thresholdSwitch;
                if (!instance.Active || !Applies(sensor) || !(__state > sensor.RangeMax))
                {
                    return;
                }
                sensor.Threshold = Mathf.Min(__state, Highest(sensor));
                __instance.UpdateTargetThresholdLabel();
            }
            catch (Exception e)
            {
                Log.WarnOnce("SensorLimits.UpdateThresholdValue", e);
            }
        }
    }
}
