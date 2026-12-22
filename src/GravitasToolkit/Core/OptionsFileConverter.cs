using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using PeterHan.PLib.Options;

namespace GravitasToolkit.Core
{
    /// <summary>
    /// Reads and writes the options file (PLib's serializer honours this converter). Every value is written, so a
    /// player keeps the values they had when a later version changes a default; only an option the file does not
    /// have yet takes its default. Versions 0.26 and 0.27 wrote only the values that differed from the defaults: such a
    /// file (no <see cref="FormatKey"/>) is read with the defaults of that time for what it leaves out, and written
    /// again in full at load (<see cref="KeepAtLoad"/>). A later format is brought up to date on the JSON, one step per
    /// format (<see cref="Upgrade"/>), before the values are read: a retired option is known there and nowhere else.
    /// </summary>
    internal sealed class OptionsFileConverter : JsonConverter
    {
        private const string FormatKey = "FileFormat";

        /// <summary>1: no key, only what differed from the defaults. 2: every value. 3: no switch over all the building reworks.</summary>
        private const int Format = 3;

        private static List<KeyValuePair<string, PropertyInfo>> properties;

        /// <summary>The file read last is of an earlier format: it must be written again.</summary>
        private static bool readOldFormat;

        public override bool CanConvert(Type objectType) => objectType == typeof(Options);

        private static List<KeyValuePair<string, PropertyInfo>> Properties()
        {
            if (properties == null)
            {
                List<KeyValuePair<string, PropertyInfo>> list = new List<KeyValuePair<string, PropertyInfo>>();
                foreach (PropertyInfo property in typeof(Options).GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    JsonPropertyAttribute json = property.GetCustomAttribute<JsonPropertyAttribute>();
                    if (json != null && property.CanRead && property.CanWrite)
                    {
                        list.Add(new KeyValuePair<string, PropertyInfo>(json.PropertyName ?? property.Name, property));
                    }
                }
                properties = list;
            }
            return properties;
        }

        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
        {
            Options options = (Options)value;
            JObject file = new JObject { [FormatKey] = Format };
            foreach (KeyValuePair<string, PropertyInfo> pair in Properties())
            {
                object current = pair.Value.GetValue(options);
                file[pair.Key] = current == null ? JValue.CreateNull() : JToken.FromObject(current, serializer);
            }
            file.WriteTo(writer);
        }

        public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
        {
            Options options = existingValue as Options ?? new Options();
            if (reader.TokenType == JsonToken.Null)
            {
                return options;
            }
            JObject file = JObject.Load(reader);
            int format = file.Value<int?>(FormatKey) ?? 1;
            readOldFormat |= format < Format;
            Upgrade(file, format);
            foreach (KeyValuePair<string, PropertyInfo> pair in Properties())
            {
                if (!file.TryGetValue(pair.Key, out JToken token))
                {
                    if (format == 1 && FeatureStages.CodedDefaults.TryGetValue(pair.Value.Name, out object coded))
                    {
                        pair.Value.SetValue(options, coded);
                    }
                    continue;
                }
                try
                {
                    pair.Value.SetValue(options, token.ToObject(pair.Value.PropertyType, serializer));
                }
                catch (Exception e)
                {
                    Log.Warn("options file: " + pair.Key + " could not be read, using its default: " + e.Message);
                }
            }
            options.ClampLimits();
            return options;
        }

        private static void Upgrade(JObject file, int format)
        {
            if (format < 3)
            {
                SplitBuildingReworks(file);
            }
        }

        /// <summary>Version 0.29.0 had one switch over the building reworks, off by default, and one per building, on by
        /// default. Now each building's own switch decides, so with the common one off they are off.</summary>
        private static void SplitBuildingReworks(JObject file)
        {
            if (file.Value<bool?>("BuildingReworks") != false)
            {
                return;
            }
            foreach (string building in new[] { "Terrarium", "IceFan", "Distiller", "Hydrofan", "OreScrubber", "Incubator", "Sublimation", "SteamEngine", "RadiationLamp" })
            {
                file["BuildingReworks" + building] = false;
            }
        }

        /// <summary>
        /// At load: a player without an options file gets one now, with the defaults of this version, and a file in an
        /// earlier format is written again in full, so later default changes do not reach them.
        /// </summary>
        public static void KeepAtLoad()
        {
            string path = POptions.GetConfigFilePath(typeof(Options));
            if (string.IsNullOrEmpty(path))
            {
                return;
            }
            bool missing = !File.Exists(path);
            Options current = Options.Instance;
            if (current != null && (missing || readOldFormat))
            {
                POptions.WriteSettings(current);
                readOldFormat = false;
                Log.Info(missing ? "options file created with this version's defaults" : "options file brought up to date, keeping the values it meant");
            }
        }
    }
}
