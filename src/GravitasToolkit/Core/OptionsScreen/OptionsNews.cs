using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using PeterHan.PLib.Options;
using T = GravitasToolkit.Core.OptionsText;

namespace GravitasToolkit.Core
{
    /// <summary>
    /// What changed since the player last looked (<see cref="Options.WhatsNewSeen"/>), sorted by what they use, and the
    /// history of each card, from <see cref="ReleaseNotes"/>. On or off is as when the window opened, so nothing moves while
    /// options are edited.
    /// </summary>
    internal sealed class OptionsNews
    {
        internal enum Mark
        {
            None,
            /// <summary>The feature is new to this player.</summary>
            New,
            /// <summary>A feature they use has something new or changed, or a new setting.</summary>
            Changed,
        }

        internal sealed class Line
        {
            public ReleaseNote Note;
            /// <summary>The setting it names; null when it is about the whole card.</summary>
            public OptionEntry Option;
            public string Text;
            /// <summary>The player's own value where a default changed; null otherwise.</summary>
            public string Yours;
        }

        /// <summary>A card's lines; <see cref="Entry"/> is null for the mod itself.</summary>
        internal sealed class Group
        {
            public FeatureEntry Entry;
            public readonly List<Line> Lines = new List<Line>();
        }

        internal sealed class RemovedOption
        {
            public string Title;
            public string Text;
            public Version Version;
            public bool WasOn;
        }

        private static readonly Regex Prefix = new Regex(@"^(?<name>[^:(]{3,60}?)(?: \([^)]*\))?: (?<text>.+)$");
        private static readonly Regex DefaultAside = new Regex(@" \((?:Alpha, |option, )?(?:on|off) by default[^)]*\)");

        private readonly Dictionary<string, OptionEntry> options = new Dictionary<string, OptionEntry>();
        private readonly Dictionary<string, FeatureEntry> features = new Dictionary<string, FeatureEntry>();
        private readonly HashSet<FeatureEntry> on = new HashSet<FeatureEntry>();
        private readonly HashSet<string> added = new HashSet<string>();
        private readonly Dictionary<FeatureEntry, Mark> marks = new Dictionary<FeatureEntry, Mark>();

        public OptionsNews(OptionsModel model)
        {
            Options working = model.Working;
            foreach (FeatureEntry entry in model.Features)
            {
                foreach (FeatureEntry change in entry.Changes)
                {
                    features[change.Id] = entry;
                }
                if (entry.IsWanted(working))
                {
                    on.Add(entry);
                }
            }
            foreach (OptionEntry option in model.AllOptions)
            {
                options[option.Property.Name] = option;
            }
            if (Seen(working, out Version seen) && seen <= ReleaseNotes.Current)
            {
                Since = seen;
                Sort(working);
            }
        }

        /// <summary>The last release seen; null when it is not known or newer than this one (the mod was put back to an older
        /// version): then nothing counts as new.</summary>
        public Version Since { get; }

        public List<FeatureEntry> NewFeatures { get; } = new List<FeatureEntry>();

        public List<RemovedOption> Removed { get; } = new List<RemovedOption>();

        public List<Group> Used { get; } = new List<Group>();

        public List<Group> Off { get; } = new List<Group>();

        /// <summary>The mod itself; null when there is no news of it.</summary>
        public Group Mod { get; private set; }

        /// <summary>Cards of news, without those of features that are off.</summary>
        public int Count => NewFeatures.Count + Removed.Count + Used.Count + (Mod != null ? 1 : 0);

        public bool Any => Count > 0 || Off.Count > 0;

        public Mark MarkOf(FeatureEntry entry) => marks.TryGetValue(entry, out Mark mark) ? mark : Mark.None;

        /// <summary>A setting new to this player on a card they already had.</summary>
        public bool IsNew(OptionEntry option) => added.Contains(option.Property.Name) && MarkOf(option.Owner) != Mark.New;

        private static bool Seen(Options options, out Version seen)
        {
            seen = null;
            return ReleaseNotes.Current != null && Version.TryParse(options.WhatsNewSeen ?? string.Empty, out seen);
        }

        /// <summary>Forgets the news in <paramref name="options"/>; false when there was nothing to forget.</summary>
        public static bool MarkSeen(Options options)
        {
            bool changed = false;
            if (Seen(options, out Version seen) && seen < ReleaseNotes.Current)
            {
                options.WhatsNewSeen = ReleaseNotes.Current.ToString();
                changed = true;
            }
            if (options.WhatsNewAdded.Count > 0 || options.WhatsNewRemoved.Count > 0)
            {
                options.WhatsNewAdded = new List<string>();
                options.WhatsNewRemoved = new Dictionary<string, bool>();
                changed = true;
            }
            return changed;
        }

        /// <summary>False when there can be no news, without building the model.</summary>
        public static bool MayHaveNews(Options options)
        {
            return Seen(options, out Version seen)
                && (seen < ReleaseNotes.Current || seen == ReleaseNotes.Current && (options.WhatsNewAdded.Count > 0 || options.WhatsNewRemoved.Count > 0));
        }

        private void Sort(Options working)
        {
            foreach (string name in working.WhatsNewAdded)
            {
                if (options.ContainsKey(name))
                {
                    added.Add(name);
                }
            }
            foreach (FeatureEntry entry in new HashSet<FeatureEntry>(features.Values))
            {
                List<OptionEntry> deciding = entry.Switches.Count > 0 ? entry.Switches : entry.Options;
                if (added.Count > 0 && deciding.Count > 0 && deciding.TrueForAll(option => added.Contains(option.Property.Name)))
                {
                    NewFeatures.Add(entry);
                    marks[entry] = Mark.New;
                }
                else if (on.Contains(entry) && entry.Options.Exists(option => added.Contains(option.Property.Name)))
                {
                    marks[entry] = Mark.Changed;
                }
            }
            NewFeatures.Sort((a, b) => a.Stage != b.Stage ? a.Stage.CompareTo(b.Stage) : ByTitle(a, b));

            foreach (Group group in Grouped(note => note.Version > Since, working))
            {
                if (group.Entry == null)
                {
                    Mod = group;
                }
                else if (MarkOf(group.Entry) != Mark.New)
                {
                    bool used = on.Contains(group.Entry);
                    (used ? Used : Off).Add(group);
                    if (used && group.Lines[0].Note.Kind <= ChangeKind.Changed)
                    {
                        marks[group.Entry] = Mark.Changed;
                    }
                }
            }
            Used.Sort((a, b) => a.Lines[0].Note.Kind != b.Lines[0].Note.Kind ? a.Lines[0].Note.Kind.CompareTo(b.Lines[0].Note.Kind) : ByTitle(a.Entry, b.Entry));
            Off.Sort((a, b) => ByTitle(a.Entry, b.Entry));

            foreach (KeyValuePair<string, bool> removed in working.WhatsNewRemoved)
            {
                // An unknown key without a note may be a typing mistake, or an option of a newer version.
                ReleaseNote note = options.ContainsKey(removed.Key) ? null : RemovalOf(removed.Key);
                if (note != null)
                {
                    Match named = Prefix.Match(note.Text);
                    Removed.Add(new RemovedOption
                    {
                        Title = named.Success ? named.Groups["name"].Value : (string)T.NewsRemovedTitle,
                        Text = named.Success ? Capitalised(named.Groups["text"].Value) : note.Text,
                        Version = note.Version,
                        WasOn = removed.Value,
                    });
                }
            }
            Removed.Sort((a, b) => string.Compare(a.Title, b.Title, StringComparison.CurrentCultureIgnoreCase));
        }

        private static int ByTitle(FeatureEntry a, FeatureEntry b) => string.Compare(a.Title, b.Title, StringComparison.CurrentCultureIgnoreCase);

        private static ReleaseNote RemovalOf(string key)
        {
            foreach (ReleaseNote note in ReleaseNotes.All)
            {
                if (note.Kind == ChangeKind.Removed && Array.IndexOf(note.Options, key) >= 0)
                {
                    return note;
                }
            }
            return null;
        }

        /// <summary>One release's notes, a group per card in the order of the notes, the mod itself last.</summary>
        public List<Group> InRelease(Version version) => Grouped(note => note.Version == version, null);

        /// <summary>Every note of a card, newest first.</summary>
        public Group History(FeatureEntry entry)
        {
            Group history = new Group { Entry = entry };
            foreach (ReleaseNote note in ReleaseNotes.All)
            {
                OptionEntry option = null;
                if (Array.Exists(note.Options, id => Find(id, out FeatureEntry owner, out option) && owner == entry))
                {
                    history.Lines.Add(new Line { Note = note, Option = option, Text = Short(note.Text, entry) });
                }
            }
            return history;
        }

        /// <param name="which">The notes to take.</param>
        /// <param name="working">Set: a changed default is taken only where the player's value differs from it.</param>
        private List<Group> Grouped(Predicate<ReleaseNote> which, Options working)
        {
            List<Group> groups = new List<Group>();
            Group mod = new Group();
            foreach (ReleaseNote note in ReleaseNotes.All)
            {
                if (!which(note))
                {
                    continue;
                }
                if (note.Options.Length == 0)
                {
                    mod.Lines.Add(new Line { Note = note, Text = note.Text });
                    continue;
                }
                Line line = About(note, working, out FeatureEntry entry);
                if (line == null)
                {
                    continue;
                }
                Group group = groups.Find(other => other.Entry == entry);
                if (group == null)
                {
                    groups.Add(group = new Group { Entry = entry });
                }
                group.Lines.Add(line);
            }
            if (mod.Lines.Count > 0)
            {
                groups.Add(mod);
            }
            foreach (Group group in groups)
            {
                SortLines(group.Lines);
            }
            return groups;
        }

        /// <summary>A note as a line of one card: of several it names, the first the player uses. Null when it names no
        /// option there is now, or a default this player follows.</summary>
        private Line About(ReleaseNote note, Options working, out FeatureEntry entry)
        {
            entry = null;
            OptionEntry option = null;
            string yours = null;
            foreach (string id in note.Options)
            {
                if (!Find(id, out FeatureEntry owner, out OptionEntry named))
                {
                    continue;
                }
                string value = null;
                if (note.IsDefault && working != null)
                {
                    OptionEntry changed = options.TryGetValue(id, out OptionEntry own) ? own : null;
                    if (changed == null || !changed.IsChanged(working))
                    {
                        continue;
                    }
                    value = string.Format(T.NewsYoursFormat, changed.FormatValue(changed.Get(working)));
                }
                if (entry == null || !on.Contains(entry) && on.Contains(owner))
                {
                    entry = owner;
                    option = named;
                    yours = value;
                }
            }
            return entry == null ? null : new Line { Note = note, Option = option, Text = Short(note.Text, entry), Yours = yours };
        }

        /// <summary>The card an id in a note belongs to, and the row when it names a setting.</summary>
        private bool Find(string id, out FeatureEntry entry, out OptionEntry row)
        {
            row = null;
            if (options.TryGetValue(id, out OptionEntry option))
            {
                entry = option.Owner;
                row = option.IsMaster ? null : option;
                return true;
            }
            return features.TryGetValue(id, out entry);
        }

        /// <summary>By kind, then newest first (the order they come in).</summary>
        private static void SortLines(List<Line> lines)
        {
            List<Line> sorted = new List<Line>(lines.Count);
            foreach (ChangeKind kind in (ChangeKind[])Enum.GetValues(typeof(ChangeKind)))
            {
                sorted.AddRange(lines.FindAll(line => line.Note.Kind == kind));
            }
            lines.Clear();
            lines.AddRange(sorted);
        }

        /// <summary>The note without what its card already says: the feature's name in front, and its default.</summary>
        private static string Short(string text, FeatureEntry entry)
        {
            Match named = Prefix.Match(text);
            if (named.Success && Names(entry, named.Groups["name"].Value))
            {
                text = Capitalised(named.Groups["text"].Value);
            }
            return DefaultAside.Replace(text, string.Empty);
        }

        private static bool Names(FeatureEntry entry, string name)
        {
            if (string.Equals(entry.Title, name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            string start = name + ":";
            // The English titles: the notes are in English whatever the game's language.
            return entry.Options.Exists(option => option.EnglishTitle.StartsWith(start, StringComparison.OrdinalIgnoreCase))
                || entry.Switches.Exists(option => string.Equals(option.EnglishTitle, name, StringComparison.OrdinalIgnoreCase));
        }

        private static string Capitalised(string text) => char.ToUpperInvariant(text[0]) + text.Substring(1);
    }
}
