using System;
using System.Collections.Generic;
using System.Linq;
using OniKit.Ui;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// One thing chosen from a tree of what there is: each with a tick box, picture, name and amount, a search when there
    /// are many. Several groups fold, the one with what is chosen is open at first; in one group alone what is not in stock folds away at the end.
    /// </summary>
    internal static class PcPickList
    {
        /// <summary>More entries than this get a search.</summary>
        public const int Few = 8;

        internal sealed class Item
        {
            public Tuple<Sprite, Color> Picture;
            public string Name;

            /// <summary>After the name.</summary>
            public string Small;
            public Func<string> Value;
            public bool On, Missing;
            public string Tip;
            public System.Action Click;

            /// <summary>What the button at its end shows on the map; null for none.</summary>
            public GameObject Where;
        }

        internal sealed class Group
        {
            public string Name;
            public List<Item> Items;
        }

        private static readonly HashSet<string> opened = new HashSet<string>();

        /// <summary>The group of what is chosen was opened once; the player may fold it.</summary>
        private static bool shown;

        private static PcTheme T => PcTheme.Current;

        public static void Reset()
        {
            opened.Clear();
            shown = false;
        }

        /// <param name="marks">The rows carry a tick box; without, a click on one only does something.</param>
        public static void Draw(PcPage page, List<Group> groups, string find, System.Action redraw, bool marks = true)
        {
            int count = groups.Sum(group => group.Items.Count);
            string search = count > Few ? PcSettings.DrawSearch(page, find, 0f, redraw) : string.Empty;
            PcTree tree = new PcTree(page);
            if (search.Length > 0)
            {
                List<Item> found = groups.SelectMany(group => Has(group.Name, search) ? group.Items : group.Items.Where(item => Has(item.Name, search))).OrderBy(item => item.Missing).ToList();
                if (found.Count == 0)
                {
                    page.Paragraph(PcPicksText.NotFound, T.T2);
                }
                found.ForEach(item => DrawItem(tree, item, marks, false));
                return;
            }
            if (groups.Count == 1)
            {
                List<Item> items = groups[0].Items, missing = items.Where(item => item.Missing && !item.On).ToList();
                bool fold = missing.Count > 0 && count > Few;
                foreach (Item item in items.Where(item => !item.Missing || item.On).Concat(fold ? new List<Item>() : missing))
                {
                    DrawItem(tree, item, marks, false);
                }
                if (fold)
                {
                    DrawGroup(tree, PcPicksText.NoneInStock, missing, missing.Count, redraw, marks);
                }
                return;
            }
            Group chosen = shown ? null : groups.Find(group => group.Items.Exists(item => item.On));
            if (chosen != null)
            {
                shown = true;
                opened.Add(chosen.Name);
            }
            foreach (Group group in groups)
            {
                DrawGroup(tree, group.Name, group.Items.OrderBy(item => item.Missing).ToList(), group.Items.Count(item => !item.Missing), redraw, marks);
            }
        }

        public static bool Has(string text, string search) => text != null && text.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0;

        private static void DrawGroup(PcTree tree, string name, List<Item> items, int count, System.Action redraw, bool marks)
        {
            bool open = opened.Contains(name);
            string number = count.ToString();
            tree.Branch(name, null, null, () => number, open, () =>
            {
                if (!opened.Remove(name))
                {
                    opened.Add(name);
                }
                redraw();
            });
            if (open)
            {
                items.ForEach(item => DrawItem(tree, item, marks, true));
            }
        }

        private static void DrawItem(PcTree tree, Item item, bool marks, bool under)
        {
            tree.Leaf(item.Name, item.Picture, marks ? () => item.On ? 1 : 0 : (Func<int>)null, item.Click, item.Value, under, item.Small, item.Missing || item.Click == null, item.Tip, item.Where);
        }

        /// <summary>A button at the row's end that shows <paramref name="where"/> on the map, after a <paramref name="value"/> if any; the texts end before them.</summary>
        public static void ShowButton(RectTransform row, GameObject where, string value = null)
        {
            const float size = 30f;
            float at = row.sizeDelta.x - size - 4f, end = at;
            if (value != null)
            {
                LocText label = PcKit.Label(row, "Value", value, at - 90f, 0f, 84f, row.sizeDelta.y, 15f, T.T2, true, false, TMPro.TextAlignmentOptions.Right);
                end -= PcKit.Width(label, value) + 12f;
            }
            foreach (string part in new[] { "Name", "Small" })
            {
                RectTransform text = row.Find(part) as RectTransform;
                if (text != null)
                {
                    text.sizeDelta = new Vector2(Mathf.Max(0f, Mathf.Min(text.sizeDelta.x, end - text.anchoredPosition.x - 6f)), text.sizeDelta.y);
                }
            }
            PcButton button = PcKit.Button(row, "Show", at, (row.sizeDelta.y - size) / 2f, size, size, PcGlyphs.Eye, 18f, null, PcPicksText.ShowIt, () =>
            {
                if (where != null)
                {
                    GameUtil.FocusCamera(where.transform, select: false);
                }
            });
            button.IconTint = T.T2;
            button.Refresh();
        }
    }
}
