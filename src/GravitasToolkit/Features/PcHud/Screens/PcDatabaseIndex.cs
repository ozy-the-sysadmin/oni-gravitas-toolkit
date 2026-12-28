using System;
using System.Collections.Generic;
using System.Linq;
using OniKit.Ui;
using STRINGS;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The articles of the game's database (<see cref="CodexCache"/>) as the Database window lists them: names without
    /// markup, what stands in a category, the search. Built once per colony; what is found or not is asked each time.
    /// </summary>
    internal sealed class PcDatabaseIndex
    {
        public const string Home = "HOME";
        private const string Root = "Root";
        private const string NotFound = "PAGENOTFOUND";

        /// <summary>Colony records, in the game's order.</summary>
        private static readonly string[] recordKeys = { "MYLOG", "INVESTIGATIONS", "EMAILS", "JOURNALS", "RESEARCHNOTES", "NOTICES" };

        /// <summary>An article, or a part of one that has its own name (a kind of Hatch).</summary>
        public sealed class Page
        {
            public string Id;
            public string Name;
            public Sprite Icon;
            public Color Colour;
            public CodexEntry Entry;
            /// <summary>Null for the article itself.</summary>
            public SubEntry Sub;
        }

        private readonly Dictionary<string, Page> pages = new Dictionary<string, Page>();
        private readonly Dictionary<string, List<Page>> groups = new Dictionary<string, List<Page>>();
        private readonly List<Page> all = new List<Page>();

        /// <summary>The game's own categories, in its order.</summary>
        public readonly List<Page> Categories = new List<Page>();

        /// <summary>Categories without a page of their own, then those of the colony's records.</summary>
        public readonly List<string> Others = new List<string>(), Records = new List<string>();

        public PcDatabaseIndex()
        {
            foreach (CodexEntry entry in CodexCache.entries.Values)
            {
                if (entry.disabled || !Game.IsCorrectDlcActiveForCurrentSave(entry))
                {
                    continue;
                }
                Page page = new Page { Id = entry.id, Name = NameOf(entry.name, entry.title), Icon = entry.icon, Colour = entry.iconColor, Entry = entry };
                Add(page);
                string group = GroupOf(entry);
                if (group == entry.id || entry.id == Home || entry.id == NotFound || page.Name.Length == 0)
                {
                    continue;
                }
                if (!groups.TryGetValue(group, out List<Page> list))
                {
                    groups[group] = list = new List<Page>();
                }
                list.Add(page);
            }
            // The articles' own ids first: a part never hides one.
            foreach (Page page in all.ToList())
            {
                foreach (SubEntry sub in page.Entry.subEntries)
                {
                    if (!sub.disabled && Game.IsCorrectDlcActiveForCurrentSave(sub))
                    {
                        Add(new Page { Id = sub.id, Name = NameOf(sub.name, sub.title), Icon = sub.icon, Colour = sub.iconColor, Entry = page.Entry, Sub = sub });
                    }
                }
            }
            foreach (List<Page> list in groups.Values)
            {
                list.Sort((a, b) => Natural(a.Name, b.Name));
            }
            foreach (CodexLabelWithLargeIcon tile in CodexCache.entries[Home].contentContainers.SelectMany(c => c.content ?? new List<ICodexWidget>()).OfType<CodexLabelWithLargeIcon>())
            {
                if (Find(tile.linkID) is Page page && !Categories.Contains(page))
                {
                    Categories.Add(page);
                }
            }
            Records.AddRange(recordKeys.Where(groups.ContainsKey));
            Others.AddRange(groups.Keys.Where(key => key != Root && !pages.ContainsKey(key) && !Records.Contains(key)).OrderBy(NameOfGroup, StringComparer.CurrentCulture));
        }

        private void Add(Page page)
        {
            string id = page.Id.ToUpperInvariant();
            if (!pages.ContainsKey(id))
            {
                pages[id] = page;
                all.Add(page);
            }
            id = CodexCache.FormatLinkID(id);
            if (!pages.ContainsKey(id))
            {
                pages[id] = page;
            }
        }

        private static string NameOf(string name, string title) => UiText.Plain(string.IsNullOrEmpty(name) ? (string)Strings.Get(title ?? string.Empty) : name).Trim();

        /// <summary>The category an article is listed under: the game's own, or its parent where that has neither page nor name.</summary>
        public static string GroupOf(CodexEntry entry)
        {
            string group = entry.category;
            if (string.IsNullOrEmpty(group) || string.Equals(group, Root, StringComparison.OrdinalIgnoreCase))
            {
                return Root;
            }
            return CodexCache.entries.ContainsKey(group) || string.IsNullOrEmpty(entry.parentId) || Strings.TryGet(NameKey(group), out _) ? group : entry.parentId;
        }

        private static string NameKey(string group) => "STRINGS.UI.CODEX.CATEGORYNAMES." + group.ToUpperInvariant();

        public string NameOfGroup(string group)
        {
            return pages.TryGetValue(group, out Page page) ? page.Name : Strings.TryGet(NameKey(group), out StringEntry name) ? UiText.Plain(name.String) : group;
        }

        /// <summary>The page a link leads to, or null.</summary>
        public Page Find(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }
            int anchor = id.IndexOf('#');
            id = (anchor >= 0 ? id.Substring(0, anchor) : id).ToUpperInvariant();
            return pages.TryGetValue(id, out Page page) || pages.TryGetValue(CodexCache.FormatLinkID(id), out page) ? page : null;
        }

        /// <summary>What stands in a category, by name; empty when it is none.</summary>
        public IReadOnlyList<Page> In(string group) => groups.TryGetValue(group, out List<Page> list) ? list : (IReadOnlyList<Page>)Array.Empty<Page>();

        /// <summary>The category above this one, or null at the top.</summary>
        public Page Above(string group)
        {
            return pages.TryGetValue(group, out Page page) && GroupOf(page.Entry) is string above && above != Root && above != page.Id && pages.TryGetValue(above, out Page up) ? up : null;
        }

        /// <summary>How many articles a category and those in it have.</summary>
        public int Count(string group)
        {
            int n = 0;
            foreach (Page page in In(group))
            {
                n += page.Entry is CategoryEntry ? Count(page.Id) : 1;
            }
            return n;
        }

        /// <summary>Nothing of it has been found yet.</summary>
        public static bool Locked(Page page)
        {
            if (page.Sub != null && Locked(page.Sub.lockID))
            {
                return true;
            }
            List<ContentContainer> parts = page.Sub != null ? page.Sub.contentContainers : page.Entry.contentContainers;
            return parts != null && parts.Count > 0 && parts.TrueForAll(part => Locked(part.lockID));
        }

        public static bool Locked(string lockId) => !string.IsNullOrEmpty(lockId) && !Game.Instance.unlocks.IsUnlocked(lockId);

        /// <summary>Pages with this in their name, the closest first.</summary>
        public List<Page> Search(string text)
        {
            text = text.Trim();
            List<(int, Page)> hits = new List<(int, Page)>();
            foreach (Page page in all)
            {
                int at = page.Name.IndexOf(text, StringComparison.CurrentCultureIgnoreCase);
                if (at < 0 || page.Id == Home || page.Id == NotFound || page.Sub != null && page.Name == UiText.Plain(page.Entry.name) || Locked(page))
                {
                    continue;
                }
                hits.Add((at == 0 ? page.Name.Length == text.Length ? 0 : 1 : char.IsLetterOrDigit(page.Name[at - 1]) ? 3 : 2, page));
            }
            return hits.OrderBy(hit => hit.Item1).ThenBy(hit => hit.Item2.Name.Length).ThenBy(hit => hit.Item2.Name, StringComparer.CurrentCulture).Select(hit => hit.Item2).ToList();
        }

        /// <summary>Where a page of the search belongs.</summary>
        public string PlaceOf(Page page)
        {
            if (page.Sub != null)
            {
                return NameOf(page.Entry.name, page.Entry.title);
            }
            string group = GroupOf(page.Entry);
            return group == Root ? string.Empty : NameOfGroup(group);
        }

        /// <summary>By name, numbers by their value: 9 before 10.</summary>
        private static int Natural(string a, string b)
        {
            int i = 0, j = 0;
            while (i < a.Length && j < b.Length)
            {
                if (char.IsDigit(a[i]) && char.IsDigit(b[j]))
                {
                    int from = i, to = j;
                    while (i < a.Length && char.IsDigit(a[i])) i++;
                    while (j < b.Length && char.IsDigit(b[j])) j++;
                    string x = a.Substring(from, i - from).TrimStart('0'), y = b.Substring(to, j - to).TrimStart('0');
                    int by = x.Length != y.Length ? x.Length.CompareTo(y.Length) : string.CompareOrdinal(x, y);
                    if (by != 0)
                    {
                        return by;
                    }
                    continue;
                }
                int letter = string.Compare(a, i, b, j, 1, StringComparison.CurrentCultureIgnoreCase);
                if (letter != 0)
                {
                    return letter;
                }
                i++;
                j++;
            }
            return (a.Length - i).CompareTo(b.Length - j);
        }
    }
}
