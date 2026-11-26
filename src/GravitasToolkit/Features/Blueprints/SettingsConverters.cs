using System;
using System.Collections.Generic;
using System.Globalization;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.Blueprints
{
    /// <summary>
    /// Reads one component's player settings into strings and applies them back through the same setters the
    /// game's own Copy Settings handler (OnCopySettings) uses, so the game's side effects run. Keys are
    /// "<see cref="Id"/>.name". Values come from strangers' files: <see cref="Apply"/> must validate and clamp
    /// against the target's own ranges and ignore anything it does not understand. Main thread only.
    /// </summary>
    public interface ISettingsConverter
    {
        /// <summary>Key prefix, unique among converters ("Door", "Threshold"...). Never change a shipped id:
        /// it is in players' files.</summary>
        string Id { get; }

        /// <summary>Writes this converter's keys for <paramref name="source"/> (a finished building) into
        /// <paramref name="into"/>. Writes nothing when the building lacks the component or holds the default.</summary>
        void Capture(GameObject source, IDictionary<string, string> into);

        /// <summary>Applies this converter's keys found in <paramref name="from"/> to <paramref name="target"/>
        /// (a finished building). Missing or invalid keys leave the building as it is.</summary>
        void Apply(GameObject target, IReadOnlyDictionary<string, string> from);

        /// <summary>Plain-language lines for the viewer ("Door: open"), one per setting it understands.</summary>
        void Describe(IReadOnlyDictionary<string, string> from, List<string> lines);
    }

    /// <summary>
    /// The converter registry and the generic plumbing: capture all, apply all, describe all, each converter
    /// isolated (one failing converter is logged once and skipped; nothing throws into the game).
    /// </summary>
    public static class SettingsConverters
    {
        private static readonly List<ISettingsConverter> converters = new List<ISettingsConverter>();
        private static bool builtInsRegistered;

        public static IReadOnlyList<ISettingsConverter> All => converters;

        /// <summary>Adds a converter. Refused (false) when its id is empty, contains '.', or is taken.</summary>
        public static bool Register(ISettingsConverter converter)
        {
            if (converter == null || string.IsNullOrEmpty(converter.Id) || converter.Id.IndexOf('.') >= 0)
            {
                return false;
            }
            foreach (ISettingsConverter existing in converters)
            {
                if (existing.Id == converter.Id)
                {
                    return false;
                }
            }
            converters.Add(converter);
            return true;
        }

        internal static void RegisterBuiltIns()
        {
            if (builtInsRegistered)
            {
                return;
            }
            builtInsRegistered = true;
            foreach (ISettingsConverter converter in BuiltInSettingsConverters.Create())
            {
                Register(converter);
            }
        }

        /// <summary>Every converter's keys for a finished building; null when it has no settings worth saving.
        /// Capped at <see cref="BlueprintFormat.MaxSettings"/> keys of at most <see cref="BlueprintFormat.MaxLongString"/> characters.</summary>
        public static Dictionary<string, string> CaptureAll(GameObject source)
        {
            if (source == null)
            {
                return null;
            }
            Dictionary<string, string> result = null;
            Dictionary<string, string> scratch = new Dictionary<string, string>();
            foreach (ISettingsConverter converter in converters)
            {
                scratch.Clear();
                try
                {
                    converter.Capture(source, scratch);
                }
                catch (Exception e)
                {
                    Log.WarnOnce("Blueprints.Settings.Capture." + converter.Id, e);
                    continue;
                }
                string prefix = converter.Id + ".";
                foreach (KeyValuePair<string, string> pair in scratch)
                {
                    if (pair.Key == null || !pair.Key.StartsWith(prefix, StringComparison.Ordinal) || pair.Value == null
                        || pair.Key.Length > BlueprintFormat.MaxString || pair.Value.Length > BlueprintFormat.MaxLongString)
                    {
                        continue;
                    }
                    if (result == null)
                    {
                        result = new Dictionary<string, string>();
                    }
                    if (result.Count < BlueprintFormat.MaxSettings)
                    {
                        result[pair.Key] = pair.Value;
                    }
                }
            }
            return result;
        }

        /// <summary>Applies every converter to a finished building. Returns how many converters failed (logged once each).</summary>
        public static int ApplyAll(GameObject target, IReadOnlyDictionary<string, string> settings)
        {
            if (target == null || settings == null || settings.Count == 0)
            {
                return 0;
            }
            int failures = 0;
            foreach (ISettingsConverter converter in converters)
            {
                try
                {
                    converter.Apply(target, settings);
                }
                catch (Exception e)
                {
                    failures++;
                    Log.WarnOnce("Blueprints.Settings.Apply." + converter.Id, e);
                }
            }
            return failures;
        }

        /// <summary>The settings as plain lines for the viewer's part card. Unknown keys give no line.</summary>
        public static List<string> DescribeAll(IReadOnlyDictionary<string, string> settings)
        {
            List<string> lines = new List<string>();
            if (settings == null || settings.Count == 0)
            {
                return lines;
            }
            foreach (ISettingsConverter converter in converters)
            {
                try
                {
                    converter.Describe(settings, lines);
                }
                catch (Exception e)
                {
                    Log.WarnOnce("Blueprints.Settings.Describe." + converter.Id, e);
                }
            }
            return lines;
        }

        // ---- Helpers for converters ------------------------------------------------------------------

        public static string F(float value)
        {
            return value.ToString("R", CultureInfo.InvariantCulture);
        }

        public static string B(bool value)
        {
            return value ? "1" : "0";
        }

        public static bool TryFloat(IReadOnlyDictionary<string, string> from, string key, out float value)
        {
            value = 0f;
            return from.TryGetValue(key, out string text)
                && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                && !float.IsNaN(value) && !float.IsInfinity(value);
        }

        public static bool TryInt(IReadOnlyDictionary<string, string> from, string key, out int value)
        {
            value = 0;
            return from.TryGetValue(key, out string text)
                && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        public static bool TryBool(IReadOnlyDictionary<string, string> from, string key, out bool value)
        {
            value = false;
            if (!from.TryGetValue(key, out string text))
            {
                return false;
            }
            if (text == "1" || text == "true")
            {
                value = true;
                return true;
            }
            return text == "0" || text == "false";
        }

        /// <summary>Clamps to [min, max], tolerating a reversed range.</summary>
        public static float Clamp(float value, float min, float max)
        {
            if (min > max)
            {
                (min, max) = (max, min);
            }
            return Mathf.Clamp(value, min, max);
        }

        /// <summary>A tag name from a file that names something this game has (an element or a prefab); null otherwise.</summary>
        public static Tag? KnownTag(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > BlueprintFormat.MaxString)
            {
                return null;
            }
            Tag tag = new Tag(name);
            if (ElementLoader.GetElement(tag) != null || Assets.TryGetPrefab(tag) != null)
            {
                return tag;
            }
            return null;
        }

        /// <summary>Display name of a tag for describe lines; never names an undiscovered element or item.</summary>
        public static string TagName(string name)
        {
            Tag? tag = KnownTag(name);
            if (!tag.HasValue || !BlueprintGame.IsDiscovered(tag.Value))
            {
                return BlueprintsText.UnknownMaterial;
            }
            return tag.Value.ProperNameStripLink();
        }
    }
}
