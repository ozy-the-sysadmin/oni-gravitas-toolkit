using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace GravitasToolkit.Features.Blueprints
{
    /// <summary>Why a file or a pasted text could not be read.</summary>
    public enum LoadError
    {
        None,
        /// <summary>Over a size limit (file, text or decompressed text).</summary>
        TooLarge,
        /// <summary>Not JSON, or nested deeper than the limit.</summary>
        NotJson,
        /// <summary>JSON, but not a blueprint (no "format": "oni-blueprint").</summary>
        NotABlueprint,
        /// <summary>Made by a newer major version of the format.</summary>
        NewerVersion,
        /// <summary>A blueprint whose required fields are missing or out of range.</summary>
        Damaged,
        /// <summary>The file could not be read from disk.</summary>
        IoError,
        /// <summary>Pasted text that does not start with the blueprint prefix.</summary>
        NotBlueprintText,
        /// <summary>Pasted text with the prefix whose base64 or compressed data is broken (usually cut short).</summary>
        TextDamaged,
    }

    /// <summary>Result of reading a blueprint: the blueprint (null on error), the error and what was dropped.</summary>
    public sealed class LoadResult
    {
        public Blueprint Blueprint;

        public LoadError Error;

        /// <summary>Technical detail for the log; never shown as is to the player.</summary>
        public string Detail = string.Empty;

        /// <summary>Parts that were malformed or out of range and left out (the rest of the file still loads).</summary>
        public int DroppedParts;

        /// <summary>Other entries left out (bad settings keys, context, carried, ports).</summary>
        public int DroppedOther;

        public bool Ok => Error == LoadError.None && Blueprint != null;

        internal static LoadResult Fail(LoadError error, string detail)
        {
            return new LoadResult { Error = error, Detail = detail ?? string.Empty };
        }
    }

    /// <summary>The cheap facts the selector shows without loading every part (streamed read).</summary>
    public sealed class BlueprintHeader
    {
        public int Width;

        public int Height;

        public int PartCount;

        public int SavedCycle = -1;

        public System.DateTime? SavedUtc;

        public string Creator = string.Empty;

        public LoadError Error;
    }

    /// <summary>
    /// The blueprint file format (version 1): JSON, UTF-8, <c>&lt;name&gt;.blueprint.json</c>, and the share text
    /// <c>ONIBP1:</c> + base64url of raw-deflated compact JSON. Files and texts come from strangers, so reading is
    /// bounded (sizes, counts, string lengths, JSON depth), never creates types from content
    /// (TypeNameHandling is not used: the JSON is walked by hand), and drops what is malformed instead of failing
    /// the whole file. Pure functions of their input: safe on any thread (they touch no game state).
    /// </summary>
    public static class BlueprintFormat
    {
        public const string FormatId = "oni-blueprint";

        /// <summary>Share-text prefix: "ONIBP" + format major version + ':'.</summary>
        public const string TextPrefix = "ONIBP1:";

        public const string FileSuffix = ".blueprint.json";

        public const long MaxFileBytes = 4L * 1024 * 1024;

        public const int MaxTextChars = 2000000;

        public const int MaxInflatedBytes = 8 * 1024 * 1024;

        public const int MaxSize = 256;

        public const int MaxParts = 20000;

        public const int MaxString = 256;

        /// <summary>Notes and settings values. The spec's general string limit is 256; notes and settings need more.</summary>
        public const int MaxLongString = 1024;

        public const int MaxSettings = 32;

        public const int MaxDepth = 16;

        public const int MaxMaterials = 8;

        public const int MaxDlcIds = 8;

        public const int MaxCarried = 4096;

        public const int MaxPorts = 4096;

        /// <summary>Context palette symbols: digits, then a-z, then A-Z (62 materials). The spec's example uses digits only.</summary>
        private const string PaletteSymbols = "0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";

        // ---- Writing ---------------------------------------------------------------------------------

        /// <summary>The file text. <paramref name="pretty"/> puts each part on its own line (files);
        /// false gives one line (share text). Deterministic: equal blueprints give equal text.</summary>
        public static string Serialize(Blueprint bp, bool pretty = true)
        {
            StringBuilder sb = new StringBuilder(256 + bp.Parts.Count * 48);
            using (StringWriter sw = new StringWriter(sb, CultureInfo.InvariantCulture))
            using (JsonTextWriter w = new JsonTextWriter(sw))
            {
                w.Formatting = Formatting.None;
                w.WriteStartObject();
                w.WritePropertyName("format");
                w.WriteValue(FormatId);
                w.WritePropertyName("version");
                w.WriteValue(Blueprint.FormatVersion);
                WriteString(w, "name", bp.Name, true);
                WriteString(w, "notes", bp.Notes, false);
                WriteString(w, "creator", bp.Creator, true);
                WriteString(w, "startAsteroid", bp.StartAsteroid, false);
                WriteString(w, "startAsteroidId", bp.StartAsteroidId, false);
                w.WritePropertyName("saved");
                w.WriteStartObject();
                WriteString(w, "game", bp.SavedGame, false);
                if (bp.SavedCycle >= 0)
                {
                    w.WritePropertyName("cycle");
                    w.WriteValue(bp.SavedCycle);
                }
                if (bp.SavedUtc.HasValue)
                {
                    w.WritePropertyName("utc");
                    w.WriteValue(bp.SavedUtc.Value.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));
                }
                WriteString(w, "mod", bp.SavedMod, false);
                w.WriteEndObject();
                w.WritePropertyName("size");
                w.WriteStartObject();
                w.WritePropertyName("w");
                w.WriteValue(bp.Width);
                w.WritePropertyName("h");
                w.WriteValue(bp.Height);
                w.WriteEndObject();
                w.WritePropertyName("parts");
                w.WriteStartArray();
                foreach (BlueprintPart part in bp.Parts)
                {
                    if (pretty)
                    {
                        // Raw values get the comma before them, so each part starts its own line.
                        w.WriteRawValue("\n  " + PartJson(part));
                    }
                    else
                    {
                        WritePart(w, part);
                    }
                }
                if (pretty && bp.Parts.Count > 0)
                {
                    w.WriteWhitespace("\n");
                }
                w.WriteEndArray();
                WriteContext(w, bp, pretty);
                if (bp.Carried.Count > 0)
                {
                    w.WritePropertyName("carried");
                    w.WriteStartArray();
                    foreach (CarriedEntry entry in bp.Carried)
                    {
                        w.WriteStartObject();
                        w.WritePropertyName("L");
                        w.WriteValue(BlueprintLayers.Key(entry.Layer));
                        WriteAt(w, entry.X, entry.Y);
                        w.WritePropertyName("el");
                        w.WriteValue(entry.Element ?? string.Empty);
                        w.WriteEndObject();
                    }
                    w.WriteEndArray();
                }
                if (bp.Ports.Count > 0)
                {
                    w.WritePropertyName("ports");
                    w.WriteStartArray();
                    foreach (EdgePort port in bp.Ports)
                    {
                        w.WriteStartObject();
                        w.WritePropertyName("L");
                        w.WriteValue(BlueprintLayers.Key(port.Layer));
                        WriteAt(w, port.X, port.Y);
                        w.WritePropertyName("side");
                        w.WriteValue(SideKey(port.Side));
                        w.WritePropertyName("label");
                        w.WriteValue(port.Label ?? string.Empty);
                        w.WriteEndObject();
                    }
                    w.WriteEndArray();
                }
                w.WriteEndObject();
                if (pretty)
                {
                    w.WriteWhitespace("\n");
                }
            }
            return sb.ToString();
        }

        private static void WriteString(JsonTextWriter w, string name, string value, bool always)
        {
            if (always || !string.IsNullOrEmpty(value))
            {
                w.WritePropertyName(name);
                w.WriteValue(value ?? string.Empty);
            }
        }

        private static void WriteAt(JsonTextWriter w, int x, int y)
        {
            w.WritePropertyName("at");
            w.WriteStartArray();
            w.WriteValue(x);
            w.WriteValue(y);
            w.WriteEndArray();
        }

        private static string PartJson(BlueprintPart part)
        {
            using (StringWriter sw = new StringWriter(CultureInfo.InvariantCulture))
            using (JsonTextWriter w = new JsonTextWriter(sw))
            {
                w.Formatting = Formatting.None;
                WritePart(w, part);
                w.Flush();
                return sw.ToString();
            }
        }

        private static void WritePart(JsonTextWriter w, BlueprintPart part)
        {
            w.WriteStartObject();
            w.WritePropertyName("id");
            w.WriteValue(part.PrefabId);
            w.WritePropertyName("x");
            w.WriteValue(part.X);
            w.WritePropertyName("y");
            w.WriteValue(part.Y);
            if (part.Orientation != Orientation.Neutral)
            {
                w.WritePropertyName("rot");
                w.WriteValue(part.Orientation.ToString());
            }
            w.WritePropertyName("el");
            w.WriteStartArray();
            foreach (string material in part.Materials)
            {
                w.WriteValue(material ?? string.Empty);
            }
            w.WriteEndArray();
            if (!string.IsNullOrEmpty(part.Facade))
            {
                w.WritePropertyName("facade");
                w.WriteValue(part.Facade);
            }
            if (part.Connections != 0)
            {
                w.WritePropertyName("conn");
                w.WriteValue(part.Connections);
            }
            if (part.Settings != null && part.Settings.Count > 0)
            {
                List<string> keys = new List<string>(part.Settings.Keys);
                keys.Sort(StringComparer.Ordinal);
                w.WritePropertyName("set");
                w.WriteStartObject();
                foreach (string key in keys)
                {
                    w.WritePropertyName(key);
                    w.WriteValue(part.Settings[key] ?? string.Empty);
                }
                w.WriteEndObject();
            }
            if (!string.IsNullOrEmpty(part.Name))
            {
                w.WritePropertyName("name");
                w.WriteValue(part.Name);
            }
            if (part.Dlc != null && part.Dlc.Length > 0)
            {
                w.WritePropertyName("dlc");
                w.WriteStartArray();
                foreach (string dlc in part.Dlc)
                {
                    w.WriteValue(dlc ?? string.Empty);
                }
                w.WriteEndArray();
            }
            if (part.Planned)
            {
                w.WritePropertyName("planned");
                w.WriteValue(true);
            }
            if (part.Width > 0 && part.Height > 0)
            {
                w.WritePropertyName("w");
                w.WriteValue(part.Width);
                w.WritePropertyName("h");
                w.WriteValue(part.Height);
            }
            if (part.StoredLayer.HasValue)
            {
                w.WritePropertyName("L");
                w.WriteValue(BlueprintLayers.Key(part.StoredLayer.Value));
            }
            w.WriteEndObject();
        }

        private static void WriteContext(JsonTextWriter w, Blueprint bp, bool pretty)
        {
            if (bp.ContextCells == null || bp.ContextPalette == null || bp.ContextPalette.Length == 0)
            {
                return;
            }
            w.WritePropertyName("context");
            w.WriteStartObject();
            w.WritePropertyName("palette");
            w.WriteStartArray();
            foreach (string element in bp.ContextPalette)
            {
                w.WriteValue(element);
            }
            w.WriteEndArray();
            w.WritePropertyName("rows");
            w.WriteStartArray();
            char[] row = new char[bp.Width];
            for (int y = bp.Height - 1; y >= 0; y--)
            {
                int length = 0;
                for (int x = 0; x < bp.Width; x++)
                {
                    byte index = bp.ContextCells[y * bp.Width + x];
                    row[x] = index < bp.ContextPalette.Length && index < PaletteSymbols.Length ? PaletteSymbols[index] : '.';
                    if (row[x] != '.')
                    {
                        length = x + 1;
                    }
                }
                string text = new string(row, 0, length);
                if (pretty)
                {
                    w.WriteRawValue("\n  " + JsonConvert.ToString(text));
                }
                else
                {
                    w.WriteValue(text);
                }
            }
            if (pretty)
            {
                w.WriteWhitespace("\n");
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }

        // ---- Reading ---------------------------------------------------------------------------------

        /// <summary>Reads a blueprint from file text. Never throws.</summary>
        public static LoadResult Parse(string json)
        {
            if (json == null)
            {
                return LoadResult.Fail(LoadError.NotJson, "null text");
            }
            if (json.Length > MaxFileBytes)
            {
                return LoadResult.Fail(LoadError.TooLarge, "text is " + json.Length + " characters");
            }
            JObject root;
            try
            {
                using (StringReader sr = new StringReader(json))
                using (JsonTextReader reader = new JsonTextReader(sr))
                {
                    reader.MaxDepth = MaxDepth;
                    reader.DateParseHandling = DateParseHandling.None;
                    reader.FloatParseHandling = FloatParseHandling.Double;
                    root = JToken.ReadFrom(reader) as JObject;
                }
            }
            catch (Exception e)
            {
                return LoadResult.Fail(LoadError.NotJson, e.Message);
            }
            if (root == null)
            {
                return LoadResult.Fail(LoadError.NotABlueprint, "top level is not an object");
            }
            try
            {
                return Map(root);
            }
            catch (Exception e)
            {
                // Map is written not to throw; this is the last guard so nothing reaches the game.
                return LoadResult.Fail(LoadError.Damaged, e.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>Reads a file, enforcing the size limit before reading it. Never throws.</summary>
        public static LoadResult ReadFile(string path)
        {
            try
            {
                FileInfo info = new FileInfo(path);
                if (!info.Exists)
                {
                    return LoadResult.Fail(LoadError.IoError, "file not found");
                }
                if (info.Length > MaxFileBytes)
                {
                    return LoadResult.Fail(LoadError.TooLarge, "file is " + info.Length + " bytes");
                }
                return Parse(File.ReadAllText(path, Encoding.UTF8));
            }
            catch (Exception e)
            {
                return LoadResult.Fail(LoadError.IoError, e.GetType().Name + ": " + e.Message);
            }
        }

        private static LoadResult Map(JObject root)
        {
            if (Str(root["format"], MaxString) != FormatId)
            {
                return LoadResult.Fail(LoadError.NotABlueprint, "format is not " + FormatId);
            }
            if (!Number(root["version"], out double version) || version < 1)
            {
                return LoadResult.Fail(LoadError.NotABlueprint, "no valid version");
            }
            if (Math.Floor(version) > Blueprint.FormatVersion)
            {
                return LoadResult.Fail(LoadError.NewerVersion, "version " + version.ToString(CultureInfo.InvariantCulture));
            }
            JObject size = root["size"] as JObject;
            if (size == null || !Int(size["w"], 1, MaxSize, out int width) || !Int(size["h"], 1, MaxSize, out int height))
            {
                return LoadResult.Fail(LoadError.Damaged, "missing or invalid size");
            }
            LoadResult result = new LoadResult();
            Blueprint bp = new Blueprint
            {
                Width = width,
                Height = height,
                Name = Str(root["name"], MaxString) ?? string.Empty,
                Notes = Str(root["notes"], MaxLongString) ?? string.Empty,
                Creator = Str(root["creator"], MaxString) ?? Str(root["author"], MaxString) ?? string.Empty,
                StartAsteroid = Str(root["startAsteroid"], MaxString) ?? string.Empty,
                StartAsteroidId = Str(root["startAsteroidId"], MaxString) ?? string.Empty,
            };
            if (root["saved"] is JObject saved)
            {
                bp.SavedGame = Str(saved["game"], MaxString) ?? string.Empty;
                bp.SavedMod = Str(saved["mod"], MaxString) ?? string.Empty;
                if (Int(saved["cycle"], 0, 10000000, out int cycle))
                {
                    bp.SavedCycle = cycle;
                }
                string utc = Str(saved["utc"], 64);
                if (utc != null && System.DateTime.TryParse(utc, CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out System.DateTime when))
                {
                    bp.SavedUtc = System.DateTime.SpecifyKind(when, DateTimeKind.Utc);
                }
            }
            if (root["parts"] is JArray parts)
            {
                if (parts.Count > MaxParts)
                {
                    return LoadResult.Fail(LoadError.Damaged, "too many parts: " + parts.Count);
                }
                bp.Parts.Capacity = parts.Count;
                foreach (JToken token in parts)
                {
                    BlueprintPart part = MapPart(token as JObject, width, height, result);
                    if (part != null)
                    {
                        bp.Parts.Add(part);
                    }
                    else
                    {
                        result.DroppedParts++;
                    }
                }
            }
            MapContext(root["context"] as JObject, bp, result);
            if (root["carried"] is JArray carried)
            {
                foreach (JToken token in carried)
                {
                    if (bp.Carried.Count >= MaxCarried)
                    {
                        result.DroppedOther++;
                        continue;
                    }
                    JObject o = token as JObject;
                    if (o != null && LayerOf(o["L"], out BlueprintLayer layer) && At(o["at"], width, height, out int x, out int y))
                    {
                        bp.Carried.Add(new CarriedEntry { Layer = layer, X = x, Y = y, Element = Str(o["el"], MaxString) ?? string.Empty });
                    }
                    else
                    {
                        result.DroppedOther++;
                    }
                }
            }
            if (root["ports"] is JArray ports)
            {
                foreach (JToken token in ports)
                {
                    if (bp.Ports.Count >= MaxPorts)
                    {
                        result.DroppedOther++;
                        continue;
                    }
                    JObject o = token as JObject;
                    if (o != null && LayerOf(o["L"], out BlueprintLayer layer) && At(o["at"], width, height, out int x, out int y)
                        && TryParseSide(Str(o["side"], 4), out PortSide side))
                    {
                        bp.Ports.Add(new EdgePort { Layer = layer, X = x, Y = y, Side = side, Label = Str(o["label"], MaxString) ?? string.Empty });
                    }
                    else
                    {
                        result.DroppedOther++;
                    }
                }
            }
            result.Blueprint = bp;
            return result;
        }

        private static BlueprintPart MapPart(JObject o, int width, int height, LoadResult result)
        {
            if (o == null)
            {
                return null;
            }
            string id = Str(o["id"], MaxString);
            if (string.IsNullOrEmpty(id) || !Int(o["x"], 0, width - 1, out int x) || !Int(o["y"], 0, height - 1, out int y))
            {
                return null;
            }
            BlueprintPart part = new BlueprintPart { PrefabId = id, X = x, Y = y };
            JToken rot = o["rot"];
            if (rot != null)
            {
                string r = Str(rot, 16);
                if (!TryParseOrientation(r, out part.Orientation))
                {
                    return null;
                }
            }
            if (o["el"] is JArray materials)
            {
                int count = Math.Min(materials.Count, MaxMaterials);
                string[] list = new string[count];
                for (int i = 0; i < count; i++)
                {
                    list[i] = Str(materials[i], MaxString) ?? string.Empty;
                }
                part.Materials = list;
            }
            part.Facade = NullIfEmpty(Str(o["facade"], MaxString));
            if (o["conn"] != null)
            {
                if (!Int(o["conn"], 0, 15, out int conn))
                {
                    return null;
                }
                part.Connections = conn;
            }
            if (o["set"] is JObject settings)
            {
                foreach (JProperty property in settings.Properties())
                {
                    string value = Str(property.Value, MaxLongString);
                    if (part.Settings != null && part.Settings.Count >= MaxSettings || property.Name.Length == 0
                        || property.Name.Length > MaxString || value == null)
                    {
                        result.DroppedOther++;
                        continue;
                    }
                    if (part.Settings == null)
                    {
                        part.Settings = new Dictionary<string, string>();
                    }
                    part.Settings[property.Name] = value;
                }
            }
            part.Name = NullIfEmpty(Str(o["name"], MaxString));
            if (o["dlc"] is JArray dlc && dlc.Count > 0)
            {
                List<string> ids = new List<string>(Math.Min(dlc.Count, MaxDlcIds));
                foreach (JToken token in dlc)
                {
                    string value = Str(token, 64);
                    if (!string.IsNullOrEmpty(value) && ids.Count < MaxDlcIds)
                    {
                        ids.Add(value);
                    }
                }
                part.Dlc = ids.Count > 0 ? ids.ToArray() : null;
            }
            part.Planned = o["planned"] is JValue planned && planned.Type == JTokenType.Boolean && (bool)planned.Value;
            if (Int(o["w"], 1, MaxSize, out int w) && Int(o["h"], 1, MaxSize, out int h))
            {
                part.Width = w;
                part.Height = h;
            }
            if (LayerOf(o["L"], out BlueprintLayer layer))
            {
                part.StoredLayer = layer;
            }
            return part;
        }

        private static void MapContext(JObject context, Blueprint bp, LoadResult result)
        {
            if (context == null)
            {
                return;
            }
            JArray palette = context["palette"] as JArray;
            JArray rows = context["rows"] as JArray;
            if (palette == null || rows == null || palette.Count == 0 || palette.Count > PaletteSymbols.Length || rows.Count > bp.Height)
            {
                result.DroppedOther++;
                return;
            }
            string[] names = new string[palette.Count];
            for (int i = 0; i < names.Length; i++)
            {
                names[i] = Str(palette[i], MaxString);
                if (string.IsNullOrEmpty(names[i]))
                {
                    result.DroppedOther++;
                    return;
                }
            }
            byte[] cells = new byte[bp.Width * bp.Height];
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i] = Blueprint.NoContext;
            }
            for (int r = 0; r < rows.Count; r++)
            {
                string row = Str(rows[r], MaxSize);
                if (row == null || row.Length > bp.Width)
                {
                    result.DroppedOther++;
                    return;
                }
                int y = bp.Height - 1 - r;
                for (int x = 0; x < row.Length; x++)
                {
                    if (row[x] == '.')
                    {
                        continue;
                    }
                    int index = PaletteSymbols.IndexOf(row[x]);
                    if (index < 0 || index >= names.Length)
                    {
                        result.DroppedOther++;
                        return;
                    }
                    cells[y * bp.Width + x] = (byte)index;
                }
            }
            bp.ContextPalette = names;
            bp.ContextCells = cells;
        }

        // ---- Streaming header ------------------------------------------------------------------------

        /// <summary>Reads only size, part count, saved time and creator, skipping the parts without building them.
        /// Never throws. Used for the selector's quiet facts.</summary>
        public static BlueprintHeader ReadHeader(string path)
        {
            BlueprintHeader header = new BlueprintHeader();
            try
            {
                FileInfo info = new FileInfo(path);
                if (info.Length > MaxFileBytes)
                {
                    header.Error = LoadError.TooLarge;
                    return header;
                }
                using (StreamReader sr = new StreamReader(path, Encoding.UTF8))
                using (JsonTextReader reader = new JsonTextReader(sr))
                {
                    reader.MaxDepth = MaxDepth;
                    reader.DateParseHandling = DateParseHandling.None;
                    if (!reader.Read() || reader.TokenType != JsonToken.StartObject)
                    {
                        header.Error = LoadError.NotABlueprint;
                        return header;
                    }
                    bool isBlueprint = false;
                    while (reader.Read() && reader.TokenType == JsonToken.PropertyName)
                    {
                        string name = (string)reader.Value;
                        if (!reader.Read())
                        {
                            break;
                        }
                        switch (name)
                        {
                            case "format":
                                isBlueprint = reader.TokenType == JsonToken.String && (string)reader.Value == FormatId;
                                break;
                            case "version":
                                if ((reader.TokenType == JsonToken.Integer || reader.TokenType == JsonToken.Float)
                                    && Math.Floor(Convert.ToDouble(reader.Value, CultureInfo.InvariantCulture)) > Blueprint.FormatVersion)
                                {
                                    header.Error = LoadError.NewerVersion;
                                }
                                break;
                            case "creator":
                                if (reader.TokenType == JsonToken.String)
                                {
                                    header.Creator = Clip((string)reader.Value, MaxString);
                                }
                                break;
                            case "size":
                            case "saved":
                                ReadSmallObject(reader, header);
                                break;
                            case "parts":
                                if (reader.TokenType == JsonToken.StartArray)
                                {
                                    while (reader.Read() && reader.TokenType != JsonToken.EndArray)
                                    {
                                        header.PartCount++;
                                        reader.Skip();
                                    }
                                }
                                break;
                            default:
                                reader.Skip();
                                break;
                        }
                    }
                    if (!isBlueprint && header.Error == LoadError.None)
                    {
                        header.Error = LoadError.NotABlueprint;
                    }
                    else if (header.Error == LoadError.None && (header.Width < 1 || header.Height < 1))
                    {
                        header.Error = LoadError.Damaged;
                    }
                }
            }
            catch (JsonException)
            {
                header.Error = LoadError.NotJson;
            }
            catch (Exception)
            {
                header.Error = LoadError.IoError;
            }
            return header;
        }

        private static void ReadSmallObject(JsonTextReader reader, BlueprintHeader header)
        {
            if (reader.TokenType != JsonToken.StartObject)
            {
                reader.Skip();
                return;
            }
            while (reader.Read() && reader.TokenType == JsonToken.PropertyName)
            {
                string name = (string)reader.Value;
                if (!reader.Read())
                {
                    return;
                }
                bool isNumber = reader.TokenType == JsonToken.Integer || reader.TokenType == JsonToken.Float;
                double number = isNumber ? Convert.ToDouble(reader.Value, CultureInfo.InvariantCulture) : 0.0;
                switch (name)
                {
                    case "w":
                        header.Width = isNumber && number >= 1 && number <= MaxSize ? (int)number : 0;
                        break;
                    case "h":
                        header.Height = isNumber && number >= 1 && number <= MaxSize ? (int)number : 0;
                        break;
                    case "cycle":
                        header.SavedCycle = isNumber && number >= 0 && number <= 10000000 ? (int)number : -1;
                        break;
                    case "utc":
                        if (reader.TokenType == JsonToken.String && System.DateTime.TryParse((string)reader.Value, CultureInfo.InvariantCulture,
                            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out System.DateTime when))
                        {
                            header.SavedUtc = System.DateTime.SpecifyKind(when, DateTimeKind.Utc);
                        }
                        break;
                    default:
                        reader.Skip();
                        break;
                }
            }
        }

        // ---- Share text ------------------------------------------------------------------------------

        /// <summary>"ONIBP1:" + base64url (no padding) of raw-deflated compact JSON.</summary>
        public static string ToShareText(Blueprint bp)
        {
            byte[] json = Encoding.UTF8.GetBytes(Serialize(bp, false));
            byte[] packed;
            using (MemoryStream ms = new MemoryStream(json.Length / 4 + 64))
            {
                using (DeflateStream deflate = new DeflateStream(ms, CompressionMode.Compress, true))
                {
                    deflate.Write(json, 0, json.Length);
                }
                packed = ms.ToArray();
            }
            string base64 = Convert.ToBase64String(packed);
            StringBuilder sb = new StringBuilder(TextPrefix.Length + base64.Length);
            sb.Append(TextPrefix);
            foreach (char c in base64)
            {
                if (c == '+')
                {
                    sb.Append('-');
                }
                else if (c == '/')
                {
                    sb.Append('_');
                }
                else if (c != '=')
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        /// <summary>Reads pasted share text. Whitespace and line breaks inside it (chat wrapping) are ignored.
        /// Decompression is capped at <see cref="MaxInflatedBytes"/>. Never throws.</summary>
        public static LoadResult FromShareText(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return LoadResult.Fail(LoadError.NotBlueprintText, "empty");
            }
            if (text.Length > MaxTextChars)
            {
                return LoadResult.Fail(LoadError.TooLarge, "text is " + text.Length + " characters");
            }
            StringBuilder clean = new StringBuilder(text.Length);
            foreach (char c in text)
            {
                if (!char.IsWhiteSpace(c))
                {
                    clean.Append(c);
                }
            }
            string t = clean.ToString();
            if (!t.StartsWith("ONIBP", StringComparison.Ordinal))
            {
                return LoadResult.Fail(LoadError.NotBlueprintText, "no prefix");
            }
            if (!t.StartsWith(TextPrefix, StringComparison.Ordinal))
            {
                int colon = t.IndexOf(':');
                return colon > 5 && int.TryParse(t.Substring(5, colon - 5), NumberStyles.None, CultureInfo.InvariantCulture, out int v) && v > Blueprint.FormatVersion
                    ? LoadResult.Fail(LoadError.NewerVersion, "text version " + v)
                    : LoadResult.Fail(LoadError.NotBlueprintText, "unknown prefix");
            }
            StringBuilder b64 = new StringBuilder(t.Length - TextPrefix.Length + 3);
            for (int i = TextPrefix.Length; i < t.Length; i++)
            {
                char c = t[i];
                if (c == '-')
                {
                    b64.Append('+');
                }
                else if (c == '_')
                {
                    b64.Append('/');
                }
                else if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))
                {
                    b64.Append(c);
                }
                else if (c != '=')
                {
                    return LoadResult.Fail(LoadError.TextDamaged, "bad character");
                }
            }
            switch (b64.Length % 4)
            {
                case 1:
                    return LoadResult.Fail(LoadError.TextDamaged, "truncated base64");
                case 2:
                    b64.Append("==");
                    break;
                case 3:
                    b64.Append('=');
                    break;
            }
            byte[] packed;
            try
            {
                packed = Convert.FromBase64String(b64.ToString());
            }
            catch (FormatException e)
            {
                return LoadResult.Fail(LoadError.TextDamaged, e.Message);
            }
            byte[] json;
            try
            {
                using (MemoryStream input = new MemoryStream(packed))
                using (DeflateStream inflate = new DeflateStream(input, CompressionMode.Decompress))
                using (MemoryStream output = new MemoryStream(packed.Length * 4))
                {
                    byte[] buffer = new byte[16384];
                    int read;
                    while ((read = inflate.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        if (output.Length + read > MaxInflatedBytes)
                        {
                            return LoadResult.Fail(LoadError.TooLarge, "decompressed text over " + MaxInflatedBytes + " bytes");
                        }
                        output.Write(buffer, 0, read);
                    }
                    json = output.ToArray();
                }
            }
            catch (Exception e)
            {
                return LoadResult.Fail(LoadError.TextDamaged, e.GetType().Name + ": " + e.Message);
            }
            if (json.Length > MaxFileBytes)
            {
                return LoadResult.Fail(LoadError.TooLarge, "blueprint over " + MaxFileBytes + " bytes");
            }
            string jsonText;
            try
            {
                jsonText = new UTF8Encoding(false, true).GetString(json);
            }
            catch (Exception e)
            {
                return LoadResult.Fail(LoadError.TextDamaged, e.Message);
            }
            return Parse(jsonText);
        }

        // ---- Small helpers ---------------------------------------------------------------------------

        public static string SideKey(PortSide side)
        {
            switch (side)
            {
                case PortSide.Left:
                    return "L";
                case PortSide.Right:
                    return "R";
                case PortSide.Up:
                    return "U";
                default:
                    return "D";
            }
        }

        public static bool TryParseSide(string key, out PortSide side)
        {
            switch (key)
            {
                case "L":
                    side = PortSide.Left;
                    return true;
                case "R":
                    side = PortSide.Right;
                    return true;
                case "U":
                    side = PortSide.Up;
                    return true;
                case "D":
                    side = PortSide.Down;
                    return true;
                default:
                    side = PortSide.Left;
                    return false;
            }
        }

        public static bool TryParseOrientation(string text, out Orientation orientation)
        {
            switch (text)
            {
                case "Neutral":
                    orientation = Orientation.Neutral;
                    return true;
                case "R90":
                    orientation = Orientation.R90;
                    return true;
                case "R180":
                    orientation = Orientation.R180;
                    return true;
                case "R270":
                    orientation = Orientation.R270;
                    return true;
                case "FlipH":
                    orientation = Orientation.FlipH;
                    return true;
                case "FlipV":
                    orientation = Orientation.FlipV;
                    return true;
                default:
                    orientation = Orientation.Neutral;
                    return false;
            }
        }

        private static bool LayerOf(JToken token, out BlueprintLayer layer)
        {
            string key = Str(token, 8);
            layer = BlueprintLayer.Buildings;
            return key != null && BlueprintLayers.TryParseKey(key, out layer);
        }

        private static bool At(JToken token, int width, int height, out int x, out int y)
        {
            x = y = 0;
            return token is JArray at && at.Count == 2 && Int(at[0], 0, width - 1, out x) && Int(at[1], 0, height - 1, out y);
        }

        /// <summary>A string value of at most <paramref name="max"/> characters, with control characters other than
        /// line breaks and tabs removed; null when the token is missing, not a string, or too long.</summary>
        private static string Str(JToken token, int max)
        {
            if (!(token is JValue value) || value.Type != JTokenType.String)
            {
                return null;
            }
            string s = (string)value.Value;
            if (s == null || s.Length > max)
            {
                return null;
            }
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (char.IsControl(c) && c != '\n' && c != '\t')
                {
                    return StripControl(s);
                }
            }
            return s;
        }

        private static string StripControl(string s)
        {
            StringBuilder sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                if (!char.IsControl(c) || c == '\n' || c == '\t')
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        internal static string Clip(string s, int max)
        {
            return s == null ? string.Empty : s.Length <= max ? s : s.Substring(0, max);
        }

        private static string NullIfEmpty(string s)
        {
            return string.IsNullOrEmpty(s) ? null : s;
        }

        private static bool Number(JToken token, out double number)
        {
            number = 0.0;
            if (!(token is JValue value) || (value.Type != JTokenType.Integer && value.Type != JTokenType.Float))
            {
                return false;
            }
            try
            {
                number = Convert.ToDouble(value.Value, CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
                return false;
            }
            return !double.IsNaN(number) && !double.IsInfinity(number);
        }

        private static bool Int(JToken token, int min, int max, out int result)
        {
            result = 0;
            if (!Number(token, out double number) || number != Math.Floor(number) || number < min || number > max)
            {
                return false;
            }
            result = (int)number;
            return true;
        }
    }
}
