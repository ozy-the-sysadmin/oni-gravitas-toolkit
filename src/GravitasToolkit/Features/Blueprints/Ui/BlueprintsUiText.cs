namespace GravitasToolkit.Features.Blueprints.Ui
{
    /// <summary>
    /// Player-facing text of the Blueprints UI (STRINGS.GRAVITASTOOLKIT.BLUEPRINTS.UI).
    /// The data texts are in <see cref="BlueprintsText"/>. The game's own
    /// strings are used where they exist (layer names: STRINGS.UI.TOOLS.FILTERLAYERS; "Show in Explorer" wording per
    /// platform: <see cref="BlueprintLibrary.RevealLabel"/> / <see cref="BlueprintLibrary.OpenFolderLabel"/>).
    /// </summary>
    internal static class BlueprintsUiText
    {
        // ---- The platform's words for showing a file or folder (BlueprintLibrary.RevealLabel / OpenFolderLabel) ----
        public static LocString RevealExplorer = "Show in Explorer";
        public static LocString RevealFinder = "Show in Finder";
        public static LocString RevealFolder = "Show in folder";
        public static LocString OpenExplorer = "Open in Explorer";
        public static LocString OpenFolder = "Open folder";

        // ---- Toolbar button ----
        public static LocString ButtonName = "Blueprints";
        public static LocString ButtonTooltip = "Save areas of your colony as layout blueprints, organise them in folders and place them as build orders.";

        // ---- Selector ----
        public static LocString SelectorTitle = "Blueprints";
        public static LocString RootName = "Blueprints";
        public static LocString Close = "Close";
        public static LocString Capture = "Capture";
        public static LocString CaptureTooltip = "Capture: drag over something you built to save it";
        public static LocString NewFolderTooltip = "New folder, inside the selected folder";
        public static LocString ImportTooltip = "Import blueprint text into the selected folder";
        public static LocString OpenRootTooltipFormat = "{0}: the blueprints folder";
        public static LocString SortTooltip = "Sort";
        public static LocString Search = "Search";
        public static LocString NoMatch = "No match";
        public static LocString EmptyLibrary = "No blueprints yet. Capture something you built, or put blueprint files in the folder (open it with the button above).";
        public static LocString More = "More";
        public static LocString NewFolderName = "New folder";
        public static LocString DamagedFact = "!";
        public static LocString PathSeparator = " › ";

        // ---- Menus ----
        public static LocString MenuOpen = "Open";
        public static LocString MenuPlace = "Place";
        public static LocString MenuCopyText = "Copy as text";
        public static LocString MenuRename = "Rename";
        public static LocString MenuMoveTo = "Move to…";
        public static LocString MenuDuplicate = "Duplicate";
        public static LocString MenuDelete = "Delete";
        public static LocString MenuNewFolderInside = "New folder inside";
        public static LocString MenuNewFolder = "New folder";
        public static LocString MenuImport = "Import…";
        public static LocString MenuSort = "Sort";
        public static LocString KeyRename = "F2";
        public static LocString KeyDelete = "Del";
        public static LocString SortName = "Name";
        public static LocString SortDate = "Date saved";
        public static LocString SortSize = "Size";

        // ---- Status line (selector bottom edge), in-place feedback, notifications ----
        // No floating notices (documentation/blueprints.md, Decisions and why): messages go in the status line or the dialog.
        public static LocString Undo = "Undo";
        public static LocString Open = "Open";
        public static LocString StatusDeletedFormat = "Deleted {0}";
        public static LocString StatusSavedFormat = "Saved {0}";
        public static LocString StatusImportedFormat = "Imported {0}";
        public static LocString StatusCaptureUnavailable = "Capture is not available right now.";
        public static LocString StatusCloseTooltip = "Dismiss";
        public static LocString UndoKeyTooltip = "Undo (Ctrl+Z)";
        public static LocString Copied = "Copied";
        public static LocString CaptureNothing = "Nothing built in that box";
        public static LocString CaptureNothingHint = "Drag over buildings, tiles or pipes";
        public static LocString CaptureFailed = "Capture failed. See the game log.";
        public static LocString DroppedPartsFormat = "{0} parts could not be read and were left out";
        public static LocString NoPlacer = "Placing is not available right now.";
        public static LocString NotifyLeftOutFormat = "Blueprint {0}: {1} parts left out";
        public static LocString NotifyLeftOutTooltipHeader = "Placed with parts left out:";
        public static LocString NotifyLeftOutTooltipClick = "Click to open the blueprint on its Place tab.";
        public static LocString NotifyUiFailed = "Blueprints window closed after an error";
        public static LocString NotifyUiFailedTooltip = "The Blueprints window hit an error and was closed. The game log has the details.";

        // ---- Dialogs ----
        public static LocString Back = "Back";
        public static LocString Cancel = "Cancel";
        public static LocString Save = "Save";
        public static LocString SaveTitle = "Save blueprint";
        public static LocString FieldName = "Name";
        public static LocString FieldCreatedBy = "Created by";
        public static LocString FieldCreatedByPlaceholder = "(no name)";
        public static LocString FieldCreatedByTooltip = "Saved in the file and shown to anyone you share it with. Clear it to stay anonymous.";
        public static LocString FieldFolder = "Folder";
        public static LocString FieldLayers = "Layers";
        public static LocString LayerChipTooltipFormat = "{0}: click to leave it out or put it back";
        public static LocString NoLayersLeft = "Choose at least one layer.";
        public static LocString ImportTitle = "Import";
        public static LocString ImportPlaceholder = "Paste blueprint text";
        public static LocString ImportPaste = "Paste";
        public static LocString ImportPasteTooltip = "Paste the text from the clipboard";
        public static LocString ImportPastedFormat = "{0} characters pasted";
        public static LocString ImportOpenFolder = "Open folder";
        public static LocString ImportOpenFolderTooltip = "Blueprint files put in this folder appear in the list";
        public static LocString ImportGo = "Import";
        public static LocString MoveTitle = "Move to";
        public static LocString MoveNow = "(now)";
        public static LocString MoveNewFolder = "New folder in the selected one";
        public static LocString MoveGo = "Move here";
        public static LocString DeleteFolderTitle = "Delete folder";
        public static LocString DeleteFolderFormat = "Delete the folder {0} and everything in it: {1} blueprints and {2} folders?";
        public static LocString DeleteFolderNoSubFormat = "Delete the folder {0} and everything in it: {1} blueprints?";
        public static LocString DeleteFilesNote = "The files are deleted from disk.";
        public static LocString DeleteGo = "Delete";

        // ---- Capture tool ----
        public static LocString CaptureToolTitle = "CAPTURE BLUEPRINT";
        public static LocString CaptureToolAction = "DRAG TO CAPTURE";
        public static LocString CaptureIdle = "Drag over what you built";
        public static LocString CaptureSizeFormat = "{0} × {1} · {2} parts";
        public static LocString CaptureCutFormat = "{0} cut by the edge, left out";
        public static LocString CaptureClamped = "Boxes are 256 cells at most";

        // ---- Viewer ----
        public static LocString All = "All";
        public static LocString Place = "Place";
        public static LocString PlaceLayersFormat = "Place {0} layers";
        public static LocString PlaceOneLayer = "Place 1 layer";
        public static LocString PlaceAllTooltip = "Place all layers";
        public static LocString PlaceOnlyFormat = "Places only: {0}";
        public static LocString ZoomIn = "Zoom in";
        public static LocString ZoomOut = "Zoom out";
        public static LocString Edit = "Edit";
        public static LocString EditTooltip = "Change this blueprint";
        public static LocString EditHint = "Drag over parts to remove them";
        /// <summary>{0}: layer names, "Liquid, Gas".</summary>
        public static LocString EditHintLayersFormat = "Removes only: {0}";
        /// <summary>{0} × {1}: the box in cells; {2}: the parts it removes.</summary>
        public static LocString EditBoxFormat = "Remove {0} × {1} · {2} parts";
        public static LocString EditDiscard = "Not saved. Do it again to discard your changes.";
        // The edit room.
        public static LocString RoomEdit = "Edit in a room";
        public static LocString RoomEditTooltip = "Move, build and change parts in a room of their own. Your colony waits.";
        public static LocString RoomMove = "Move";
        public static LocString RoomMoveTooltip = "Drag over parts to pick them up, then click to put them down";
        public static LocString RoomRemove = "Remove";
        public static LocString RoomRemoveTooltip = "Drag over parts to remove them";
        public static LocString RoomCutTooltip = "Drag across pipes or wires to part them";
        public static LocString RoomLayers = "Move and Remove take";
        public static LocString RoomLayerTooltipFormat = "Move and Remove take: {0}";
        /// <summary>{0}: how many parts.</summary>
        public static LocString RoomUnknownFormat = "{0} parts can't be shown here. They stay in the blueprint.";
        public static LocString RoomRemoveTitle = "REMOVE PARTS";
        public static LocString RoomDrag = "DRAG";
        public static LocString RoomPartsFormat = "{0} parts";
        public static LocString RoomNothing = "No parts there in the chosen layers";
        public static LocString RoomDiscard = "Not saved. Cancel again to drop your changes.";
        public static LocString SaveAsCopy = "Save as copy";
        public static LocString DragAgain = "Capture again";
        public static LocString Fit = "Fit";
        public static LocString FitTooltip = "Fit";
        public static LocString ResizeTooltip = "Drag to resize";
        public static LocString ShowSideBar = "Show the side bar";
        public static LocString HideSideBar = "Hide the side bar";
        public static LocString LayerTooltipFormat = "{0} · {1}\nClick to {2} the selection";
        public static LocString LayerAdd = "add to";
        public static LocString LayerRemove = "remove from";
        public static LocString LayerPlaced = "Placed";
        public static LocString WarnBadgeFormat = "⚠ {0}";
        public static LocString WarnBadgeTooltipFormat = "{0} can't be built here now\n{1}";
        public static LocString HoverCellFormat = "x {0}, y {1}";
        public static LocString HoverSizeFormat = "{0} × {1}";
        public static LocString HoverMoreFormat = "+{0}";
        public static LocString OpenEnd = "open end";
        public static LocString CarriedFormat = "carried {0}";
        public static LocString EmptyWhenSaved = "empty when saved";
        public static LocString CircuitLoadFormat = "{0} of {1}";
        public static LocString MakesFormat = "makes {0}";
        public static LocString WhileMoving = " while moving";

        // Short layer labels for the buttons (the full game names are in the tooltips).
        public static LocString ShortTiles = "Tiles";
        public static LocString ShortBackground = "Background";
        public static LocString ShortBuildings = "Buildings";
        public static LocString ShortLiquid = "Liquid";
        public static LocString ShortGas = "Gas";
        public static LocString ShortConveyor = "Conveyor";
        public static LocString ShortPower = "Power";
        public static LocString ShortAutomation = "Automation";

        // ---- Side bar ----
        public static LocString TabDetails = "Details";
        public static LocString TabSteps = "Steps";
        public static LocString TabMaterials = "Materials";
        public static LocString TabPlace = "Place";
        public static LocString FactSize = "Size";
        public static LocString FactParts = "Parts";
        public static LocString FactCreatedBy = "Created by";
        public static LocString FactAsteroid = "Asteroid";
        public static LocString FactSaved = "Saved";
        public static LocString SavedCycleFormat = "Cycle {0}";
        public static LocString SizeFormat = "{0} × {1}";
        public static LocString NeedsMakes = "Needs & makes";
        public static LocString Nominal = "nominal";
        public static LocString NominalTooltip = "At full speed, from each building's own figures. Not a simulation: real rates depend on what runs and when.";
        public static LocString FlowPower = "Power";
        public static LocString FlowPowerUsedMadeFormat = "{0} used · {1} made";
        /// <summary>{0}: an amount (power or flow), going into the blueprint's buildings.</summary>
        public static LocString FlowInFormat = "{0} in";
        /// <summary>{0}: an amount coming out of them.</summary>
        public static LocString FlowOutFormat = "{0} out";
        public static LocString FlowHeat = "Heat";
        public static LocString FlowHeatFormat = "{0:0.##} kDTU/s";
        public static LocString FlowPerUseFormat = "{0} in · {1} out";
        public static LocString FlowPerUse = "per use";
        public static LocString FlowPerUseLoopFormat = "per use, +{0} to the loop";
        public static LocString FlowSkippedFormat = "{0} parts from a missing mod not counted";
        public static LocString CircuitFormat = "Circuit {0}";
        public static LocString Circuit = "Circuit";
        public static LocString WireMaxFormat = "wire {0} max";
        public static LocString FromOutside = "From outside";
        public static LocString Load = "Load";
        public static LocString LoadFormat = "{0} / {1}";
        public static LocString Overload = " overload";
        public static LocString NoWire = "no wire";
        public static LocString MovingOnly = " moving only";
        public static LocString CantBuildYet = "Can't build here yet";
        public static LocString PartCardCellFormat = "x {0}, y {1}";
        public static LocString Clear = "Clear";
        public static LocString RowMaterial = "Material";
        public static LocString RowJoins = "Joins";
        public static LocString RowBase = "Base";
        public static LocString RowTurned = "Turned";
        public static LocString RowContents = "Contents";
        public static LocString RowCircuit = "Circuit";
        public static LocString RowPower = "Power";
        public static LocString RowEdge = "Edge";
        public static LocString BaseFormat = "x {0}, y {1} ({2}×{3})";
        public static LocString NoWireAtPort = "No wire at its power port";
        public static LocString ContentNotActive = "Content not active here";
        public static LocString ModNotInstalled = "Mod not installed";
        public static LocString PlannedPart = "Planned when saved (a construction site)";
        public static LocString JoinLeft = "left";
        public static LocString JoinRight = "right";
        public static LocString JoinUp = "up";
        public static LocString JoinDown = "down";
        public static LocString JoinNone = "none";
        public static LocString TurnedR90 = "a quarter turn";
        public static LocString TurnedR180 = "upside down";
        public static LocString TurnedR270 = "three quarter turns";
        public static LocString TurnedFlipH = "mirrored left to right";
        public static LocString TurnedFlipV = "mirrored top to bottom";
        public static LocString HadContextFormat = "Had {0} when saved, not placed";
        public static LocString StepHeaderFormat = "{0}. {1}";
        public static LocString StepCountFormat = "{0}/{1}";
        public static LocString StepTickTooltip = "Tick when built (this session only)";
        public static LocString CountFormat = "×{0}";
        public static LocString AsSaved = "As saved";
        public static LocString AsSavedTooltip = "Use the saved materials (where the colony has them)";
        public static LocString MostInStock = "Most in stock";
        public static LocString MostInStockTooltip = "Swap each material for the one the colony has most of. Swaps apply to placing only; the blueprint file is not changed.";
        public static LocString Undiscovered = "Undiscovered";
        public static LocString SwapManualTooltipFormat = "Swapped for this placement only. The blueprint file keeps {0}.";
        public static LocString SwapAutoTooltipFormat = "This colony has no {0}; {1} is used instead.";
        public static LocString SwapClickTooltipFormat = "Click to swap for another material. Colony has {0}.";
        public static LocString ShortTooltipFormat = "Colony has {0}: Duplicants wait for the rest";
        public static LocString RevertTooltipFormat = "Back to {0}";
        public static LocString ChooserCommon = "Only materials every building here accepts";
        public static LocString ChooserSaved = "saved";
        public static LocString ChooserNone = "No other material fits these buildings.";
        public static LocString MaterialsNone = "Nothing in the chosen layers needs materials.";
        public static LocString ApplySettings = "Apply settings";
        public static LocString ApplySettingsTooltip = "Each building gets its saved settings when it is finished";
        public static LocString DigOpenSpace = "Dig open space";
        public static LocString DigOpenSpaceTooltip = "Also dig natural tiles where the blueprint is open. Tiles under parts are always dug.";
        public static LocString OutlineOnly = "Outline only";
        public static LocString OutlineOnlyTooltip = "Leave a faint outline to build by hand. No build orders.";
        public static LocString Mirror = "Mirror";
        public static LocString MirrorTooltipFormat = "Place it mirrored left to right ({0} while placing)";
        public static LocString MirrorBlockedFormat = "Can't mirror: {0}";
        public static LocString KeepPlacing = "Keep placing";
        public static LocString KeepPlacingTooltip = "Stamp several copies until you right-click or press Esc";
        public static LocString MaterialsSummaryAsSaved = "Materials: as saved";
        public static LocString MaterialsSummarySwappedFormat = "Materials: {0} swapped";
        public static LocString MaterialsSummaryTooltip = "Choose materials in the Materials tab";
        public static LocString LeftOutFormat = "{0} parts can't be built here and will be left out";
        public static LocString UndoLastPlacement = "Undo last placement";
        public static LocString ClearOutlinesFormat = "Remove outlines ({0})";
        public static LocString ClearOutlinesTooltip = "Remove the outlines left on the map by Outline only";
        public static LocString LastPlacementLeftOutFormat = "Last placement: {0} parts left out";
        public static LocString LastPlacementFormat = "Last placement: {0} build orders";
        public static LocString LastPlacementOutline = "Last placement: outline left on the map";
        public static LocString LastPlacementSkippedFormat = ", {0} already there";
        public static LocString LastPlacementBlockedFormat = ", {0} blocked";
        public static LocString LeftOutDetails = "Why";
    }
}
