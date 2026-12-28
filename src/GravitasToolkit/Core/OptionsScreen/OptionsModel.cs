using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using Newtonsoft.Json;
using PeterHan.PLib.Options;

namespace GravitasToolkit.Core
{
    internal enum OptionKind
    {
        Toggle,
        Number,
        Choice,
        /// <summary>A string, edited in a text field. Null in the file reads as empty.</summary>
        Text,
        /// <summary>A type the screen has no control for: shown read-only, edited in the file.</summary>
        Unsupported,
    }

    /// <summary>One value of an enum option, with the title and tooltip of its [Option] attribute.</summary>
    internal sealed class ChoiceValue
    {
        public ChoiceValue(object value, string title, string tooltip)
        {
            Value = value;
            Title = title;
            Tooltip = tooltip;
        }

        public object Value { get; }

        public string Title { get; }

        public string Tooltip { get; }
    }

    /// <summary>One [Option] property of <see cref="Options"/>, read by reflection when the screen opens.</summary>
    internal sealed class OptionEntry
    {
        /// <summary>A slider whose range spans this ratio or more is logarithmic (SensorLimitFactor: 1 to 100000).</summary>
        private const double LogRatio = 1000.0;

        public OptionEntry(PropertyInfo property, OptionAttribute spec, object defaultValue, object atOpen)
        {
            Property = property;
            Title = Translations.Option(property.Name, "NAME", OptionsEntry.LookInStrings(spec.Title)) ?? property.Name;
            EnglishTitle = spec.Title ?? string.Empty;
            Help = Translations.Option(property.Name, "TOOLTIP", OptionsEntry.LookInStrings(spec.Tooltip)) ?? string.Empty;
            FormatString = spec.Format;
            Default = defaultValue;
            AtOpen = atOpen;
            RestartRequired = property.GetCustomAttribute<RestartRequiredAttribute>() != null;
            Dlc = property.GetCustomAttribute<OptionDlcAttribute>()?.Dlc ?? FeatureDlc.None;
            GameValue = property.GetCustomAttribute<GameValueAttribute>()?.Value;
            Section = Translations.Option(property.Name, "SECTION", property.GetCustomAttribute<OptionSectionAttribute>()?.Title);
            Type type = property.PropertyType;
            if (type == typeof(bool))
            {
                Kind = OptionKind.Toggle;
            }
            else if (type == typeof(int) || type == typeof(float) || type == typeof(double))
            {
                Kind = OptionKind.Number;
                IsInteger = type == typeof(int);
                LimitAttribute limit = property.GetCustomAttribute<LimitAttribute>();
                if (limit != null && limit.Maximum > limit.Minimum)
                {
                    HasLimit = true;
                    Min = limit.Minimum;
                    Max = limit.Maximum;
                    Step = limit.Step;
                    Logarithmic = Min > 0.0 && Max / Min >= LogRatio;
                }
            }
            else if (type.IsEnum)
            {
                Kind = OptionKind.Choice;
                Choices = ReadChoices(type);
            }
            else if (type == typeof(string))
            {
                Kind = OptionKind.Text;
                Default = Default ?? string.Empty;
                AtOpen = AtOpen ?? string.Empty;
            }
            else
            {
                Kind = OptionKind.Unsupported;
            }
        }

        public PropertyInfo Property { get; }

        public string Title { get; }

        /// <summary>The title whatever the game's language, as the release notes name it.</summary>
        public string EnglishTitle { get; }

        /// <summary>The title without the feature-name prefix and the unit, as shown inside its feature's card.</summary>
        public string Label { get; private set; }

        /// <summary>Unit taken from the end of the title, "(kg)" -> "kg"; empty when none.</summary>
        public string Unit { get; private set; } = string.Empty;

        public string Help { get; }

        public string FormatString { get; }

        public OptionKind Kind { get; }

        public bool IsInteger { get; }

        public bool HasLimit { get; }

        public double Min { get; }

        public double Max { get; }

        public double Step { get; }

        public bool Logarithmic { get; }

        public ChoiceValue[] Choices { get; }

        public object Default { get; }

        /// <summary>The value when the screen opened: the changes to apply are the values that differ from it.</summary>
        public object AtOpen { get; }

        public bool RestartRequired { get; }

        /// <summary>The DLCs this option needs beyond its feature's.</summary>
        public FeatureDlc Dlc { get; set; }

        /// <summary>Heading above this option, from [OptionSection]; null inside a section.</summary>
        public string Section { get; }

        /// <summary>The switch this setting depends on; null when only its feature's.</summary>
        public OptionEntry Under { get; set; }

        /// <summary>The switch of one of several changes on a building's card: its row carries the change's summary.</summary>
        public bool IsChange { get; set; }

        /// <summary>The feature's stage, for the row of a change.</summary>
        public FeatureStage Stage { get; set; }

        /// <summary>How many switches it sits under.</summary>
        public int Depth => Under != null ? Under.Depth + 1 : 0;

        /// <summary>False while a switch above it is off.</summary>
        public bool InEffect(Options options) => Under == null || (Under.GetBool(options) && Under.InEffect(options));

        /// <summary>The base game's value, from [GameValue]; null where the base game has none.</summary>
        public object GameValue { get; }

        public FeatureEntry Owner { get; set; }

        public bool IsMaster { get; set; }

        public object Get(Options options) => Kind == OptionKind.Text ? Property.GetValue(options) ?? string.Empty : Property.GetValue(options);

        /// <summary>Longest text a text option takes.</summary>
        public const int TextMaxLength = 64;

        /// <summary>Stores typed text, trimmed and cut to <see cref="TextMaxLength"/>.</summary>
        public void SetText(Options options, string text)
        {
            text = (text ?? string.Empty).Trim();
            Set(options, text.Length > TextMaxLength ? text.Substring(0, TextMaxLength) : text);
        }

        public void Set(Options options, object value) => Property.SetValue(options, value);

        public bool IsChanged(Options options) => !Equals(Get(options), Default);

        public bool IsPending(Options options) => !Equals(Get(options), AtOpen);

        public bool GetBool(Options options) => Get(options) is bool on && on;

        /// <summary>Called once the owner is known: shortens the title for display inside the owner's card.</summary>
        public void MakeLabel(string featureTitle)
        {
            string text = Title;
            int colon = text.IndexOf(": ", StringComparison.Ordinal);
            if (colon > 0 && !IsMaster)
            {
                text = text.Substring(colon + 2);
            }
            else if (!IsMaster && featureTitle != null && text.Length > featureTitle.Length + 1
                && text.StartsWith(featureTitle + " ", StringComparison.OrdinalIgnoreCase))
            {
                text = text.Substring(featureTitle.Length + 1);
            }
            if (Kind == OptionKind.Number && text.EndsWith(")", StringComparison.Ordinal))
            {
                int open = text.LastIndexOf(" (", StringComparison.Ordinal);
                if (open > 0)
                {
                    Unit = text.Substring(open + 2, text.Length - open - 3);
                    text = text.Substring(0, open);
                }
            }
            Label = text.Length > 0 ? char.ToUpper(text[0], CultureInfo.CurrentCulture) + text.Substring(1) : Title;
        }

        public double GetNumber(Options options) => Convert.ToDouble(Get(options), CultureInfo.InvariantCulture);

        /// <summary>Stores a number, clamped to the limits; integers are rounded, other values kept to 0.01.</summary>
        public void SetNumber(Options options, double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return;
            }
            if (HasLimit)
            {
                value = Math.Max(Min, Math.Min(Max, value));
            }
            value = IsInteger ? Math.Round(value) : Math.Round(value, 2);
            Type type = Property.PropertyType;
            object boxed = type == typeof(int) ? (object)(int)value : type == typeof(float) ? (object)(float)value : value;
            Set(options, boxed);
        }

        /// <summary>Rounds a slider position's value to a step a person would choose: the [Limit] step, else whole
        /// numbers over wide ranges and tenths over narrow ones.</summary>
        public double RoundSliderValue(double value)
        {
            if (Step > 0.0)
            {
                return Math.Round(value / Step) * Step;
            }
            if (IsInteger)
            {
                return Math.Round(value);
            }
            if (Logarithmic)
            {
                return value >= 10.0 ? Math.Round(value) : Math.Round(value, 1);
            }
            return Max - Min >= 20.0 ? Math.Round(value) : Math.Round(value, 1);
        }

        /// <summary>Slider position (0..1) for a value, logarithmic where the range asks for it.</summary>
        public float ToSlider(double value)
        {
            if (!HasLimit)
            {
                return 0f;
            }
            double t = Logarithmic ? Math.Log(value / Min) / Math.Log(Max / Min) : (value - Min) / (Max - Min);
            return (float)Math.Max(0.0, Math.Min(1.0, t));
        }

        public double FromSlider(float position)
        {
            double t = Math.Max(0.0, Math.Min(1.0, position));
            return Logarithmic ? Min * Math.Pow(Max / Min, t) : Min + (Max - Min) * t;
        }

        public string FormatNumber(double value)
        {
            if (!string.IsNullOrEmpty(FormatString))
            {
                return value.ToString(FormatString, CultureInfo.InvariantCulture);
            }
            return value.ToString(IsInteger ? "0" : "0.##", CultureInfo.InvariantCulture);
        }

        /// <summary>A value as the screen shows it, with the unit.</summary>
        public string FormatValue(object value)
        {
            switch (Kind)
            {
                case OptionKind.Toggle:
                    return value is bool on && on ? OptionsText.ValueOn : OptionsText.ValueOff;
                case OptionKind.Number:
                    string number = FormatNumber(Convert.ToDouble(value, CultureInfo.InvariantCulture));
                    return Unit.Length > 0 ? number + " " + Unit : number;
                case OptionKind.Choice:
                    foreach (ChoiceValue choice in Choices)
                    {
                        if (Equals(choice.Value, value))
                        {
                            return choice.Title;
                        }
                    }
                    return Convert.ToString(value, CultureInfo.InvariantCulture);
                case OptionKind.Text:
                    return value is string text && text.Length > 0 ? text : OptionsText.ValueEmpty;
                default:
                    return Convert.ToString(value, CultureInfo.InvariantCulture);
            }
        }

        /// <summary>Enum members with their [Option] titles; members whose IRequireFilter says no are left out, as PLib does.</summary>
        private static ChoiceValue[] ReadChoices(Type type)
        {
            List<ChoiceValue> choices = new List<ChoiceValue>();
            foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                string title = field.Name;
                string tooltip = string.Empty;
                bool keep = true;
                foreach (object attribute in field.GetCustomAttributes(false))
                {
                    if (attribute is OptionAttribute option && !string.IsNullOrEmpty(option.Title))
                    {
                        title = Translations.Choice(type, field.Name, "NAME", OptionsEntry.LookInStrings(option.Title));
                        tooltip = Translations.Choice(type, field.Name, "TOOLTIP", OptionsEntry.LookInStrings(option.Tooltip)) ?? string.Empty;
                    }
                    else if (attribute is IRequireFilter filter && !filter.Filter())
                    {
                        keep = false;
                    }
                }
                if (keep)
                {
                    choices.Add(new ChoiceValue(field.GetValue(null), title, tooltip));
                }
            }
            return choices.ToArray();
        }
    }

    /// <summary>A card on the options screen: a registered feature with its options, the features changing one building
    /// (<see cref="Join"/>), or one unclaimed option.</summary>
    internal sealed class FeatureEntry
    {
        public FeatureEntry(string id, Feature feature, FeatureInfoAttribute info)
        {
            Id = id;
            Feature = feature;
            Info = info;
            Stage = info != null ? info.Stage : FeatureStage.Stable;
            Tags = info != null ? info.Tags : FeatureTags.None;
            Dlc = info != null ? info.Dlc : FeatureDlc.None;
            changes.Add(this);
            Category = info != null ? info.Category : FeatureCategory.Other;
        }

        public string Id { get; }

        /// <summary>Null for an option no feature claims.</summary>
        public Feature Feature { get; }

        public FeatureInfoAttribute Info { get; }

        public FeatureCategory Category { get; }

        /// <summary>Those of every change.</summary>
        public FeatureTags Tags { get; private set; }

        /// <summary>What the whole card needs; a change needing more says so on its row.</summary>
        public FeatureDlc Dlc { get; private set; }

        /// <summary>The most settled stage of its changes.</summary>
        public FeatureStage Stage { get; private set; }

        /// <summary>The features on this card: itself, then those joined to it.</summary>
        private readonly List<FeatureEntry> changes = new List<FeatureEntry>();

        public IEnumerable<FeatureEntry> Changes => changes;

        public bool HasSeveralChanges => changes.Count > 1;

        public bool HasStage(FeatureStage stage) => changes.Exists(change => (change.Info?.Stage ?? FeatureStage.Stable) == stage);

        /// <summary>The base-game note behind the card's "i" button: <see cref="BaseGameText"/>'s sentence, then each
        /// setting's base-game value; null when there is neither. Built when shown, in the loaded language.</summary>
        public string BaseGameNote()
        {
            StringBuilder note = new StringBuilder();
            foreach (FeatureEntry change in changes)
            {
                LocString sentence = BaseGameText.Of(change.Id);
                if (sentence != null)
                {
                    note.Append(note.Length > 0 ? "\n" : string.Empty).Append(sentence);
                }
            }
            foreach (OptionEntry option in Options)
            {
                if (option.GameValue != null)
                {
                    if (note.Length > 0)
                    {
                        note.Append('\n');
                    }
                    note.AppendFormat(OptionsText.BaseGameValueFormat, option.Label, option.FormatValue(option.GameValue));
                }
            }
            return note.Length > 0 ? note.ToString() : null;
        }

        public string Title { get; private set; }

        public string Summary { get; private set; }

        public string Help { get; private set; }

        /// <summary>The help without the summary it starts with: what an opened card shows under the summary.</summary>
        public string Details { get; private set; }

        /// <summary>The bool option that turns the whole card on and off; null when its settings decide (DupeGeneration)
        /// or it holds several changes.</summary>
        public OptionEntry Master { get; set; }

        /// <summary>The on/off options: the <see cref="Master"/>, or one per change; empty when the settings decide.</summary>
        public List<OptionEntry> Switches { get; } = new List<OptionEntry>();

        /// <summary>The rows, in Options.cs order: every option but the <see cref="Master"/>.</summary>
        public List<OptionEntry> Options { get; } = new List<OptionEntry>();

        public bool RestartRequired { get; private set; }

        /// <summary>Lower-case text the search box looks in.</summary>
        public string SearchText { get; private set; }

        /// <summary>Puts another feature changing the same building on this card. From then on each one's switch is a row,
        /// with its settings under it.</summary>
        public void Join(FeatureEntry other)
        {
            if (!HasSeveralChanges)
            {
                MakeRows(this);
            }
            changes.Add(other);
            FeatureDlc shared = Dlc & other.Dlc;
            foreach (OptionEntry change in Switches)
            {
                change.Dlc |= Dlc & ~shared;
            }
            MakeRows(other);
            other.Switches[0].Dlc |= other.Dlc & ~shared;
            Dlc = shared;
            Tags |= other.Tags;
            Stage = other.Stage < Stage ? other.Stage : Stage;
            Options.AddRange(other.Options);
            Switches.AddRange(other.Switches);
            foreach (OptionEntry option in other.Options)
            {
                option.Owner = this;
            }
        }

        private static void MakeRows(FeatureEntry entry)
        {
            OptionEntry change = entry.Master;
            foreach (OptionEntry option in entry.Options)
            {
                option.Under = option.Under ?? change;
            }
            change.IsMaster = false;
            change.IsChange = true;
            change.Stage = entry.Stage;
            entry.Master = null;
            entry.Options.Insert(0, change);
        }

        public bool IsWanted(Options options)
        {
            if (Feature != null && !HasSeveralChanges)
            {
                try
                {
                    return Feature.IsWanted(options);
                }
                catch (Exception e)
                {
                    Log.WarnOnce("OptionsScreen.IsWanted." + Id, e);
                }
            }
            if (Master != null)
            {
                return Master.GetBool(options);
            }
            foreach (OptionEntry option in Options)
            {
                if (option.Kind == OptionKind.Toggle && option.GetBool(options))
                {
                    return true;
                }
            }
            return false;
        }

        public int SwitchesOn(Options options)
        {
            int on = 0;
            foreach (OptionEntry change in Switches)
            {
                on += change.GetBool(options) ? 1 : 0;
            }
            return on;
        }

        /// <summary>Off by default and turned on.</summary>
        public bool IsSwitchedOn(Options options) => Switches.Exists(change => change.IsChanged(options) && change.GetBool(options));

        /// <summary>On by default and turned off.</summary>
        public bool IsSwitchedOff(Options options) => Switches.Exists(change => change.IsChanged(options) && !change.GetBool(options));

        /// <summary>Anything on the card differs from its default, a switch included.</summary>
        public bool DiffersFromDefaults(Options options) => IsChanged(options) || Switches.Exists(change => change.IsChanged(options));

        /// <summary>A setting differs from its default; the on/off switches do not count.</summary>
        public bool IsChanged(Options options)
        {
            foreach (OptionEntry option in Options)
            {
                if (!option.IsChange && option.IsChanged(options))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Puts everything on the card back to its default, the on/off switches too.</summary>
        public void Reset(Options options)
        {
            Master?.Set(options, Master.Default);
            foreach (OptionEntry option in Options)
            {
                option.Set(options, option.Default);
            }
        }

        /// <summary>Fills the texts once every option is attached.</summary>
        public void Finish()
        {
            OptionEntry first = Master ?? (Options.Count > 0 ? Options[0] : null);
            string infoTitle = Translations.Feature(Id, "TITLE", Info?.Title);
            string infoSummary = Translations.Feature(Id, "SUMMARY", Info?.Summary);
            Title = !string.IsNullOrEmpty(infoTitle) ? infoTitle : BuildingName(Info?.Building) ?? (first != null ? first.Title : Id);
            Help = HasSeveralChanges ? ChangesHelp() : Master != null ? Master.Help : !string.IsNullOrEmpty(infoSummary) ? infoSummary : first?.Help ?? string.Empty;
            int lineEnd = Help.IndexOf('\n');
            Summary = !string.IsNullOrEmpty(infoSummary) ? infoSummary : lineEnd > 0 ? Help.Substring(0, lineEnd).Trim() : UiText.FirstSentence(Help);
            Details = HasSeveralChanges ? string.Empty : Help.StartsWith(Summary, StringComparison.Ordinal) ? Help.Substring(Summary.Length).Trim() : Help;
            StringBuilder search = new StringBuilder(Title.Length + Help.Length + 64);
            search.Append(Title).Append('\n').Append(Summary).Append('\n').Append(Help);
            foreach (FeatureEntry change in changes)
            {
                search.Append('\n').Append(change.Info?.IdeaBy).Append('\n').Append(change.Info?.IdeaMod);
            }
            AppendTagNames(search);
            if (Master != null)
            {
                Master.MakeLabel(Title);
                search.Append('\n').Append(Master.Title);
                RestartRequired |= Master.RestartRequired;
            }
            foreach (OptionEntry option in Options)
            {
                option.MakeLabel(Title);
                RestartRequired |= option.RestartRequired;
                search.Append('\n').Append(option.Title).Append('\n').Append(option.Help);
            }
            if (RestartRequired)
            {
                search.Append('\n').Append(OptionsText.ChipRestart);
            }
            SearchText = search.ToString().ToLowerInvariant();
        }

        /// <summary>A building's name in the game's language, without its link; null when the game has none by that id.</summary>
        private static string BuildingName(string prefabId)
        {
            return prefabId != null && Strings.TryGet("STRINGS.BUILDINGS.PREFABS." + prefabId.ToUpperInvariant() + ".NAME", out StringEntry name)
                ? STRINGS.UI.StripLinkFormatting(name.String) : null;
        }

        private string ChangesHelp()
        {
            StringBuilder help = new StringBuilder();
            foreach (OptionEntry change in Switches)
            {
                change.MakeLabel(Title);
                help.Append(help.Length > 0 ? "\n\n" : string.Empty).Append("<b>").Append(change.Label).Append("</b>\n").Append(change.Help);
            }
            return help.ToString();
        }

        /// <summary>The chips' names, so that typing one in the search box lists the features that carry it. A feature
        /// that adds buildings adds content too.</summary>
        private void AppendTagNames(StringBuilder search)
        {
            FeatureTags tags = Tags;
            if ((tags & FeatureTags.AddsBuildings) != 0)
            {
                search.Append('\n').Append(OptionsText.ChipAddsBuildings);
            }
            if ((tags & (FeatureTags.AddsContent | FeatureTags.AddsBuildings)) != 0)
            {
                search.Append('\n').Append(OptionsText.ChipContent);
            }
            if ((tags & FeatureTags.ChangesBalance) != 0)
            {
                search.Append('\n').Append(OptionsText.ChipBalance);
            }
            if ((tags & FeatureTags.SavedWithColony) != 0)
            {
                search.Append('\n').Append(OptionsText.ChipColony);
            }
            if (Dlc != FeatureDlc.None)
            {
                search.Append('\n').Append(OptionsDlc.Names(Dlc));
            }
        }
    }

    /// <summary>
    /// What the options screen shows and edits: the features of <see cref="FeatureRegistry"/> with their [Option]
    /// properties, built by reflection when the screen opens. Edits go to a working copy read from config.json the
    /// way PLib reads it; Apply writes it the way PLib writes it and runs the same change path as PLib's OK button.
    /// </summary>
    internal sealed class OptionsModel
    {
        private readonly string configPath;
        private readonly bool indent;

        private OptionsModel(Options working, string configPath, bool indent)
        {
            Working = working;
            this.configPath = configPath;
            this.indent = indent;
        }

        /// <summary>The values being edited; becomes <see cref="Options.Instance"/> on Apply.</summary>
        public Options Working { get; }

        /// <summary>Registry order; the screen sorts for display.</summary>
        public List<FeatureEntry> Features { get; } = new List<FeatureEntry>();

        public List<OptionEntry> AllOptions { get; } = new List<OptionEntry>();

        public static OptionsModel Load()
        {
            Type type = typeof(Options);
            string path = POptions.GetConfigFilePath(type);
            ConfigFileAttribute config = type.GetCustomAttribute<ConfigFileAttribute>();
            Options working = POptions.ReadSettings(path, type) as Options ?? new Options();
            OptionsModel model = new OptionsModel(working, path, config != null && config.IndentOutput);
            model.Build(new Options());
            return model;
        }

        private void Build(Options defaults)
        {
            Dictionary<string, FeatureEntry> byId = new Dictionary<string, FeatureEntry>();
            foreach (Feature feature in FeatureRegistry.All)
            {
                FeatureEntry entry = new FeatureEntry(feature.Id, feature, feature.GetType().GetCustomAttribute<FeatureInfoAttribute>());
                byId[feature.Id] = entry;
                Features.Add(entry);
            }
            foreach (PropertyInfo property in typeof(Options).GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                OptionAttribute spec = property.GetCustomAttribute<OptionAttribute>();
                if (spec == null || !property.CanRead || !property.CanWrite || !IsShown(property))
                {
                    continue;
                }
                OptionEntry option = new OptionEntry(property, spec, property.GetValue(defaults), property.GetValue(Working));
                AllOptions.Add(option);
                FeatureEntry owner = FindOwner(property, byId);
                if (owner == null)
                {
                    // An option no feature claims still appears, as a card of its own under Other.
                    owner = new FeatureEntry(property.Name, null, null);
                    Features.Add(owner);
                }
                option.Owner = owner;
                if (owner.Master == null && option.Kind == OptionKind.Toggle && property.Name == owner.Id
                    && property.GetCustomAttribute<FeatureOptionAttribute>() == null)
                {
                    option.IsMaster = true;
                    owner.Master = option;
                    owner.Switches.Add(option);
                }
                else if (owner.Feature == null && owner.Master == null && owner.Options.Count == 0 && option.Kind == OptionKind.Toggle)
                {
                    option.IsMaster = true;
                    owner.Master = option;
                    owner.Switches.Add(option);
                }
                else
                {
                    owner.Options.Add(option);
                    string under = property.GetCustomAttribute<OptionUnderAttribute>()?.Property;
                    if (under != null)
                    {
                        option.Under = owner.Options.Find(other => other.Property.Name == under);
                        if (option.Under == null)
                        {
                            Log.Warn("options screen: " + property.Name + " goes under '" + under + "', which is not a setting above it");
                        }
                    }
                }
            }
            // A feature whose switch is a setting of another card ([FeatureOption]) has no card of its own.
            Features.RemoveAll(entry => entry.Feature != null && entry.Master == null && entry.Options.Count == 0);
            JoinByBuilding();
            foreach (FeatureEntry entry in Features)
            {
                entry.Finish();
            }
        }

        /// <summary>One card per building: the features that name the same one go on the first one's card.</summary>
        private void JoinByBuilding()
        {
            Dictionary<string, FeatureEntry> byBuilding = new Dictionary<string, FeatureEntry>();
            Features.RemoveAll(entry =>
            {
                string building = entry.Info?.Building;
                if (building == null || entry.Master == null)
                {
                    return false;
                }
                if (!byBuilding.TryGetValue(building, out FeatureEntry card))
                {
                    byBuilding.Add(building, entry);
                    return false;
                }
                card.Join(entry);
                return true;
            });
        }

        /// <summary>PLib's own rule: an IRequireFilter attribute that says no hides the option (the value stays in the file).</summary>
        private static bool IsShown(PropertyInfo property)
        {
            foreach (object attribute in property.GetCustomAttributes(true))
            {
                if (attribute is IRequireFilter filter && !filter.Filter())
                {
                    return false;
                }
            }
            return true;
        }

        private static FeatureEntry FindOwner(PropertyInfo property, Dictionary<string, FeatureEntry> byId)
        {
            string id = FeatureStages.OwnerId(property, byId.Keys);
            if (id == null && property.GetCustomAttribute<FeatureOptionAttribute>() is FeatureOptionAttribute named)
            {
                Log.Warn("options screen: " + property.Name + " names unknown feature '" + named.FeatureId + "'");
            }
            return id != null ? byId[id] : null;
        }

        public int PendingCount()
        {
            int count = 0;
            foreach (OptionEntry option in AllOptions)
            {
                if (option.IsPending(Working))
                {
                    count++;
                }
            }
            return count;
        }

        /// <summary>Features with a pending change to an option that needs a restart, into <paramref name="result"/>.</summary>
        public void PendingRestart(List<FeatureEntry> result)
        {
            result.Clear();
            foreach (OptionEntry option in AllOptions)
            {
                if (option.RestartRequired && option.IsPending(Working) && !result.Contains(option.Owner))
                {
                    result.Add(option.Owner);
                }
            }
        }

        /// <summary>Every shown option back to its default. Data the game keeps in the file (panel positions, muted
        /// buildings, load times) is left alone, unlike PLib's reset, which replaced the whole object.</summary>
        public void ResetToDefaults()
        {
            foreach (OptionEntry option in AllOptions)
            {
                option.Set(Working, option.Default);
            }
        }

        /// <summary>
        /// Writes config.json with PLib's writer and settings (same path, same JSON) and runs Options.OnOptionsChanged,
        /// the handler PLib calls after its OK button. Returns true when a changed option needs a restart. Nothing is
        /// written when nothing changed.
        /// </summary>
        public bool Apply()
        {
            if (PendingCount() == 0)
            {
                return false;
            }
            bool restart = false;
            foreach (OptionEntry option in AllOptions)
            {
                restart |= option.RestartRequired && option.IsPending(Working);
            }
            CopyGameData(Options.Instance, Working);
            POptions.WriteSettings(Working, configPath, indent);
            ((IOptions)Working).OnOptionsChanged();
            return restart;
        }

        /// <summary>
        /// The [JsonProperty] members without [Option] are written by the game while it runs (MuteAlerts,
        /// LoadingScreen save Options.Instance at once), so the running copy is newer than the file read at open.
        /// </summary>
        private static void CopyGameData(Options from, Options to)
        {
            if (from == null || ReferenceEquals(from, to))
            {
                return;
            }
            foreach (PropertyInfo property in typeof(Options).GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (property.CanRead && property.CanWrite && property.GetCustomAttribute<JsonPropertyAttribute>() != null
                    && property.GetCustomAttribute<OptionAttribute>() == null)
                {
                    property.SetValue(to, property.GetValue(from));
                }
            }
        }
    }
}
