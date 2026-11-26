using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The Auto-Compost list on the Compost building: one checkbox row per compostable kind the colony
    /// has discovered. Built on a copy of the game's FlatTagFilterSideScreen prefab (the row list used by
    /// the Missile Launcher and oxidizer tanks), so rows, icons and checkboxes are the game's own.
    /// One instance serves as both the prefab and the instance of its SideScreenRef.
    /// </summary>
    internal sealed class FilterableCompostSideScreen : SideScreenContent
    {
        // Names in the Config tab body (DetailsScreen prefab, U60): the "no configuration" screen and its text block.
        private const string NoConfigReference = "NoConfigMessage";
        private const string NoConfigBlockName = "Container";
        private const float BlockSpacing = 4f;

        private GameObject rowPrefab;
        private GameObject listContainer;
        private GameObject emptyContainer;
        private LocText emptyLabel;

        private readonly List<KeyValuePair<Tag, GameObject>> rows = new List<KeyValuePair<Tag, GameObject>>();

        /// <summary>Adds the screen to the details panel. Called from a postfix on DetailsScreen.OnPrefabInit.</summary>
        public static void AddTo(DetailsScreen details)
        {
            List<DetailsScreen.SideScreenRef> refs = details.sideScreens;
            if (refs == null)
            {
                return;
            }
            FlatTagFilterSideScreen template = null;
            foreach (DetailsScreen.SideScreenRef entry in refs)
            {
                if (entry != null && entry.screenPrefab != null && entry.screenPrefab.GetType() == typeof(FlatTagFilterSideScreen))
                {
                    template = (FlatTagFilterSideScreen)entry.screenPrefab;
                    break;
                }
            }
            DetailsScreen.SidescreenTab tab = details.GetTabOfType(DetailsScreen.SidescreenTabTypes.Config);
            if (template == null || tab == null || tab.bodyInstance == null)
            {
                Log.Warn("FilterableCompost: the game's tag filter side screen was not found; the Compost building gets no Auto-Compost list.");
                return;
            }

            // Clone under an inactive parent so the vanilla script never wakes up, swap it for ours, then
            // move the clone into the Config tab, inactive until the details panel shows it.
            GameObject holder = new GameObject("GravitasToolkitCloneHolder");
            holder.SetActive(false);
            GameObject clone = Object.Instantiate(template.gameObject, holder.transform, false);
            clone.name = nameof(FilterableCompostSideScreen);
            FlatTagFilterSideScreen old = clone.GetComponent<FlatTagFilterSideScreen>();
            FilterableCompostSideScreen screen = clone.AddComponent<FilterableCompostSideScreen>();
            screen.rowPrefab = old.rowPrefab;
            screen.listContainer = old.listContainer;
            screen.emptyContainer = old.noDiscoveredTagsContainer;
            screen.emptyLabel = old.noDiscoveredTagsLabel;
            screen.ContentContainer = old.ContentContainer;
            LocText headerLabel = old.headerLabel;
            Object.DestroyImmediate(old);
            clone.SetActive(false);
            BuildHeader(tab, clone, screen.ContentContainer, headerLabel);
            clone.transform.SetParent(tab.bodyInstance.transform, false);
            Object.Destroy(holder);

            if (screen.rowPrefab == null || screen.listContainer == null)
            {
                Log.Warn("FilterableCompost: the tag filter side screen has changed shape; the Compost building gets no Auto-Compost list.");
                Object.Destroy(clone);
                return;
            }
            refs.Add(new DetailsScreen.SideScreenRef
            {
                name = nameof(FilterableCompostSideScreen),
                screenPrefab = screen,
                screenInstance = screen,
                offset = Vector2.zero,
                tab = DetailsScreen.SidescreenTabTypes.Config,
            });
        }

        /// <summary>
        /// The copied prefab starts with its own maroon header bar (TitleBox: a fixed 24 px box whose label is
        /// stretched over it and centred, so it holds one line only). The Config tab already draws the screen's
        /// title (GetTitle) in its own bar just above, so the copy's bar is hidden and the explanation goes in a
        /// copy of the tab's "no configuration" text block: the game's white panel with dark body text, which
        /// wraps and takes its own height in the screen's vertical layout.
        /// </summary>
        private static void BuildHeader(DetailsScreen.SidescreenTab tab, GameObject root, GameObject content, LocText headerLabel)
        {
            GameObject titleBox = headerLabel != null && headerLabel.transform.parent != null
                && headerLabel.transform.parent.gameObject != root ? headerLabel.transform.parent.gameObject : null;

            HierarchyReferences bodyRefs = tab.bodyInstance.GetComponent<HierarchyReferences>();
            Component noConfig = bodyRefs != null && bodyRefs.HasReference(NoConfigReference) ? bodyRefs.GetReference(NoConfigReference) : null;
            Transform template = noConfig != null ? noConfig.transform.Find(NoConfigBlockName) : null;
            if (template == null || template.GetComponentInChildren<LocText>(true) == null || content == null)
            {
                // Without the game's text block, keep the copy's bar with a line that fits in it.
                Log.Warn("FilterableCompost: the side screen text block was not found; the Auto-Compost list shows a short header instead.");
                SetFixedText(headerLabel, FilterableCompost.ListHeaderShort);
                return;
            }

            // The root is inactive here, so the copy's LocText wakes up later, after its key is cleared.
            GameObject block = Object.Instantiate(template.gameObject, root.transform, false);
            block.name = "Explanation";
            block.SetActive(true);
            block.transform.SetSiblingIndex(content.transform.GetSiblingIndex());
            // Full width whatever the text's natural width; height comes from the block's own layout group.
            block.AddOrGet<LayoutElement>().flexibleWidth = 1f;
            SetFixedText(block.GetComponentInChildren<LocText>(true), FilterableCompost.ListHeader);

            if (titleBox != null)
            {
                titleBox.SetActive(false);
            }
            // A small gap between the text block and the list, as the game's own text screen has.
            VerticalLayoutGroup layout = root.GetComponent<VerticalLayoutGroup>();
            if (layout != null)
            {
                layout.spacing = BlockSpacing;
            }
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
        // The publicizer exposes both the event and its backing field under the same name, so `+=` is
        // ambiguous at compile time; go through the event's own add/remove accessors instead.
        private static readonly System.Reflection.EventInfo DiscoverEvent = typeof(DiscoveredResources).GetEvent("OnDiscover");
        private System.Action<Tag, Tag> discoverHandler;

        public override void OnCmpEnable()
        {
            base.OnCmpEnable();
            try
            {
                if (DiscoveredResources.Instance != null && DiscoverEvent != null)
                {
                    discoverHandler = discoverHandler ?? OnDiscover;
                    DiscoverEvent.AddEventHandler(DiscoveredResources.Instance, discoverHandler);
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
                if (DiscoveredResources.Instance != null && DiscoverEvent != null && discoverHandler != null)
                {
                    DiscoverEvent.RemoveEventHandler(DiscoveredResources.Instance, discoverHandler);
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
                GameObject row = Util.KInstantiateUI(rowPrefab, listContainer);
                row.name = kind.Name;
                HierarchyReferences refs = row.GetComponent<HierarchyReferences>();
                SetFixedText(refs.GetReference<LocText>("Label"), kind.ProperNameStripLink());
                var sprite = Def.GetUISprite(kind);
                Image icon = refs.GetReference<Image>("Icon");
                icon.sprite = sprite.first;
                icon.color = sprite.second;
                Tag captured = kind;
                refs.GetReference<MultiToggle>("Toggle").onClick = () => OnRowClicked(captured);
                rows.Add(new KeyValuePair<Tag, GameObject>(kind, row));
            }
        }

        /// <summary>
        /// Sets a label's text and clears its string key: rows may be made before they wake up, and a
        /// LocText's Awake replaces the text with its key's string.
        /// </summary>
        private static void SetFixedText(LocText label, string text)
        {
            if (label != null)
            {
                label.key = "";
                label.SetText(text);
            }
        }

        private void OnRowClicked(Tag kind)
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
