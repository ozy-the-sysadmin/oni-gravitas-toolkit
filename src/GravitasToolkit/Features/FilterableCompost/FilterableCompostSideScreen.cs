using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>The Auto-Compost list on the Compost building: one checkbox row per compostable kind the colony has discovered.</summary>
    internal sealed class FilterableCompostSideScreen : TagListSideScreen
    {
        /// <summary>Adds the screen to the details panel. Called from a postfix on DetailsScreen.OnPrefabInit.</summary>
        public static void AddTo(DetailsScreen details)
        {
            Clone<FilterableCompostSideScreen>(details, "FilterableCompost", "the Compost building gets no Auto-Compost list");
        }

        public override bool IsValidForTarget(GameObject target) => FilterableCompost.ShowsList(target);

        public override string GetTitle() => FilterableCompost.ListTitle;

        public override int GetSideScreenSortOrder() => 0;

        public override void SetTarget(GameObject target)
        {
            base.SetTarget(target);
            try
            {
                BuildRows();
                Refresh();
            }
            catch (System.Exception e)
            {
                Log.WarnOnce("FilterableCompost.SideScreen", e);
            }
        }

        // A kind discovered while the Compost stays selected gets its row at once (as FlatTagFilterSideScreen does).
        public override void OnCmpEnable()
        {
            base.OnCmpEnable();
            try
            {
                if (DiscoveredResources.Instance != null)
                {
                    DiscoveredResources.Instance.OnDiscover += OnDiscover;
                }
            }
            catch (System.Exception e)
            {
                Log.WarnOnce("FilterableCompost.SideScreen.Subscribe", e);
            }
        }

        public override void OnCmpDisable()
        {
            try
            {
                if (DiscoveredResources.Instance != null)
                {
                    DiscoveredResources.Instance.OnDiscover -= OnDiscover;
                }
            }
            catch (System.Exception e)
            {
                Log.WarnOnce("FilterableCompost.SideScreen.Unsubscribe", e);
            }
            base.OnCmpDisable();
        }

        private void OnDiscover(Tag categoryTag, Tag tag)
        {
            try
            {
                if (rows.Count != 0)
                {
                    Refresh();
                }
            }
            catch (System.Exception e)
            {
                Log.WarnOnce("FilterableCompost.SideScreen.Discover", e);
            }
        }

        /// <summary>One row per compostable kind, made once; discovery only changes which rows show.</summary>
        private void BuildRows()
        {
            if (rows.Count != 0)
            {
                return;
            }
            foreach (Tag kind in FilterableCompost.CompostableKinds())
            {
                HierarchyReferences refs = AddRow(kind, forceActive: false);
                SetFixedText(refs.GetReference<LocText>("Label"), kind.ProperNameStripLink());
            }
        }

        protected override void OnRowClicked(Tag kind)
        {
            try
            {
                FilterableCompost.ToggleKind(kind);
                Refresh();
            }
            catch (System.Exception e)
            {
                Log.WarnOnce("FilterableCompost.SideScreen.Click", e);
            }
        }

        private void Refresh()
        {
            SetHeader(FilterableCompost.ListHeader, FilterableCompost.ListHeaderShort);
            bool any = false;
            DiscoveredResources discovered = DiscoveredResources.Instance;
            foreach (KeyValuePair<Tag, GameObject> row in rows)
            {
                bool chosen = FilterableCompost.IsChosen(row.Key);
                bool show = chosen || (discovered != null && discovered.IsDiscovered(row.Key));
                row.Value.GetComponent<HierarchyReferences>().GetReference<MultiToggle>("Toggle").ChangeState(chosen ? 1 : 0);
                if (row.Value.activeSelf != show)
                {
                    row.Value.SetActive(show);
                }
                any |= show;
            }
            if (emptyContainer != null)
            {
                SetFixedText(emptyLabel, any ? "" : FilterableCompost.ListEmpty);
                emptyContainer.SetActive(!any);
            }
            listContainer.SetActive(any);
        }
    }
}
