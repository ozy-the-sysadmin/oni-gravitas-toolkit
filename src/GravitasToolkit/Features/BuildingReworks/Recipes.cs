using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.BuildingReworks
{
    /// <summary>
    /// Changes one building's ElementConverter while it runs. A prefab's converter carries every recipe's elements, the
    /// other recipes' ones inactive; the building switches its own copy.
    /// </summary>
    internal static class Recipes
    {
        /// <summary>The converter shows a status per element and forgets only those of active elements, so they are taken down before a switch.</summary>
        public static void BeginSwitch(ElementConverter converter)
        {
            converter.smi.RemoveStatusItems();
        }

        public static void SetInput(ElementConverter converter, Tag element, bool active)
        {
            int i = Array.FindIndex(converter.consumedElements, e => e.Tag == element);
            converter.consumedElements[i].IsActive = active;
        }

        public static void SetOutput(ElementConverter converter, SimHashes element, float kgPerSecond)
        {
            int i = Array.FindIndex(converter.outputElements, e => e.elementHash == element);
            converter.outputElements[i].massGenerationRate = kgPerSecond;
            converter.outputElements[i].IsActive = kgPerSecond > 0f;
        }

        /// <summary>GetDescriptors from CollectDescriptors: the interface's default bodies cannot be used on this runtime.</summary>
        public static List<Descriptor> Descriptors(IGameObjectEffectDescriptor source, GameObject go)
        {
            List<Descriptor> list = new List<Descriptor>();
            source.CollectDescriptors(go, list);
            return list;
        }

        /// <summary>An amount per second as the building's own effect lines show it.</summary>
        public static string PerSecond(float kg)
        {
            return GameUtil.GetFormattedMass(kg, GameUtil.TimeSlice.PerSecond, GameUtil.MetricMassFormat.UseThreshold, includeSuffix: true, "0.##");
        }
    }
}
