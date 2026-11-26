using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features
{
    /// <summary>Text and helpers shared by the two screens' critter rows.</summary>
    internal static class CritterText
    {
        // Player-visible text (STRINGS.GRAVITASTOOLKIT.CRITTER_INVENTORY).
        public static LocString CategoryTame = "Critters (Tame)";
        public static LocString CategoryWild = "Critters (Wild)";
        public static LocString Tame = "Tame";
        public static LocString Wild = "Wild";
        /// <summary>{1} of <see cref="TooltipHeaderFormat"/>.</summary>
        public static LocString TameInSentence = "tame";
        public static LocString WildInSentence = "wild";
        public static LocString PinnedNameFormat = "{0} ({1})";
        public static LocString TooltipHeaderFormat = "{0}, {1}, on this asteroid";
        public static LocString TooltipAdultsFormat = "Adults: {0}";
        public static LocString TooltipBabiesFormat = "Babies: {0}";
        public static LocString TooltipEggsFormat = "Eggs: {0}";
        public static LocString TooltipClickToCycle = "Click to select them one after another.";
        public static LocString TooltipClickToPin = "Click to pin to the resources panel.";
        public static LocString TooltipClickToUnpin = "Click to unpin from the resources panel.";

        public static string KindName(CritterKind kind) => kind.Adult.ProperNameStripLink();

        public static string Tooltip(CritterKind kind, string clickHint)
        {
            CritterCount count = CritterCensus.Get(kind);
            int adults = count != null ? count.Adults : 0;
            int babies = count != null ? count.Babies : 0;
            int eggs = count != null ? count.Eggs : 0;
            return string.Format(TooltipHeaderFormat, KindName(kind), kind.Tame ? TameInSentence : WildInSentence)
                + "\n" + string.Format(TooltipAdultsFormat, adults)
                + "\n" + string.Format(TooltipBabiesFormat, babies)
                + "\n" + string.Format(TooltipEggsFormat, eggs)
                + "\n\n" + clickHint;
        }

        public static void SetTooltip(GameObject go, Func<string> text)
        {
            // A second ToolTip on one object raises an error log, so reuse the prefab's if it has one.
            ToolTip tip = go.GetComponent<ToolTip>();
            if (tip == null)
            {
                tip = go.AddComponent<ToolTip>();
            }
            tip.OnToolTip = text;
            tip.refreshWhileHovering = true;
        }

        public static void SetIcon(Image icon, Tag prefab)
        {
            if (icon == null)
            {
                return;
            }
            Tuple<Sprite, Color> sprite = Def.GetUISprite(prefab);
            icon.sprite = sprite.first;
            icon.color = sprite.second;
        }

        public static void TogglePin(CritterKind kind)
        {
            CritterInventoryPins pins = CritterInventoryPins.Instance;
            if (pins == null || ClusterManager.Instance == null)
            {
                return;
            }
            int world = ClusterManager.Instance.activeWorldId;
            pins.SetPinned(world, kind, !pins.IsPinned(world, kind));
        }
    }

    /// <summary>
    /// Pinned critter rows in the resources panel on the right of the screen (PinnedResourcesPanel).
    /// The rows are clones of the panel's own line prefab, kept outside the panel's row table, so the
    /// panel's code never sees them. They go after the resource rows, above the panel's two buttons.
    /// </summary>
    internal static class PinnedCritterRows
    {
        private sealed class Row
        {
            public CritterKind Kind;
            public GameObject GameObject;
            public LocText ValueLabel;
            public string SortName;
            public int ShownValue = -1;
            public int ClickIndex;
        }

        private static readonly Dictionary<CritterKind, Row> rows = new Dictionary<CritterKind, Row>();
        private static readonly List<Row> ordered = new List<Row>();
        private static readonly List<Brain> cycleScratch = new List<Brain>();
        private static PinnedResourcesPanel owner;
        private static int syncedPinVersion = -1;
        private static int syncedWorld = -1;
        private static bool syncedActive;

        /// <summary>Shows the rows of the pinned kinds and updates their counts.</summary>
        /// <param name="reorder">True after the panel reordered its own rows.</param>
        public static void Sync(PinnedResourcesPanel panel, bool active, bool reorder)
        {
            if (panel == null)
            {
                return;
            }
            if (panel != owner)
            {
                // A new colony: the old rows went with the old panel.
                rows.Clear();
                ordered.Clear();
                owner = panel;
                reorder = true;
                syncedPinVersion = -1;
            }
            CritterInventoryPins pins = CritterInventoryPins.Instance;
            int world = ClusterManager.Instance != null ? ClusterManager.Instance.activeWorldId : -1;
            bool changed = reorder || active != syncedActive;
            if (!active || pins == null)
            {
                if (changed)
                {
                    foreach (Row row in ordered)
                    {
                        row.GameObject.SetActive(false);
                    }
                    syncedActive = active;
                    Arrange(panel);
                }
                return;
            }
            if (changed || pins.Version != syncedPinVersion || world != syncedWorld)
            {
                syncedActive = true;
                syncedPinVersion = pins.Version;
                syncedWorld = world;
                HashSet<CritterKind> pinned = pins.ForWorld(world);
                bool created = false;
                foreach (CritterKind kind in pinned)
                {
                    if (!rows.ContainsKey(kind) && Assets.TryGetPrefab(kind.Adult) != null)
                    {
                        Row row = CreateRow(panel, kind);
                        rows.Add(kind, row);
                        ordered.Add(row);
                        created = true;
                    }
                }
                if (created)
                {
                    ordered.Sort((a, b) => string.Compare(a.SortName, b.SortName, StringComparison.CurrentCulture));
                }
                foreach (Row row in ordered)
                {
                    bool show = pinned.Contains(row.Kind);
                    if (row.GameObject.activeSelf != show)
                    {
                        row.GameObject.SetActive(show);
                    }
                }
                Arrange(panel);
            }
            bool counted = false;
            foreach (Row row in ordered)
            {
                if (!row.GameObject.activeSelf)
                {
                    continue;
                }
                if (!counted)
                {
                    // Nothing to count while no critter is pinned on this world.
                    CritterCensus.EnsureCounted();
                    counted = true;
                }
                CritterCount count = CritterCensus.Get(row.Kind);
                int value = count != null ? count.Critters : 0;
                if (value != row.ShownValue)
                {
                    row.ShownValue = value;
                    row.ValueLabel.SetText(value.ToString());
                }
            }
        }

        private static void Arrange(PinnedResourcesPanel panel)
        {
            foreach (Row row in ordered)
            {
                row.GameObject.transform.SetAsLastSibling();
            }
            if (panel.clearNewButton != null)
            {
                panel.clearNewButton.transform.SetAsLastSibling();
            }
            if (panel.seeAllButton != null)
            {
                panel.seeAllButton.transform.SetAsLastSibling();
            }
            if (panel.rowContainerLayout != null)
            {
                panel.rowContainerLayout.ForceUpdate();
            }
        }

        private static Row CreateRow(PinnedResourcesPanel panel, CritterKind kind)
        {
            GameObject go = Util.KInstantiateUI(panel.linePrefab, panel.rowContainer);
            go.name = "GravitasToolkitCritter_" + kind.Adult.Name + (kind.Tame ? "_Tame" : "_Wild");
            HierarchyReferences refs = go.GetComponent<HierarchyReferences>();
            string name = CritterText.KindName(kind);
            Row row = new Row
            {
                Kind = kind,
                GameObject = go,
                ValueLabel = refs.GetReference<LocText>("ValueLabel"),
                SortName = name + (kind.Tame ? " 0" : " 1"),
            };
            CritterText.SetIcon(refs.GetReference<Image>("Icon"), kind.Adult);
            refs.GetReference<LocText>("NameLabel").SetText(string.Format(CritterText.PinnedNameFormat, name,
                kind.Tame ? CritterText.Tame : CritterText.Wild));
            MultiToggle pin = refs.GetReference<MultiToggle>("PinToggle");
            pin.gameObject.SetActive(true);
            pin.onClick = () => OnUnpin(kind);
            refs.GetReference<MultiToggle>("NotifyToggle").gameObject.SetActive(false);
            refs.GetReference<MultiToggle>("NewLabel").gameObject.SetActive(false);
            MultiToggle click = go.GetComponent<MultiToggle>();
            if (click != null)
            {
                click.onClick = () => OnClick(row);
            }
            CritterText.SetTooltip(go, () => CritterText.Tooltip(kind, CritterText.TooltipClickToCycle));
            return row;
        }

        private static void OnUnpin(CritterKind kind)
        {
            try
            {
                CritterInventoryPins pins = CritterInventoryPins.Instance;
                if (pins != null && ClusterManager.Instance != null)
                {
                    pins.SetPinned(ClusterManager.Instance.activeWorldId, kind, false);
                }
                Sync(owner, CritterInventory.IsActive, false);
                AllResourcesCritterRows.Refresh(AllResourcesScreen.Instance, CritterInventory.IsActive);
            }
            catch (Exception e)
            {
                Core.Log.WarnOnce("CritterInventory.Unpin", e);
            }
        }

        /// <summary>Selects and centres the next critter of the row's kind, like a resource row does with its items.</summary>
        private static void OnClick(Row row)
        {
            try
            {
                if (ClusterManager.Instance == null || SelectTool.Instance == null)
                {
                    return;
                }
                CritterCensus.Collect(row.Kind, ClusterManager.Instance.activeWorldId, cycleScratch);
                if (cycleScratch.Count == 0)
                {
                    row.ClickIndex = 0;
                    return;
                }
                Brain target = cycleScratch[row.ClickIndex % cycleScratch.Count];
                row.ClickIndex++;
                cycleScratch.Clear();
                KSelectable selectable = target.GetComponent<KSelectable>();
                if (selectable != null)
                {
                    SelectTool.Instance.SelectAndFocus(target.transform.GetPosition(), selectable);
                }
            }
            catch (Exception e)
            {
                Core.Log.WarnOnce("CritterInventory.Click", e);
            }
        }
    }

    /// <summary>
    /// The two critter categories of the All Resources screen, with a row per kind present on the
    /// active world (or pinned). Rows and categories are clones of the screen's own prefabs, kept
    /// outside the screen's tables (units, resourceRows, categoryRows), so its code and everything that
    /// reads those tables are unaffected. Clicking a row pins it, as for resources.
    /// </summary>
    internal static class AllResourcesCritterRows
    {
        private const float ChartSeconds = 600f;
        private const float ChartGuideSeconds = 120f;

        private sealed class Category
        {
            public bool Tame;
            public string Name;
            public string UpperName;
            public GameObject GameObject;
            public GameObject Container;
            public Labels Labels;
        }

        private sealed class Row
        {
            public CritterKind Kind;
            public string Name;
            public string UpperName;
            public GameObject GameObject;
            public Labels Labels;
            public MultiToggle Pin;
        }

        private sealed class Labels
        {
            public LocText Available;
            public LocText Reserved;
            public LocText Total;
            public int Shown = -1;

            public Labels(HierarchyReferences refs)
            {
                Available = refs.GetReference<LocText>("AvailableLabel");
                Reserved = refs.GetReference<LocText>("ReservedLabel");
                Total = refs.GetReference<LocText>("TotalLabel");
                // Critters cannot be reserved for errands.
                Reserved.SetText(string.Empty);
                SparkLayer chart = refs.GetReference<SparkLayer>("Chart");
                GraphBase graph = chart != null ? chart.GetComponent<GraphBase>() : null;
                if (graph != null)
                {
                    graph.axis_x.min_value = 0f;
                    graph.axis_x.max_value = ChartSeconds;
                    graph.axis_x.guide_frequency = ChartGuideSeconds;
                    graph.RefreshGuides();
                }
            }

            public void Show(int value)
            {
                if (value != Shown)
                {
                    Shown = value;
                    string text = value.ToString();
                    Available.SetText(text);
                    Total.SetText(text);
                }
            }
        }

        private static readonly Dictionary<CritterKind, Row> rows = new Dictionary<CritterKind, Row>();
        private static readonly List<Row> ordered = new List<Row>();
        private static AllResourcesScreen owner;
        private static Category tameCategory;
        private static Category wildCategory;
        private static int knownKindsVersion = -1;
        private static int knownPinVersion = -1;
        private static string filter = string.Empty;

        /// <summary>Creates the two categories if needed and moves them after the game's (it has just sorted its own).</summary>
        public static void EnsureCategories(AllResourcesScreen screen, bool active)
        {
            if (screen == null)
            {
                return;
            }
            if (screen != owner)
            {
                rows.Clear();
                ordered.Clear();
                tameCategory = null;
                wildCategory = null;
                knownKindsVersion = -1;
                knownPinVersion = -1;
                owner = screen;
            }
            if (tameCategory == null)
            {
                if (!active)
                {
                    // Nothing is added to the screen while the option is off; made when it is turned on.
                    return;
                }
                tameCategory = CreateCategory(screen, true, CritterText.CategoryTame);
                wildCategory = CreateCategory(screen, false, CritterText.CategoryWild);
            }
            tameCategory.GameObject.transform.SetAsLastSibling();
            wildCategory.GameObject.transform.SetAsLastSibling();
            if (!active)
            {
                tameCategory.GameObject.SetActive(false);
                wildCategory.GameObject.SetActive(false);
            }
        }

        public static void SetFilter(AllResourcesScreen screen, string search, bool active)
        {
            filter = string.IsNullOrEmpty(search) ? string.Empty : search.ToUpperInvariant();
            Refresh(screen, active);
        }

        /// <summary>Adds rows for new kinds, shows the rows that have critters, pins or match the search, and updates the counts.</summary>
        public static void Refresh(AllResourcesScreen screen, bool active)
        {
            if (screen == null || owner != screen || tameCategory == null)
            {
                return;
            }
            if (!active)
            {
                tameCategory.GameObject.SetActive(false);
                wildCategory.GameObject.SetActive(false);
                return;
            }
            if (!screen.IsScreenActive())
            {
                return;
            }
            CritterInventoryPins pins = CritterInventoryPins.Instance;
            int world = ClusterManager.Instance.activeWorldId;
            CritterCensus.EnsureCounted();
            HashSet<CritterKind> pinned = pins != null ? pins.ForWorld(world) : null;
            AddMissingRows(screen, pins, pinned);

            bool tameMatches = Matches(tameCategory.UpperName);
            bool wildMatches = Matches(wildCategory.UpperName);
            int tameTotal = 0;
            int wildTotal = 0;
            bool anyTame = false;
            bool anyWild = false;
            foreach (Row row in ordered)
            {
                CritterCount count = CritterCensus.Get(row.Kind);
                int value = count != null ? count.Critters : 0;
                bool isPinned = pinned != null && pinned.Contains(row.Kind);
                bool show = (value > 0 || isPinned) && ((row.Kind.Tame ? tameMatches : wildMatches) || Matches(row.UpperName));
                if (row.GameObject.activeSelf != show)
                {
                    row.GameObject.SetActive(show);
                }
                if (row.Kind.Tame)
                {
                    tameTotal += value;
                    anyTame |= show;
                }
                else
                {
                    wildTotal += value;
                    anyWild |= show;
                }
                if (show)
                {
                    row.Labels.Show(value);
                    row.Pin.ChangeState(isPinned ? 1 : 0);
                }
            }
            ShowCategory(tameCategory, anyTame, tameTotal);
            ShowCategory(wildCategory, anyWild, wildTotal);
        }

        private static void ShowCategory(Category category, bool show, int total)
        {
            if (category.GameObject.activeSelf != show)
            {
                category.GameObject.SetActive(show);
            }
            if (show)
            {
                category.Labels.Show(total);
            }
        }

        private static bool Matches(string upperName)
        {
            return filter.Length == 0 || upperName.Contains(filter);
        }

        private static void AddMissingRows(AllResourcesScreen screen, CritterInventoryPins pins, HashSet<CritterKind> pinned)
        {
            int pinVersion = pins != null ? pins.Version : -1;
            if (knownKindsVersion == CritterCensus.KindsVersion && knownPinVersion == pinVersion)
            {
                return;
            }
            knownKindsVersion = CritterCensus.KindsVersion;
            knownPinVersion = pinVersion;
            bool created = false;
            foreach (KeyValuePair<CritterKind, CritterCount> entry in CritterCensus.Counts)
            {
                created |= AddRow(screen, entry.Key);
            }
            if (pinned != null)
            {
                foreach (CritterKind kind in pinned)
                {
                    created |= AddRow(screen, kind);
                }
            }
            if (created)
            {
                ordered.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCulture));
                foreach (Row row in ordered)
                {
                    row.GameObject.transform.SetAsLastSibling();
                }
            }
        }

        private static bool AddRow(AllResourcesScreen screen, CritterKind kind)
        {
            if (rows.ContainsKey(kind) || Assets.TryGetPrefab(kind.Adult) == null)
            {
                return false;
            }
            Category category = kind.Tame ? tameCategory : wildCategory;
            GameObject go = Util.KInstantiateUI(screen.resourceLinePrefab, category.Container, force_active: true);
            go.name = "GravitasToolkitCritter_" + kind.Adult.Name + (kind.Tame ? "_Tame" : "_Wild");
            HierarchyReferences refs = go.GetComponent<HierarchyReferences>();
            Row row = new Row
            {
                Kind = kind,
                Name = CritterText.KindName(kind),
                GameObject = go,
                Labels = new Labels(refs),
                Pin = refs.GetReference<MultiToggle>("PinToggle"),
            };
            CritterText.SetIcon(refs.GetReference<Image>("Icon"), kind.Adult);
            row.UpperName = row.Name.ToUpperInvariant();
            refs.GetReference<LocText>("NameLabel").SetText(row.Name);
            // Critters raise no low-amount notification, so the bell is hidden but keeps its place in the columns.
            HideKeepingLayout(refs.GetReference<MultiToggle>("NotificationToggle").gameObject);
            System.Action toggle = () => OnTogglePin(kind);
            row.Pin.onClick = toggle;
            MultiToggle click = go.GetComponent<MultiToggle>();
            if (click != null)
            {
                click.onClick = toggle;
            }
            CritterText.SetTooltip(go, () => CritterText.Tooltip(kind, IsPinned(kind)
                ? CritterText.TooltipClickToUnpin : CritterText.TooltipClickToPin));
            rows.Add(kind, row);
            ordered.Add(row);
            return true;
        }

        private static bool IsPinned(CritterKind kind)
        {
            CritterInventoryPins pins = CritterInventoryPins.Instance;
            return pins != null && ClusterManager.Instance != null && pins.IsPinned(ClusterManager.Instance.activeWorldId, kind);
        }

        private static void HideKeepingLayout(GameObject go)
        {
            CanvasGroup group = go.GetComponent<CanvasGroup>();
            if (group == null)
            {
                group = go.AddComponent<CanvasGroup>();
            }
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
        }

        private static void OnTogglePin(CritterKind kind)
        {
            try
            {
                CritterText.TogglePin(kind);
                Refresh(owner, CritterInventory.IsActive);
                PinnedCritterRows.Sync(PinnedResourcesPanel.Instance, CritterInventory.IsActive, false);
            }
            catch (Exception e)
            {
                Core.Log.WarnOnce("CritterInventory.TogglePin", e);
            }
        }

        private static Category CreateCategory(AllResourcesScreen screen, bool tame, string name)
        {
            GameObject go = Util.KInstantiateUI(screen.categoryLinePrefab, screen.rootListContainer, force_active: true);
            go.name = "GravitasToolkitCritters_" + (tame ? "Tame" : "Wild");
            HierarchyReferences refs = go.GetComponent<HierarchyReferences>();
            refs.GetReference<LocText>("NameLabel").SetText(name);
            FoldOutPanel fold = go.GetComponent<FoldOutPanel>();
            Category category = new Category
            {
                Tame = tame,
                Name = name,
                UpperName = name.ToUpperInvariant(),
                GameObject = go,
                Container = fold != null && fold.container != null ? fold.container : go,
                Labels = new Labels(refs),
            };
            go.SetActive(false);
            return category;
        }
    }
}
