using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Adds the figures players otherwise work out by hand to a geyser's information panel.
    ///
    /// The game lists a geyser's eruption rate and timings, and (once analysed) its lifetime average
    /// output, through Geyser.CollectDescriptors. The feature appends, from the same configuration:
    ///  - the mass of one eruption, and the average rate over an eruption cycle (eruption plus idle);
    ///  - once the geyser is analysed: the mass produced over one active period, and the stock needed
    ///    to keep consuming at the lifetime average rate through one dormancy.
    /// The texts are cached and rebuilt only when the geyser's numbers change (a Geotuner changes them),
    /// because the panel asks for descriptors repeatedly while it is open.
    /// </summary>
    [FeatureInfo(FeatureCategory.Information, "sprite:codexIconGeysers", IdeaBy = "mesi", IdeaMod = "Automatic Geyser Calculation")]
    internal sealed class GeyserCalculator : Feature
    {
        private static LocString EruptionText = "Per eruption: {0}";
        private static LocString EruptionTooltip = "Mass released by one eruption.";
        private static LocString CycleAverageText = "Average while active: {0}";
        private static LocString CycleAverageTooltip = "Average output over a whole eruption cycle (eruption and idle time), while the geyser is not dormant.";
        private static LocString ActivePeriodText = "Per active period: {0}";
        private static LocString ActivePeriodTooltip = "Total mass released between two dormancies.";
        private static LocString DormancyStockText = "Stock for dormancy: {0}";
        private static LocString DormancyStockTooltip = "Mass to have in store to keep consuming at the lifetime average output through one dormancy.";

        private static GeyserCalculator instance;

        private struct Figures : IEquatable<Figures>
        {
            public float emitRate;
            public float onDuration;
            public float iterationLength;
            public float yearOnDuration;
            public float yearOffDuration;
            public float averageEmission;
            public bool studied;

            public bool Equals(Figures other)
            {
                return emitRate == other.emitRate && onDuration == other.onDuration && iterationLength == other.iterationLength
                    && yearOnDuration == other.yearOnDuration && yearOffDuration == other.yearOffDuration
                    && averageEmission == other.averageEmission && studied == other.studied;
            }

            public override bool Equals(object obj) => obj is Figures other && Equals(other);

            public override int GetHashCode() =>
                (emitRate, onDuration, iterationLength, yearOnDuration, yearOffDuration, averageEmission, studied).GetHashCode();
        }

        private sealed class Cached
        {
            public Figures figures;
            public readonly List<Descriptor> descriptors = new List<Descriptor>(4);
        }

        // One entry per geyser looked at this session, keyed by instance id; cleared when it grows.
        private readonly Dictionary<int, Cached> cache = new Dictionary<int, Cached>();

        public GeyserCalculator()
        {
            instance = this;
        }

        public override string Id => "GeyserCalculator";

        public override string[] ConflictingMods => new[] { "AutomaticGeyserCalculation" };

        public override bool IsWanted(Options options) => options.GeyserCalculator;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(Geyser), nameof(Geyser.CollectDescriptors)),
                nameof(CollectDescriptors_Postfix), "Geyser.CollectDescriptors");
        }

        private static void CollectDescriptors_Postfix(Geyser __instance, List<Descriptor> descriptors)
        {
            try
            {
                if (instance.Active && descriptors != null && __instance.configuration != null)
                {
                    descriptors.AddRange(instance.DescriptorsFor(__instance));
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("GeyserCalculator.CollectDescriptors", e);
            }
        }

        private List<Descriptor> DescriptorsFor(Geyser geyser)
        {
            GeyserConfigurator.GeyserInstanceConfiguration config = geyser.configuration;
            Studyable studyable = geyser.GetComponent<Studyable>();
            Figures figures = new Figures
            {
                emitRate = config.GetEmitRate(),
                onDuration = config.GetOnDuration(),
                iterationLength = config.GetIterationLength(),
                yearOnDuration = config.GetYearOnDuration(),
                yearOffDuration = config.GetYearOffDuration(),
                averageEmission = config.GetAverageEmission(),
                // The game hides the dormancy figures until the geyser is analysed; so does this.
                studied = studyable == null || studyable.Studied,
            };

            int id = geyser.GetInstanceID();
            if (!cache.TryGetValue(id, out Cached cached))
            {
                if (cache.Count > 64)
                {
                    cache.Clear();
                }
                cached = new Cached();
                cache.Add(id, cached);
            }
            else if (cached.figures.Equals(figures))
            {
                return cached.descriptors;
            }

            cached.figures = figures;
            List<Descriptor> list = cached.descriptors;
            list.Clear();
            float perEruption = figures.emitRate * figures.onDuration;
            list.Add(new Descriptor(string.Format(EruptionText, GameUtil.GetFormattedMass(perEruption)), EruptionTooltip));
            if (figures.iterationLength > 0f)
            {
                float cycleAverage = perEruption / figures.iterationLength;
                list.Add(new Descriptor(
                    string.Format(CycleAverageText, GameUtil.GetFormattedMass(cycleAverage, GameUtil.TimeSlice.PerSecond)),
                    CycleAverageTooltip));
                if (figures.studied)
                {
                    list.Add(new Descriptor(
                        string.Format(ActivePeriodText, GameUtil.GetFormattedMass(cycleAverage * figures.yearOnDuration)),
                        ActivePeriodTooltip));
                    list.Add(new Descriptor(
                        string.Format(DormancyStockText, GameUtil.GetFormattedMass(figures.averageEmission * figures.yearOffDuration)),
                        DormancyStockTooltip));
                }
            }
            return list;
        }
    }
}
