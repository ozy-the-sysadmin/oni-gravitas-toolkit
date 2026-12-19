using System;
using System.Collections.Generic;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace GravitasToolkit.Core
{
    /// <summary>
    /// Reads and writes the options file (PLib's serializer honours this converter). Only the values that differ from
    /// their defaults are written, so a player left at a default follows it when a later version changes it, while a
    /// value the player chose stays. A value missing from the file is the property's default.
    /// </summary>
    internal sealed class OptionsFileConverter : JsonConverter
    {
        private static List<KeyValuePair<string, PropertyInfo>> properties;
        private static JObject defaults;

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

        private static JToken Token(object value, JsonSerializer serializer) => value == null ? JValue.CreateNull() : JToken.FromObject(value, serializer);

        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
        {
            Options options = (Options)value;
            if (defaults == null)
            {
                Options fresh = new Options();
                JObject all = new JObject();
                foreach (KeyValuePair<string, PropertyInfo> pair in Properties())
                {
                    all[pair.Key] = Token(pair.Value.GetValue(fresh), serializer);
                }
                defaults = all;
            }
            JObject file = new JObject();
            foreach (KeyValuePair<string, PropertyInfo> pair in Properties())
            {
                JToken token = Token(pair.Value.GetValue(options), serializer);
                if (!JToken.DeepEquals(token, defaults[pair.Key]))
                {
                    file[pair.Key] = token;
                }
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
            foreach (KeyValuePair<string, PropertyInfo> pair in Properties())
            {
                if (!file.TryGetValue(pair.Key, out JToken token))
                {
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
    }
}
