using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.SteamDeck.Hud
{
    /// <summary>
    /// The colony panel (R5 tap, or touch the column), in place of the column: the asteroids in the world selector's
    /// order (left and right, L1 and R1 preview one without moving the camera; A goes there), the places of this asteroid
    /// (the Printing Pod and the camera bookmarks stored on it; Y stores the camera), its diagnostics, the ones in trouble
    /// first (A opens a diagnostic's criteria), and its pins in the order pinned (Y unpins; A opens one held on several
    /// asteroids). Two sub-pages: every diagnostic, those needing attention first with what is wrong, the fine ones quiet,
    /// the never visible ones folded (A opens the criteria, Y changes the display setting); and every discovered resource
    /// (Y pins).
    /// </summary>
    internal sealed class DeckColonyPanel : IDeckMode
    {
        private const float PanelWidth = 384f;
        private const float MaxHeight = 570f;
        private const int MaxPinLines = 4;
        private const int Bookmarks = 10;

        private enum Page { Main, Diagnostics, Resources }

        private static DeckColonyPanel open;

        private readonly DeckListPanel panel;
        private Page page = Page.Main;
        private int world;
        private string openDiagnostic;
        /// <summary>The Diagnostics page shows the never visible diagnostics, not only their count.</summary>
        private bool showHidden;
        /// <summary>The All resources page shows only resources whose name holds this (empty: all).</summary>
        private string search = string.Empty;
        /// <summary>The places cell lit after a store (a bookmark slot, or -1 for the + cell), until <see cref="flashUntil"/>.</summary>
        private int flashSlot = -2;
        private float flashUntil;
        /// <summary>A short line shown in the header's second line instead of the usual one, until <see cref="noticeUntil"/>.</summary>
        private string notice;
        private float noticeUntil;
        private Tag openPin = Tag.Invalid;
        private float nextRefresh;
        private readonly Dictionary<Tag, ResourceTracker> trackers = new Dictionary<Tag, ResourceTracker>();
        private readonly List<int> worlds = new List<int>();

        public static bool IsOpen => open != null && DeckInput.Mode == open;

        public static void Open()
        {
            if (IsOpen || !DeckHud.Shown || ModalScreens.AnyShown())
            {
                return;
            }
            DeckInput.Open(new DeckColonyPanel());
        }

        public static void Toggle()
        {
            if (IsOpen)
            {
                DeckInput.Open(null);
            }
            else
            {
                Open();
            }
        }

        public static void Forget()
        {
            open = null;
        }

        private DeckColonyPanel()
        {
            open = this;
            world = ClusterManager.Instance.activeWorldId;
            panel = new DeckListPanel(DeckHud.Root, "ColonyPanel", 6f, 46f, PanelWidth, MaxHeight, OnTap);
            Refresh(true);
        }

        private void OnTap(int index, int cell)
        {
            panel.TapFocusThenAct(index, cell);
        }

        private static bool Previewing(int id) => ClusterManager.Instance != null && id != ClusterManager.Instance.activeWorldId;

        // ---- Rows ----

        private void Refresh(bool first)
        {
            WorldContainer container = ClusterManager.Instance.GetWorld(world);
            if (container == null)
            {
                world = ClusterManager.Instance.activeWorldId;
                container = ClusterManager.Instance.activeWorld;
            }
            Header(container);
            List<PanelRow> rows = new List<PanelRow>();
            int focus = panel.Focus;
            switch (page)
            {
                case Page.Main:
                    int opening = MainRows(container, rows);
                    if (first)
                    {
                        focus = opening;
                    }
                    break;
                case Page.Diagnostics:
                    DiagnosticRows(container, rows);
                    break;
                case Page.Resources:
                    ResourceRows(container, rows);
                    break;
            }
            // Keep the focus on the same diagnostic when the rows come back in another order.
            string key = !first ? panel.Focused?.Key : null;
            if (key != null)
            {
                int same = rows.FindIndex(row => row.Key == key);
                if (same >= 0)
                {
                    focus = same;
                }
            }
            // Keep the cells' focus across a rebuild.
            if (!first && focus >= 0 && focus < panel.Rows.Count && focus < rows.Count && rows[focus].Kind == PanelRow.Kinds.Cells
                && panel.Rows[focus].Kind == PanelRow.Kinds.Cells && rows[focus].Cells != null)
            {
                rows[focus].CellFocus = Mathf.Min(panel.Rows[focus].CellFocus, rows[focus].Cells.Count - 1);
            }
            if (!first && page == Page.Main && rows.Count > 0 && panel.Rows.Count > 0 && panel.Rows[0].Kind == PanelRow.Kinds.Cells)
            {
                rows[0].CellFocus = StripIndex(world);
            }
            panel.SetRows(rows, focus);
        }

        private void Header(WorldContainer container)
        {
            ClusterGridEntity entity = container.GetComponent<ClusterGridEntity>();
            Sprite icon = entity != null ? entity.GetUISprite() : null;
            bool preview = page == Page.Main && Previewing(world);
            panel.SetPreview(preview, page != Page.Main);
            bool noticed = notice != null && Time.unscaledTime < noticeUntil;
            if (page == Page.Resources)
            {
                panel.SetHeader(icon, DeckText.ALL_RESOURCES, container.GetProperName());
                return;
            }
            if (page == Page.Diagnostics)
            {
                int trouble = 0;
                foreach (ColonyDiagnostic d in Diagnostics(container, false))
                {
                    if (Setting(container, d) != ColonyDiagnosticUtility.DisplaySetting.Never && InTrouble(container, d))
                    {
                        trouble++;
                    }
                }
                string count = trouble == 0 ? (string)DeckText.ALL_FINE : trouble == 1 ? (string)DeckText.ATTENTION_ONE : string.Format(DeckText.ATTENTION_COUNT, trouble);
                panel.SetHeader(icon, DeckText.DIAGNOSTICS, noticed ? notice : container.GetProperName() + " · " + count);
                return;
            }
            int duplicants = Components.LiveMinionIdentities.GetWorldItems(world).Count;
            string sub = duplicants == 1 ? (string)DeckText.ONE_DUPLICANT : string.Format(DeckText.DUPLICANTS, duplicants);
            if (preview)
            {
                sub += " · " + string.Format(DeckText.CAMERA_ON, ClusterManager.Instance.activeWorld.GetProperName());
            }
            else
            {
                ColonyDiagnostic warning = FirstWarning(container);
                if (warning != null)
                {
                    sub += " · ● " + DeckColumn.Name(warning);
                }
            }
            if (noticed)
            {
                sub = notice;
            }
            panel.SetHeader(icon, container.GetProperName(), sub);
        }

        /// <summary>Builds the main page; returns the opening focus (the first warning, else the Printing Pod).</summary>
        private int MainRows(WorldContainer container, List<PanelRow> rows)
        {
            rows.Add(StripRow());
            rows.Add(PlacesRow(container));
            int opening = 1;
            ColonyDiagnosticUtility utility = ColonyDiagnosticUtility.Instance;
            List<ColonyDiagnostic> shown = Diagnostics(container, true);
            ByUrgency(shown);
            if (shown.Count > 0)
            {
                rows.Add(new PanelRow { Kind = PanelRow.Kinds.Section, Name = DeckText.DIAGNOSTICS });
                foreach (ColonyDiagnostic d in shown)
                {
                    bool warns = DeckColumn.Warns(d);
                    if (warns && opening == 1)
                    {
                        opening = rows.Count;
                    }
                    bool isOpen = d.id == openDiagnostic;
                    string id = d.id;
                    rows.Add(new PanelRow
                    {
                        Icon = !string.IsNullOrEmpty(d.icon) ? Assets.GetSprite(d.icon) : null,
                        IconTint = new Color(1f, 1f, 1f, 0.9f),
                        Key = id,
                        Bar = warns ? Severity(d) : Color.clear,
                        Name = DeckColumn.Name(d),
                        Sub = warns ? DeckColumn.Message(d.LatestResult.Message) : string.Empty,
                        SubColour = DeckLook.Soft,
                        Value = Previewing(world) ? string.Empty : DeckColumn.Value(d),
                        Chevron = true,
                        Open = isOpen,
                        OnA = () => ToggleCriteria(id),
                    });
                    if (isOpen)
                    {
                        CriteriaRows(utility, d, rows);
                    }
                }
            }
            rows.Add(new PanelRow
            {
                Name = string.Format(DeckText.SEE_ALL_COUNT, Diagnostics(container, false).Count),
                Height = 40f,
                OnA = () => OpenPage(Page.Diagnostics),
            });
            rows[rows.Count - 1].ValueColour = DeckLook.Grey;
            PinRows(container, rows);
            return opening;
        }

        private PanelRow StripRow()
        {
            worlds.Clear();
            WorldSelector selector = WorldSelector.Instance;
            if (selector != null && selector.worldRows != null)
            {
                List<KeyValuePair<int, MultiToggle>> ordered = new List<KeyValuePair<int, MultiToggle>>();
                foreach (KeyValuePair<int, MultiToggle> pair in selector.worldRows)
                {
                    if (pair.Value != null && pair.Value.gameObject.activeSelf)
                    {
                        ordered.Add(pair);
                    }
                }
                ordered.Sort((a, b) => a.Value.transform.GetSiblingIndex().CompareTo(b.Value.transform.GetSiblingIndex()));
                foreach (KeyValuePair<int, MultiToggle> pair in ordered)
                {
                    worlds.Add(pair.Key);
                }
            }
            if (worlds.Count == 0)
            {
                worlds.Add(ClusterManager.Instance.activeWorldId);
            }
            List<PanelCell> cells = new List<PanelCell>(worlds.Count);
            foreach (int id in worlds)
            {
                WorldContainer w = ClusterManager.Instance.GetWorld(id);
                ClusterGridEntity entity = w != null ? w.GetComponent<ClusterGridEntity>() : null;
                int target = id;
                cells.Add(new PanelCell
                {
                    Icon = entity != null ? entity.GetUISprite() : null,
                    Current = id == ClusterManager.Instance.activeWorldId,
                    Underline = id == world && Previewing(id),
                    Dot = w != null && FirstWarning(w) != null,
                    OnA = () => GoTo(target),
                });
            }
            return new PanelRow { Kind = PanelRow.Kinds.Cells, Height = 48f, Cells = cells, CellFocus = StripIndex(world) };
        }

        private int StripIndex(int id)
        {
            int index = worlds.IndexOf(id);
            return index >= 0 ? index : 0;
        }

        private PanelRow PlacesRow(WorldContainer container)
        {
            List<PanelCell> cells = new List<PanelCell>();
            foreach (Telepad pad in Components.Telepads.Items)
            {
                if (pad != null && pad.gameObject.GetMyWorldId() == container.id)
                {
                    Vector3 at = pad.transform.GetPosition();
                    Tuple<Sprite, Color> icon = Def.GetUISprite(pad.gameObject);
                    cells.Add(new PanelCell { Icon = icon?.first, OnA = () => Look(container.id, at, 0f) });
                    break;
                }
            }
            UserNavigation navigation = SaveGame.Instance != null ? SaveGame.Instance.GetComponent<UserNavigation>() : null;
            bool full = true;
            if (navigation != null)
            {
                for (int slot = 0; slot < Bookmarks && slot < navigation.hotkeyNavPoints.Count; slot++)
                {
                    UserNavigation.NavPoint point = navigation.hotkeyNavPoints[slot];
                    if (!point.IsValid())
                    {
                        full = false;
                        continue;
                    }
                    int cell = Grid.PosToCell(point.pos);
                    if (!Grid.IsValidCell(cell) || Grid.WorldIdx[cell] != container.id)
                    {
                        continue;
                    }
                    int index = slot;
                    cells.Add(new PanelCell
                    {
                        Text = ((slot + 1) % 10).ToString(),
                        Flash = Flashing(slot),
                        OnA = () => Look(container.id, point.pos, point.orthoSize),
                        OnY = () => Store(index),
                    });
                }
            }
            cells.Add(new PanelCell
            {
                Text = full ? "<alpha=#59>+" : "+",
                Flash = Flashing(-1),
                OnA = () => StoreFirstFree(),
                OnY = () => StoreFirstFree(),
            });
            return new PanelRow { Kind = PanelRow.Kinds.Cells, Height = 49f, Cells = cells, FocusGlyph = global::Action.BuildingCancel };
        }

        private static void CriteriaRows(ColonyDiagnosticUtility utility, ColonyDiagnostic d, List<PanelRow> rows)
        {
            foreach (DiagnosticCriterion criterion in d.GetCriteria())
            {
                if (utility != null && !utility.IsCriteriaEnabled(d.worldID, d.id, criterion.id))
                {
                    continue;
                }
                ColonyDiagnostic.DiagnosticResult result = criterion.Evaluate();
                bool fails = result.opinion < ColonyDiagnostic.DiagnosticResult.Opinion.Normal
                    && result.opinion != ColonyDiagnostic.DiagnosticResult.Opinion.Unset;
                GameObject target = result.clickThroughTarget?.second;
                Vector3 at = result.clickThroughTarget != null ? result.clickThroughTarget.first : Vector3.zero;
                rows.Add(new PanelRow
                {
                    Indent = 44f,
                    Name = UiText.Plain(criterion.name),
                    Sub = DeckColumn.Message(result.Message),
                    SubColour = fails ? DeckLook.Amber : DeckLook.Grey,
                    Bar = new Color(1f, 1f, 1f, 0.12f),
                    FocusGlyph = fails && target != null ? global::Action.MouseLeft : global::Action.NumActions,
                    OnA = fails && target != null ? () => Jump(target, at) : (System.Action)null,
                });
            }
        }

        private void PinRows(WorldContainer container, List<PanelRow> rows)
        {
            WorldInventory inventory = container.worldInventory;
            if (inventory == null)
            {
                return;
            }
            rows.Add(new PanelRow { Kind = PanelRow.Kinds.Section, Name = DeckText.PINNED });
            foreach (Tag tag in inventory.pinnedResources)
            {
                List<KeyValuePair<int, float>> holders = Holders(tag);
                bool several = holders.Count > 1;
                bool isOpen = several && tag == openPin;
                float amount = inventory.GetAmount(tag, false);
                Tag pinned = tag;
                PanelRow row = ResourceRow(container.id, tag, amount);
                row.Sub = holders.Count == 1 && holders[0].Key != container.id
                    ? string.Format(DeckText.ONLY_ON, ClusterManager.Instance.GetWorld(holders[0].Key).GetProperName()) : string.Empty;
                row.Chevron = several;
                row.Open = isOpen;
                row.FocusGlyph = global::Action.BuildingCancel;
                row.OnA = several ? () => TogglePin(pinned) : (System.Action)null;
                row.OnY = () => Unpin(pinned);
                rows.Add(row);
                if (isOpen)
                {
                    PinLines(tag, holders, rows);
                }
            }
            rows.Add(new PanelRow
            {
                Name = string.Format(DeckText.SEE_ALL_COUNT, DiscoveredResources.Instance != null ? DiscoveredResources.Instance.GetDiscovered().Count : 0),
                Height = 40f,
                OnA = () => OpenPage(Page.Resources),
            });
        }

        private void PinLines(Tag tag, List<KeyValuePair<int, float>> holders, List<PanelRow> rows)
        {
            int shown = holders.Count > MaxPinLines ? MaxPinLines - 1 : holders.Count;
            for (int i = 0; i < shown; i++)
            {
                WorldContainer w = ClusterManager.Instance.GetWorld(holders[i].Key);
                ClusterGridEntity entity = w.GetComponent<ClusterGridEntity>();
                DeckColumn.Amount(tag, Assets.TryGetPrefab(tag), holders[i].Value, out string number, out string unit);
                int target = w.id;
                rows.Add(new PanelRow
                {
                    Indent = 32f,
                    Height = 40f,
                    Icon = entity != null ? entity.GetUISprite() : null,
                    Name = w.GetProperName(),
                    Value = number + " " + unit,
                    FocusGlyph = global::Action.MouseLeft,
                    OnA = () =>
                    {
                        DeckInput.Open(null);
                        if (target != ClusterManager.Instance.activeWorldId)
                        {
                            CameraController.Instance.ActiveWorldStarWipe(target);
                        }
                    },
                });
            }
            if (holders.Count > shown)
            {
                rows.Add(new PanelRow { Kind = PanelRow.Kinds.Section, Indent = 32f, Name = string.Format(DeckText.MORE_WORLDS, holders.Count - shown) });
            }
        }

        private PanelRow ResourceRow(int worldId, Tag tag, float amount)
        {
            Tuple<Sprite, Color> icon = Def.GetUISprite(tag);
            DeckColumn.Amount(tag, Assets.TryGetPrefab(tag), amount, out string number, out string unit);
            Color zero = new Color(DeckLook.Grey.r, DeckLook.Grey.g, DeckLook.Grey.b, 0.6f);
            PanelRow row = new PanelRow
            {
                Icon = icon?.first,
                IconTint = icon != null ? icon.second : Color.white,
                Name = tag.ProperNameStripLink(),
                Value = number + " " + unit,
                ValueColour = amount > 0f ? Color.white : zero,
            };
            float delta = Tracker(worldId, tag) is ResourceTracker tracker ? tracker.GetDelta(600f) : 0f;
            if (delta < 0f && amount > 0f)
            {
                float cycles = amount / -delta;
                row.Right = "▼ " + GameUtil.GetFormattedInt(Mathf.Floor(cycles)) + " " + (string)DeckText.CYCLES_SHORT;
                row.RightColour = cycles < 5f ? DeckLook.Red : cycles < 20f ? DeckLook.Amber : DeckLook.Grey;
            }
            else if (delta > 0f)
            {
                row.Right = "▲";
            }
            return row;
        }

        private ResourceTracker Tracker(int worldId, Tag tag)
        {
            if (!trackers.TryGetValue(tag, out ResourceTracker tracker))
            {
                tracker = TrackerTool.Instance != null ? TrackerTool.Instance.GetResourceStatistic(worldId, tag) : null;
                trackers[tag] = tracker;
            }
            return tracker;
        }

        /// <summary>The asteroids holding any <paramref name="tag"/>, most first.</summary>
        private static List<KeyValuePair<int, float>> Holders(Tag tag)
        {
            List<KeyValuePair<int, float>> holders = new List<KeyValuePair<int, float>>();
            foreach (WorldContainer w in ClusterManager.Instance.WorldContainers)
            {
                if (w != null && w.IsDiscovered && w.worldInventory != null)
                {
                    float amount = w.worldInventory.GetAmount(tag, false);
                    if (amount > 0f)
                    {
                        holders.Add(new KeyValuePair<int, float>(w.id, amount));
                    }
                }
            }
            holders.Sort((a, b) => b.Value.CompareTo(a.Value));
            return holders;
        }

        // ---- Sub-pages ----

        private void DiagnosticRows(WorldContainer container, List<PanelRow> rows)
        {
            ColonyDiagnosticUtility utility = ColonyDiagnosticUtility.Instance;
            List<ColonyDiagnostic> all = Diagnostics(container, false);
            if (all.Count == 0)
            {
                return;
            }
            // Diagnostics() lists only diagnostics with a display setting on this asteroid.
            Dictionary<string, ColonyDiagnosticUtility.DisplaySetting> settings = utility.diagnosticDisplaySettings[container.id];
            ByUrgency(all);
            List<ColonyDiagnostic> trouble = new List<ColonyDiagnostic>();
            List<ColonyDiagnostic> fine = new List<ColonyDiagnostic>();
            List<ColonyDiagnostic> hidden = new List<ColonyDiagnostic>();
            foreach (ColonyDiagnostic d in all)
            {
                (settings[d.id] == ColonyDiagnosticUtility.DisplaySetting.Never ? hidden : InTrouble(container, d) ? trouble : fine).Add(d);
            }
            if (trouble.Count > 0)
            {
                rows.Add(new PanelRow { Kind = PanelRow.Kinds.Section, Name = DeckText.NEEDS_ATTENTION });
                AddDiagnosticRows(utility, container, trouble, settings, rows, true);
            }
            if (fine.Count > 0)
            {
                rows.Add(new PanelRow { Kind = PanelRow.Kinds.Section, Name = DeckText.FINE });
                AddDiagnosticRows(utility, container, fine, settings, rows, false);
            }
            if (hidden.Count > 0)
            {
                rows.Add(new PanelRow
                {
                    Key = HiddenKey,
                    Name = string.Format(DeckText.HIDDEN_COUNT, hidden.Count),
                    NameColour = DeckLook.Grey4,
                    Height = 40f,
                    Chevron = true,
                    Open = showHidden,
                    OnA = () =>
                    {
                        showHidden = !showHidden;
                        Refresh(false);
                    },
                });
                if (showHidden)
                {
                    AddDiagnosticRows(utility, container, hidden, settings, rows, false);
                }
            }
        }

        private const string HiddenKey = "#hidden";

        /// <summary>
        /// One row per diagnostic: in trouble, the game's message under the name and the value in its severity colour; else
        /// quiet grey, the display setting shown while focused. A opens the criteria, Y changes the display setting.
        /// </summary>
        private void AddDiagnosticRows(ColonyDiagnosticUtility utility, WorldContainer container, List<ColonyDiagnostic> list,
            Dictionary<string, ColonyDiagnosticUtility.DisplaySetting> settings, List<PanelRow> rows, bool trouble)
        {
            int worldId = container.id;
            foreach (ColonyDiagnostic d in list)
            {
                string id = d.id;
                bool never = settings[id] == ColonyDiagnosticUtility.DisplaySetting.Never;
                Color quiet = never ? DeckLook.Grey4 : DeckLook.Grey;
                bool isOpen = id == openDiagnostic;
                rows.Add(new PanelRow
                {
                    Key = id,
                    Icon = !string.IsNullOrEmpty(d.icon) ? Assets.GetSprite(d.icon) : null,
                    IconTint = new Color(1f, 1f, 1f, trouble ? 0.9f : 0.5f),
                    Dot = never && InTrouble(container, d),
                    Bar = trouble ? Severity(d) : Color.clear,
                    Name = DeckColumn.Name(d),
                    NameColour = trouble ? Color.white : quiet,
                    Sub = trouble ? DeckColumn.Message(d.LatestResult.Message) : string.Empty,
                    SubColour = DeckLook.Soft,
                    FocusSub = SettingText(settings[id]),
                    Value = DeckColumn.Value(d),
                    ValueColour = trouble ? Severity(d) : quiet,
                    Height = trouble ? 44f : 40f,
                    Chevron = true,
                    Open = isOpen,
                    FocusGlyph = global::Action.BuildingCancel,
                    OnA = () => ToggleCriteria(id),
                    OnY = () => CycleSetting(worldId, id),
                });
                if (isOpen)
                {
                    CriteriaRows(utility, d, rows);
                }
            }
        }

        private static string SettingText(ColonyDiagnosticUtility.DisplaySetting setting)
        {
            return setting == ColonyDiagnosticUtility.DisplaySetting.Always ? (string)DeckText.ALWAYS_VISIBLE
                : setting == ColonyDiagnosticUtility.DisplaySetting.AlertOnly ? (string)DeckText.ALERT_ONLY : (string)DeckText.NEVER_VISIBLE;
        }

        private void ResourceRows(WorldContainer container, List<PanelRow> rows)
        {
            DiscoveredResources discovered = DiscoveredResources.Instance;
            WorldInventory inventory = container.worldInventory;
            if (discovered == null || inventory == null)
            {
                return;
            }
            List<Tag> categories = new List<Tag>();
            categories.AddRange(GameTags.MaterialCategories);
            categories.AddRange(GameTags.CalorieCategories);
            categories.AddRange(GameTags.UnitCategories);
            categories.Sort((a, b) => string.CompareOrdinal(a.ProperNameStripLink(), b.ProperNameStripLink()));
            rows.Add(SearchRow());
            HashSet<Tag> seen = new HashSet<Tag>();
            List<KeyValuePair<Tag, float>> items = new List<KeyValuePair<Tag, float>>();
            foreach (Tag category in categories)
            {
                if (!seen.Add(category) || !discovered.TryGetDiscoveredResourcesFromTag(category, out HashSet<Tag> resources) || resources.Count == 0)
                {
                    continue;
                }
                items.Clear();
                foreach (Tag tag in resources)
                {
                    if (search.Length == 0 || tag.ProperNameStripLink().IndexOf(search, System.StringComparison.CurrentCultureIgnoreCase) >= 0)
                    {
                        items.Add(new KeyValuePair<Tag, float>(tag, inventory.GetAmount(tag, false)));
                    }
                }
                if (items.Count == 0)
                {
                    continue;
                }
                items.Sort((a, b) => b.Value.CompareTo(a.Value));
                rows.Add(new PanelRow { Kind = PanelRow.Kinds.Section, Name = category.ProperNameStripLink() });
                foreach (KeyValuePair<Tag, float> item in items)
                {
                    Tag tag = item.Key;
                    PanelRow row = ResourceRow(container.id, tag, item.Value);
                    bool pinned = inventory.pinnedResources.Contains(tag);
                    row.Right = pinned ? "★" : string.Empty;
                    row.RightColour = UiPalette.Hex(0xf4e6c0);
                    row.FocusGlyph = global::Action.BuildingCancel;
                    row.OnY = () => TogglePinned(inventory, tag);
                    row.OnA = item.Value > 0f ? () => GoToLargest(inventory, tag) : (System.Action)null;
                    rows.Add(row);
                }
            }
        }

        /// <summary>The All resources page's first row: A types a filter on Steam's keyboard, Y clears it.</summary>
        private PanelRow SearchRow()
        {
            bool filtered = search.Length > 0;
            return new PanelRow
            {
                Icon = UiGlyphs.Search,
                IconTint = DeckLook.Soft,
                Name = filtered ? search : (string)DeckText.SEARCH,
                Sub = filtered ? (string)DeckText.SEARCH_CLEAR : (string)DeckText.SEARCH_TYPE,
                SubColour = DeckLook.Grey3,
                FocusGlyph = filtered ? global::Action.BuildingCancel : global::Action.NumActions,
                OnA = () =>
                {
                    if (!DeckKeyboard.Ask(DeckText.SEARCH, search, text =>
                    {
                        search = text.Trim();
                        if (DeckInput.Mode == this)
                        {
                            Refresh(true);
                        }
                    }))
                    {
                        DeckWheels.PlaySound("Negative");
                    }
                },
                OnY = filtered ? () =>
                {
                    search = string.Empty;
                    Refresh(true);
                } : (System.Action)null,
            };
        }

        // ---- Data ----

        /// <summary>The asteroid's diagnostics: the ones the game shows now (<paramref name="visibleOnly"/>), or all of them.</summary>
        private static List<ColonyDiagnostic> Diagnostics(WorldContainer container, bool visibleOnly)
        {
            List<ColonyDiagnostic> list = new List<ColonyDiagnostic>();
            ColonyDiagnosticUtility utility = ColonyDiagnosticUtility.Instance;
            if (utility == null || !utility.worldDiagnostics.TryGetValue(container.id, out List<ColonyDiagnostic> all))
            {
                return list;
            }
            bool inhabited = Components.LiveMinionIdentities.GetWorldItems(container.id).Count > 0;
            foreach (ColonyDiagnostic d in all)
            {
                if (d is WorkTimeDiagnostic || d is ChoreGroupDiagnostic || utility.IsDiagnosticTutorialDisabled(d.id))
                {
                    continue;
                }
                if (!utility.diagnosticDisplaySettings.TryGetValue(container.id, out Dictionary<string, ColonyDiagnosticUtility.DisplaySetting> settings)
                    || !settings.ContainsKey(d.id))
                {
                    continue;
                }
                if (visibleOnly && (!inhabited && DeckColumn.ForDuplicants(d) || !DeckColumn.Visible(utility, container.id, d)))
                {
                    continue;
                }
                list.Add(d);
            }
            return list;
        }

        private static ColonyDiagnostic FirstWarning(WorldContainer container)
        {
            foreach (ColonyDiagnostic d in Diagnostics(container, true))
            {
                if (DeckColumn.Warns(d))
                {
                    return d;
                }
            }
            return null;
        }

        /// <summary>Its display setting (listed diagnostics always have one).</summary>
        private static ColonyDiagnosticUtility.DisplaySetting Setting(WorldContainer container, ColonyDiagnostic d)
        {
            return ColonyDiagnosticUtility.Instance.diagnosticDisplaySettings[container.id][d.id];
        }

        /// <summary>It warns, and means something here (no Duplicant diagnostic on an empty asteroid).</summary>
        private static bool InTrouble(WorldContainer container, ColonyDiagnostic d)
        {
            return DeckColumn.Warns(d) && (!DeckColumn.ForDuplicants(d) || Components.LiveMinionIdentities.GetWorldItems(container.id).Count > 0);
        }

        /// <summary>The game's most severe opinions first; equal ones keep the game's order.</summary>
        private static void ByUrgency(List<ColonyDiagnostic> list)
        {
            List<ColonyDiagnostic> order = new List<ColonyDiagnostic>(list);
            list.Sort((a, b) =>
            {
                int c = Urgency(a).CompareTo(Urgency(b));
                return c != 0 ? c : order.IndexOf(a).CompareTo(order.IndexOf(b));
            });
        }

        private static int Urgency(ColonyDiagnostic d) => DeckColumn.Warns(d) ? (int)d.LatestResult.opinion : int.MaxValue;

        /// <summary>Red for the game's warnings and worse, amber for a concern, grey for a suggestion.</summary>
        private static Color Severity(ColonyDiagnostic d)
        {
            ColonyDiagnostic.DiagnosticResult.Opinion opinion = d.LatestResult.opinion;
            return opinion <= ColonyDiagnostic.DiagnosticResult.Opinion.Warning ? DeckLook.Red
                : opinion == ColonyDiagnostic.DiagnosticResult.Opinion.Concern ? DeckLook.Amber : DeckLook.Grey4;
        }

        // ---- Actions ----

        private void Preview(int id)
        {
            if (id == world)
            {
                return;
            }
            world = id;
            openDiagnostic = null;
            openPin = Tag.Invalid;
            trackers.Clear();
            Refresh(false);
        }

        private void StepWorld(int direction)
        {
            if (worlds.Count < 2)
            {
                DeckHaptics.Firm();
                return;
            }
            int index = (StripIndex(world) + direction + worlds.Count) % worlds.Count;
            DeckWheels.PlaySound("HUD_Mouseover");
            Preview(worlds[index]);
        }

        /// <summary>Star wipe to the asteroid; the panel stays, now on it.</summary>
        private void GoTo(int id)
        {
            if (id != ClusterManager.Instance.activeWorldId)
            {
                CameraController.Instance.ActiveWorldStarWipe(id);
            }
            world = id;
            Refresh(false);
        }

        /// <summary>Camera to a place (switching asteroid when needed); <paramref name="ortho"/> 0 keeps the zoom.</summary>
        private static void Look(int id, Vector3 at, float ortho)
        {
            CameraController camera = CameraController.Instance;
            float size = ortho > 0f ? ortho : camera.targetOrthographicSize;
            if (id != ClusterManager.Instance.activeWorldId)
            {
                camera.ActiveWorldStarWipe(id, at, size);
            }
            else
            {
                camera.SetTargetPos(at, size, true);
            }
        }

        private void Store(int slot)
        {
            UserNavigation navigation = SaveGame.Instance != null ? SaveGame.Instance.GetComponent<UserNavigation>() : null;
            if (navigation == null)
            {
                return;
            }
            Camera camera = CameraController.Instance.baseCamera;
            navigation.SetHotkeyNavPoint(global::Action.SetUserNav1 + slot, camera.transform.GetPosition(), camera.orthographicSize);
            DeckHaptics.Tick();
            Flash(slot);
        }

        private const float FlashSeconds = 0.5f;
        private const float NoticeSeconds = 2f;

        private bool Flashing(int slot) => flashSlot == slot && Time.unscaledTime < flashUntil;

        private void Flash(int slot)
        {
            flashSlot = slot;
            flashUntil = Time.unscaledTime + FlashSeconds;
            Refresh(false);
        }

        private void StoreFirstFree()
        {
            UserNavigation navigation = SaveGame.Instance != null ? SaveGame.Instance.GetComponent<UserNavigation>() : null;
            if (navigation == null)
            {
                return;
            }
            for (int slot = 0; slot < Bookmarks && slot < navigation.hotkeyNavPoints.Count; slot++)
            {
                if (!navigation.hotkeyNavPoints[slot].IsValid())
                {
                    Store(slot);
                    Flash(-1);
                    return;
                }
            }
            DeckWheels.PlaySound("Negative");
            DeckHaptics.Firm();
            notice = DeckText.BOOKMARKS_FULL;
            noticeUntil = Time.unscaledTime + NoticeSeconds;
            Refresh(false);
        }

        private void ToggleCriteria(string id)
        {
            openDiagnostic = openDiagnostic == id ? null : id;
            int at = panel.Focus;
            Refresh(false);
            if (openDiagnostic == null)
            {
                return;
            }
            // Focus the first failing criterion.
            for (int i = at + 1; i < panel.Rows.Count && panel.Rows[i].Indent > 0f; i++)
            {
                if (panel.Rows[i].SubColour == DeckLook.Amber)
                {
                    panel.FocusOn(i);
                    return;
                }
            }
        }

        private void FocusKey(string key)
        {
            for (int i = 0; i < panel.Rows.Count; i++)
            {
                if (panel.Rows[i].Key == key)
                {
                    panel.FocusOn(i);
                    return;
                }
            }
        }

        private void TogglePin(Tag tag)
        {
            openPin = openPin == tag ? Tag.Invalid : tag;
            Refresh(false);
        }

        private void Unpin(Tag tag)
        {
            WorldContainer container = ClusterManager.Instance.GetWorld(world);
            container?.worldInventory?.pinnedResources.Remove(tag);
            if (openPin == tag)
            {
                openPin = Tag.Invalid;
            }
            Refresh(false);
        }

        private void TogglePinned(WorldInventory inventory, Tag tag)
        {
            if (!inventory.pinnedResources.Remove(tag))
            {
                inventory.pinnedResources.Add(tag);
            }
            Refresh(false);
        }

        private static void GoToLargest(WorldInventory inventory, Tag tag)
        {
            Pickupable largest = null;
            foreach (Pickupable p in inventory.GetPickupables(tag, false) ?? (ICollection<Pickupable>)System.Array.Empty<Pickupable>())
            {
                if (p != null && (largest == null || p.TotalAmount > largest.TotalAmount))
                {
                    largest = p;
                }
            }
            if (largest == null)
            {
                DeckWheels.PlaySound("Negative");
                return;
            }
            DeckInput.Open(null);
            Jump(largest.gameObject, largest.transform.GetPosition());
        }

        /// <summary>Closes the panel, selects <paramref name="target"/> and brings the camera to it.</summary>
        private static void Jump(GameObject target, Vector3 at)
        {
            DeckInput.Open(null);
            if (target == null)
            {
                return;
            }
            int id = target.GetMyWorldId();
            if (id >= 0 && id != ClusterManager.Instance.activeWorldId)
            {
                CameraController.Instance.ActiveWorldStarWipe(id, at, CameraController.Instance.targetOrthographicSize);
            }
            KSelectable selectable = target.GetComponent<KSelectable>();
            if (selectable != null)
            {
                SelectTool.Instance.SelectAndFocus(at, selectable);
            }
        }

        private void CycleSetting(int worldId, string id)
        {
            ColonyDiagnosticUtility utility = ColonyDiagnosticUtility.Instance;
            // The game's own order: Always, Never, Visible On Alert Only.
            int next = (int)utility.diagnosticDisplaySettings[worldId][id] - 1;
            if (next < 0)
            {
                next = 2;
            }
            ColonyDiagnosticUtility.DisplaySetting setting = (ColonyDiagnosticUtility.DisplaySetting)next;
            utility.diagnosticDisplaySettings[worldId][id] = setting;
            ColonyDiagnosticScreen.Instance?.RefreshAll();
            if (setting == ColonyDiagnosticUtility.DisplaySetting.Never)
            {
                showHidden = true;
            }
            ColonyDiagnostic d = utility.GetDiagnostic(id, worldId);
            notice = string.Format(DeckText.SETTING_CHANGED, d != null ? DeckColumn.Name(d) : id, SettingText(setting));
            noticeUntil = Time.unscaledTime + NoticeSeconds;
            DeckHaptics.Tick();
            Refresh(false);
        }

        private void OpenPage(Page next)
        {
            page = next;
            openDiagnostic = null;
            showHidden = false;
            Refresh(false);
            panel.FocusOn(0);
        }

        /// <summary>D-pad left / right on a list row: the next (or previous) section's first row, else eight rows.</summary>
        private void JumpSection(int direction)
        {
            IReadOnlyList<PanelRow> rows = panel.Rows;
            int start = panel.Focus;
            // The section the focus is in starts after the title above it.
            int current = start;
            while (current > 0 && rows[current - 1].Kind != PanelRow.Kinds.Section)
            {
                current--;
            }
            if (direction > 0)
            {
                for (int i = start + 1; i < rows.Count; i++)
                {
                    if (rows[i].Kind == PanelRow.Kinds.Section && i + 1 < rows.Count)
                    {
                        panel.FocusOn(i + 1);
                        return;
                    }
                }
            }
            else
            {
                int target = current < start ? current : -1;
                for (int i = current - 2; target < 0 && i >= 0; i--)
                {
                    if (rows[i].Kind == PanelRow.Kinds.Section)
                    {
                        target = i + 1;
                    }
                }
                if (target >= 0)
                {
                    panel.FocusOn(target);
                    return;
                }
            }
            int to = Mathf.Clamp(start + direction * 8, 0, rows.Count - 1);
            if (to == start)
            {
                DeckHaptics.Firm();
                return;
            }
            panel.FocusOn(to);
        }

        // ---- IDeckMode ----

        public bool OnButton(global::Action action, bool down)
        {
            switch (action)
            {
                case global::Action.ManageSkills:
                case global::Action.ManageStarmap:
                    if (down)
                    {
                        panel.Step(action == global::Action.ManageSkills ? -1 : 1);
                    }
                    return true;
                case global::Action.ManagePriorities:
                case global::Action.ManageResearch:
                    if (down)
                    {
                        int dx = action == global::Action.ManageResearch ? 1 : -1;
                        if (page == Page.Main && panel.Focus == 0)
                        {
                            StepWorld(dx);
                        }
                        else if (!panel.StepCell(dx))
                        {
                            JumpSection(dx);
                        }
                    }
                    return true;
                case global::Action.ZoomIn:
                case global::Action.ZoomOut:
                    if (down && page == Page.Main)
                    {
                        StepWorld(action == global::Action.ZoomIn ? 1 : -1);
                    }
                    return true;
                case global::Action.MouseLeft:
                    if (down)
                    {
                        if (!panel.ClaimA())
                        {
                            return false;
                        }
                        // Previewing: A on anything but the strip and places goes to the asteroid first.
                        if (page == Page.Main && Previewing(world) && panel.Focus > 1)
                        {
                            GoTo(world);
                        }
                        else
                        {
                            panel.ActA();
                        }
                    }
                    return true;
                case global::Action.BuildingCancel:
                    if (down)
                    {
                        panel.ActY();
                    }
                    return true;
                case global::Action.MouseRight:
                    if (down)
                    {
                        if (openDiagnostic != null)
                        {
                            string closed = openDiagnostic;
                            openDiagnostic = null;
                            Refresh(false);
                            FocusKey(closed);
                        }
                        else if (page != Page.Main)
                        {
                            page = Page.Main;
                            Refresh(true);
                        }
                        else
                        {
                            DeckInput.Open(null);
                        }
                    }
                    return true;
                default:
                    return false;
            }
        }

        public bool HoldsCursor => false;

        public void Tick(Vector2 stick)
        {
            float now = Time.unscaledTime;
            // A flash or a notice that just ended is redrawn at once, not at the next second.
            bool ended = false;
            if (flashSlot != -2 && now >= flashUntil)
            {
                flashSlot = -2;
                ended = true;
            }
            if (notice != null && now >= noticeUntil)
            {
                notice = null;
                ended = true;
            }
            if (ended || now >= nextRefresh)
            {
                nextRefresh = now + 1f;
                Refresh(false);
            }
        }

        public void Close()
        {
            panel.Destroy();
            if (open == this)
            {
                open = null;
            }
        }
    }
}
