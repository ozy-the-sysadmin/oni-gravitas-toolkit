using System;
using System.Collections.Generic;
using KSerialization;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The minimum freshness of one food storage (Refrigerator, Ration Box, Mini Fridge), saved with the
    /// building. Shown through the game's own single-slider side screen, which picks up any component
    /// implementing ISingleSliderControl and hides itself when the slider's minimum equals its maximum:
    /// that is how the slider disappears while the option is off. A save loaded without the mod skips
    /// this unknown component and the storage accepts all food again.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class FoodFreshnessFilter : KMonoBehaviour, ISingleSliderControl
    {
        /// <summary>Storages with a threshold above zero, so the fetch checks cost one lookup.</summary>
        private static readonly Dictionary<Storage, FoodFreshnessFilter> limited = new Dictionary<Storage, FoodFreshnessFilter>();

        private static readonly Action<object, object> OnCopySettingsDelegate = (component, data) =>
            ((FoodFreshnessFilter)component).OnCopySettings(data);

        /// <summary>Minimum freshness in percent (0 accepts everything, as in the base game).</summary>
        [Serialize]
        private float minFreshness;

#pragma warning disable CS0649 // set by the game's component injection
        [MyCmpGet]
        private Storage storage;
#pragma warning restore CS0649

        internal static int LimitedCount => limited.Count;

        internal static void ForgetAll() => limited.Clear();

        internal static bool TryGetMinimum(Storage destination, out float percent)
        {
            if (destination != null && limited.TryGetValue(destination, out FoodFreshnessFilter filter) && filter != null)
            {
                percent = filter.minFreshness;
                return true;
            }
            percent = 0f;
            return false;
        }

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Subscribe((int)GameHashes.CopySettings, OnCopySettingsDelegate, this);
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            Register();
        }

        protected override void OnCleanUp()
        {
            if (storage != null)
            {
                limited.Remove(storage);
            }
            base.OnCleanUp();
        }

        private void Register()
        {
            if (storage == null)
            {
                return;
            }
            if (minFreshness > 0f)
            {
                limited[storage] = this;
            }
            else
            {
                limited.Remove(storage);
            }
        }

        private void OnCopySettings(object data)
        {
            try
            {
                GameObject source = data as GameObject;
                FoodFreshnessFilter other = source != null ? source.GetComponent<FoodFreshnessFilter>() : null;
                if (other != null)
                {
                    minFreshness = other.minFreshness;
                    Register();
                }
            }
            catch (Exception e)
            {
                Core.Log.WarnOnce("WasteNot.CopySettings", e);
            }
        }

        // ---- ISingleSliderControl ----------------------------------------------------------------

        public string SliderTitleKey => WasteNot.SliderTitleKey;

        public string SliderUnits => "%";

        public int SliderDecimalPlaces(int index) => 0;

        public float GetSliderMin(int index) => 0f;

        // Equal bounds make SingleSliderSideScreen.IsValidForTarget false: no slider while the option is off.
        public float GetSliderMax(int index) => WasteNot.SliderOn ? 100f : 0f;

        public float GetSliderValue(int index) => minFreshness;

        public void SetSliderValue(float percent, int index)
        {
            minFreshness = Mathf.Clamp(Mathf.Round(percent), 0f, 100f);
            Register();
        }

        public string GetSliderTooltipKey(int index) => "";

        public string GetSliderTooltip(int index)
        {
            return minFreshness > 0f
                ? string.Format(WasteNot.SliderTooltip, GameUtil.GetFormattedPercent(minFreshness))
                : WasteNot.SliderTooltipZero;
        }
    }
}
