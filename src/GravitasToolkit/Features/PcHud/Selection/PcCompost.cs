using System;
using System.Collections.Generic;
using System.Linq;
using OniKit.Ui;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>What a Compost takes: what it always accepts, then the kinds Auto-Compost (<see cref="FilterableCompost"/>) may mark for it.</summary>
    internal static class PcCompost
    {
        private enum Group
        {
            Seeds,
            Food,
            Other,
        }

        /// <summary>The groups unfolded; null until the first drawing opens those with a choice in them.</summary>
        private static HashSet<Group> opened;

        public static void Reset() => opened = null;

        /// <summary>Changes when a kind is discovered or chosen (also from an item's own Auto-Compost button).</summary>
        public static int Shape()
        {
            int n = 1;
            foreach (Tag kind in Always().Concat(Kinds()))
            {
                n = n * 31 + kind.GetHash() + (FilterableCompost.IsChosen(kind) ? 1 : 0);
            }
            return n;
        }

        public static void Draw(PcPage page, System.Action redraw)
        {
            List<Tag> kinds = Kinds();
            string search = kinds.Count > PcPickList.Few ? PcSettings.DrawSearch(page, PcPicksText.FindItem, 0f, redraw) : string.Empty;
            PcTree tree = new PcTree(page);
            bool any = false;
            foreach (Tag tag in Always().Where(tag => Fits(tag, search)))
            {
                any = true;
                tree.Leaf(tag.ProperNameStripLink(), Def.GetUISprite(tag), () => 1, null, () => PcSettings.Amount(tag), false, PcPicksText.AlwaysComposted);
            }
            opened = opened ?? new HashSet<Group>(kinds.Where(FilterableCompost.IsChosen).Select(GroupOf));
            if (kinds.Count > 0)
            {
                page.Space(6f);
                page.Section(FilterableCompost.ListTitle, () => string.Format(PcSelectionText.OfTotal, kinds.Count(FilterableCompost.IsChosen), kinds.Count));
                page.Paragraph(PcPicksText.CompostedFromFloor, PcTheme.Current.T2, 15f);
                page.Space(4f);
            }
            foreach (IGrouping<Group, Tag> group in kinds.GroupBy(GroupOf).OrderBy(group => group.Key))
            {
                List<Tag> members = group.ToList();
                List<Tag> shown = members.Where(tag => Fits(tag, search)).ToList();
                if (shown.Count == 0)
                {
                    continue;
                }
                any = true;
                Group key = group.Key;
                bool open = search.Length > 0 || opened.Contains(key);
                // No box for a whole group: one click would send every seed of the colony to the compost.
                tree.Branch(NameOf(key), null, null, () => string.Format(PcSelectionText.OfTotal, members.Count(FilterableCompost.IsChosen), members.Count), open, () =>
                {
                    if (!opened.Remove(key))
                    {
                        opened.Add(key);
                    }
                    redraw();
                });
                foreach (Tag tag in open ? shown : new List<Tag>())
                {
                    tree.Leaf(tag.ProperNameStripLink(), Def.GetUISprite(tag), () => FilterableCompost.IsChosen(tag) ? 1 : 0, () =>
                    {
                        FilterableCompost.ToggleKind(tag);
                        redraw();
                    }, () => PcSettings.Amount(tag), true);
                }
            }
            if (!any)
            {
                page.Paragraph(PcPicksText.NotFound, PcTheme.Current.T2);
            }
        }

        private static bool Fits(Tag tag, string search) => search.Length == 0 || PcPickList.Has(tag.ProperNameStripLink(), search);

        private static bool Known(Tag tag) => DiscoveredResources.Instance.IsDiscovered(tag);

        private static List<Tag> Always() => FilterableCompost.AlwaysComposted().Where(Known).ToList();

        private static List<Tag> Kinds() => FilterableCompost.CompostableKinds().Where(tag => Known(tag) || FilterableCompost.IsChosen(tag)).ToList();

        private static Group GroupOf(Tag tag)
        {
            GameObject prefab = Assets.GetPrefab(tag);
            return prefab.HasTag(GameTags.Seed) || prefab.HasTag(GameTags.CropSeed) ? Group.Seeds : prefab.TryGetComponent(out Edible _) ? Group.Food : Group.Other;
        }

        private static string NameOf(Group group) => group == Group.Seeds ? (string)PcPicksText.Seeds : group == Group.Food ? (string)PcPicksText.Food : (string)PcPicksText.OtherItems;
    }
}
