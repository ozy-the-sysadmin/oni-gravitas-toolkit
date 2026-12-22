using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using HarmonyLib;

namespace GravitasToolkit.Core
{
    /// <summary>
    /// The mod's string table, on the game's own localisation types (documentation/translations.md).
    ///
    /// Every player-facing text is a <c>static LocString</c> field (never readonly, never const) in one of the classes
    /// listed by <see cref="StringTables"/>. At load each field gets the key
    /// <c>STRINGS.GRAVITASTOOLKIT.&lt;table path&gt;.&lt;FIELD_NAME&gt;</c> (the field name in upper snake case) and its
    /// English text goes into the game's <see cref="Strings"/> table, as LocString.CreateLocStringKeys does for the
    /// game's own STRINGS classes. Option titles and descriptions, option values and feature summaries stay in their
    /// attributes (PLib needs them there) as the English text, under keys made from their names (<see cref="Option"/>,
    /// <see cref="Choice"/>, <see cref="Feature"/>).
    ///
    /// After the game has chosen its language (Localization.Initialize), <c>translations\&lt;code&gt;.po</c> next to
    /// the DLL is loaded when there is one for that language: each translated text replaces its field and its
    /// Strings entry, as Localization.OverloadStrings does. No file: everything stays English. The game restarts
    /// on a language change, so this runs once per start.
    ///
    /// Why not Localization.RegisterForTranslation: it wants every text inside one tree of public nested classes in a
    /// STRINGS namespace. Here the texts stay beside the code that uses them, keys are the same shape, and the loader
    /// is the few lines below. Nothing is saved in colonies; internal ids and log lines are never translated.
    /// </summary>
    internal static class Translations
    {
        internal const string Root = "STRINGS.GRAVITASTOOLKIT";
        internal const string FolderName = "translations";

        private const BindingFlags StaticFields = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        /// <summary>One text field with its key.</summary>
        private struct FieldEntry
        {
            public FieldInfo Field;
            public string Key;
        }

        private static readonly List<FieldEntry> fields = new List<FieldEntry>();

        /// <summary>Key -> English text, for every key (fields and attributes), in registration order.</summary>
        private static readonly Dictionary<string, string> english = new Dictionary<string, string>();

        private static bool registered;

        /// <summary>Between a language and its region in a language code ("pt_BR", "zh-CN").</summary>
        private static readonly char[] RegionSeparators = { '_', '-' };

        /// <summary>The language code whose file was loaded, or null (English).</summary>
        internal static string LoadedCode { get; private set; }

        /// <summary>Every key with its English text.</summary>
        internal static IReadOnlyDictionary<string, string> English => english;

        // ---- Registration ----------------------------------------------------------------------------------------

        /// <summary>Gives every text its key and puts the English texts into the game's string table. Called once, at
        /// load, after the features exist and before anything reads a text.</summary>
        internal static void Register()
        {
            if (registered)
            {
                return;
            }
            registered = true;
            foreach (KeyValuePair<Type, string> table in StringTables.All)
            {
                RegisterTable(table.Key, table.Value);
            }
            RegisterAttributes();
        }

        private static void RegisterTable(Type type, string path)
        {
            try
            {
                string prefix = Root + "." + path + ".";
                foreach (FieldInfo field in type.GetFields(StaticFields))
                {
                    if (field.FieldType != typeof(LocString))
                    {
                        continue;
                    }
                    if (field.IsInitOnly || field.IsLiteral)
                    {
                        Log.Warn("strings: " + type.Name + "." + field.Name + " is readonly and cannot be translated");
                        continue;
                    }
                    LocString value = (LocString)field.GetValue(null);
                    if (value == null)
                    {
                        continue;
                    }
                    string key = prefix + UpperSnake(field.Name);
                    if (english.ContainsKey(key))
                    {
                        Log.Warn("strings: key " + key + " is used twice");
                        continue;
                    }
                    english.Add(key, value.text);
                    fields.Add(new FieldEntry { Field = field, Key = key });
                    field.SetValue(null, new LocString(value.text, key));
                    Strings.Add(key, value.text);
                }
            }
            catch (Exception e)
            {
                Log.Warn("strings: table " + type.FullName + " failed: " + e);
            }
        }

        /// <summary>Option, option value and feature texts, which live in attributes.</summary>
        private static void RegisterAttributes()
        {
            try
            {
                foreach (KeyValuePair<string, string> pair in AttributeTexts())
                {
                    if (!english.ContainsKey(pair.Key))
                    {
                        english.Add(pair.Key, pair.Value);
                        Strings.Add(pair.Key, pair.Value);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Warn("strings: option texts failed: " + e);
            }
        }

        /// <summary>Keys and English texts of the attributes: [Option] on Options' properties and on the values of
        /// enum options, Title and Summary of each feature's [FeatureInfo].</summary>
        internal static IEnumerable<KeyValuePair<string, string>> AttributeTexts()
        {
            HashSet<Type> enums = new HashSet<Type>();
            foreach (PropertyInfo property in typeof(Options).GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                PeterHan.PLib.Options.OptionAttribute spec = property.GetCustomAttribute<PeterHan.PLib.Options.OptionAttribute>();
                if (spec == null)
                {
                    continue;
                }
                if (!string.IsNullOrEmpty(spec.Title))
                {
                    yield return new KeyValuePair<string, string>(OptionKey(property.Name, "NAME"), spec.Title);
                }
                if (!string.IsNullOrEmpty(spec.Tooltip))
                {
                    yield return new KeyValuePair<string, string>(OptionKey(property.Name, "TOOLTIP"), spec.Tooltip);
                }
                string section = property.GetCustomAttribute<OptionSectionAttribute>()?.Title;
                if (section != null)
                {
                    yield return new KeyValuePair<string, string>(OptionKey(property.Name, "SECTION"), section);
                }
                if (property.PropertyType.IsEnum && enums.Add(property.PropertyType))
                {
                    foreach (FieldInfo value in property.PropertyType.GetFields(BindingFlags.Public | BindingFlags.Static))
                    {
                        PeterHan.PLib.Options.OptionAttribute choice = value.GetCustomAttribute<PeterHan.PLib.Options.OptionAttribute>();
                        if (choice == null)
                        {
                            continue;
                        }
                        if (!string.IsNullOrEmpty(choice.Title))
                        {
                            yield return new KeyValuePair<string, string>(ChoiceKey(property.PropertyType, value.Name, "NAME"), choice.Title);
                        }
                        if (!string.IsNullOrEmpty(choice.Tooltip))
                        {
                            yield return new KeyValuePair<string, string>(ChoiceKey(property.PropertyType, value.Name, "TOOLTIP"), choice.Tooltip);
                        }
                    }
                }
            }
            foreach (Feature feature in FeatureRegistry.All)
            {
                FeatureInfoAttribute info = feature.GetType().GetCustomAttribute<FeatureInfoAttribute>();
                if (info == null)
                {
                    continue;
                }
                if (!string.IsNullOrEmpty(info.Title))
                {
                    yield return new KeyValuePair<string, string>(FeatureKey(feature.Id, "TITLE"), info.Title);
                }
                if (!string.IsNullOrEmpty(info.Summary))
                {
                    yield return new KeyValuePair<string, string>(FeatureKey(feature.Id, "SUMMARY"), info.Summary);
                }
            }
        }

        private static string OptionKey(string property, string part) => Root + ".OPTIONS." + UpperSnake(property) + "." + part;

        private static string ChoiceKey(Type enumType, string value, string part) => Root + ".OPTION_VALUES." + UpperSnake(enumType.Name) + "." + UpperSnake(value) + "." + part;

        private static string FeatureKey(string id, string part) => Root + ".FEATURES." + UpperSnake(id) + "." + part;

        // ---- Look-ups for attribute texts --------------------------------------------------------------------------

        /// <summary>An option's title ("NAME"), description ("TOOLTIP") or the "SECTION" it starts, translated; <paramref name="english"/> when
        /// there is no translation.</summary>
        internal static string Option(string property, string part, string englishText) => Lookup(OptionKey(property, part), englishText);

        /// <summary>The title ("NAME") or tooltip ("TOOLTIP") of a value of an enum option.</summary>
        internal static string Choice(Type enumType, string value, string part, string englishText) => Lookup(ChoiceKey(enumType, value, part), englishText);

        /// <summary>A feature's card "TITLE" or "SUMMARY".</summary>
        internal static string Feature(string id, string part, string englishText) => Lookup(FeatureKey(id, part), englishText);

        /// <summary>The English of a table text whatever language is loaded, for text that stays English (reports, logs).
        /// Before registration (outside the game) the field's own text.</summary>
        internal static string EnglishOf(LocString text)
        {
            if (text == null)
            {
                return null;
            }
            string key = text.key.String;
            return key != null && english.TryGetValue(key, out string original) ? original : text.text;
        }

        private static string Lookup(string key, string englishText)
        {
            if (string.IsNullOrEmpty(englishText))
            {
                return englishText;
            }
            return LoadedCode != null && Strings.TryGet(key, out StringEntry entry) && !string.IsNullOrEmpty(entry.String) ? entry.String : englishText;
        }

        // ---- Loading a translation ---------------------------------------------------------------------------------

        internal static void Install(Harmony harmony)
        {
            Patching.TryPatch(harmony, AccessTools.Method(typeof(Localization), nameof(Localization.Initialize)), "Localization.Initialize",
                typeof(Translations), "strings: texts stay English", postfix: nameof(Initialize_Postfix));
        }

        private static void Initialize_Postfix()
        {
            try
            {
                LoadForCurrentLanguage();
            }
            catch (Exception e)
            {
                Log.WarnOnce("Translations.Load", e);
            }
        }

        /// <summary>The folder of translation files next to the DLL, or null.</summary>
        internal static string Folder
        {
            get
            {
                string modDir = PeterHan.PLib.Core.PUtil.GetModPath(typeof(Translations).Assembly);
                return string.IsNullOrEmpty(modDir) ? null : Path.Combine(modDir, FolderName);
            }
        }

        /// <summary>Loads translations\&lt;code&gt;.po for the game's language: the locale's code, then the selected
        /// language code, each also without its region or "_klei" part ("zh_klei" -> "zh"). No file: nothing.</summary>
        internal static void LoadForCurrentLanguage()
        {
            string folder = Folder;
            if (folder == null || !Directory.Exists(folder))
            {
                return;
            }
            List<string> codes = new List<string>(4);
            AddCode(codes, Localization.GetLocale()?.Code);
            AddCode(codes, Localization.GetCurrentLanguageCode());
            foreach (string code in codes)
            {
                // English too: an en.po may reword the English (the pseudo-locale check uses it).
                string path = Path.Combine(folder, code + ".po");
                if (File.Exists(path))
                {
                    LoadFile(path, code);
                    return;
                }
            }
        }

        private static void AddCode(List<string> codes, string code)
        {
            if (string.IsNullOrEmpty(code))
            {
                return;
            }
            code = code.Trim().ToLowerInvariant();
            if (code.Length > 0 && !codes.Contains(code))
            {
                codes.Add(code);
            }
            int cut = code.IndexOfAny(RegionSeparators);
            if (cut > 0 && !codes.Contains(code.Substring(0, cut)))
            {
                codes.Add(code.Substring(0, cut));
            }
        }

        /// <summary>Reads a .po file and applies it. Returns how many texts were replaced.</summary>
        internal static int LoadFile(string path, string code)
        {
            Dictionary<string, string> translated = Localization.LoadStringsFile(path, false);
            int count = Apply(translated, out int rejected);
            LoadedCode = code;
            Log.Info("translation '" + code + "' loaded: " + count + " of " + english.Count + " texts" + (rejected > 0 ? ", " + rejected + " rejected (placeholders or links differ from the English)" : string.Empty));
            return count;
        }

        /// <summary>Replaces each text that has a translation. A translation whose {n} placeholders or links differ
        /// from the English is refused, as the game does, and the English stays.</summary>
        internal static int Apply(Dictionary<string, string> translated, out int rejected)
        {
            rejected = 0;
            int count = 0;
            foreach (FieldEntry entry in fields)
            {
                if (translated.TryGetValue(entry.Key, out string text) && !string.IsNullOrEmpty(text))
                {
                    if (Localization.ValidateTranslatedString(english[entry.Key], text) != Localization.TranslationError.None)
                    {
                        rejected++;
                        Log.Warn("strings: translation of " + entry.Key + " refused");
                        continue;
                    }
                    entry.Field.SetValue(null, new LocString(text, entry.Key));
                    Strings.Add(entry.Key, text);
                    count++;
                }
            }
            foreach (KeyValuePair<string, string> pair in english)
            {
                if (pair.Key.StartsWith(Root + ".OPTIONS.", StringComparison.Ordinal) || pair.Key.StartsWith(Root + ".OPTION_VALUES.", StringComparison.Ordinal)
                    || pair.Key.StartsWith(Root + ".FEATURES.", StringComparison.Ordinal))
                {
                    if (translated.TryGetValue(pair.Key, out string text) && !string.IsNullOrEmpty(text))
                    {
                        if (Localization.ValidateTranslatedString(pair.Value, text) != Localization.TranslationError.None)
                        {
                            rejected++;
                            continue;
                        }
                        Strings.Add(pair.Key, text);
                        count++;
                    }
                }
            }
            return count;
        }

        /// <summary>Puts every text back to English (for tests).</summary>
        internal static void ResetToEnglish()
        {
            foreach (FieldEntry entry in fields)
            {
                string text = english[entry.Key];
                entry.Field.SetValue(null, new LocString(text, entry.Key));
            }
            foreach (KeyValuePair<string, string> pair in english)
            {
                Strings.Add(pair.Key, pair.Value);
            }
            LoadedCode = null;
        }

        // ---- Template ----------------------------------------------------------------------------------------------

        /// <summary>
        /// Writes the translators' template: every key with its English text, sorted by key, in the game's .pot
        /// layout. Works outside the game too (tools/StringsTemplate): it reads the fields' values, not the keys
        /// given at load.
        /// </summary>
        internal static string MakeTemplate(out List<string> problems)
        {
            problems = new List<string>();
            SortedDictionary<string, string> all = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<Type, string> table in StringTables.All)
            {
                string prefix = Root + "." + table.Value + ".";
                FieldInfo[] tableFields;
                try
                {
                    tableFields = table.Key.GetFields(StaticFields);
                }
                catch (Exception e)
                {
                    problems.Add(table.Key.FullName + ": " + e.Message);
                    continue;
                }
                int texts = 0;
                foreach (FieldInfo field in tableFields)
                {
                    if (field.FieldType != typeof(LocString))
                    {
                        continue;
                    }
                    texts++;
                    if (field.IsInitOnly || field.IsLiteral)
                    {
                        problems.Add(table.Key.FullName + "." + field.Name + " is readonly");
                        continue;
                    }
                    LocString value;
                    try
                    {
                        value = (LocString)field.GetValue(null);
                    }
                    catch (Exception e)
                    {
                        problems.Add(table.Key.FullName + ": static initialiser failed outside the game: " + (e.InnerException ?? e).Message);
                        break;
                    }
                    if (value == null)
                    {
                        continue;
                    }
                    string key = prefix + UpperSnake(field.Name);
                    if (all.ContainsKey(key))
                    {
                        problems.Add("key used twice: " + key);
                        continue;
                    }
                    // A table may already be translated in game: the template is always the English.
                    all.Add(key, english.TryGetValue(key, out string original) ? original : value.text);
                }
                if (texts == 0)
                {
                    problems.Add(table.Key.FullName + " is listed in StringTables but has no texts");
                }
            }
            // Every class with texts must be listed, or its texts would stay English without anyone noticing.
            HashSet<Type> listed = new HashSet<Type>();
            foreach (KeyValuePair<Type, string> table in StringTables.All)
            {
                listed.Add(table.Key);
            }
            foreach (Type type in LoadableTypes())
            {
                if (listed.Contains(type) || type.Namespace == null || !type.Namespace.StartsWith("GravitasToolkit", StringComparison.Ordinal))
                {
                    continue;
                }
                foreach (FieldInfo field in type.GetFields(StaticFields))
                {
                    if (field.FieldType == typeof(LocString))
                    {
                        problems.Add(type.FullName + " has texts but is not listed in StringTables");
                        break;
                    }
                }
            }
            foreach (KeyValuePair<string, string> pair in AttributeTexts())
            {
                if (all.ContainsKey(pair.Key))
                {
                    if (all[pair.Key] != pair.Value)
                    {
                        problems.Add("key used twice: " + pair.Key);
                    }
                    continue;
                }
                all.Add(pair.Key, pair.Value);
            }
            StringBuilder text = new StringBuilder(all.Count * 160);
            text.Append("msgid \"\"\n");
            text.Append("msgstr \"\"\n");
            text.Append("\"Application: Oxygen Not Included\\n\"\n");
            text.Append("\"POT Version: 2.0\\n\"\n");
            text.Append("\"Mod: Gravitas Toolkit\\n\"\n");
            text.Append('\n');
            foreach (KeyValuePair<string, string> pair in all)
            {
                if (pair.Value.Contains("\\n") || pair.Value.Contains("\\\"") || pair.Value.IndexOf('\t') >= 0 || pair.Value.IndexOf('\r') >= 0)
                {
                    problems.Add(pair.Key + ": a backslash before n or a quote, a tab or a carriage return (the game's .po reader cannot read them back)");
                }
                text.Append("#. ").Append(pair.Key).Append('\n');
                text.Append("msgctxt \"").Append(pair.Key).Append("\"\n");
                text.Append("msgid \"").Append(Escape(pair.Value)).Append("\"\n");
                text.Append("msgstr \"\"\n");
                text.Append('\n');
            }
            return text.ToString();
        }

        private static IEnumerable<Type> LoadableTypes()
        {
            try
            {
                return typeof(Translations).Assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException e)
            {
                List<Type> types = new List<Type>();
                foreach (Type type in e.Types)
                {
                    if (type != null)
                    {
                        types.Add(type);
                    }
                }
                return types;
            }
        }

        /// <summary>Escapes as the game's reader expects: it turns \" and \n back and leaves any other backslash as it is
        /// (so a path's backslashes are written as they are).</summary>
        internal static string Escape(string value) => value.Replace("\"", "\\\"").Replace("\n", "\\n");

        /// <summary>"WindowTitle" -> "WINDOW_TITLE", "HelpHungerIntro" -> "HELP_HUNGER_INTRO", "POIName" -> "POI_NAME";
        /// names already in upper snake case stay as they are.</summary>
        internal static string UpperSnake(string name)
        {
            StringBuilder result = new StringBuilder(name.Length + 8);
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (i > 0 && char.IsUpper(c))
                {
                    char before = name[i - 1];
                    bool nextLower = i + 1 < name.Length && char.IsLower(name[i + 1]);
                    if (char.IsLower(before) || char.IsDigit(before) || (char.IsUpper(before) && nextLower))
                    {
                        result.Append('_');
                    }
                }
                result.Append(char.ToUpperInvariant(c));
            }
            return result.ToString();
        }
    }
}
