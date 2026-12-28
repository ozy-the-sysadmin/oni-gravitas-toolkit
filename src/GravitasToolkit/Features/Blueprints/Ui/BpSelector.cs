using System;
using System.Collections;
using System.Collections.Generic;
using GravitasToolkit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using T = GravitasToolkit.Features.Blueprints.Ui.BlueprintsUiText;

namespace GravitasToolkit.Features.Blueprints.Ui
{
    /// <summary>
    /// The Blueprints selector: a sidebar docked at the right edge between the overlay buttons and the
    /// tool row, in the place of the Resources column. Title, command bar (Capture | New folder, Import, Open in
    /// Explorer … Sort), search, and a tree of folders and blueprints with pooled rows (only visible rows exist),
    /// inline rename, context menus, keyboard and pointer drag and drop, and a one-line status band reserved at the bottom
    /// edge (empty when idle; "Deleted X · Undo", "Saved X · Open", refusals). Everything is redrawn on events only; the one
    /// Update returns at once unless a key went down.
    /// </summary>
    internal sealed class BpSelector : MonoBehaviour
    {
        public const float Width = 252f;
        private const float RowHeight = 26f;
        private const float ErrorHeight = 18f;
        private const float IndentStep = 14f;
        private const float StatusHeight = 24f;

        private struct Item
        {
            public LibraryNode Node;
            public int Depth;
        }

        private RectTransform panel;
        private RectTransform treeArea;
        private UiScroll scroll;
        private Image treeBack;
        private TMP_InputField search;
        private LocText emptyText;
        private UiButton sortButton;
        private LocText statusText;
        private UiButton statusAction;
        private UiButton statusClose;
        private readonly List<Item> items = new List<Item>();
        private readonly List<BpRow> pool = new List<BpRow>();
        private readonly Dictionary<int, BpRow> bound = new Dictionary<int, BpRow>();
        private string query = string.Empty;
        private bool visible;
        private bool focused;

        // Rename.
        private LibraryNode renaming;
        private bool renamingFresh;
        private string renameError;
        private TMP_InputField renameField;
        private LocText renameErrorText;

        // Menu-open row.
        private LibraryNode menuNode;

        // Drag and drop.
        private LibraryNode dragNode;
        private RectTransform dragChip;
        private Image dragLine;
        private LibraryFolder dropTarget;
        private bool dragCancelled;
        private Vector2 dragPointer;
        private Coroutine dragTick;
        private LibraryFolder hoverFolder;
        private float hoverSince;

        public RectTransform Panel => panel;

        public bool Visible => visible;

        /// <summary>A drag or a rename is in progress (Escape belongs to us).</summary>
        public bool Busy => dragNode != null || renaming != null;

        public static BpSelector Create(RectTransform root)
        {
            RectTransform rt = UiKit.Rect(root, "BlueprintsSelector");
            BpSelector selector = rt.gameObject.AddComponent<BpSelector>();
            selector.panel = rt;
            selector.Build();
            rt.gameObject.SetActive(false);
            return selector;
        }

        // ---- Building ------------------------------------------------------------------------------------

        private void Build()
        {
            UiKit.Panel(panel, Color.black, true);
            RectTransform inner = UiKit.Fill(panel, "Inner", 2f, 2f, 2f, 2f);
            UiKit.Panel(inner, UiPalette.Win, true);
            UiPointer focus = inner.gameObject.AddComponent<UiPointer>();
            focus.Down = e => focused = true;

            // Title bar.
            RectTransform title = TopBand(inner, "Title", 0f, 28f, UiPalette.Pink);
            LocText titleText = UiKit.Text(title, "Text", ((string)T.SelectorTitle).ToUpperInvariant(), UiText.Head(15, UiPalette.Text, true));
            UiKit.Stretch(titleText.rectTransform, 10f, 0f, 36f, 0f);
            UiButton close = UiButton.Create(title, "Close", null, UiGlyphs.Close, 0f, 0f, 26f, 20f, () => BpHost.CloseSelector(), T.Close, UiButtonKind.Blue, 12);
            AnchorRight((RectTransform)close.transform, 4f, 4f);

            // Command bar.
            RectTransform bar = TopBand(inner, "Commands", 28f, 36f, UiPalette.Toolbar);
            UiKit.Rule(bar, "Line", 0f, 35f, Width, 1f, BpColors.Line);
            UiButton.Create(bar, "Capture", T.Capture, BpIcons.Blueprint, 6f, 5f, 86f, 26f, BpHost.StartCapture, T.CaptureTooltip, UiButtonKind.Pink, 13);
            UiKit.Rule(bar, "Sep", 98f, 9f, 1f, 18f, UiPalette.Separator);
            UiButton.Create(bar, "NewFolder", null, BpGlyphs.NewFolder, 104f, 5f, 28f, 26f, NewFolderCommand, T.NewFolderTooltip, UiButtonKind.Blue, 12);
            UiButton.Create(bar, "Import", null, BpGlyphs.Import, 135f, 5f, 28f, 26f, () => BpDialogs.ShowImport(BpLibraryOps.SelectedFolder()), T.ImportTooltip, UiButtonKind.Blue, 12);
            UiButton.Create(bar, "OpenFolder", null, UiGlyphs.External, 166f, 5f, 28f, 26f, () => BpLibraryOps.Reveal(BlueprintLibrary.Root),
                string.Format(T.OpenRootTooltipFormat, BlueprintLibrary.OpenFolderLabel), UiButtonKind.Blue, 12);
            sortButton = UiButton.Create(bar, "Sort", null, BpGlyphs.Sort, Width - 4f - 6f - 28f, 5f, 28f, 26f, null, T.SortTooltip, UiButtonKind.Blue, 12);
            sortButton.OnClick = () => SortMenu((RectTransform)sortButton.transform, true);

            // Search.
            RectTransform searchBand = TopBand(inner, "Search", 64f, 36f, UiPalette.Toolbar);
            UiKit.Rule(searchBand, "Line", 0f, 35f, Width, 1f, BpColors.Line);
            search = UiField.Plain(searchBand, string.Empty, T.Search, 64, 6f, 6f, Width - 4f - 12f, 24f);
            Transform area = search.transform.Find("Text Area");
            if (area is RectTransform areaRt)
            {
                areaRt.offsetMin = new Vector2(areaRt.offsetMin.x + 18f, areaRt.offsetMin.y);
            }
            UiKit.Icon(search.transform, "Glass", UiGlyphs.Search, UiPalette.Dim, 6f, 6f, 12f);
            search.onValueChanged.AddListener(OnSearch);

            // Status line: reserved at the bottom edge, empty when idle, so nothing moves when a message comes or goes.
            BuildStatus(inner);

            // Tree.
            treeArea = UiKit.Fill(inner, "Tree", 0f, 100f, 0f, StatusHeight);
            treeBack = UiKit.Image(treeArea, Color.clear, null, true);
            scroll = UiScroll.Create(treeArea, "Scroll");
            scroll.Viewport.offsetMin = new Vector2(0f, 0f);
            scroll.Scrolled = Bind;
            UiPointer treePointer = scroll.Viewport.gameObject.AddComponent<UiPointer>();
            treePointer.Click = e =>
            {
                if (e.button == PointerEventData.InputButton.Right)
                {
                    RootMenu(e.position);
                }
            };
            treePointer.Scroll = e => scroll.OnScroll(e);
            emptyText = UiKit.Text(scroll.Content, "Empty", string.Empty, UiText.Body(12, UiPalette.Faint), TextAlignmentOptions.TopLeft, true);
            UiKit.Place(emptyText.rectTransform, 12f, 10f, Width - 28f, 80f);
            dragLine = UiKit.Rule(scroll.Content, "DropLine", 0f, 0f, 10f, 2f, UiPalette.PinkActive);
            dragLine.gameObject.SetActive(false);
        }

        private void BuildStatus(RectTransform inner)
        {
            RectTransform band = UiKit.Rect(inner, "Status");
            band.anchorMin = new Vector2(0f, 0f);
            band.anchorMax = new Vector2(1f, 0f);
            band.pivot = new Vector2(0f, 0f);
            band.offsetMin = Vector2.zero;
            band.offsetMax = new Vector2(0f, StatusHeight);
            UiKit.Image(band, UiPalette.Toolbar);
            UiKit.Rule(band, "Line", 0f, 0f, Width, 1f, BpColors.Line);
            statusText = UiKit.Text(band, "Text", string.Empty, UiText.Body(11, UiPalette.Soft));
            statusAction = UiButton.Create(band, "Action", T.Undo, null, 0f, 3f, 40f, 18f, BpHost.RunStatusAction, null, UiButtonKind.Blue, 11, true);
            statusAction.Kind = UiButtonKind.Flat;
            statusAction.FlatHover = Color.clear;
            statusAction.Label.color = WindowColors.Link;
            statusAction.Refresh();
            statusClose = UiButton.Create(band, "Dismiss", null, UiGlyphs.Close, Width - 4f - 4f - 18f, 4f, 18f, 16f, BpHost.ClearStatus, T.StatusCloseTooltip, UiButtonKind.Blue, 12);
            statusClose.Kind = UiButtonKind.Flat;
            statusClose.Refresh();
            RefreshStatus();
        }

        /// <summary>Shows <see cref="BpHost"/>'s status message: text, then the inline button, then ✕ at the right.</summary>
        public void RefreshStatus()
        {
            if (statusText == null)
            {
                return;
            }
            string text = BpHost.StatusText;
            bool any = text != null;
            statusText.color = BpHost.StatusBad ? BpColors.BadText : UiPalette.Soft;
            UiKit.SetText(statusText, text ?? string.Empty);
            statusClose.gameObject.SetActive(any);
            bool action = any && BpHost.StatusActionLabel != null;
            statusAction.gameObject.SetActive(action);
            float right = Width - 4f - 4f - 18f - 4f;
            float actionW = 0f;
            if (action)
            {
                UiKit.SetText(statusAction.Label, BpHost.StatusActionLabel);
                actionW = UiText.Width(statusAction.Label) + 10f;
                UiKit.Place((RectTransform)statusAction.transform, right - actionW, 3f, actionW, 18f);
                UiKit.Tip(statusAction.gameObject, BpHost.StatusIsUndo ? (string)T.UndoKeyTooltip : null);
            }
            float textW = Mathf.Max(10f, right - actionW - 4f - 8f);
            UiKit.Place(statusText.rectTransform, 8f, 0f, textW, StatusHeight);
            // The full text on hover, for a message cut short by the sidebar's width.
            statusText.raycastTarget = any;
            UiKit.Tip(statusText.gameObject, text);
        }

        private static RectTransform TopBand(RectTransform parent, string name, float y, float h, Color colour)
        {
            RectTransform rt = UiKit.Rect(parent, name);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.offsetMin = new Vector2(0f, -(y + h));
            rt.offsetMax = new Vector2(0f, -y);
            UiKit.Image(rt, colour);
            return rt;
        }

        private static void AnchorRight(RectTransform rt, float right, float top)
        {
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-right, -top);
        }

        // ---- Showing ----------------------------------------------------------------------------------------

        public void Show()
        {
            visible = true;
            panel.gameObject.SetActive(true);
            Relayout();
            Rebuild();
            scroll.SetOffset(BpHost.TreeScroll);
            RevealSelected();
            RefreshStatus();
        }

        public void Hide()
        {
            CancelDrag();
            EndRename(false);
            visible = false;
            panel.gameObject.SetActive(false);
        }

        /// <summary>Out of the way of a window opened over it, and back; its state stays.</summary>
        public void StepAside(bool aside)
        {
            if (visible && panel.gameObject.activeSelf == aside)
            {
                CancelDrag();
                EndRename(false);
                panel.gameObject.SetActive(!aside);
            }
        }

        public void SaveViewState()
        {
            if (scroll != null)
            {
                BpHost.TreeScroll = scroll.Offset;
            }
        }

        /// <summary>The PC interface's edge the list stands on: the priority and sandbox rows come and go under it.</summary>
        private float dockedOver;

        public void Relayout()
        {
            BpHost.DockArea(out float top, out float bottom);
            dockedOver = PcHud.PcLayout.RightStackTop;
            RectTransform root = BpHost.Root;
            float height = Mathf.Max(200f, (root != null ? root.rect.height : 700f) - top - bottom);
            panel.anchorMin = new Vector2(1f, 1f);
            panel.anchorMax = new Vector2(1f, 1f);
            panel.pivot = new Vector2(1f, 1f);
            panel.anchoredPosition = new Vector2(-10f, -top);
            panel.sizeDelta = new Vector2(Width, height);
            if (visible)
            {
                Bind();
            }
        }

        public void ClearSearch()
        {
            if (search != null && search.text.Length > 0)
            {
                search.text = string.Empty;
            }
            query = string.Empty;
        }

        public void LibraryChanged()
        {
            if (!visible)
            {
                return;
            }
            if (renaming != null && BlueprintLibrary.Find(renaming.RelativePath) != renaming)
            {
                EndRename(false);
            }
            Rebuild();
        }

        private void OnSearch(string text)
        {
            query = (text ?? string.Empty).Trim();
            EndRename(false);
            Rebuild();
            scroll.SetOffset(0f);
        }

        // ---- The flat list ---------------------------------------------------------------------------------

        private void Rebuild()
        {
            items.Clear();
            if (query.Length > 0)
            {
                foreach (LibraryEntry hit in BlueprintLibrary.Search(query))
                {
                    items.Add(new Item { Node = hit, Depth = 0 });
                }
            }
            else
            {
                Walk(BlueprintLibrary.Root, 0);
            }
            UiKit.SetText(emptyText, items.Count == 0 ? (query.Length > 0 ? T.NoMatch : T.EmptyLibrary) : string.Empty);
            emptyText.gameObject.SetActive(items.Count == 0);
            scroll.ContentHeight = ContentHeight();
            Bind();
        }

        private void Walk(LibraryFolder folder, int depth)
        {
            foreach (LibraryNode child in BlueprintLibrary.Children(folder, BpHost.Sort))
            {
                items.Add(new Item { Node = child, Depth = depth });
                if (child is LibraryFolder sub && BpHost.Expanded.Contains(sub.RelativePath))
                {
                    Walk(sub, depth + 1);
                }
            }
        }

        private int RenameIndex()
        {
            if (renaming == null || renameError == null)
            {
                return -1;
            }
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].Node == renaming)
                {
                    return i;
                }
            }
            return -1;
        }

        private float RowY(int index)
        {
            int r = RenameIndex();
            return 4f + index * RowHeight + (r >= 0 && index > r ? ErrorHeight : 0f);
        }

        private float ContentHeight()
        {
            return 4f + items.Count * RowHeight + (RenameIndex() >= 0 ? ErrorHeight : 0f) + 20f;
        }

        private int IndexAt(float contentY)
        {
            int r = RenameIndex();
            float y = contentY - 4f;
            if (r >= 0 && y > (r + 1) * RowHeight)
            {
                y = Mathf.Max((r + 1) * RowHeight - 0.5f, y - ErrorHeight);
            }
            int index = Mathf.FloorToInt(y / RowHeight);
            return index >= 0 && index < items.Count ? index : -1;
        }

        /// <summary>Binds pooled rows to the visible part of the list (on scroll, rebuild and resize only).</summary>
        private void Bind()
        {
            if (!visible || scroll == null)
            {
                return;
            }
            float view = scroll.ViewHeight;
            int first = Mathf.Max(0, IndexAt(scroll.Offset) - 1);
            if (IndexAt(scroll.Offset) < 0)
            {
                first = 0;
            }
            int last = Mathf.Min(items.Count - 1, Mathf.FloorToInt((scroll.Offset + view) / RowHeight) + 1);
            foreach (KeyValuePair<int, BpRow> pair in bound)
            {
                pair.Value.Unbind();
            }
            bound.Clear();
            int used = 0;
            for (int i = first; i <= last; i++)
            {
                if (used >= pool.Count)
                {
                    pool.Add(BpRow.Create(this, scroll.Content));
                }
                BpRow row = pool[used++];
                Item item = items[i];
                row.Bind(item.Node, item.Depth, i, RowY(i), query.Length > 0);
                bound[i] = row;
            }
            for (int i = used; i < pool.Count; i++)
            {
                pool[i].Unbind();
            }
            PlaceRenameError();
        }

        private void RefreshRowStates()
        {
            foreach (KeyValuePair<int, BpRow> pair in bound)
            {
                pair.Value.RefreshState();
            }
        }

        public bool IsSelected(LibraryNode node)
        {
            return node != null && string.Equals(node.RelativePath, BpHost.SelectedPath, StringComparison.OrdinalIgnoreCase);
        }

        public bool IsMenuOpen(LibraryNode node) => node != null && node == menuNode;

        public bool IsDropTarget(LibraryNode node) => node != null && dragNode != null && node == dropTarget;

        public bool IsDragged(LibraryNode node) => node != null && node == dragNode;

        public bool IsRenaming(LibraryNode node) => node != null && node == renaming;

        public void RevealSelected()
        {
            if (!visible)
            {
                return;
            }
            for (int i = 0; i < items.Count; i++)
            {
                if (IsSelected(items[i].Node))
                {
                    scroll.Reveal(RowY(i), RowY(i) + RowHeight);
                    break;
                }
            }
            RefreshRowStates();
        }

        // ---- Row actions -----------------------------------------------------------------------------------

        public void RowClicked(LibraryNode node)
        {
            focused = true;
            if (node == null || renaming == node)
            {
                return;
            }
            EndRename(true);
            BpHost.SelectedPath = node.RelativePath;
            if (node is LibraryFolder folder)
            {
                if (!BpHost.Expanded.Remove(folder.RelativePath))
                {
                    BpHost.Expanded.Add(folder.RelativePath);
                }
                Rebuild();
            }
            else
            {
                RefreshRowStates();
                BpHost.OpenBlueprint((LibraryEntry)node);
            }
        }

        public void RowMenu(LibraryNode node, RectTransform moreButton, Vector2? screenPoint)
        {
            UiMenu menu = BpHost.GetMenu();
            if (menu == null || node == null)
            {
                return;
            }
            focused = true;
            EndRename(true);
            BpHost.SelectedPath = node.RelativePath;
            List<UiMenuItem> list = new List<UiMenuItem>();
            if (node is LibraryEntry entry)
            {
                list.Add(UiMenuItem.Of(T.MenuOpen, () => BpHost.OpenBlueprint(entry)));
                list.Add(UiMenuItem.Of(T.MenuPlace, () => BpHost.OpenBlueprint(entry, true)));
                list.Add(UiMenuItem.Separator);
                list.Add(new UiMenuItem { Label = T.MenuCopyText, Confirm = () => BpLibraryOps.CopyText(entry), ConfirmLabel = T.Copied });
                list.Add(UiMenuItem.Of(BlueprintLibrary.RevealLabel, () => BpLibraryOps.Reveal(entry), UiGlyphs.External));
                list.Add(UiMenuItem.Separator);
                list.Add(UiMenuItem.Of(T.MenuRename, () => StartRename(entry, false), null, T.KeyRename));
                list.Add(UiMenuItem.Of(T.MenuMoveTo, () => BpDialogs.ShowMove(entry)));
                list.Add(UiMenuItem.Of(T.MenuDuplicate, () => BpLibraryOps.Duplicate(entry)));
                list.Add(UiMenuItem.Separator);
                list.Add(UiMenuItem.Of(T.MenuDelete, () => BpLibraryOps.AskDelete(entry), null, T.KeyDelete, true));
            }
            else
            {
                LibraryFolder folder = (LibraryFolder)node;
                list.Add(UiMenuItem.Of(T.MenuNewFolderInside, () => NewFolder(folder)));
                list.Add(UiMenuItem.Of(BlueprintLibrary.OpenFolderLabel, () => BpLibraryOps.Reveal(folder), UiGlyphs.External));
                list.Add(UiMenuItem.Separator);
                list.Add(UiMenuItem.Of(T.MenuRename, () => StartRename(folder, false), null, T.KeyRename));
                list.Add(UiMenuItem.Of(T.MenuMoveTo, () => BpDialogs.ShowMove(folder)));
                list.Add(UiMenuItem.Separator);
                list.Add(UiMenuItem.Of(T.MenuDelete, () => BpLibraryOps.AskDelete(folder), null, T.KeyDelete, true));
            }
            menuNode = node;
            RefreshRowStates();
            System.Action closed = () =>
            {
                menuNode = null;
                RefreshRowStates();
            };
            if (screenPoint.HasValue)
            {
                menu.ShowAt(RootPoint(screenPoint.Value), list, closed);
            }
            else
            {
                menu.ShowBelow(moreButton, list, closed);
            }
        }

        private void RootMenu(Vector2 screenPoint)
        {
            UiMenu menu = BpHost.GetMenu();
            if (menu == null)
            {
                return;
            }
            focused = true;
            List<UiMenuItem> list = new List<UiMenuItem>
            {
                UiMenuItem.Of(T.MenuNewFolder, () => NewFolder(BlueprintLibrary.Root)),
                UiMenuItem.Of(T.MenuImport, () => BpDialogs.ShowImport(BlueprintLibrary.Root)),
                UiMenuItem.Of(BlueprintLibrary.OpenFolderLabel, () => BpLibraryOps.Reveal(BlueprintLibrary.Root), UiGlyphs.External),
                UiMenuItem.Separator,
            };
            UiMenuItem sort = new UiMenuItem { Label = T.MenuSort, Submenu = true };
            sort.OnClick = () => menu.OpenSubmenu(menu.LastRow(3), SortItems());
            list.Add(sort);
            menu.ShowAt(RootPoint(screenPoint), list);
        }

        private List<UiMenuItem> SortItems()
        {
            List<UiMenuItem> list = new List<UiMenuItem>(3);
            AddSort(list, T.SortName, LibrarySort.Name);
            AddSort(list, T.SortDate, LibrarySort.Date);
            AddSort(list, T.SortSize, LibrarySort.Size);
            return list;
        }

        private void AddSort(List<UiMenuItem> list, string label, LibrarySort sort)
        {
            list.Add(new UiMenuItem
            {
                Label = label,
                Checked = BpHost.Sort == sort,
                OnClick = () =>
                {
                    BpHost.Sort = sort;
                    Rebuild();
                },
            });
        }

        private void SortMenu(RectTransform anchor, bool fromButton)
        {
            UiMenu menu = BpHost.GetMenu();
            if (menu == null)
            {
                return;
            }
            sortButton.On = true;
            menu.ShowBelow(anchor, SortItems(), () =>
            {
                if (sortButton != null)
                {
                    sortButton.On = false;
                }
            });
        }

        private static Vector2 RootPoint(Vector2 screen)
        {
            RectTransform root = BpHost.Root;
            Vector2 local = UiKit.Local(root, screen);
            return new Vector2(local.x - root.rect.xMin, -(local.y - root.rect.yMax));
        }

        private void NewFolderCommand()
        {
            NewFolder(BpLibraryOps.SelectedFolder());
        }

        private void NewFolder(LibraryFolder parent)
        {
            ClearSearch();
            LibraryFolder created = BpLibraryOps.NewFolderIn(parent);
            if (created != null)
            {
                Rebuild();
                StartRename(created, true);
            }
        }

        // ---- Rename -----------------------------------------------------------------------------------------

        public void StartRename(LibraryNode node, bool fresh)
        {
            if (node == null || node.Parent == null)
            {
                return;
            }
            EndRename(true);
            renaming = node;
            renamingFresh = fresh;
            renameError = null;
            BpHost.SelectedPath = node.RelativePath;
            KScreenManager.Instance?.RefreshStack();
            RevealSelected();
            Bind();
        }

        /// <summary>Called by the bound row: puts the shared rename field over the row.</summary>
        public void AttachRenameField(BpRow row, float nameX)
        {
            if (renameField == null)
            {
                renameField = UiField.Plain(scroll.Content, renaming.Name, null, BlueprintLibrary.MaxNameLength, 0f, 0f, 100f, 22f);
                renameField.onEndEdit.AddListener(OnRenameEnd);
                renameField.onValueChanged.AddListener(_ =>
                {
                    if (renameError != null)
                    {
                        renameError = null;
                        scroll.ContentHeight = ContentHeight();
                        Bind();
                    }
                });
                UiKit.Focus(renameField, true);
            }
            RectTransform rt = (RectTransform)renameField.transform;
            UiKit.Place(rt, nameX, row.Y + 2f, Width - 4f - nameX - 8f, 22f);
            rt.SetAsLastSibling();
            if (renameField.GetComponent<Image>() is Image border)
            {
                border.color = renameError != null ? UiPalette.Bad : UiPalette.FieldBorder;
            }
        }

        private void PlaceRenameError()
        {
            int index = RenameIndex();
            if (index < 0)
            {
                if (renameErrorText != null)
                {
                    renameErrorText.gameObject.SetActive(false);
                }
                if (renameField != null && (renaming == null || !RowVisible(renaming)))
                {
                    renameField.gameObject.SetActive(renaming != null && RowVisible(renaming));
                }
                return;
            }
            if (renameErrorText == null)
            {
                renameErrorText = UiKit.Text(scroll.Content, "RenameError", string.Empty, UiText.Body(11, BpColors.BadText));
            }
            renameErrorText.gameObject.SetActive(true);
            UiKit.SetText(renameErrorText, renameError);
            float indent = 24f + items[index].Depth * IndentStep;
            UiKit.Place(renameErrorText.rectTransform, indent, RowY(index) + RowHeight, Width - 4f - indent - 6f, ErrorHeight - 2f);
        }

        private bool RowVisible(LibraryNode node)
        {
            foreach (KeyValuePair<int, BpRow> pair in bound)
            {
                if (pair.Value.Node == node)
                {
                    return true;
                }
            }
            return false;
        }

        private void OnRenameEnd(string text)
        {
            if (renaming == null)
            {
                return;
            }
            if (Input.GetKey(KeyCode.Escape))
            {
                EndRename(false);
                return;
            }
            CommitRename(text);
        }

        private void CommitRename(string text)
        {
            LibraryNode node = renaming;
            if (node == null)
            {
                return;
            }
            if (BpLibraryOps.Rename(node, text, renamingFresh, out string error))
            {
                EndRename(false);
                Rebuild();
                RevealSelected();
                return;
            }
            renameError = error;
            scroll.ContentHeight = ContentHeight();
            Bind();
            UiKit.Focus(renameField, true);
        }

        /// <summary>Ends a rename: commits what was typed when <paramref name="commit"/>, else drops it.</summary>
        private void EndRename(bool commit)
        {
            if (renaming == null)
            {
                return;
            }
            if (commit && renameField != null && renameField.text.Trim() != renaming.Name)
            {
                LibraryNode node = renaming;
                string text = renameField.text;
                ClearRenameState();
                BpLibraryOps.Rename(node, text, false, out string _);
                return;
            }
            ClearRenameState();
            if (visible)
            {
                Rebuild();
            }
        }

        private void ClearRenameState()
        {
            renaming = null;
            renameError = null;
            if (renameField != null)
            {
                renameField.onEndEdit.RemoveAllListeners();
                Destroy(renameField.gameObject);
                renameField = null;
            }
            if (renameErrorText != null)
            {
                renameErrorText.gameObject.SetActive(false);
            }
            KScreenManager.Instance?.RefreshStack();
        }

        public bool CancelRename()
        {
            if (renaming == null)
            {
                return false;
            }
            EndRename(false);
            return true;
        }

        // ---- Drag and drop -------------------------------------------------------------

        public void RowBeginDrag(LibraryNode node, PointerEventData e)
        {
            if (node == null || e.button != PointerEventData.InputButton.Left || renaming != null)
            {
                return;
            }
            dragNode = node;
            dragCancelled = false;
            dropTarget = null;
            hoverFolder = null;
            BpHost.GetMenu()?.Close();
            RectTransform root = BpHost.Root;
            dragChip = UiKit.Rect(root, "DragChip");
            UiKit.Panel(dragChip, Color.black);
            RectTransform chipInner = UiKit.Fill(dragChip, "Inner", 1f, 1f, 1f, 1f);
            UiKit.Panel(chipInner, UiPalette.MenuBack);
            UiKit.Rule(chipInner, "Accent", 0f, 0f, 3f, 22f, UiPalette.PinkActive);
            UiKit.Icon(chipInner, "Icon", node.IsFolder ? BpIcons.Folder : BpIcons.Blueprint, Color.white, 8f, 4f, 14f);
            LocText label = UiKit.Text(chipInner, "Name", node.Name, UiText.Body(12, UiPalette.Text));
            float width = Mathf.Min(220f, UiText.Width(label));
            UiKit.Place(label.rectTransform, 27f, 0f, width, 22f);
            dragChip.sizeDelta = new Vector2(27f + width + 10f, 24f);
            foreach (Graphic g in dragChip.GetComponentsInChildren<Graphic>())
            {
                g.raycastTarget = false;
            }
            dragChip.SetAsLastSibling();
            KScreenManager.Instance?.RefreshStack();
            RowDrag(e);
            dragTick = StartCoroutine(DragTick());
        }

        public void RowDrag(PointerEventData e)
        {
            if (dragNode == null || dragCancelled)
            {
                return;
            }
            dragPointer = e.position;
            UpdateDrag();
        }

        private void UpdateDrag()
        {
            // The chip sits just right of and below the pointer.
            Vector2 p = RootPoint(dragPointer);
            UiKit.Place(dragChip, p.x + 12f, p.y + 10f, dragChip.sizeDelta.x, dragChip.sizeDelta.y);
            LibraryFolder target = null;
            LibraryNode over = null;
            int overIndex = -1;
            dragLine.gameObject.SetActive(false);
            if (UiKit.Contains(scroll.Viewport, dragPointer))
            {
                Vector2 local = UiKit.Local(scroll.Content, dragPointer);
                float contentY = -local.y;
                overIndex = IndexAt(contentY);
                if (overIndex >= 0)
                {
                    over = items[overIndex].Node;
                    target = over as LibraryFolder ?? over.Parent;
                }
                else
                {
                    target = BlueprintLibrary.Root;
                }
            }
            if (!BpLibraryOps.CanDrop(dragNode, target))
            {
                target = null;
            }
            dropTarget = target;
            treeBack.color = target != null && target.Parent == null && (over == null || !over.IsFolder) && !RowShown(target) ? UiPalette.Selected : Color.clear;
            if (target != null && over != null && !over.IsFolder)
            {
                float indent = 20f;
                UiKit.Place(dragLine.rectTransform, indent, RowY(overIndex) + RowHeight - 1f, Width - 4f - indent - 4f, 2f);
                dragLine.gameObject.SetActive(true);
                dragLine.rectTransform.SetAsLastSibling();
            }
            // A collapsed folder under the pointer opens after a short wait.
            LibraryFolder overFolder = over as LibraryFolder;
            if (overFolder != null && !BpHost.Expanded.Contains(overFolder.RelativePath))
            {
                if (hoverFolder != overFolder)
                {
                    hoverFolder = overFolder;
                    hoverSince = Time.unscaledTime;
                }
            }
            else
            {
                hoverFolder = null;
            }
            RefreshRowStates();
        }

        private bool RowShown(LibraryFolder folder)
        {
            return folder != null && RowVisible(folder);
        }

        private IEnumerator DragTick()
        {
            while (dragNode != null && !dragCancelled)
            {
                Vector2 pointer = KInputManager.GetMousePos();
                bool changed = false;
                if (hoverFolder != null && Time.unscaledTime - hoverSince > 0.7f)
                {
                    BpHost.Expanded.Add(hoverFolder.RelativePath);
                    hoverFolder = null;
                    Rebuild();
                    changed = true;
                }
                // Auto-scroll near the list's top and bottom edges.
                RectTransform vp = scroll.Viewport;
                if (UiKit.Contains(treeArea, pointer) || Mathf.Abs(UiKit.Local(vp, pointer).x) < Width)
                {
                    Vector2 local = UiKit.Local(vp, pointer);
                    float fromTop = vp.rect.yMax - local.y;
                    float fromBottom = local.y - vp.rect.yMin;
                    if (fromTop < 24f && fromTop > -40f)
                    {
                        scroll.SetOffset(scroll.Offset - 8f);
                        changed = true;
                    }
                    else if (fromBottom < 24f && fromBottom > -40f)
                    {
                        scroll.SetOffset(scroll.Offset + 8f);
                        changed = true;
                    }
                }
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    CancelDrag();
                    yield break;
                }
                if (changed)
                {
                    dragPointer = pointer;
                    UpdateDrag();
                }
                yield return null;
            }
        }

        public void RowEndDrag(PointerEventData e)
        {
            if (dragNode == null)
            {
                return;
            }
            LibraryNode node = dragNode;
            LibraryFolder target = dropTarget;
            bool cancelled = dragCancelled;
            FinishDrag();
            if (!cancelled && target != null)
            {
                BpLibraryOps.Move(node, target);
            }
        }

        public bool CancelDrag()
        {
            if (dragNode == null)
            {
                return false;
            }
            dragCancelled = true;
            FinishDrag();
            return true;
        }

        private void FinishDrag()
        {
            if (dragTick != null)
            {
                StopCoroutine(dragTick);
                dragTick = null;
            }
            if (dragChip != null)
            {
                Destroy(dragChip.gameObject);
                dragChip = null;
            }
            dragLine.gameObject.SetActive(false);
            treeBack.color = Color.clear;
            dragNode = null;
            dropTarget = null;
            hoverFolder = null;
            RefreshRowStates();
            KScreenManager.Instance?.RefreshStack();
        }

        // ---- Keyboard (F2, Del, arrows, Enter, the menu key) -------------------------------------------

        private void Update()
        {
            if (visible && dockedOver != PcHud.PcLayout.RightStackTop && PcHud.PcHud.Serves)
            {
                Relayout();
            }
            if (!visible || !Input.anyKeyDown)
            {
                return;
            }
            try
            {
                Keys();
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.Ui.SelectorKeys", e);
            }
        }

        private void Keys()
        {
            Vector2 mouse = KInputManager.GetMousePos();
            bool over = UiKit.Contains(panel, mouse);
            if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1))
            {
                focused = over;
                return;
            }
            if (!(focused || over) || renaming != null || dragNode != null || BpHost.MenuOpen || BpHost.DialogOpen || KeyInput.TextFieldFocused())
            {
                return;
            }
            // Ctrl+Z: the status line's pending Undo (a deletion), if there is one. Only while the selector has the
            // keyboard (pointer over it or last clicked), never in a text field.
            if (Input.GetKeyDown(KeyCode.Z) && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)))
            {
                if (BpHost.UndoPending)
                {
                    BpHost.RunStatusAction();
                }
                return;
            }
            LibraryNode node = BpLibraryOps.Selected();
            int index = -1;
            for (int i = 0; node != null && i < items.Count; i++)
            {
                if (items[i].Node == node)
                {
                    index = i;
                    break;
                }
            }
            if (Input.GetKeyDown(KeyCode.F2) && node != null)
            {
                StartRename(node, false);
            }
            else if (Input.GetKeyDown(KeyCode.Delete) && node != null)
            {
                BpLibraryOps.AskDelete(node);
            }
            else if (Input.GetKeyDown(KeyCode.DownArrow))
            {
                Select(Mathf.Min(items.Count - 1, index + 1));
            }
            else if (Input.GetKeyDown(KeyCode.UpArrow))
            {
                Select(index < 0 ? 0 : Mathf.Max(0, index - 1));
            }
            else if (Input.GetKeyDown(KeyCode.RightArrow) && node is LibraryFolder openIt && !BpHost.Expanded.Contains(openIt.RelativePath))
            {
                BpHost.Expanded.Add(openIt.RelativePath);
                Rebuild();
            }
            else if (Input.GetKeyDown(KeyCode.LeftArrow) && node != null)
            {
                if (node is LibraryFolder closeIt && BpHost.Expanded.Remove(closeIt.RelativePath))
                {
                    Rebuild();
                }
                else if (node.Parent != null && node.Parent.Parent != null)
                {
                    BpHost.SelectedPath = node.Parent.RelativePath;
                    RevealSelected();
                }
            }
            else if ((Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) && node != null)
            {
                RowClicked(node);
            }
            else if (Input.GetKeyDown(KeyCode.Menu) && node != null && index >= 0 && bound.TryGetValue(index, out BpRow row))
            {
                RowMenu(node, row.MoreButton, null);
            }
        }

        private void Select(int index)
        {
            if (index < 0 || index >= items.Count)
            {
                return;
            }
            BpHost.SelectedPath = items[index].Node.RelativePath;
            scroll.Reveal(RowY(index), RowY(index) + RowHeight);
            RefreshRowStates();
        }

        private void OnDisable()
        {
            if (dragNode != null)
            {
                CancelDrag();
            }
        }
    }

    /// <summary>One pooled tree row.</summary>
    internal sealed class BpRow : MonoBehaviour
    {
        private BpSelector owner;
        private RectTransform rt;
        private Image back;
        private Image accent;
        private Image chevron;
        private Image glyph;
        private LocText nameText;
        private LocText factText;
        private UiButton more;
        private bool hover;
        private bool searchHit;
        private int depth;

        public LibraryNode Node { get; private set; }

        public float Y { get; private set; }

        public RectTransform MoreButton => (RectTransform)more.transform;

        public static BpRow Create(BpSelector owner, RectTransform content)
        {
            RectTransform rt = UiKit.Rect(content, "Row");
            BpRow row = rt.gameObject.AddComponent<BpRow>();
            row.owner = owner;
            row.rt = rt;
            row.back = UiKit.Image(rt, Color.clear, null, true);
            row.accent = UiKit.Rule(rt, "Accent", 0f, 0f, 3f, 26f, UiPalette.PinkActive);
            row.chevron = UiKit.Icon(rt, "Chevron", UiGlyphs.ChevronRight, UiPalette.Dim, 0f, 7f, 12f);
            row.glyph = UiKit.Icon(rt, "Glyph", BpIcons.Folder, Color.white, 0f, 5f, 16f);
            row.nameText = UiKit.Text(rt, "Name", string.Empty, UiText.Body(13, UiPalette.Text));
            row.factText = UiKit.Text(rt, "Fact", string.Empty, UiText.Body(11, UiPalette.Faint), TextAlignmentOptions.MidlineRight);
            row.more = UiButton.Create(rt, "More", null, UiGlyphs.More, BpSelector.Width - 4f - 4f - 22f, 3f, 22f, 20f, null, T.More, UiButtonKind.Blue, 12);
            row.more.Kind = UiButtonKind.Flat;
            row.more.OnClick = () => owner.RowMenu(row.Node, row.MoreButton, null);
            row.more.Refresh();
            UiPointer pointer = rt.gameObject.AddComponent<UiPointer>();
            pointer.Enter = e =>
            {
                row.hover = true;
                row.RefreshState();
            };
            pointer.Exit = e =>
            {
                row.hover = false;
                row.RefreshState();
            };
            pointer.Click = e =>
            {
                if (e.button == PointerEventData.InputButton.Left)
                {
                    UiKit.Click();
                    owner.RowClicked(row.Node);
                }
                else if (e.button == PointerEventData.InputButton.Right)
                {
                    owner.RowMenu(row.Node, row.MoreButton, e.position);
                }
            };
            pointer.BeginDrag = e => owner.RowBeginDrag(row.Node, e);
            pointer.Dragging = e => owner.RowDrag(e);
            pointer.EndDrag = e => owner.RowEndDrag(e);
            rt.gameObject.SetActive(false);
            return row;
        }

        public void Bind(LibraryNode node, int depth, int index, float y, bool search)
        {
            Node = node;
            Y = y;
            this.depth = depth;
            searchHit = search;
            gameObject.SetActive(true);
            UiKit.Place(rt, 0f, y, BpSelector.Width - 4f, 26f);
            float x = 4f + depth * 14f;
            bool folder = node.IsFolder;
            chevron.gameObject.SetActive(folder);
            if (folder)
            {
                chevron.sprite = BpHost.Expanded.Contains(node.RelativePath) ? UiGlyphs.ChevronDown : UiGlyphs.ChevronRight;
                UiKit.Place(chevron.rectTransform, x, 7f, 12f, 12f);
            }
            glyph.sprite = folder ? BpIcons.Folder : BpIcons.Blueprint;
            UiKit.Place(glyph.rectTransform, x + 17f, 5f, 16f, 16f);
            float nameX = x + 38f;
            string fact = string.Empty;
            string tooltip = null;
            if (search)
            {
                fact = BpLibraryOps.PathWithoutRoot(node.Parent);
            }
            else if (node is LibraryEntry entry)
            {
                BlueprintHeader header = BlueprintLibrary.GetHeader(entry);
                if (header.Error == LoadError.None)
                {
                    fact = string.Format(T.SizeFormat, header.Width, header.Height).Replace(" ", string.Empty);
                }
                else
                {
                    fact = T.DamagedFact;
                    tooltip = LibraryResult.MessageFor(LibraryResult.FromLoad(header.Error));
                }
            }
            UiKit.SetText(factText, fact);
            float factW = fact.Length > 0 ? Mathf.Min(90f, UiText.Width(factText)) : 0f;
            float right = BpSelector.Width - 4f - 6f;
            UiKit.Place(factText.rectTransform, right - factW, 0f, factW, 26f);
            nameText.fontStyle = folder ? FontStyles.Bold : FontStyles.Normal;
            UiKit.SetText(nameText, node.Name);
            UiKit.Place(nameText.rectTransform, nameX, 0f, Mathf.Max(20f, right - factW - 6f - nameX), 26f);
            UiKit.Tip(gameObject, tooltip);
            RefreshState();
            if (owner.IsRenaming(node))
            {
                owner.AttachRenameField(this, nameX - 2f);
            }
        }

        public void Unbind()
        {
            Node = null;
            hover = false;
            gameObject.SetActive(false);
        }

        public void RefreshState()
        {
            if (Node == null)
            {
                return;
            }
            bool selected = owner.IsSelected(Node);
            bool menuOpen = owner.IsMenuOpen(Node);
            bool drop = owner.IsDropTarget(Node);
            bool renaming = owner.IsRenaming(Node);
            back.color = drop ? UiPalette.Selected : menuOpen ? BpColors.RowMenuOpen : selected ? BpColors.RowSelected : hover ? UiPalette.FlatHover : Color.clear;
            accent.gameObject.SetActive(selected);
            bool showMore = (hover || menuOpen) && !renaming;
            more.gameObject.SetActive(showMore);
            factText.gameObject.SetActive(!showMore && !renaming);
            nameText.gameObject.SetActive(!renaming);
            float alpha = owner.IsDragged(Node) ? 0.4f : 1f;
            nameText.alpha = alpha;
            glyph.color = UiPalette.WithAlpha(Color.white, 0.9f * alpha);
        }
    }
}
