using System.Collections.Generic;
using System.Linq;
using OniKit.Ui;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>What the colony's Composts take (<see cref="FilterableCompost"/>), under the same categories as in a storage.</summary>
    internal static class PcCompost
    {
        /// <summary>Whether the categories with a choice in them were unfolded since the card was opened.</summary>
        private static bool unfolded;

        public static void Reset() => unfolded = false;

        /// <summary>Changes when a kind is discovered or chosen (also from an item's own Auto-Compost button).</summary>
        public static int Shape()
        {
            int n = 1;
            foreach (Tag kind in Kinds())
            {
                n = n * 31 + kind.GetHash() + (FilterableCompost.IsChosen(kind) ? 1 : 0);
            }
            return n;
        }

        public static void Draw(PcPage page, System.Action redraw)
        {
            List<Tag> kinds = Kinds().ToList();
            page.Section(FilterableCompost.ListTitle, () => string.Format(PcSelectionText.OfTotal, kinds.Count(FilterableCompost.IsChosen), kinds.Count));
            if (kinds.Count == 0)
            {
                page.Paragraph(FilterableCompost.ListEmpty, PcTheme.Current.T2);
                return;
            }
            PcSettings.DrawSearch(page, PcPicksText.FindItem, 0f, redraw);
            if (!unfolded)
            {
                unfolded = true;
                PcSettings.Unfold(kinds.Where(FilterableCompost.IsChosen).Select(CategoryOf));
            }
            IEnumerable<KeyValuePair<Tag, List<Tag>>> categories = kinds.GroupBy(CategoryOf).OrderBy(group => TagManager.GetProperName(group.Key, true))
                .Select(group => new KeyValuePair<Tag, List<Tag>>(group.Key, group.OrderBy(tag => TagManager.GetProperName(tag, true)).ToList()));
            bool any = PcSettings.DrawCategories(page, new PcTree(page), categories, FilterableCompost.IsChosen, (tags, on) =>
            {
                foreach (Tag tag in tags.Where(tag => FilterableCompost.IsChosen(tag) != on).ToList())
                {
                    FilterableCompost.ToggleKind(tag);
                }
                redraw();
            }, tag => FilterableCompost.AlwaysComposted().Contains(tag) ? PcPicksText.EveryCompost : PcPicksText.CompostedFromFloor, redraw);
            if (!any)
            {
                page.Paragraph(PcPicksText.NotFound, PcTheme.Current.T2);
            }
        }

        private static IEnumerable<Tag> Kinds() => FilterableCompost.AlwaysComposted().Concat(FilterableCompost.CompostableKinds()).Where(FilterableCompost.IsListed);

        private static Tag CategoryOf(Tag kind)
        {
            Tag category = DiscoveredResources.GetCategoryForEntity(Assets.GetPrefab(kind).GetComponent<KPrefabID>());
            return category.IsValid ? category : GameTags.Other;
        }
    }
}
