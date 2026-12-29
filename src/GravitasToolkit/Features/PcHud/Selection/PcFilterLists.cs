using System;
using System.Collections.Generic;
using System.Linq;
using OniKit.Ui;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// What a Storage Tile stores (SingleItemSelectionSideScreen), a filter lets out or a sensor looks for (FilterSideScreen), and the
    /// short lists of materials to allow (FlatTagFilterSideScreen).
    /// </summary>
    internal static class PcFilterLists
    {
        private static PcTheme T => PcTheme.Current;

        // ---- One of many ----

        /// <summary>What is chosen, read from the building: it changes without the game's panel (settings copied to it).</summary>
        private static Tag Chosen(SingleItemSelectionSideScreenBase screen)
        {
            return screen is FilterSideScreen filter ? filter.targetFilterable.SelectedTag : ((SingleItemSelectionSideScreen)screen).CurrentTarget.TargetTag;
        }

        private static bool Ready(SingleItemSelectionSideScreenBase screen)
        {
            return screen is FilterSideScreen filter ? filter.targetFilterable != null && filter.voidRow != null
                : screen is SingleItemSelectionSideScreen tile && tile.CurrentTarget != null && tile.noneOptionRow != null;
        }

        /// <summary>The Storage Tile's change waits for a Duplicant.</summary>
        private static bool Waits(SingleItemSelectionSideScreenBase screen) => screen is SingleItemSelectionSideScreen tile && tile.CurrentTarget.IsPendingChange;

        private static IEnumerable<SingleItemSelectionSideScreenBase.Category> Categories(SingleItemSelectionSideScreenBase screen)
        {
            return screen.categories.Values.Where(category => !category.IsProhibited && category.CategoryTag != GameTags.Void && category.items != null && category.items.Count > 0);
        }

        public static int Shape(SingleItemSelectionSideScreenBase screen)
        {
            if (!Ready(screen))
            {
                return 0;
            }
            int n = Chosen(screen).GetHash() * 31 + (Waits(screen) ? 1 : 0);
            foreach (SingleItemSelectionSideScreenBase.Category category in Categories(screen))
            {
                n = (n * 31 + category.CategoryTag.GetHash()) * 31 + category.items.Count;
            }
            return n;
        }

        public static bool Draw(PcPage page, SingleItemSelectionSideScreenBase screen, System.Action redraw)
        {
            if (!Ready(screen))
            {
                return false;
            }
            Tag chosen = Chosen(screen);
            FilterSideScreen filter = screen as FilterSideScreen;
            string name = chosen == GameTags.Void ? PcPicksText.Nothing : chosen.ProperNameStripLink();
            page.Section(filter == null ? PcPicksText.Stores : filter.isLogicFilter ? PcPicksText.Detects : PcPicksText.Filters, filter != null && !filter.isLogicFilter ? (Func<string>)null : () => name);
            if (filter != null && !filter.isLogicFilter)
            {
                page.Row(PcPicksText.FilteredOutput, () => name, null, filter.outputIcon.sprite, filter.outputIcon.color);
                page.Row(PcPicksText.OtherOutput, () => PcPicksText.EverythingElse, null, filter.everythingElseIcon.sprite, filter.everythingElseIcon.color);
                page.Space(6f);
            }
            List<PcPickList.Group> groups = Categories(screen).Select(category => new PcPickList.Group
            {
                Name = category.CategoryTag.ProperNameStripLink(),
                Items = category.items.OrderBy(row => row.tag.ProperNameStripLink(), StringComparer.CurrentCulture).Select(row => Entry(screen, row, chosen, redraw)).ToList(),
            }).ToList();
            if (groups.Count == 0)
            {
                page.Paragraph(PcPicksText.NothingFits, T.T2);
                return true;
            }
            PcPickList.Draw(page, groups, PcSelectionText.FindMaterial, redraw);
            return true;
        }

        private static PcPickList.Item Entry(SingleItemSelectionSideScreenBase screen, SingleItemSelectionRow row, Tag chosen, System.Action redraw)
        {
            Tag tag = row.tag;
            return new PcPickList.Item
            {
                Picture = Def.GetUISprite(tag),
                Name = tag.ProperNameStripLink(),
                Small = tag == chosen && Waits(screen) ? (string)PcSelectionText.WaitingWorker : null,
                // What the tile holds already stands above; the colony's free stock beside it would read as "none".
                Value = tag == chosen && screen is SingleItemSelectionSideScreen ? (Func<string>)null : () => PcSettings.Amount(tag),
                On = tag == chosen,
                // Unticked, it is nothing again.
                Click = () => Pick(screen, tag != chosen ? row : screen is FilterSideScreen filter ? filter.voidRow : ((SingleItemSelectionSideScreen)screen).noneOptionRow, redraw),
            };
        }

        private static void Pick(SingleItemSelectionSideScreenBase screen, SingleItemSelectionRow row, System.Action redraw)
        {
            screen.ItemRowClicked(row);
            redraw();
        }

        // ---- Some of a few ----

        public static int Shape(FlatTagFilterSideScreen screen)
        {
            if (screen.tagFilterable == null)
            {
                return 0;
            }
            int n = 1;
            foreach (Tag tag in Tags(screen))
            {
                n = n * 31 + tag.GetHash() + (screen.tagFilterable.selectedTags.Contains(tag) ? 1 : 0);
            }
            return n;
        }

        private static IEnumerable<Tag> Tags(FlatTagFilterSideScreen screen)
        {
            return screen.tagFilterable.tagOptions.Where(tag => screen.rows.ContainsKey(tag) && (!screen.tagFilterable.displayOnlyDiscoveredTags || DiscoveredResources.Instance.IsDiscovered(tag)));
        }

        public static bool Draw(PcPage page, FlatTagFilterSideScreen screen, System.Action redraw)
        {
            if (screen.tagFilterable == null)
            {
                return false;
            }
            List<Tag> tags = Tags(screen).ToList();
            page.Section(screen.tagFilterable.GetHeaderText());
            if (tags.Count == 0)
            {
                page.Paragraph(screen.tagFilterable.TryGetComponent(out TreeFilterable tree) ? tree.noDiscoveredTagsString : STRINGS.UI.UISIDESCREENS.TREEFILTERABLESIDESCREEN.NO_DISCOVERED_ELEMENTS, T.T2);
            }
            string search = tags.Count > PcPickList.Few ? PcSettings.DrawSearch(page, PcPicksText.FindItem, 0f, redraw) : string.Empty;
            PcTree rows = new PcTree(page);
            foreach (Tag tag in tags.Where(tag => search.Length == 0 || PcPickList.Has(tag.ProperNameStripLink(), search)))
            {
                // A meteor to shoot at is nothing one has in stock.
                bool stock = Assets.GetPrefab(tag)?.GetComponent<Pickupable>() != null;
                rows.Leaf(tag.ProperNameStripLink(), Def.GetUISprite(tag), () => screen.tagFilterable.selectedTags.Contains(tag) ? 1 : 0, () =>
                {
                    screen.tagFilterable.ToggleTag(tag);
                    redraw();
                }, stock ? () => PcSettings.Amount(tag) : (Func<string>)null, false);
            }
            return true;
        }
    }
}
