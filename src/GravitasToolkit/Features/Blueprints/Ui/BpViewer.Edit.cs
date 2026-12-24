using System;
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
    /// The viewer's edit mode: a box dragged over the drawing (or a click) removes the parts it touches, in the picked
    /// layers only; the colony is never touched. A fresh capture opens in it before it has a name (<see cref="Entry"/>
    /// is null then). Every step is a new blueprint, so the library's loaded one stays as it is until Save.
    /// </summary>
    internal sealed partial class BpViewer
    {
        private const float EditH = 32f;
        private const float EditGap = 4f;
        private const float HintRowH = 20f;

        private struct EditStep
        {
            public Blueprint Blueprint;
            public BlueprintTrim Trim;
        }

        private readonly Stack<EditStep> undo = new Stack<EditStep>();
        private RectTransform editBar;
        private LocText editHint;
        private UiButton undoButton;
        private UiButton cancelButton;
        private UiButton roomButton;
        private UiButton otherButton;
        private UiButton saveButton;
        private UiButton editButton;
        private Image removeBox;
        private Vector2I removeFrom;
        private Vector2I removeTo;
        private bool removing;
        private bool discardAsked;
        private string editError;

        public bool Editing { get; private set; }

        /// <summary>The edit bar's height: in a narrow window its text takes a line of its own.</summary>
        private float EditBarHeight => !Editing ? 0f : narrow ? EditH + HintRowH : EditH;

        public bool HasUnsavedEdits => undo.Count > 0;

        /// <summary>The blueprint's place in the library; empty for a capture not saved yet.</summary>
        public string LibraryPath => Entry != null ? Entry.RelativePath : string.Empty;

        public string DisplayName => Entry != null ? Entry.Name : Blueprint.Name;

        private void BuildEditBar()
        {
            editBar = UiKit.Rect(mainColumn, "Edit");
            UiKit.Image(editBar, UiPalette.Footer);
            editHint = UiKit.Text(editBar, "Hint", string.Empty, UiText.Body(12, UiPalette.Soft));
            undoButton = UiButton.Create(editBar, "Undo", null, UiGlyphs.Undo, 0f, 4f, 28f, 24f, UndoEdit, T.UndoKeyTooltip, UiButtonKind.Blue, 12);
            cancelButton = UiButton.Create(editBar, "Cancel", T.Cancel, null, 0f, 4f, 60f, 24f, CancelEdit, null, UiButtonKind.Blue, 13);
            otherButton = Entry != null
                ? UiButton.Create(editBar, "Copy", T.SaveAsCopy, null, 0f, 4f, 60f, 24f, SaveCopy, null, UiButtonKind.Blue, 13)
                : UiButton.Create(editBar, "Again", T.DragAgain, null, 0f, 4f, 60f, 24f, BpHost.CaptureAgain, null, UiButtonKind.Blue, 13);
            roomButton = UiButton.Create(editBar, "Room", T.RoomEdit, null, 0f, 4f, 60f, 24f, EditClicked, T.RoomEditTooltip, UiButtonKind.Blue, 13);
            saveButton = UiButton.Create(editBar, "Save", T.Save, null, 0f, 4f, 60f, 24f, SaveEdit, null, UiButtonKind.Pink, 13);
            editBar.gameObject.SetActive(false);
            removeBox = UiKit.Image(UiKit.Rect(overlay, "Remove"), BpColors.RemoveBox);
            Image edge = UiKit.Image(UiKit.Fill(removeBox.transform, "Edge"), BpColors.BadText, UiGlyphs.Outline);
            edge.raycastTarget = false;
            removeBox.gameObject.SetActive(false);
        }

        private void LayoutEditBar(float width, float y)
        {
            editBar.gameObject.SetActive(Editing);
            if (!Editing)
            {
                return;
            }
            UiKit.Place(editBar, 0f, y, width, EditBarHeight);
            undoButton.Disabled = undo.Count == 0;
            saveButton.Disabled = Blueprint.Parts.Count == 0 || (Entry != null && undo.Count == 0);
            if (Entry != null)
            {
                otherButton.Disabled = Blueprint.Parts.Count == 0;
            }
            float x = width - 6f;
            roomButton.gameObject.SetActive(Entry == null && BpEditRoom.Possible(Blueprint));
            foreach (UiButton button in new[] { saveButton, otherButton, roomButton, cancelButton, undoButton })
            {
                if (!button.gameObject.activeSelf)
                {
                    continue;
                }
                float w = button.Label != null ? Mathf.Max(52f, UiText.Width(button.Label) + 18f) : 28f;
                x -= w;
                UiKit.Place((RectTransform)button.transform, x, 4f, w, 24f);
                x -= EditGap;
            }
            if (narrow)
            {
                UiKit.Place(editHint.rectTransform, 8f, EditH - 2f, width - 16f, HintRowH);
            }
            else
            {
                UiKit.Place(editHint.rectTransform, 8f, 0f, x - 12f, EditH);
            }
            RefreshHint();
        }

        private void RefreshHint()
        {
            string text = editError;
            if (text == null && discardAsked)
            {
                text = T.EditDiscard;
            }
            editHint.color = text != null ? BpColors.WarnBarText : UiPalette.Soft;
            if (text == null)
            {
                text = T.EditHint;
                if (!AllSelected)
                {
                    List<string> names = new List<string>();
                    foreach (BlueprintLayer layer in BlueprintLayers.BuildOrder)
                    {
                        if (BlueprintLayers.Contains(Selection, layer))
                        {
                            names.Add(ShortName(layer));
                        }
                    }
                    text = string.Format(T.EditHintLayersFormat, string.Join(", ", names.ToArray()));
                }
            }
            UiKit.SetText(editHint, text);
        }

        /// <summary>Edit: the room where there is one, else removing parts from the drawing.</summary>
        private void EditClicked()
        {
            if (!BpHost.OpenRoom(this))
            {
                StartEdit();
            }
        }

        public void StartEdit()
        {
            SelectedCell = null;
            ForgetNotes();
            SwitchMode(true);
            side.Rebuild();
            Redraw();
        }

        /// <summary>Leaves edit mode with the drawing as it is.</summary>
        private void EndEdit()
        {
            StopRemoving();
            undo.Clear();
            ForgetNotes();
            SwitchMode(false);
        }

        /// <summary>The edit bar takes its height from the drawing: one that was all in view stays so.</summary>
        private void SwitchMode(bool editing)
        {
            bool whole = ox >= 0f && oy >= 0f && ox + Blueprint.Width * cs <= viewport.rect.width && oy + Blueprint.Height * cs <= viewport.rect.height;
            Editing = editing;
            Layout(whole);
        }

        private void ForgetNotes()
        {
            discardAsked = false;
            editError = null;
        }

        /// <summary>Asks once before edits are lost. True when there are none, or it was asked just before.</summary>
        public bool MayDiscard()
        {
            if (!Editing || undo.Count == 0 || discardAsked)
            {
                return true;
            }
            editError = null;
            discardAsked = true;
            RefreshHint();
            return false;
        }

        /// <summary>Escape in edit mode: a box being dragged first, then the mode itself.</summary>
        public bool EditEscape()
        {
            if (!Editing)
            {
                return false;
            }
            if (removing)
            {
                StopRemoving();
            }
            else if (MayDiscard())
            {
                CancelEdit();
            }
            return true;
        }

        private void CancelEdit()
        {
            if (Entry == null)
            {
                BpHost.CloseViewer(false);
                return;
            }
            while (undo.Count > 0)
            {
                StepBack();
            }
            EndEdit();
            side.Rebuild();
        }

        // ---- Removing -----------------------------------------------------------------------------------

        private void BeginRemove(PointerEventData e)
        {
            removing = true;
            removeFrom = RawCellAt(e.pressPosition);
            DragRemove(e);
        }

        private void DragRemove(PointerEventData e)
        {
            removeTo = RawCellAt(e.position);
            if (!RemoveArea(out int x0, out int y0, out int x1, out int y1))
            {
                removeBox.gameObject.SetActive(false);
                UiKit.SetText(hoverText, string.Empty);
                return;
            }
            removeBox.gameObject.SetActive(true);
            UiKit.Place(removeBox.rectTransform, ox + x0 * cs, oy + (Blueprint.Height - 1 - y1) * cs, (x1 - x0 + 1) * cs, (y1 - y0 + 1) * cs);
            UiKit.SetText(hoverText, string.Format(T.EditBoxFormat, x1 - x0 + 1, y1 - y0 + 1, PartsIn(x0, y0, x1, y1).Count));
        }

        private void EndRemove()
        {
            bool any = RemoveArea(out int x0, out int y0, out int x1, out int y1);
            StopRemoving();
            if (any)
            {
                RemoveParts(PartsIn(x0, y0, x1, y1));
            }
        }

        private void StopRemoving()
        {
            removing = false;
            removeBox.gameObject.SetActive(false);
            SetHover(null);
            UiKit.SetText(hoverText, string.Empty);
        }

        /// <summary>The dragged box cut to the blueprint; false when it lies outside.</summary>
        private bool RemoveArea(out int x0, out int y0, out int x1, out int y1)
        {
            x0 = Mathf.Max(0, Mathf.Min(removeFrom.x, removeTo.x));
            y0 = Mathf.Max(0, Mathf.Min(removeFrom.y, removeTo.y));
            x1 = Mathf.Min(Blueprint.Width - 1, Mathf.Max(removeFrom.x, removeTo.x));
            y1 = Mathf.Min(Blueprint.Height - 1, Mathf.Max(removeFrom.y, removeTo.y));
            return x0 <= x1 && y0 <= y1;
        }

        private HashSet<int> PartsIn(int x0, int y0, int x1, int y1)
        {
            HashSet<int> found = new HashSet<int>();
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    found.UnionWith(VisiblePartsAt(new Vector2I(x, y)));
                }
            }
            return found;
        }

        private void RemoveParts(HashSet<int> parts)
        {
            if (!Editing || parts.Count == 0 || BpHost.DialogOpen)
            {
                return;
            }
            BpHost.Guard("Edit", () =>
            {
                Blueprint before = Blueprint;
                Blueprint after = BlueprintTransforms.Without(before, parts, out BlueprintTrim trim);
                undo.Push(new EditStep { Blueprint = before, Trim = trim });
                Show(after, trim.Left, trim.Top);
            });
        }

        private void UndoEdit()
        {
            if (Editing && undo.Count > 0 && !BpHost.DialogOpen)
            {
                StepBack();
            }
        }

        private void StepBack()
        {
            EditStep step = undo.Pop();
            Show(step.Blueprint, -step.Trim.Left, -step.Trim.Top);
        }

        /// <summary>Shows another state of the blueprint; what stayed keeps its place on screen.</summary>
        private void Show(Blueprint bp, int columns, int rows)
        {
            bool all = AllSelected;
            Blueprint = bp;
            Analysis = BlueprintAnalysis.For(bp);
            Analysis.Recheck();
            Present = Analysis.PresentLayers();
            Selection = all || (Selection & Present) == 0 ? Present : (byte)(Selection & Present);
            Highlight.Clear();
            HighlightKey = null;
            SelectedCell = null;
            hoverCell = null;
            ox += columns * cs;
            oy += rows * cs;
            ForgetNotes();
            drawingRenderer?.Release();
            drawingRenderer = new BpRenderer(bp);
            BuildLayerButtons();
            LayersChanged();
        }

        // ---- Saving -------------------------------------------------------------------------------------

        private void SaveEdit()
        {
            if (Entry == null)
            {
                BpDialogs.ShowSave(Blueprint.Clone(), BpHost.CaptureSaved);
                return;
            }
            string path = Entry.RelativePath;
            LibraryResult result = BlueprintLibrary.Overwrite(Entry, Blueprint);
            if (!result.Ok)
            {
                editError = result.Message;
                RefreshHint();
                return;
            }
            Entry = BlueprintLibrary.Find(path) as LibraryEntry ?? Entry;
            EndEdit();
            side.Rebuild();
        }

        private void SaveCopy()
        {
            BpDialogs.ShowSave(Blueprint.Clone(), entry => BpHost.OpenBlueprint(entry));
        }
    }
}
