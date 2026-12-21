using System;
using System.Collections.Generic;
using System.Reflection;
using PeterHan.PLib.Options;

namespace GravitasToolkit.Core
{
    /// <summary>
    /// What a feature's <see cref="FeatureInfoAttribute.Stage"/> does to the defaults: the switch of a beta or alpha
    /// feature defaults to off. The switch is the [Option] property named like the feature (off: false, or an enum's
    /// first value); a feature without one has each of its bool settings off. Only defaults change: the options file
    /// keeps every value a player has (<see cref="OptionsFileConverter"/>), so a stage change reaches new players only.
    /// </summary>
    internal static class FeatureStages
    {
        private static Dictionary<string, FeatureStage> stages;
        private static List<KeyValuePair<PropertyInfo, object>> offSwitches;
        private static Dictionary<string, object> codedDefaults;

        public static FeatureStage Of(string featureId)
        {
            Build();
            return stages.TryGetValue(featureId, out FeatureStage stage) ? stage : FeatureStage.Stable;
        }

        /// <summary>Called by the <see cref="Options"/> constructor, after the property initializers.</summary>
        public static void ApplyDefaults(Options options)
        {
            Build();
            bool first = codedDefaults == null;
            if (first)
            {
                codedDefaults = new Dictionary<string, object>();
            }
            foreach (KeyValuePair<PropertyInfo, object> entry in offSwitches)
            {
                if (first)
                {
                    codedDefaults[entry.Key.Name] = entry.Key.GetValue(options);
                }
                entry.Key.SetValue(options, entry.Value);
            }
        }

        /// <summary>The switches <see cref="ApplyDefaults"/> turns off, with the default their initializer gives: what a
        /// file written before stages meant by leaving them out.</summary>
        public static IReadOnlyDictionary<string, object> CodedDefaults
        {
            get
            {
                if (codedDefaults == null)
                {
                    ApplyDefaults(new Options());
                }
                return codedDefaults;
            }
        }

        /// <summary>The feature an option belongs to: the one [FeatureOption] names, else the longest feature id that
        /// starts the property's name; null for none.</summary>
        public static string OwnerId(PropertyInfo property, ICollection<string> featureIds)
        {
            FeatureOptionAttribute named = property.GetCustomAttribute<FeatureOptionAttribute>();
            if (named != null)
            {
                return featureIds.Contains(named.FeatureId) ? named.FeatureId : null;
            }
            string best = null;
            foreach (string id in featureIds)
            {
                if (property.Name.StartsWith(id, StringComparison.Ordinal) && (best == null || id.Length > best.Length))
                {
                    best = id;
                }
            }
            return best;
        }

        private static void Build()
        {
            if (stages != null)
            {
                return;
            }
            Dictionary<string, FeatureStage> found = new Dictionary<string, FeatureStage>();
            HashSet<string> ids = new HashSet<string>();
            foreach (Feature feature in FeatureRegistry.All)
            {
                ids.Add(feature.Id);
                FeatureInfoAttribute info = feature.GetType().GetCustomAttribute<FeatureInfoAttribute>();
                if (info != null && info.Stage != FeatureStage.Stable)
                {
                    found[feature.Id] = info.Stage;
                }
            }
            List<KeyValuePair<PropertyInfo, object>> off = new List<KeyValuePair<PropertyInfo, object>>();
            List<PropertyInfo> options = new List<PropertyInfo>();
            foreach (PropertyInfo property in typeof(Options).GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (property.CanRead && property.CanWrite && property.GetCustomAttribute<OptionAttribute>() != null)
                {
                    options.Add(property);
                }
            }
            foreach (string id in found.Keys)
            {
                PropertyInfo master = null;
                foreach (PropertyInfo property in options)
                {
                    if (property.Name == id && OwnerId(property, ids) == id
                        && (property.PropertyType == typeof(bool) || property.PropertyType.IsEnum))
                    {
                        master = property;
                    }
                }
                if (master != null)
                {
                    off.Add(new KeyValuePair<PropertyInfo, object>(master, master.PropertyType == typeof(bool) ? (object)false : Enum.ToObject(master.PropertyType, 0)));
                    continue;
                }
                foreach (PropertyInfo property in options)
                {
                    if (property.PropertyType == typeof(bool) && OwnerId(property, ids) == id)
                    {
                        off.Add(new KeyValuePair<PropertyInfo, object>(property, false));
                    }
                }
            }
            offSwitches = off;
            stages = found;
        }
    }
}
