using System.Collections.Generic;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// Colony bonuses: one-time rewards of space discoveries, kept as flags in <see cref="SpaceDiscoveriesData"/>. Each acts
    /// only while "Space traits and colony bonuses" is on (patches in SpaceTraitPatches; Survey data changes the telescopes'
    /// shared defs and puts them back when off or when the colony is left).
    /// </summary>
    internal static class SpaceBonuses
    {
        public const string StarCharts = "StarCharts";
        public const string HarvestTechniques = "HarvestTechniques";
        public const string SurveyData = "SurveyData";
        public const string FieldResonance = "FieldResonance";

        public static readonly string[] All = { StarCharts, HarvestTechniques, SurveyData, FieldResonance };

        public const float StarChartsFuel = 0.9f;
        public const float HarvestTechniquesRate = 1.1f;
        public const float HarvestCap = 1.25f;
        public const float FieldResonanceRate = 1.1f;
        public const int SurveyExtraRadius = 1;

        private static readonly string[] Telescopes = { ClusterTelescopeConfig.ID, ClusterTelescopeEnclosedConfig.ID };

        /// <summary>The telescope defs changed by Survey data, with their own radius.</summary>
        private static readonly Dictionary<ClusterTelescope.Def, int> surveyed = new Dictionary<ClusterTelescope.Def, int>();

        public static bool Has(string id)
        {
            SpaceDiscoveriesData data = SpaceDiscoveriesData.Instance;
            return data != null && data.bonuses.Contains(id);
        }

        /// <summary>A bonus the colony does not have yet, picked with <paramref name="random"/>; null when it has all.</summary>
        public static string Missing(System.Random random)
        {
            List<string> missing = new List<string>();
            foreach (string id in All)
            {
                if (!Has(id))
                {
                    missing.Add(id);
                }
            }
            return missing.Count == 0 ? null : missing[random.Next(missing.Count)];
        }

        public static void Grant(string id)
        {
            SpaceDiscoveriesData data = SpaceDiscoveriesData.Instance;
            if (data != null && !data.bonuses.Contains(id))
            {
                data.bonuses.Add(id);
                ApplySurvey();
            }
        }

        public static string Name(string id)
        {
            switch (id)
            {
                case StarCharts: return SpaceTraitsText.StarChartsName;
                case HarvestTechniques: return SpaceTraitsText.HarvestTechniquesName;
                case SurveyData: return SpaceTraitsText.SurveyDataName;
                case FieldResonance: return SpaceTraitsText.FieldResonanceName;
                default: return id;
            }
        }

        /// <summary>What the bonus does, in a few words (the discovery log's value column).</summary>
        public static string Effect(string id)
        {
            switch (id)
            {
                case StarCharts: return SpaceDiscoveriesText.LogStarChartsEffect;
                case HarvestTechniques: return SpaceDiscoveriesText.LogHarvestTechniquesEffect;
                case SurveyData: return SpaceDiscoveriesText.LogSurveyDataEffect;
                case FieldResonance: return SpaceDiscoveriesText.LogFieldResonanceEffect;
                default: return "";
            }
        }

        public static string Description(string id)
        {
            switch (id)
            {
                case StarCharts: return SpaceTraitsText.StarChartsDesc;
                case HarvestTechniques: return SpaceTraitsText.HarvestTechniquesDesc;
                case SurveyData: return SpaceTraitsText.SurveyDataDesc;
                case FieldResonance: return SpaceTraitsText.FieldResonanceDesc;
                default: return "";
            }
        }

        /// <summary>Telescope radius +1 while Survey data applies; the game's radius otherwise.</summary>
        public static void ApplySurvey()
        {
            bool on = SpaceTraits.IsActive && Has(SurveyData);
            foreach (string id in Telescopes)
            {
                GameObject prefab = Assets.TryGetPrefab(id);
                ClusterTelescope.Def def = prefab != null ? prefab.GetDef<ClusterTelescope.Def>() : null;
                if (def == null)
                {
                    continue;
                }
                bool done = surveyed.TryGetValue(def, out int own);
                if (on && !done)
                {
                    surveyed[def] = def.analyzeClusterRadius;
                    def.analyzeClusterRadius += SurveyExtraRadius;
                }
                else if (!on && done)
                {
                    def.analyzeClusterRadius = own;
                    surveyed.Remove(def);
                }
            }
        }

        /// <summary>The defs outlive the colony: put them back when it is left.</summary>
        public static void ResetSurvey()
        {
            foreach (KeyValuePair<ClusterTelescope.Def, int> entry in surveyed)
            {
                entry.Key.analyzeClusterRadius = entry.Value;
            }
            surveyed.Clear();
        }
    }
}
