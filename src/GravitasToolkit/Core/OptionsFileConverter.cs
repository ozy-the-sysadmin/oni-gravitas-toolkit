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
    /// again in full at load (<see cref="KeepAtLoad"/>).
    /// </summary>
    internal sealed class OptionsFileConverter : JsonConverter
    {
        private const string FormatKey = "FileFormat";
        private const int Format = 2;

        private static List<KeyValuePair<string, PropertyInfo>> properties;

        /// <summary>The file read last had no <see cref="FormatKey"/>: it must be written again in full.</summary>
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
            bool oldFormat = file.Property(FormatKey) == null;
            readOldFormat |= oldFormat;
            foreach (KeyValuePair<string, PropertyInfo> pair in Properties())
            {
                if (!file.TryGetValue(pair.Key, out JToken token))
                {
                    if (oldFormat && FeatureStages.CodedDefaults.TryGetValue(pair.Value.Name, out object coded))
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

        /// <summary>
        /// At load: a player without an options file gets one now, with the defaults of this version, and a file in the
        /// format of 0.26 and 0.27 is written again in full, so later default changes do not reach them.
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
                Log.Info(missing ? "options file created with this version's defaults" : "options file written in full, keeping the values it meant");
            }
        }
    }
}
