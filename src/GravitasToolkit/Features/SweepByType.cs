using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using GravitasToolkit.Core;
using GravitasToolkit.Features.PcHud;
using STRINGS;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// A type filter for the Sweep tool. While the tool is active, a panel next to the tool menu lists
    /// the discovered loose-item categories, each expanding to its discovered items, with an "All items"
    /// checkbox on top. A drag marks only the items whose type is ticked. With everything ticked,
    /// as at first, the tool behaves exactly as the base game's (including items that belong to no
    /// category). The choice lasts for the play session, or, by option, starts over each time the tool
    /// opens; it is not saved.
    ///
    /// The panel is a copy of the game's own storage filter side screen (TreeFilterableSideScreen),
    /// so rows, checkboxes, icons, the search box and the "all" checkbox look and behave as they do
    /// for a Storage Bin. That screen reads and writes its state through a TreeFilterable target; for
    /// the copy, a few of its methods are redirected to this feature's filter instead.
    /// </summary>
    [FeatureInfo(FeatureCategory.Interface, "sprite:icon_action_store", IdeaBy = "Peter Han", IdeaMod = "Sweep By Type")]
    internal sealed class SweepByType : Feature
    {
        private static LocString PanelTitle = "Sweep filter";
        private static LocString AllItemsLabel = "All items";
        private static LocString AllItemsTooltip = "Sweep every kind of item, as the Sweep tool normally does";
        private static LocString CategoryTooltipFormat = "Sweep anything in the {0} category";
        private static LocString NothingSelected = "nothing";
        private static LocString MoreKindsFormat = "{0} kinds";

        private const float PanelWidth = 300f;
        /// <summary>The body and text of the game's tool filter list (ToolParameterMenu).</summary>
        private static readonly Color PanelColour = new Color32(73, 73, 73, 255);
        private static readonly Color TextColour = Color.white;
        /// <summary>On the Steam Deck's interface: the least room kept above the corner buttons and the priority strip.</summary>
        private const float DeckClearance = 8f;
        // Six rows, about as tall as the game's own tool filter list in the same place (which also overlaps
        // the bottom of a long pinned Resources list; the game puts tool filters there).
        private const float ListHeight = 216f;
        private const int Padding = 4;
        private const int MaxNamesInTitle = 3;

        private static SweepByType instance;

        // ---- Filter state: kept for the whole game session ----------------------------------------

        /// <summary>True while every kind is ticked: the tool then behaves exactly as in the base game.</summary>
        private static bool sweepAll = true;

        /// <summary>The ticked item prefab tags; meaningful only while <see cref="sweepAll"/> is false.</summary>
        private static readonly HashSet<Tag> accepted = new HashSet<Tag>();

        /// <summary>Kinds the filter has decided on since it was narrowed; any other kind is new (see AdoptNewKind).</summary>
        private static readonly HashSet<Tag> known = new HashSet<Tag>();

        /// <summary>Whether a kind of a category new since the filter was narrowed starts ticked.</summary>
        private static bool tickNewCategories;

        /// <summary>Set by a tick: whether everything is ticked again is checked when next needed.</summary>
        private static bool recheckAll;

        private static bool titleDirty;

        private static Tag[] categoryTags;

        // ---- The panel ----------------------------------------------------------------------------

        private static GameObject panel;
        private static TreeFilterableSideScreen screen;
        private static ClearTool panelOwner;
        private static bool tickerHooked;
        private static readonly Vector3[] corners = new Vector3[4];
        private static readonly System.Action onTick = OnTick;

        // ---- The hover card title -----------------------------------------------------------------

        private static HoverTextConfiguration titleOwner;
        private static string originalTitle;

        public SweepByType()
        {
            instance = this;
        }

        public override string Id => "SweepByType";

        public override string[] ConflictingMods => new[] { "PeterHan.SweepByType" };

        public override bool IsWanted(Options options) => options.SweepByType;

        protected override void InstallPatches()
        {
            Prefix(AccessTools.Method(typeof(ClearTool), nameof(ClearTool.OnDragTool)),
                nameof(OnDragTool_Prefix), "ClearTool.OnDragTool");
            Postfix(AccessTools.Method(typeof(ClearTool), nameof(ClearTool.OnActivateTool)),
                nameof(OnActivateTool_Postfix), "ClearTool.OnActivateTool");
            Postfix(AccessTools.Method(typeof(ClearTool), nameof(ClearTool.OnDeactivateTool)),
                nameof(OnDeactivateTool_Postfix), "ClearTool.OnDeactivateTool");

            // The copied side screen: these read or write the filter of a TreeFilterable target.
            Type side = typeof(TreeFilterableSideScreen);
            Prefix(AccessTools.Method(side, nameof(TreeFilterableSideScreen.IsTagAllowed)),
                nameof(IsTagAllowed_Prefix), "TreeFilterableSideScreen.IsTagAllowed");
            Prefix(AccessTools.Method(side, nameof(TreeFilterableSideScreen.GetElementTagAcceptedState)),
                nameof(GetElementTagAcceptedState_Prefix), "TreeFilterableSideScreen.GetElementTagAcceptedState");
            Prefix(AccessTools.Method(side, nameof(TreeFilterableSideScreen.AddTag)),
                nameof(AddTag_Prefix), "TreeFilterableSideScreen.AddTag");
            Prefix(AccessTools.Method(side, nameof(TreeFilterableSideScreen.RemoveTag)),
                nameof(RemoveTag_Prefix), "TreeFilterableSideScreen.RemoveTag");
            Prefix(AccessTools.Method(side, nameof(TreeFilterableSideScreen.RefreshNoElementsDiscovered)),
                nameof(RefreshNoElementsDiscovered_Prefix), "TreeFilterableSideScreen.RefreshNoElementsDiscovered");
            Prefix(AccessTools.Method(side, nameof(TreeFilterableSideScreen.SetTarget)),
                nameof(SetTarget_Prefix), "TreeFilterableSideScreen.SetTarget");
            Postfix(AccessTools.Method(side, nameof(TreeFilterableSideScreen.OnSpawn)),
                nameof(OnSpawn_Postfix), "TreeFilterableSideScreen.OnSpawn");
        }

        protected override void OnActiveChanged()
        {
            PlayerController controller = PlayerController.Instance;
            if (Active && controller != null && ClearTool.Instance != null && controller.ActiveTool == ClearTool.Instance)
            {
                ShowPanel();
            }
            else
            {
                HidePanel();
            }
            ApplyTitle();
        }

        // ---- The filter ---------------------------------------------------------------------------

        private static Tag[] Categories
        {
            get
            {
                if (categoryTags == null)
                {
                    var list = new List<Tag>();
                    foreach (Tag tag in GameTags.AllCategories)
                    {
                        // Not a loose item.
                        if (tag != GameTags.HighEnergyParticle)
                        {
                            list.Add(tag);
                        }
                    }
                    categoryTags = list.ToArray();
                }
                return categoryTags;
            }
        }

        private static bool IsTicked(Tag tag) => sweepAll || accepted.Contains(tag) || AdoptNewKind(tag);

        /// <summary>The drag's test. Untagged or uncategorised items pass only while everything is ticked.</summary>
        private static bool ShouldSweep(Tag prefabTag)
        {
            if (recheckAll)
            {
                RecheckAll();
            }
            return IsTicked(prefabTag);
        }

        /// <summary>
        /// A kind first met after the filter was narrowed (discovered since) takes its category's state: ticked when
        /// any kind of that category the player has seen is ticked; unticked when the player unticked the whole
        /// category. A whole new category is ticked unless the filter opened with nothing ticked. Decided
        /// once, then kept like any other kind.
        /// </summary>
        private static bool AdoptNewKind(Tag tag)
        {
            if (!known.Add(tag))
            {
                return false;
            }
            GameObject prefab = Assets.TryGetPrefab(tag);
            KPrefabID id = prefab != null ? prefab.GetComponent<KPrefabID>() : null;
            DiscoveredResources discovered = DiscoveredResources.Instance;
            Tag category = id != null ? DiscoveredResources.GetCategoryForEntity(id) : Tag.Invalid;
            if (discovered == null || !category.IsValid || Array.IndexOf(Categories, category) < 0)
            {
                // Uncategorised: as for any such item, only while everything is ticked.
                return false;
            }
            discovered.TryGetDiscoveredResourcesFromTag(category, out HashSet<Tag> items);
            bool seenOther = false;
            bool otherTicked = false;
            foreach (Tag item in items ?? (IEnumerable<Tag>)Array.Empty<Tag>())
            {
                if (item != tag && known.Contains(item))
                {
                    seenOther = true;
                    if (accepted.Contains(item))
                    {
                        otherTicked = true;
                        break;
                    }
                }
            }
            bool tick = seenOther ? otherTicked : tickNewCategories;
            if (tick)
            {
                accepted.Add(tag);
                titleDirty = true;
            }
            return tick;
        }

        private static void Tick(Tag tag)
        {
            known.Add(tag);
            if (sweepAll || !accepted.Add(tag))
            {
                return;
            }
            recheckAll = true;
            titleDirty = true;
        }

        private static void Untick(Tag tag)
        {
            if (sweepAll)
            {
                // Leaving "everything": start from every discovered kind, then drop this one.
                Narrow(true);
            }
            known.Add(tag);
            if (accepted.Remove(tag))
            {
                titleDirty = true;
            }
            recheckAll = false;
        }

        /// <summary>Leaves "everything", with every discovered kind ticked or none.</summary>
        private static void Narrow(bool ticked)
        {
            accepted.Clear();
            known.Clear();
            DiscoveredResources discovered = DiscoveredResources.Instance;
            if (discovered != null)
            {
                foreach (Tag category in Categories)
                {
                    if (discovered.TryGetDiscoveredResourcesFromTag(category, out HashSet<Tag> items))
                    {
                        known.UnionWith(items);
                    }
                }
            }
            if (ticked)
            {
                accepted.UnionWith(known);
            }
            tickNewCategories = ticked;
            sweepAll = false;
        }

        /// <summary>The filter as the option wants it when the tool opens.</summary>
        private static void StartFilter()
        {
            switch (Options.Instance.SweepByTypeStart)
            {
                case SweepFilterStart.Everything:
                    sweepAll = true;
                    recheckAll = false;
                    break;
                case SweepFilterStart.Nothing:
                    Narrow(false);
                    recheckAll = false;
                    break;
            }
        }

        private static void RecheckAll()
        {
            recheckAll = false;
            DiscoveredResources discovered = DiscoveredResources.Instance;
            if (sweepAll || discovered == null)
            {
                return;
            }
            foreach (Tag category in Categories)
            {
                if (discovered.TryGetDiscoveredResourcesFromTag(category, out HashSet<Tag> items))
                {
                    foreach (Tag item in items)
                    {
                        if (!IsTicked(item))
                        {
                            return;
                        }
                    }
                }
            }
            sweepAll = true;
            titleDirty = true;
        }

        // ---- Marking ------------------------------------------------------------------------------

        private static bool OnDragTool_Prefix(int cell)
        {
            try
            {
                if (!instance.Active)
                {
                    return true;
                }
                if (recheckAll)
                {
                    RecheckAll();
                }
                if (sweepAll)
                {
                    return true;
                }
                MarkCell(cell);
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("SweepByType.OnDragTool", e);
                return true;
            }
        }

        /// <summary>The base game's sweep of one cell, with the type test added.</summary>
        private static void MarkCell(int cell)
        {
            if (!Grid.IsValidCell(cell))
            {
                return;
            }
            GameObject first = Grid.Objects[cell, (int)ObjectLayer.Pickupables];
            if (first == null)
            {
                return;
            }
            Pickupable firstPickupable = first.GetComponent<Pickupable>();
            if (firstPickupable == null)
            {
                return;
            }
            PrioritySetting priority = ToolMenu.Instance.PriorityScreen.GetLastSelectedPriority();
            ObjectLayerListItem item = firstPickupable.objectLayerListItem;
            while (item != null)
            {
                GameObject go = item.gameObject;
                Pickupable pickupable = item.pickupable;
                item = item.nextItem;
                if (go == null || pickupable == null)
                {
                    continue;
                }
                KPrefabID id = pickupable.KPrefabID;
                if (id == null || id.HasTag(GameTags.BaseMinion) || pickupable.Clearable == null
                    || !pickupable.Clearable.isClearable || !ShouldSweep(id.PrefabTag))
                {
                    continue;
                }
                pickupable.Clearable.MarkForClear();
                Prioritizable prioritizable = go.GetComponent<Prioritizable>();
                if (prioritizable != null)
                {
                    prioritizable.SetMasterPriority(priority);
                }
            }
        }

        // ---- Tool activation ----------------------------------------------------------------------

        private static void OnActivateTool_Postfix()
        {
            try
            {
                if (instance.Active)
                {
                    StartFilter();
                    ShowPanel();
                    ApplyTitle();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SweepByType.OnActivateTool", e);
            }
        }

        private static void OnDeactivateTool_Postfix()
        {
            try
            {
                HidePanel();
            }
            catch (Exception e)
            {
                Log.WarnOnce("SweepByType.OnDeactivateTool", e);
            }
        }

        private static void OnTick()
        {
            if (titleDirty)
            {
                if (recheckAll)
                {
                    RecheckAll();
                }
                ApplyTitle();
            }
            if (InPcHud && panel != null)
            {
                PlaceInPcHud(panel.rectTransform());
            }
        }

        // ---- The panel ----------------------------------------------------------------------------

        private static void ShowPanel()
        {
            if (!EnsurePanel())
            {
                return;
            }
            Place();
            panel.transform.SetAsLastSibling();
            // Enabling the copied screen rebuilds its rows through SetTarget (see EnsurePanel), and it
            // rebuilds them again on each discovery while it is shown.
            panel.SetActive(true);
            if (!tickerHooked)
            {
                Ticker.Update += onTick;
                tickerHooked = true;
            }
        }

        private static void HidePanel()
        {
            if (tickerHooked)
            {
                Ticker.Update -= onTick;
                tickerHooked = false;
            }
            if (panel == null || !panel.activeSelf)
            {
                return;
            }
            if (screen != null)
            {
                if (screen.inputField != null && !string.IsNullOrEmpty(screen.inputField.text))
                {
                    screen.inputField.text = "";
                }
                screen.SetIsEditing(false);
            }
            panel.SetActive(false);
        }

        /// <summary>Builds the panel once per colony (the tool menu, and with it the panel, is rebuilt on load).</summary>
        private static bool EnsurePanel()
        {
            ClearTool tool = ClearTool.Instance;
            if (panel != null && screen != null && ReferenceEquals(panelOwner, tool))
            {
                return true;
            }
            if (panel != null)
            {
                UnityEngine.Object.Destroy(panel);
            }
            panel = null;
            screen = null;
            panelOwner = null;

            TreeFilterableSideScreen prefab = FindSideScreenPrefab();
            ToolMenu toolMenu = ToolMenu.Instance;
            if (prefab == null || toolMenu == null || tool == null)
            {
                Log.Warn("SweepByType: the storage filter screen or the tool menu was not found; no filter panel");
                return false;
            }

            // Sit where the game shows the filter list of other tools, with the same scaling.
            GameObject nativeFilter = toolMenu.toolParameterMenu != null ? toolMenu.toolParameterMenu.content : null;
            Transform parent = nativeFilter != null ? nativeFilter.transform.parent : toolMenu.transform;

            var go = new GameObject("GravitasToolkitSweepFilter", typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);

            // The grey of the game's own tool filter beside it; the copied rows' dark text is lightened to match
            // (see Lighten).
            Image background = go.AddComponent<Image>();
            background.color = PanelColour;

            go.AddComponent<LayoutElement>().ignoreLayout = true;
            VerticalLayoutGroup layout = go.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(Padding, Padding, Padding, Padding);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            ContentSizeFitter fitter = go.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // A plain screen on the frame stops the mouse wheel zooming the camera while over the list.
            KScreen frame = go.AddComponent<KScreen>();
            frame.ConsumeMouseScroll = true;

            GameObject copy = Util.KInstantiateUI(prefab.gameObject, go, force_active: true);
            copy.name = "GravitasToolkitSweepFilterList";
            TreeFilterableSideScreen side = copy.GetComponent<TreeFilterableSideScreen>();
            LayoutElement size = copy.GetComponent<LayoutElement>();
            if (size == null)
            {
                size = copy.AddComponent<LayoutElement>();
            }
            size.minWidth = PanelWidth;
            size.preferredWidth = PanelWidth;

            // The panel exists before the screen's own setup runs; the redirects need it now.
            panel = go;
            screen = side;
            panelOwner = tool;
            ConfigureScreen(side);
            // Any non-null target: the screen's own OnCmpEnable and discovery handler then call SetTarget,
            // which the redirect turns into a rebuild from the sweep filter.
            side.target = go;

            frame.Activate();
            // Pushed on the screen stack so typing in the search box does not reach the game's hotkeys.
            side.Activate();
            go.SetActive(false);
            return true;
        }

        private static TreeFilterableSideScreen FindSideScreenPrefab()
        {
            DetailsScreen details = DetailsScreen.Instance;
            if (details == null || details.sideScreens == null)
            {
                return null;
            }
            foreach (DetailsScreen.SideScreenRef entry in details.sideScreens)
            {
                if (entry != null && entry.screenPrefab != null && entry.screenPrefab.GetType() == typeof(TreeFilterableSideScreen))
                {
                    return (TreeFilterableSideScreen)entry.screenPrefab;
                }
            }
            return null;
        }

        private static void ConfigureScreen(TreeFilterableSideScreen side)
        {
            if (side.contentMask != null)
            {
                LayoutElement mask = side.contentMask.GetComponent<LayoutElement>();
                if (mask != null)
                {
                    mask.minHeight = ListHeight;
                }
            }
            // Storage-only rows.
            SetActive(side.onlyallowTransportItemsRow, false);
            SetActive(side.onlyallowSpicedItemsRow, false);
            SetActive(side.specialItemsHeader, false);
            if (side.titlebar != null)
            {
                side.titlebar.SetActive(true);
                LocText title = side.titlebar.GetComponentInChildren<LocText>();
                if (title != null)
                {
                    title.key = "";
                    title.SetText(PanelTitle);
                }
            }
            if (side.allCheckBoxLabel != null)
            {
                side.allCheckBoxLabel.key = "";
                side.allCheckBoxLabel.SetText(AllItemsLabel);
            }
            // The list's ContentSizeFitter makes it as wide as its widest row would like (about 410 units in
            // game, against a 280-unit mask) and its pivot centres it, so its left edge, with the checkboxes,
            // was cut off. Stretch it to the mask's width instead, as the rows expect.
            if (side.rowGroup != null)
            {
                ContentSizeFitter fitter = side.rowGroup.GetComponent<ContentSizeFitter>();
                if (fitter != null)
                {
                    fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                }
                RectTransform list = side.rowGroup.rectTransform();
                list.anchorMin = new Vector2(0f, 1f);
                list.anchorMax = new Vector2(1f, 1f);
                list.pivot = new Vector2(0.5f, 1f);
                list.sizeDelta = new Vector2(0f, list.sizeDelta.y);
                list.anchoredPosition = new Vector2(0f, list.anchoredPosition.y);
            }
        }

        private static void SetActive(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active)
            {
                go.SetActive(active);
            }
        }

        /// <summary>Puts the panel's bottom right corner where the game's tool filter list has its own.</summary>
        private static void Place()
        {
            RectTransform rect = panel.rectTransform();
            rect.pivot = new Vector2(1f, 0f);
            ToolMenu toolMenu = ToolMenu.Instance;
            GameObject nativeFilter = toolMenu != null && toolMenu.toolParameterMenu != null ? toolMenu.toolParameterMenu.content : null;
            if (InPcHud && toolMenu != null)
            {
                // The PC interface shrinks the game's filter to nothing, with all that stands in it.
                rect.SetParent(toolMenu.transform, false);
                PlaceInPcHud(rect);
                return;
            }
            if (nativeFilter != null)
            {
                rect.SetParent(nativeFilter.transform.parent, false);
            }
            if (nativeFilter != null)
            {
                RectTransform nativeRect = nativeFilter.rectTransform();
                rect.anchorMin = nativeRect.anchorMin;
                rect.anchorMax = nativeRect.anchorMin;
                nativeRect.GetWorldCorners(corners);
                rect.position = corners[3];
            }
            else
            {
                rect.anchorMin = new Vector2(1f, 0f);
                rect.anchorMax = new Vector2(1f, 0f);
                rect.anchoredPosition = new Vector2(-8f, 160f);
            }
            ClearDeckCorner(rect);
        }

        private static bool InPcHud => PcHud.PcHud.Serves && PcHudLayer.Shown && PcHudLayer.Root != null;

        /// <summary>Taller than the game's filter list: beside the resources column, over the priority row.</summary>
        private static void PlaceInPcHud(RectTransform rect)
        {
            RectTransform pc = PcHudLayer.Root;
            Vector3 corner = pc.TransformPoint(pc.rect.xMin + PcLayout.ColumnLeft - PcLayout.Gap, pc.rect.yMax - PcLayout.RightStackTop + PcLayout.Gap, 0f);
            if ((rect.position - corner).sqrMagnitude > 0.01f)
            {
                rect.position = corner;
            }
        }

        /// <summary>
        /// On the Steam Deck's interface the corner buttons (and the tool's priority strip) sit under the game's filter
        /// place: the panel is lifted clear of both.
        /// </summary>
        private static void ClearDeckCorner(RectTransform rect)
        {
            float floor = SteamDeck.Hud.DeckTiles.TopOnScreen;
            if (floor <= 0f)
            {
                return;
            }
            PriorityScreen priority = ToolMenu.Instance != null ? ToolMenu.Instance.PriorityScreen : null;
            if (priority != null && priority.isActiveAndEnabled)
            {
                ((RectTransform)priority.transform).GetWorldCorners(corners);
                floor = Mathf.Max(floor, corners[1].y);
            }
            Canvas.ForceUpdateCanvases();
            rect.GetWorldCorners(corners);
            float bottom = corners[0].y;
            float scale = rect.lossyScale.y > 0f ? rect.lossyScale.y : 1f;
            float lift = floor + DeckClearance * scale - bottom;
            if (lift > 0f)
            {
                rect.position += new Vector3(0f, lift, 0f);
            }
        }

        /// <summary>The rows' names and the "All items" label in light text, for the dark body (the search box keeps its own).</summary>
        private static void Lighten(TreeFilterableSideScreen side)
        {
            Transform search = side.inputField != null ? side.inputField.transform : null;
            Transform title = side.titlebar != null ? side.titlebar.transform : null;
            foreach (LocText text in side.GetComponentsInChildren<LocText>(true))
            {
                Transform t = text.transform;
                if ((search == null || !t.IsChildOf(search)) && (title == null || !t.IsChildOf(title)))
                {
                    text.color = TextColour;
                }
            }
        }

        /// <summary>The storage screen's row building (SetTarget, CreateCategories, AddRow), fed from the sweep filter.</summary>
        private static void Rebuild()
        {
            TreeFilterableSideScreen side = screen;
            DiscoveredResources discovered = DiscoveredResources.Instance;
            if (side == null || discovered == null)
            {
                return;
            }
            side.rowPool.ClearAll();
            side.elementPool.ClearAll();
            side.tagRowMap.Clear();

            var comparer = new TagNameComparer();
            var categories = new List<Tag>();
            foreach (Tag category in Categories)
            {
                if (discovered.TryGetDiscoveredResourcesFromTag(category, out HashSet<Tag> items) && items.Count > 0)
                {
                    categories.Add(category);
                }
            }
            categories.Sort(comparer);

            var sorted = new List<Tag>();
            foreach (Tag category in categories)
            {
                if (side.tagRowMap.ContainsKey(category))
                {
                    continue;
                }
                sorted.Clear();
                sorted.AddRange(discovered.GetDiscoveredResourcesFromTag(category));
                sorted.Sort(comparer);
                var states = new Dictionary<Tag, bool>(sorted.Count);
                foreach (Tag item in sorted)
                {
                    states[item] = IsTicked(item);
                }

                TreeFilterableSideScreenRow row = side.rowPool.GetFreeElement(side.rowGroup, forceActive: true);
                row.Parent = side;
                // Every row counts for "All items": eggs, clothes and the like are swept like the rest.
                row.standardCommodity = true;
                side.tagRowMap.Add(category, row);
                row.SetElement(category, false, states);
                row.transform.SetAsLastSibling();
                if (row.checkBoxToggle != null)
                {
                    ToolTip tip = row.checkBoxToggle.GetComponent<ToolTip>();
                    if (tip != null)
                    {
                        tip.SetSimpleTooltip(string.Format(CategoryTooltipFormat, category.ProperNameStripLink()));
                    }
                }
                // Open only the categories that are partly ticked, so a narrowed choice is visible at a glance.
                row.SetArrowToggleState(row.GetState() == TreeFilterableSideScreenRow.State.Mixed);
            }
            Lighten(side);
            side.visualDirty = true;
            if (!side.InputFieldEmpty)
            {
                side.UpdateSearchFilter();
            }
            side.ToggleSearchConfiguration(!side.InputFieldEmpty);
        }

        // ---- Redirects for the copied screen -------------------------------------------------------

        private static bool IsOurs(TreeFilterableSideScreen side) => screen != null && ReferenceEquals(side, screen);

        private static bool IsTagAllowed_Prefix(TreeFilterableSideScreen __instance, Tag tag, ref bool __result)
        {
            if (!IsOurs(__instance))
            {
                return true;
            }
            __result = IsTicked(tag);
            return false;
        }

        private static bool GetElementTagAcceptedState_Prefix(TreeFilterableSideScreen __instance, Tag t, ref bool __result)
        {
            if (!IsOurs(__instance))
            {
                return true;
            }
            __result = IsTicked(t);
            return false;
        }

        private static bool AddTag_Prefix(TreeFilterableSideScreen __instance, Tag tag)
        {
            if (!IsOurs(__instance))
            {
                return true;
            }
            try
            {
                Tick(tag);
            }
            catch (Exception e)
            {
                Log.WarnOnce("SweepByType.AddTag", e);
            }
            return false;
        }

        private static bool RemoveTag_Prefix(TreeFilterableSideScreen __instance, Tag tag)
        {
            if (!IsOurs(__instance))
            {
                return true;
            }
            try
            {
                Untick(tag);
            }
            catch (Exception e)
            {
                Log.WarnOnce("SweepByType.RemoveTag", e);
            }
            return false;
        }

        private static bool RefreshNoElementsDiscovered_Prefix(TreeFilterableSideScreen __instance)
        {
            if (!IsOurs(__instance))
            {
                return true;
            }
            try
            {
                bool none = __instance.tagRowMap.Count == 0;
                __instance.noDiscoveredTagsLabel.SetText(none ? (string)UI.UISIDESCREENS.TREEFILTERABLESIDESCREEN.NO_DISCOVERED_ELEMENTS : "");
                __instance.noDiscoveredTagsContainer.SetActive(none);
                __instance.configurationRowsContainer.SetActive(!none);
            }
            catch (Exception e)
            {
                Log.WarnOnce("SweepByType.RefreshNoElementsDiscovered", e);
            }
            return false;
        }

        private static bool SetTarget_Prefix(TreeFilterableSideScreen __instance)
        {
            if (!IsOurs(__instance))
            {
                return true;
            }
            try
            {
                Rebuild();
            }
            catch (Exception e)
            {
                Log.WarnOnce("SweepByType.SetTarget", e);
            }
            return false;
        }

        private static void OnSpawn_Postfix(TreeFilterableSideScreen __instance)
        {
            if (!IsOurs(__instance))
            {
                return;
            }
            try
            {
                // OnSpawn writes the storage wording into this tooltip.
                ToolTip tip = __instance.allCheckBox.transform.parent.parent.GetComponent<ToolTip>();
                if (tip != null)
                {
                    tip.SetSimpleTooltip(AllItemsTooltip);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SweepByType.OnSpawn", e);
            }
        }

        // ---- Hover card ---------------------------------------------------------------------------

        /// <summary>Names the filter in the tool's hover card title, as the Harvest tool does with its own.</summary>
        private static void ApplyTitle()
        {
            titleDirty = false;
            ClearTool tool = ClearTool.Instance;
            HoverTextConfiguration hover = tool != null ? tool.hoverTextConfiguration : null;
            if (hover == null)
            {
                return;
            }
            if (!ReferenceEquals(hover, titleOwner))
            {
                titleOwner = hover;
                originalTitle = hover.ToolName;
            }
            if (originalTitle == null)
            {
                return;
            }
            if (!instance.Active || sweepAll)
            {
                hover.ToolName = originalTitle;
                return;
            }
            hover.ToolName = string.Format(UI.TOOLS.CAPITALS,
                originalTitle + string.Format(UI.TOOLS.FILTER_HOVERCARD_HEADER, Summary()));
        }

        /// <summary>A whole ticked category by its name, otherwise the ticked items, or a count when there are many.</summary>
        private static string Summary()
        {
            DiscoveredResources discovered = DiscoveredResources.Instance;
            if (discovered == null)
            {
                return NothingSelected;
            }
            var names = new List<string>();
            int kinds = 0;
            foreach (Tag category in Categories)
            {
                if (!discovered.TryGetDiscoveredResourcesFromTag(category, out HashSet<Tag> items) || items.Count == 0)
                {
                    continue;
                }
                int ticked = 0;
                foreach (Tag item in items)
                {
                    if (IsTicked(item))
                    {
                        ticked++;
                    }
                }
                if (ticked == 0)
                {
                    continue;
                }
                if (ticked == items.Count)
                {
                    kinds++;
                    names.Add(category.ProperNameStripLink());
                    continue;
                }
                foreach (Tag item in items)
                {
                    if (IsTicked(item))
                    {
                        kinds++;
                        names.Add(item.ProperNameStripLink());
                    }
                }
            }
            if (kinds == 0)
            {
                return NothingSelected;
            }
            if (kinds > MaxNamesInTitle)
            {
                return string.Format(MoreKindsFormat, kinds);
            }
            var text = new StringBuilder();
            for (int i = 0; i < names.Count; i++)
            {
                if (i > 0)
                {
                    text.Append(", ");
                }
                text.Append(names[i]);
            }
            return text.ToString();
        }
    }
}
