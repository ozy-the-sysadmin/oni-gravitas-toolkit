using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using T = GravitasToolkit.Features.Blueprints.Ui.BlueprintsUiText;

namespace GravitasToolkit.Features.Blueprints.Ui
{
    /// <summary>Placement options chosen in the viewer's Place tab; kept for the session.</summary>
    internal sealed class BpPlaceOptions
    {
        public bool ApplySettings = true;
        public bool DigOpenSpace;
        public bool OutlineOnly;
        public bool Mirror;
        public bool KeepPlacing;
    }

    /// <summary>One confirmed placement of this session, for the layer ticks and "Undo last placement".</summary>
    internal sealed class BpPlacementRecord
    {
        public string BlueprintPath;
        public byte Layers;
    }

    /// <summary>
    /// The Blueprints UI controller: one overlay root under the game's overlay canvas holding the selector, the viewer,
    /// menus and dialogs; the toolbar button; and the session state (expanded folders, selection, scroll, sort,
    /// placement ticks and options, the selector's status line). Everything is built on first open and destroyed when
    /// nothing is open, so the cost is zero while closed. Main thread only.
    /// No floating notices: routine confirmations are not shown; necessary messages go in reserved space in the panel
    /// they concern (the selector's status line, the viewer's tabs, a dialog's error line, the capture tool's card) or
    /// in the game's own notification list (<see cref="BpNotify"/>) when no panel is open.
    /// </summary>
    internal static class BpHost
    {
        private const string RootName = "GravitasToolkitBlueprintsUi";

        private static RectTransform root;
        private static BpInputScreen input;
        private static BpSelector selector;
        private static BpViewer viewer;
        private static UiMenu menu;
        private static BpDialog dialog;
        private static bool libraryHooked;
        private static bool failedOnce;

        // Toolbar button.
        private static GameObject toolbarButton;
        private static GameObject toolbarSeparator;
        private static KToggle toolbarToggle;
        private static int toolChangedHandle = -1;

        // Resources / diagnostics column hidden while the selector shows.
        private static readonly BpHudCover hiddenColumn = new BpHudCover();

        // ---- Session state (survives closing the selector; cleared when the colony unloads) ----
        public static readonly HashSet<string> Expanded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public static string SelectedPath;
        public static float TreeScroll;
        public static LibrarySort Sort = LibrarySort.Name;
        public static readonly BpPlaceOptions PlaceOptions = new BpPlaceOptions();
        public static readonly List<BpPlacementRecord> Placements = new List<BpPlacementRecord>();
        public static readonly Dictionary<string, HashSet<string>> StepTicks = new Dictionary<string, HashSet<string>>();

        /// <summary>The last confirmed placement's result and its blueprint (the Place tab's left-out line).</summary>
        public static PlacementResult LastResult;

        public static string LastResultPath;

        /// <summary>The last placement was Outline only (its line says so instead of counting build orders).</summary>
        public static bool LastResultOutline;

        // ---- The selector's status line (one message; newest replaces; cleared by the next action or its ✕) ----
        public static string StatusText { get; private set; }

        public static bool StatusBad { get; private set; }

        public static string StatusActionLabel { get; private set; }

        public static System.Action StatusAction { get; private set; }

        public static bool StatusIsUndo { get; private set; }

        public static RectTransform Root => root;

        public static bool SelectorVisible => selector != null && selector.Visible;

        public static bool ViewerOpen => viewer != null;

        public static BpViewer Viewer => viewer;

        public static BpSelector Selector => selector;

        public static bool MenuOpen => menu != null && menu.IsOpen;

        public static bool DialogOpen => dialog != null && dialog.IsOpen;

        public static UiMenu Menu => menu;

        public static BpDialog Dialog => dialog;

        /// <summary>True while placement started from the viewer runs (the window hides or closes meanwhile).</summary>
        public static bool Placing { get; private set; }

        // ---- Entry points --------------------------------------------------------------------------

        /// <summary>The toolbar button: with the viewer open (or hidden for placing) it stops placing,
        /// closes the viewer and shows the selector; with only the selector open it closes it; otherwise it opens it.</summary>
        public static void ToolbarClicked()
        {
            Guard("Toolbar", () =>
            {
                if (viewer != null)
                {
                    if (viewer.MayDiscard())
                    {
                        StopPlacing();
                        CloseViewer(true);
                    }
                }
                else if (SelectorVisible)
                {
                    CloseSelector();
                }
                else
                {
                    if (BpCaptureTool.IsActive)
                    {
                        SelectTool.Instance?.Activate();
                    }
                    ShowSelector();
                }
                RefreshToolbarState();
            });
        }

        public static void ShowSelector()
        {
            if (!EnsureRoot())
            {
                return;
            }
            if (selector == null)
            {
                selector = BpSelector.Create(root);
            }
            BlueprintLibrary.Refresh();
            selector.Show();
            HideResourcesColumn(true);
            BringToFront();
            RefreshToolbarState();
        }

        /// <summary>Closed by the player: ends the library session (Undo of deletions ends with it).</summary>
        public static void CloseSelector()
        {
            if (selector != null)
            {
                selector.SaveViewState();
                selector.Hide();
            }
            menu?.Close();
            HideResourcesColumn(false);
            // The session ends (and Undo of deletions with it): the status line's message goes too.
            ClearStatus();
            try
            {
                BlueprintLibrary.CloseSession();
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.Ui.CloseSession", e);
            }
            RefreshToolbarState();
            TeardownIfIdle();
        }

        /// <summary>Opens a blueprint in the viewer; the selector hides.</summary>
        public static void OpenBlueprint(LibraryEntry entry, bool place = false)
        {
            Guard("Open", () =>
            {
                if (entry == null || !EnsureRoot())
                {
                    return;
                }
                LoadResult loaded = BlueprintLibrary.Load(entry);
                if (!loaded.Ok)
                {
                    StatusError(LibraryResult.MessageFor(LibraryResult.FromLoad(loaded.Error)));
                    return;
                }
                ClearStatus();
                SelectedPath = entry.RelativePath;
                if (selector != null)
                {
                    selector.SaveViewState();
                    selector.Hide();
                }
                menu?.Close();
                HideResourcesColumn(false);
                if (viewer != null)
                {
                    viewer.Destroy();
                    viewer = null;
                }
                viewer = BpViewer.Create(root, entry, loaded.Blueprint);
                if (loaded.DroppedParts > 0)
                {
                    // Shown in the Details tab.
                    viewer.DroppedParts = loaded.DroppedParts;
                    viewer.PlacementChanged();
                }
                if (string.Equals(LastResultPath, entry.RelativePath, StringComparison.OrdinalIgnoreCase))
                {
                    // Its Place tab now shows what the notification said.
                    BpNotify.ClearLeftOut();
                }
                BringToFront();
                RefreshToolbarState();
                if (place)
                {
                    viewer.PlaceClicked();
                }
            });
        }

        /// <summary>From the game's notification about left-out parts: the blueprint on its Place tab.</summary>
        public static void OpenForPlaceResult(string path)
        {
            Guard("OpenPlaceResult", () =>
            {
                if (Placing || string.IsNullOrEmpty(path) || (viewer != null && viewer.Editing))
                {
                    return;
                }
                if (BpCaptureTool.IsActive)
                {
                    SelectTool.Instance?.Activate();
                }
                if (!(BlueprintLibrary.Find(path) is LibraryEntry entry))
                {
                    return;
                }
                OpenBlueprint(entry);
                if (viewer != null && string.Equals(viewer.LibraryPath, path, StringComparison.OrdinalIgnoreCase))
                {
                    viewer.ShowPlaceResult();
                }
            });
        }

        /// <summary>The viewer's ✕ (or the toolbar button): the selector comes back as it was.</summary>
        public static void CloseViewer(bool showSelector)
        {
            if (viewer != null)
            {
                viewer.Destroy();
                viewer = null;
            }
            BpRenderer.ReleaseCache();
            if (showSelector)
            {
                ShowSelector();
            }
            else
            {
                RefreshToolbarState();
                TeardownIfIdle();
            }
        }

        public static void StartCapture()
        {
            Guard("Capture", () =>
            {
                menu?.Close();
                dialog?.Close();
                if (!BpCaptureTool.Activate())
                {
                    StatusError(T.StatusCaptureUnavailable);
                }
                RefreshToolbarState();
            });
        }

        /// <summary>The capture tool finished a drag with something in it: the capture opens for a clean-up, not saved yet.</summary>
        public static void CaptureFinished(CaptureResult result)
        {
            Guard("CaptureFinished", () =>
            {
                if (!EnsureRoot())
                {
                    return;
                }
                if (result?.Blueprint == null)
                {
                    return;
                }
                viewer?.Destroy();
                viewer = BpViewer.Create(root, null, result.Blueprint);
                viewer.StartEdit();
                BringToFront();
                RefreshToolbarState();
            });
        }

        /// <summary>Opens the viewer's blueprint in the edit room; false when this game has no space for one.</summary>
        public static bool OpenRoom(BpViewer from)
        {
            menu?.Close();
            return BpEditRoom.Open(from.Blueprint, from.DisplayName, inRoom =>
            {
                if (viewer != null)
                {
                    viewer.SetHiddenForPlacement(inRoom);
                }
            });
        }

        /// <summary>The room's Save: an edited blueprint is written over, an unsaved capture gets its name first.</summary>
        public static void SaveRoom(BpEditRoom room)
        {
            Blueprint result = room.Result();
            if (viewer.Entry == null)
            {
                BpDialogs.ShowSave(result, entry => room.Leave(() => Guard("RoomSaved", () => CaptureSaved(entry))));
                return;
            }
            string path = viewer.Entry.RelativePath;
            LibraryResult written = BlueprintLibrary.Overwrite(viewer.Entry, result);
            if (written.Ok)
            {
                room.Leave(() => Reopen(path));
            }
            else
            {
                BpRoomBar.Say(written.Message);
            }
        }

        public static void SaveRoomCopy(BpEditRoom room)
        {
            BpDialogs.ShowSave(room.Result(), entry => room.Leave(() => OpenBlueprint(entry)));
        }

        private static void Reopen(string path)
        {
            if (BlueprintLibrary.Find(path) is LibraryEntry entry)
            {
                OpenBlueprint(entry);
            }
        }

        /// <summary>The unsaved capture is dropped and the capture tool starts again.</summary>
        public static void CaptureAgain()
        {
            if (viewer == null || viewer.MayDiscard())
            {
                CloseViewer(false);
                StartCapture();
            }
        }

        /// <summary>A capture got its name and file: back to the selector, on it.</summary>
        public static void CaptureSaved(LibraryEntry entry)
        {
            CloseViewer(true);
            BpLibraryOps.SelectAndShow(entry);
            Status(string.Format(T.StatusSavedFormat, entry.Name), false, T.Open, () => OpenBlueprint(entry));
        }

        // ---- Placement -------------------------------------------------------------------

        public static void BeginPlacement(PlacementRequest request, bool allLayers)
        {
            BlueprintPlacer placer = BlueprintPlacement.Placer;
            if (placer == null)
            {
                viewer?.ShowPlaceError(T.NoPlacer);
                return;
            }
            placer.Finished -= OnPlacementFinished;
            placer.Finished += OnPlacementFinished;
            Placing = true;
            BpNotify.ClearLeftOut();
            if (viewer != null)
            {
                viewer.PlaceError = null;
                if (allLayers)
                {
                    // All layers: the window closes and nothing reopens by itself.
                    viewer.PlacingAll = true;
                    viewer.SetHiddenForPlacement(true);
                }
                else
                {
                    viewer.SetHiddenForPlacement(true);
                }
            }
            try
            {
                placer.Begin(request);
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.Ui.PlacerBegin", e);
                Placing = false;
                if (viewer != null)
                {
                    viewer.PlacingAll = false;
                    viewer.SetHiddenForPlacement(false);
                    viewer.ShowPlaceError(T.NoPlacer);
                }
            }
            RefreshToolbarState();
        }

        private static void OnPlacementFinished(PlacementResult result)
        {
            Guard("PlacementFinished", () =>
            {
                if (result == null)
                {
                    return;
                }
                if (result.Undone)
                {
                    // The cancelled orders vanish from the map and the Undo link goes: nothing more to say.
                    if (Placements.Count > 0)
                    {
                        Placements.RemoveAt(Placements.Count - 1);
                    }
                    LastResult = null;
                    LastResultPath = null;
                    BpNotify.ClearLeftOut();
                    viewer?.PlacementChanged();
                    return;
                }
                Placing = false;
                string path = viewer?.LibraryPath;
                if (!result.Cancelled || result.Placements > 0)
                {
                    if (result.Placements > 0)
                    {
                        // Shown as one quiet line in the Place tab (counts, then the left-out line with reasons).
                        LastResult = result;
                        LastResultPath = path;
                        LastResultOutline = PlaceOptions.OutlineOnly;
                    }
                    if (result.LayersPlaced != 0 && path != null)
                    {
                        Placements.Add(new BpPlacementRecord { BlueprintPath = path, Layers = result.LayersPlaced });
                    }
                }
                if (viewer != null)
                {
                    if (viewer.PlacingAll)
                    {
                        // All layers: the window closed when Place was clicked and nothing reopens by itself,
                        // whether the placement was made or stopped (the toolbar button brings the
                        // selector back). No panel is left to hold a message: nothing is said when everything was
                        // placed; parts left out go to the game's own notification list (click opens the Place tab).
                        int leftOut = LeftOutParts(result);
                        if (result.Placements > 0 && leftOut > 0 && path != null)
                        {
                            BpNotify.LeftOut(viewer.DisplayName, path, result, leftOut);
                        }
                        viewer.PlacingAll = false;
                        CloseViewer(false);
                    }
                    else
                    {
                        viewer.SetHiddenForPlacement(false);
                        viewer.AfterPartialPlacement(result.Placements > 0);
                    }
                }
                RefreshToolbarState();
            });
        }

        /// <summary>Parts a placement left out (the reasons' total; the blocked count when there are no reasons).</summary>
        public static int LeftOutParts(PlacementResult result)
        {
            int left = 0;
            foreach (PlacementReasonLine line in result.Reasons)
            {
                left += line.Parts;
            }
            return left > 0 ? left : result.Blocked;
        }

        private static void StopPlacing()
        {
            BlueprintPlacer placer = BlueprintPlacement.Placer;
            if (placer != null && placer.IsPlacing)
            {
                try
                {
                    placer.Cancel();
                }
                catch (Exception e)
                {
                    Log.WarnOnce("Blueprints.Ui.PlacerCancel", e);
                }
            }
            Placing = false;
        }

        /// <summary>Layers placed this session for a blueprint (ticks on the layer buttons).</summary>
        public static byte PlacedLayers(string path)
        {
            byte mask = 0;
            foreach (BpPlacementRecord record in Placements)
            {
                if (string.Equals(record.BlueprintPath, path, StringComparison.OrdinalIgnoreCase))
                {
                    mask |= record.Layers;
                }
            }
            return mask;
        }

        public static bool LastPlacementWas(string path)
        {
            return Placements.Count > 0 && string.Equals(Placements[Placements.Count - 1].BlueprintPath, path, StringComparison.OrdinalIgnoreCase);
        }

        // ---- Status line, menus, dialogs ---------------------------------------------------------

        /// <summary>Puts one message in the selector's status line (replacing the previous one), with an optional inline
        /// text button. Shown at once when the selector is open, else the next time it opens (until cleared).</summary>
        public static void Status(string text, bool bad = false, string actionLabel = null, System.Action action = null, bool undo = false)
        {
            StatusText = string.IsNullOrEmpty(text) ? null : text;
            StatusBad = StatusText != null && bad;
            StatusActionLabel = StatusText != null && action != null ? actionLabel : null;
            StatusAction = StatusActionLabel != null ? action : null;
            StatusIsUndo = StatusAction != null && undo;
            selector?.RefreshStatus();
        }

        public static void StatusError(string message)
        {
            Status(message, true);
        }

        /// <summary>The next action replaces the line: routine successes clear it.</summary>
        public static void ClearStatus()
        {
            if (StatusText != null)
            {
                Status(null);
            }
        }

        /// <summary>The status line's inline button (or Ctrl+Z when it is an Undo). The line clears first, so a
        /// message from the action itself (an Undo that failed) replaces it.</summary>
        public static void RunStatusAction()
        {
            System.Action action = StatusAction;
            ClearStatus();
            if (action != null)
            {
                Guard("StatusAction", () => action());
            }
        }

        public static bool UndoPending => StatusIsUndo && StatusAction != null;

        public static UiMenu GetMenu()
        {
            if (!EnsureRoot())
            {
                return null;
            }
            if (menu == null)
            {
                menu = UiMenu.Create(root, false);
            }
            return menu;
        }

        public static BpDialog GetDialog()
        {
            if (!EnsureRoot())
            {
                return null;
            }
            if (dialog == null)
            {
                dialog = BpDialog.Create(root);
            }
            return dialog;
        }

        // ---- Root ------------------------------------------------------------------------------

        private static bool EnsureRoot()
        {
            if (root != null)
            {
                return true;
            }
            try
            {
                GameObject canvas = GameScreenManager.Instance != null ? GameScreenManager.Instance.ssOverlayCanvas : null;
                if (canvas == null)
                {
                    return false;
                }
                root = UiKit.Fill(canvas.transform, RootName);
                root.gameObject.AddComponent<BpRootBehaviour>();
                RectTransform inputRt = UiKit.Rect(root, "Input");
                UiKit.Place(inputRt, 0f, 0f, 0f, 0f);
                input = inputRt.gameObject.AddComponent<BpInputScreen>();
                input.Activate();
                if (!libraryHooked)
                {
                    BlueprintLibrary.Changed += OnLibraryChanged;
                    libraryHooked = true;
                }
                return true;
            }
            catch (Exception e)
            {
                Fail("Root", e);
                return false;
            }
        }

        public static void BringToFront()
        {
            if (root != null)
            {
                root.SetAsLastSibling();
            }
        }

        /// <summary>Destroys the overlay when nothing is shown, so a closed UI costs nothing.</summary>
        private static void TeardownIfIdle()
        {
            if (root == null || SelectorVisible || viewer != null || DialogOpen)
            {
                return;
            }
            DestroyAll();
        }

        private static void DestroyAll()
        {
            if (libraryHooked)
            {
                BlueprintLibrary.Changed -= OnLibraryChanged;
                libraryHooked = false;
            }
            if (root != null)
            {
                UnityEngine.Object.Destroy(root.gameObject);
            }
            root = null;
            input = null;
            selector = null;
            viewer = null;
            menu = null;
            dialog = null;
            BpRenderer.ReleaseCache();
            UiArt.ReportMissing();
        }

        /// <summary>Feature turned off: close everything, stop placing and capturing, remove the button.</summary>
        public static void CloseAll()
        {
            StopPlacing();
            if (BpCaptureTool.IsActive)
            {
                SelectTool.Instance?.Activate();
            }
            HideResourcesColumn(false);
            bool sessionOpen = SelectorVisible;
            DestroyAll();
            if (sessionOpen)
            {
                BlueprintLibrary.CloseSession();
            }
            Status(null);
            BpNotify.ClearLeftOut();
            RemoveToolbarButton();
        }

        /// <summary>Before a scene load: the overlay dies with the scene; forget it and the colony's session state.</summary>
        public static void ForgetColony()
        {
            if (SelectorVisible)
            {
                BlueprintLibrary.CloseSession();
            }
            if (libraryHooked)
            {
                BlueprintLibrary.Changed -= OnLibraryChanged;
                libraryHooked = false;
            }
            root = null;
            input = null;
            selector = null;
            viewer = null;
            menu = null;
            dialog = null;
            toolbarButton = null;
            toolbarSeparator = null;
            toolbarToggle = null;
            toolChangedHandle = -1;
            hiddenColumn.Forget();
            Placements.Clear();
            StepTicks.Clear();
            LastResult = null;
            LastResultPath = null;
            LastResultOutline = false;
            Status(null);
            BpNotify.Forget();
            // Finished is not raised when the colony unloads while placing: the hidden/placing state resets here.
            Placing = false;
            BpRenderer.ReleaseCache();
        }

        private static void OnLibraryChanged()
        {
            Guard("LibraryChanged", () =>
            {
                selector?.LibraryChanged();
                dialog?.LibraryChanged();
            });
        }

        public static void ScreenResized()
        {
            Guard("Resize", () =>
            {
                selector?.Relayout();
                viewer?.Revalidate();
                dialog?.Relayout();
            });
        }

        public static void AppFocused()
        {
            if (SelectorVisible)
            {
                Guard("Focus", BlueprintLibrary.Refresh);
            }
        }

        /// <summary>Runs a UI action; a failure is logged once, everything is closed and the game stays usable.</summary>
        public static void Guard(string what, System.Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Fail(what, e);
            }
        }

        private static void Fail(string what, Exception e)
        {
            Log.WarnOnce("Blueprints.Ui." + what, e);
            if (!failedOnce)
            {
                failedOnce = true;
            }
            try
            {
                StopPlacing();
                BpEditRoom.Current?.Leave();
                HideResourcesColumn(false);
                bool hadRoot = root != null;
                DestroyAll();
                if (hadRoot)
                {
                    // The window vanished and no panel is left: one entry in the game's notification list says why.
                    BpNotify.UiFailed();
                }
                RefreshToolbarState();
            }
            catch (Exception e2)
            {
                Log.WarnOnce("Blueprints.Ui.FailCleanup", e2);
            }
        }

        // ---- Escape and the mouse wheel (from BpInputScreen) ---------------------------------------

        /// <summary>Escape closes the innermost thing: a menu, a drag, a dialog, a rename, the clicked part.</summary>
        public static bool HandleEscape()
        {
            if (menu != null && menu.IsOpen)
            {
                menu.Close();
                return true;
            }
            if (selector != null && selector.CancelDrag())
            {
                return true;
            }
            if (dialog != null && dialog.IsOpen)
            {
                dialog.Back();
                return true;
            }
            if (selector != null && selector.Visible && selector.CancelRename())
            {
                return true;
            }
            if (BpEditRoom.IsOpen)
            {
                // The game's own order first (a tool, a selection, an overlay); BpRoomBar.Escape comes last.
                return false;
            }
            if (viewer != null && viewer.EditEscape())
            {
                return true;
            }
            if (viewer != null && viewer.ClearSelectedPart())
            {
                return true;
            }
            return false;
        }

        /// <summary>True when a modal-like state needs Escape before the game's own screens and tools.</summary>
        public static bool WantsKeysFirst => MenuOpen || DialogOpen || (selector != null && selector.Busy);

        public static bool PointerOverUi(Vector2 screen)
        {
            return (selector != null && selector.Visible && UiKit.Contains(selector.Panel, screen))
                || (viewer != null && viewer.ContainsScreenPoint(screen))
                || (menu != null && menu.IsOpen)
                || (dialog != null && dialog.IsOpen);
        }

        // ---- Resources column ----------------------------------------------------------------------

        private static void HideResourcesColumn(bool hide)
        {
            if (!hide)
            {
                hiddenColumn.Restore();
            }
            else if (!hiddenColumn.Any)
            {
                hiddenColumn.Hide(PinnedResourcesPanel.Instance);
                hiddenColumn.Hide(ColonyDiagnosticScreen.Instance);
            }
        }

        // ---- Toolbar button --------------------------------------------------------------------

        /// <summary>Adds the Blueprints button at the end of the bottom-right tool row (after Disconnect), with a
        /// separator, by cloning the game's large tool icon prefab. Called from ToolMenu.OnSpawn and when the feature
        /// is turned on.</summary>
        public static void CreateToolbarButton(ToolMenu toolMenu)
        {
            if (toolMenu == null || toolbarButton != null)
            {
                return;
            }
            try
            {
                if (toolMenu.basicTools == null || toolMenu.basicTools.Count == 0 || toolMenu.basicTools[0].toggle == null
                    || toolMenu.toolIconLargePrefab == null)
                {
                    return;
                }
                Transform largeSet = toolMenu.basicTools[0].toggle.transform.parent;
                Transform row = largeSet != null ? largeSet.parent : null;
                if (row == null)
                {
                    return;
                }
                RectTransform sep = UiKit.Rect(row, "BlueprintsSeparator");
                UiKit.Image(sep, UiPalette.Separator);
                LayoutElement sepLayout = sep.gameObject.AddComponent<LayoutElement>();
                sepLayout.minWidth = sepLayout.preferredWidth = 1f;
                sepLayout.minHeight = sepLayout.preferredHeight = 34f;
                sepLayout.flexibleWidth = 0f;
                toolbarSeparator = sep.gameObject;

                GameObject button = Util.KInstantiateUI(toolMenu.toolIconLargePrefab, row.gameObject, true);
                button.name = "BlueprintsButton";
                button.transform.SetAsLastSibling();
                Transform fg = button.transform.Find("FG");
                if (fg != null && fg.TryGetComponent(out Image fgImage))
                {
                    fgImage.sprite = BpIcons.Blueprint;
                }
                Transform text = button.transform.Find("Text");
                if (text != null && text.TryGetComponent(out LocText label))
                {
                    label.text = T.ButtonName;
                    // One line under the icon like the game's own tools; a longer name shrinks instead of wrapping.
                    label.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                    label.fontSizeMax = label.fontSize;
                    label.fontSizeMin = Mathf.Max(8f, Mathf.Floor(label.fontSize * 0.6f));
                    label.enableAutoSizing = true;
                }
                if (button.TryGetComponent(out ToolTip tip))
                {
                    tip.ClearMultiStringTooltip();
                    tip.AddMultiStringTooltip(T.ButtonName, toolMenu.TooltipHeader);
                    tip.AddMultiStringTooltip(T.ButtonTooltip, toolMenu.ToggleToolTipTextStyleSetting);
                }
                toolbarToggle = button.GetComponent<KToggle>();
                if (toolbarToggle != null && toolbarToggle.soundPlayer != null)
                {
                    toolbarToggle.soundPlayer.Enabled = false;
                }
                // Our own click handler: the KToggle keeps its look and sounds, we set its state.
                UiPointer pointer = button.AddComponent<UiPointer>();
                pointer.Click = e =>
                {
                    if (e.button == PointerEventData.InputButton.Left)
                    {
                        ToolbarClicked();
                    }
                };
                toolbarButton = button;
                if (Game.Instance != null && toolChangedHandle < 0)
                {
                    // Keeps the button's look in step with the capture tool.
                    toolChangedHandle = Game.Instance.Subscribe((int)GameHashes.ActiveToolChanged, data => RefreshToolbarState());
                }
                RefreshToolbarState();
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.Ui.ToolbarButton", e);
                RemoveToolbarButton();
            }
        }

        public static void RemoveToolbarButton()
        {
            if (toolbarButton != null)
            {
                UnityEngine.Object.Destroy(toolbarButton);
            }
            if (toolbarSeparator != null)
            {
                UnityEngine.Object.Destroy(toolbarSeparator);
            }
            toolbarButton = null;
            toolbarSeparator = null;
            toolbarToggle = null;
            if (toolChangedHandle >= 0 && Game.Instance != null)
            {
                Game.Instance.Unsubscribe(toolChangedHandle);
            }
            toolChangedHandle = -1;
        }

        public static void RefreshToolbarState()
        {
            if (toolbarToggle == null)
            {
                return;
            }
            try
            {
                bool on = SelectorVisible || viewer != null || BpCaptureTool.IsActive || Placing;
                if (on)
                {
                    toolbarToggle.isOn = true;
                }
                else
                {
                    toolbarToggle.isOn = false;
                    toolbarToggle.Deselect();
                }
                toolbarToggle.ForceUpdateVisualState();
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.Ui.ToolbarState", e);
            }
        }

        /// <summary>The rectangle the selector docks into, in root units: right edge, between the overlay buttons and
        /// the tool row. Measured from the game's panels each time; fixed fallbacks when they are missing.</summary>
        public static void DockArea(out float top, out float bottom)
        {
            top = 110f;
            bottom = 150f;
            if (root == null)
            {
                return;
            }
            try
            {
                float height = root.rect.height;
                RectTransform pc = PcHud.PcHud.Serves ? PcHud.PcHudLayer.Root : null;
                if (pc != null)
                {
                    top = -EdgeOf(pc, PcHud.PcColumn.Top);
                    bottom = height + EdgeOf(pc, PcHud.PcLayout.RightStackTop - PcHud.PcLayout.Gap);
                    return;
                }
                RectTransform overlay = OverlayMenu.Instance != null ? OverlayMenu.Instance.transform as RectTransform : null;
                if (overlay != null && overlay.gameObject.activeInHierarchy)
                {
                    top = Mathf.Max(40f, -BottomOf(overlay) + 6f);
                }
                RectTransform world = WorldSelector.Instance != null ? WorldSelector.Instance.transform as RectTransform : null;
                if (world != null && world.gameObject.activeInHierarchy)
                {
                    top = Mathf.Max(top, -BottomOf(world) + 6f);
                }
                if (toolbarButton != null && toolbarButton.transform.parent is RectTransform row)
                {
                    bottom = Mathf.Max(60f, height + TopOf(row) + 8f);
                }
                if (top > height * 0.5f)
                {
                    top = 110f;
                }
                if (bottom > height * 0.5f)
                {
                    bottom = 150f;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.Ui.DockArea", e);
            }
        }

        private static readonly Vector3[] corners = new Vector3[4];

        /// <summary>A height of the PC interface (from its top, down) in root units from the root's top (negative down).</summary>
        private static float EdgeOf(RectTransform pc, float y)
        {
            return UiKit.Local(root, RectTransformUtility.WorldToScreenPoint(null, pc.TransformPoint(0f, pc.rect.yMax - y, 0f))).y;
        }

        /// <summary>A panel's lowest edge in root units from the root's top (negative down).</summary>
        private static float BottomOf(RectTransform rt)
        {
            rt.GetWorldCorners(corners);
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, corners[0]);
            Vector2 local = UiKit.Local(root, screen);
            return local.y;
        }

        /// <summary>A panel's top edge in root units from the root's top (negative down).</summary>
        private static float TopOf(RectTransform rt)
        {
            rt.GetWorldCorners(corners);
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, corners[1]);
            Vector2 local = UiKit.Local(root, screen);
            return local.y;
        }
    }

    /// <summary>Lives on the overlay root: screen-size changes and the game window regaining focus.</summary>
    internal sealed class BpRootBehaviour : MonoBehaviour
    {
        private Vector2 lastSize;

        private void OnRectTransformDimensionsChange()
        {
            RectTransform rt = transform as RectTransform;
            if (rt == null)
            {
                return;
            }
            Vector2 size = rt.rect.size;
            if ((size - lastSize).sqrMagnitude > 0.5f)
            {
                lastSize = size;
                BpHost.ScreenResized();
            }
        }

        private void OnApplicationFocus(bool focus)
        {
            if (focus)
            {
                BpHost.AppFocused();
            }
        }
    }

    /// <summary>
    /// The UI's input handler in the game's screen stack: Escape for menus, drags, dialogs and renames, and the mouse
    /// wheel kept from zooming the camera while the pointer is over our panels. It sits on an empty child of the
    /// overlay root, not on the panels' ancestors, so a panel-moving mod (which moves the KScreen above what is clicked)
    /// never finds our windows: the viewer keeps its own move/resize/park rule.
    /// </summary>
    internal sealed class BpInputScreen : KScreen
    {
        public override float GetSortKey()
        {
            // Above the tool menu (5) while a menu, dialog, drag or rename is open, so Escape reaches us first.
            return BpHost.WantsKeysFirst ? 21f : 0f;
        }

        public override void OnKeyDown(KButtonEvent e)
        {
            if (e.Consumed)
            {
                return;
            }
            try
            {
                if (e.IsAction(Action.Escape) && BpHost.HandleEscape())
                {
                    e.TryConsume(Action.Escape);
                    return;
                }
                if ((e.IsAction(Action.ZoomIn) || e.IsAction(Action.ZoomOut)) && BpHost.PointerOverUi(KInputManager.GetMousePos()))
                {
                    if (!e.TryConsume(Action.ZoomIn))
                    {
                        e.TryConsume(Action.ZoomOut);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.WarnOnce("Blueprints.Ui.Keys", ex);
            }
        }

        public override void OnKeyUp(KButtonEvent e)
        {
        }
    }

    /// <summary>
    /// Entries in the game's own notification list (NotificationScreen, the left-side list), for the two cases where no
    /// Blueprints panel is open to hold a necessary message: parts left out by an all-layers placement (the window has
    /// closed by design) and the window closing after an error. Posted the way the game and GravitasToolkit's other features
    /// post (no Notifier, expires false, dismiss button, clear on click). At most one of each at a time.
    /// </summary>
    internal static class BpNotify
    {
        private static Notification leftOut;
        private static Notification uiFailed;

        public static void LeftOut(string blueprintName, string path, PlacementResult result, int parts)
        {
            ClearLeftOut();
            List<string> lines = new List<string>();
            foreach (PlacementReasonLine line in result.Reasons)
            {
                string text = string.IsNullOrEmpty(line.Text) ? line.Reason.ToString() : line.Text;
                lines.Add(text + "  " + string.Format(T.CountFormat, line.Parts));
            }
            string tooltip = T.NotifyLeftOutTooltipHeader + "\n" + string.Join("\n", lines.ToArray()) + "\n\n" + T.NotifyLeftOutTooltipClick;
            leftOut = Post(string.Format(T.NotifyLeftOutFormat, blueprintName, parts), tooltip, data =>
            {
                leftOut = null;
                BpHost.OpenForPlaceResult(path);
            });
        }

        public static void UiFailed()
        {
            Clear(ref uiFailed);
            uiFailed = Post(T.NotifyUiFailed, T.NotifyUiFailedTooltip, data => uiFailed = null);
        }

        public static void ClearLeftOut()
        {
            Clear(ref leftOut);
        }

        /// <summary>The colony unloads: the list goes with it.</summary>
        public static void Forget()
        {
            leftOut = null;
            uiFailed = null;
        }

        private static Notification Post(string title, string tooltip, Notification.ClickCallback click)
        {
            try
            {
                NotificationManager manager = NotificationManager.Instance;
                if (manager == null || Game.IsQuitting())
                {
                    return null;
                }
                // The tooltip callback can get a null list from the alert bar; it ignores both arguments.
                Notification notification = new Notification(title, NotificationType.BadMinor, (list, data) => tooltip,
                    expires: false, custom_click_callback: click, clear_on_click: true, show_dismiss_button: true);
                notification.Time = KTime.Instance != null ? KTime.Instance.UnscaledGameTime : 0f;
                notification.GameTime = Time.time;
                manager.AddNotification(notification);
                return notification;
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.Ui.Notify", e);
                return null;
            }
        }

        private static void Clear(ref Notification notification)
        {
            Notification n = notification;
            notification = null;
            if (n == null || NotificationManager.Instance == null)
            {
                return;
            }
            try
            {
                n.Clear();
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.Ui.NotifyClear", e);
            }
        }
    }
}
