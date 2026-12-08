using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using T = GravitasToolkit.Features.Blueprints.Ui.BlueprintsUiText;

namespace GravitasToolkit.Features.Blueprints.Ui
{
    /// <summary>
    /// The dialogs' sheet (<see cref="UiSheet"/> in the Blueprints root): one dialog at a time, Escape runs Back, the game
    /// is not paused. <see cref="Rebuild"/> re-runs the current builder (state lives with the builder: its closure or its object).
    /// </summary>
    internal sealed class BpDialog : MonoBehaviour
    {
        private UiSheet sheet;
        private System.Action<BpDialog> builder;
        private System.Action back;
        private System.Action libraryChanged;

        public RectTransform Body => sheet.Body;

        public RectTransform Footer => sheet.Footer;

        public bool IsOpen => builder != null;

        public float BodyWidth => sheet.BodyWidth;

        public static BpDialog Create(RectTransform root)
        {
            UiSheet sheet = UiSheet.Create(root, "Dialog", false);
            BpDialog dialog = sheet.gameObject.AddComponent<BpDialog>();
            dialog.sheet = sheet;
            return dialog;
        }

        /// <summary>Shows a dialog. <paramref name="build"/> fills it (call <see cref="Frame"/> first); it runs again on
        /// <see cref="Rebuild"/>. <paramref name="onBack"/> is Escape and the Back button (null: close).</summary>
        public void Open(System.Action<BpDialog> build, System.Action onBack = null, System.Action onLibraryChanged = null)
        {
            builder = build;
            back = onBack;
            libraryChanged = onLibraryChanged;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            BpHost.BringToFront();
            Rebuild();
            KScreenManager.Instance?.RefreshStack();
        }

        public void Rebuild()
        {
            if (builder == null)
            {
                return;
            }
            try
            {
                builder(this);
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.Ui.Dialog", e);
                Close();
            }
        }

        public void Close()
        {
            builder = null;
            back = null;
            libraryChanged = null;
            sheet.Close();
            KScreenManager.Instance?.RefreshStack();
        }

        public void Back()
        {
            System.Action action = back;
            if (action != null)
            {
                action();
            }
            else
            {
                Close();
            }
        }

        public void Relayout()
        {
            if (IsOpen)
            {
                Rebuild();
            }
        }

        public void LibraryChanged()
        {
            libraryChanged?.Invoke();
        }

        /// <summary>Starts the dialog: title (and a subtitle after it), width, an empty body. Finish with <see cref="Finish"/>.</summary>
        public void Frame(string title, string subtitle, float dialogWidth) => sheet.Begin(title, dialogWidth, subtitle);

        /// <summary>Sizes and centres the dialog once the body is <paramref name="bodyHeight"/> tall.</summary>
        public void Finish(float bodyHeight) => sheet.Finish(bodyHeight);

        public UiButton FooterButton(string label, UiButtonKind kind, System.Action onClick, bool left, string tooltip = null, Sprite icon = null)
        {
            return sheet.FooterButton(label, kind, onClick, left, tooltip, icon);
        }

        /// <summary>A field caption (small caps, dim).</summary>
        public float Caption(string text, float y)
        {
            LocText caption = UiKit.Text(Body, "Caption", text.ToUpperInvariant(), UiText.Head(11, UiPalette.Dim));
            UiKit.Place(caption.rectTransform, 0f, y, BodyWidth, 16f);
            return y + 18f;
        }
    }

    /// <summary>The Save, Import, Move to and Delete dialogs.</summary>
    internal static class BpDialogs
    {
        // ---- Save (after a capture) ------------------------------------------------------------------

        public static void ShowSave(CaptureResult capture)
        {
            BpDialog dialog = BpHost.GetDialog();
            if (dialog == null || capture?.Blueprint == null)
            {
                return;
            }
            new SaveDialog(dialog, capture.Blueprint).Open();
        }

        /// <summary>The Save dialog's state across rebuilds: name, creator, folder and layers as the player set them.</summary>
        private sealed class SaveDialog
        {
            private readonly BpDialog dialog;
            private readonly Blueprint bp;
            private readonly BlueprintAnalysis analysis;
            private readonly int[] counts;
            private LibraryFolder dest;
            private string name;
            private string creator;
            private byte included;
            private string saveError;
            private TMP_InputField nameField;
            private TMP_InputField creatorField;
            private LocText errorLine;
            private UiButton saveButton;

            public SaveDialog(BpDialog dialog, Blueprint bp)
            {
                this.dialog = dialog;
                this.bp = bp;
                dest = BpLibraryOps.SelectedFolder();
                name = BlueprintLibrary.UniqueName(dest, BlueprintLibrary.MakeSafeName(bp.Name, T.NewFolderName), false);
                creator = bp.Creator ?? string.Empty;
                analysis = BlueprintAnalysis.For(bp);
                counts = analysis.CountByLayer();
                included = analysis.PresentLayers();
            }

            public void Open()
            {
                dialog.Open(Build, BackToCapture, FindFolderAgain);
            }

            private void BackToCapture()
            {
                dialog.Close();
                BpHost.StartCapture();
            }

            /// <summary>A refresh may replace the folder: find it again by its path.</summary>
            private void FindFolderAgain()
            {
                string path = dest != null ? dest.RelativePath : string.Empty;
                dest = BlueprintLibrary.Find(path) as LibraryFolder ?? BlueprintLibrary.Root;
            }

            private void Read()
            {
                if (nameField != null)
                {
                    name = nameField.text;
                }
                if (creatorField != null)
                {
                    creator = creatorField.text;
                }
            }

            private string Error()
            {
                LibraryError error = BlueprintLibrary.ValidateName(name);
                if (error == LibraryError.None && dest != null
                    && !string.Equals(BlueprintLibrary.UniqueName(dest, name.Trim(), false), name.Trim(), StringComparison.Ordinal))
                {
                    error = LibraryError.NameClash;
                }
                return error == LibraryError.None ? null : LibraryResult.MessageFor(error);
            }

            private void Build(BpDialog d)
            {
                d.Frame(T.SaveTitle, null, 460f);
                float w = d.BodyWidth;
                float y = BuildFields(d, w);
                y = BuildLayerChips(d, w, y);
                d.Finish(y);
                BuildFooter(d);
                nameField.onValueChanged.AddListener(NameChanged);
                UiKit.Focus(nameField, true);
            }

            /// <summary>Name with its error line, creator and folder; returns the y below them.</summary>
            private float BuildFields(BpDialog d, float w)
            {
                float y = d.Caption(T.FieldName, 0f);
                nameField = UiField.Plain(d.Body, name, null, BlueprintLibrary.MaxNameLength, 0f, y, w, 26f);
                y += 28f;
                errorLine = UiKit.Text(d.Body, "Error", Error() ?? saveError ?? string.Empty, UiText.Body(11, BpColors.BadText));
                UiKit.Place(errorLine.rectTransform, 0f, y, w, 16f);
                y += 22f;
                y = d.Caption(T.FieldCreatedBy, y);
                creatorField = UiField.Plain(d.Body, creator, T.FieldCreatedByPlaceholder, 64, 0f, y, w, 26f, T.FieldCreatedByTooltip);
                y += 36f;
                y = d.Caption(T.FieldFolder, y);
                UiButton folder = UiButton.Create(d.Body, "Folder", BpLibraryOps.FolderLabel(dest), BpIcons.Folder, 0f, y, w, 26f, null, null, UiButtonKind.Blue, 13, true);
                folder.OnClick = () =>
                {
                    Read();
                    BpLibraryOps.PickFolder((RectTransform)folder.transform, dest, null, picked =>
                    {
                        dest = picked;
                        saveError = null;
                        d.Rebuild();
                    });
                };
                return y + 36f;
            }

            /// <summary>One chip per layer the capture holds, wrapping to new rows; returns the y below them.</summary>
            private float BuildLayerChips(BpDialog d, float w, float y)
            {
                y = d.Caption(T.FieldLayers, y);
                float cx = 0f;
                foreach (BlueprintLayer layer in BlueprintLayers.BuildOrder)
                {
                    int n = counts[(int)layer];
                    if (n == 0)
                    {
                        continue;
                    }
                    BlueprintLayer captured = layer;
                    bool on = BlueprintLayers.Contains(included, layer);
                    float chipW = Chip(d.Body, layer, n, on, cx, y, () =>
                    {
                        Read();
                        included ^= BlueprintLayers.Bit(captured);
                        d.Rebuild();
                    });
                    if (cx + chipW > w && cx > 0f)
                    {
                        cx = 0f;
                        y += 28f;
                        Transform last = d.Body.GetChild(d.Body.childCount - 1);
                        ((RectTransform)last).anchoredPosition = new Vector2(0f, -y);
                    }
                    cx += chipW + 5f;
                }
                y += 26f;
                if (included == 0)
                {
                    LocText none = UiKit.Text(d.Body, "None", T.NoLayersLeft, UiText.Body(11, BpColors.BadText));
                    UiKit.Place(none.rectTransform, 0f, y + 4f, w, 16f);
                    y += 20f;
                }
                return y;
            }

            private void BuildFooter(BpDialog d)
            {
                d.FooterButton(T.Back, UiButtonKind.Blue, BackToCapture, true, T.BackTooltip);
                saveButton = d.FooterButton(T.Save, UiButtonKind.Pink, Save, false);
                saveButton.Disabled = Error() != null || included == 0;
                d.FooterButton(T.Cancel, UiButtonKind.Blue, d.Close, false);
            }

            private void NameChanged(string text)
            {
                name = text;
                saveError = null;
                string message = Error();
                UiKit.SetText(errorLine, message ?? string.Empty);
                saveButton.Disabled = message != null || included == 0;
            }

            private void Save()
            {
                Read();
                if (Error() != null || included == 0)
                {
                    dialog.Rebuild();
                    return;
                }
                Blueprint toSave = included == analysis.PresentLayers() ? bp : BlueprintTransforms.KeepLayers(bp, included);
                toSave.Name = name.Trim();
                toSave.Creator = (creator ?? string.Empty).Trim();
                toSave.Touch();
                LibraryResult result = BlueprintLibrary.Save(dest ?? BlueprintLibrary.Root, name.Trim(), toSave, out LibraryEntry entry);
                if (!result.Ok)
                {
                    // In the dialog's own error line, under the name.
                    saveError = result.Message;
                    dialog.Rebuild();
                    return;
                }
                dialog.Close();
                BpLibraryOps.SelectAndShow(entry);
                LibraryEntry saved = entry;
                BpHost.Status(string.Format(T.StatusSavedFormat, entry.Name), false, T.Open, () => BpHost.OpenBlueprint(saved));
            }
        }

        /// <summary>A layer chip (icon, short name, count); returns its width.</summary>
        private static float Chip(RectTransform parent, BlueprintLayer layer, int count, bool on, float x, float y, System.Action toggle)
        {
            RectTransform rt = UiKit.Rect(parent, "Chip");
            LocText label = UiKit.Text(rt, "Label", BpViewer.ShortName(layer), UiText.Body(12, UiPalette.Text));
            LocText number = UiKit.Text(rt, "Count", count.ToString(), UiText.Body(11, UiPalette.Text), TextAlignmentOptions.Center);
            float lw = UiText.Width(label);
            float nw = Mathf.Max(18f, UiText.Width(number) + 10f);
            float width = 6f + 16f + 5f + lw + 5f + nw + 6f;
            UiKit.Place(rt, x, y, width, 24f);
            Image back = UiKit.Image(rt, on ? UiPalette.Pink : UiPalette.Blue, UiGlyphs.Pill, true);
            back.rectTransform.SetAsFirstSibling();
            UiButton button = rt.gameObject.AddComponent<UiButton>();
            button.Background = back;
            button.On = on;
            button.OnClick = toggle;
            UiKit.Icon(rt, "Icon", BpIcons.Layer(layer), Color.white, 6f, 4f, 16f);
            UiKit.Place(label.rectTransform, 27f, 0f, lw, 24f);
            RectTransform pill = UiKit.Rect(rt, "CountBack");
            UiKit.Place(pill, 27f + lw + 5f, 4f, nw, 16f);
            UiKit.Image(pill, BpColors.PillShade, UiGlyphs.Pill);
            number.rectTransform.SetParent(pill, false);
            UiKit.Stretch(number.rectTransform);
            UiKit.Tip(rt.gameObject, string.Format(T.LayerChipTooltipFormat, BlueprintLayers.DisplayName(layer)));
            button.Refresh();
            return width;
        }

        // ---- Import ------------------------------------------------------------------------------------

        public static void ShowImport(LibraryFolder destination)
        {
            BpDialog dialog = BpHost.GetDialog();
            if (dialog == null)
            {
                return;
            }
            string text = string.Empty;
            string pasted = null;
            string error = null;
            TMP_InputField field = null;
            LibraryFolder dest = destination ?? BlueprintLibrary.Root;

            void Build(BpDialog d)
            {
                d.Frame(T.ImportTitle, BpLibraryOps.FolderLabel(dest), 460f);
                float w = d.BodyWidth;
                field = UiField.Plain(d.Body, pasted != null ? string.Format(T.ImportPastedFormat, pasted.Length) : text,
                    T.ImportPlaceholder, 20000, 0f, 0f, w - 70f, 26f);
                field.onValueChanged.AddListener(value =>
                {
                    if (pasted != null && value != string.Format(T.ImportPastedFormat, pasted.Length))
                    {
                        pasted = null;
                    }
                    text = value;
                });
                UiButton.Create(d.Body, "Paste", T.ImportPaste, null, w - 64f, 0f, 64f, 26f, () =>
                {
                    string clip = GUIUtility.systemCopyBuffer ?? string.Empty;
                    if (clip.Length > 20000)
                    {
                        // Too long to show in a field: keep it aside and show its length.
                        pasted = clip;
                        text = string.Empty;
                    }
                    else
                    {
                        pasted = null;
                        text = clip;
                    }
                    error = null;
                    d.Rebuild();
                }, T.ImportPasteTooltip, UiButtonKind.Blue, 12);
                LocText err = UiKit.Text(d.Body, "Error", error ?? string.Empty, UiText.Body(12, BpColors.BadText), TextAlignmentOptions.TopLeft, true);
                UiKit.Place(err.rectTransform, 0f, 32f, w, 34f);
                d.Finish(66f);
                d.FooterButton(T.ImportOpenFolder, UiButtonKind.Blue, () =>
                {
                    string refused = BpLibraryOps.TryReveal(dest);
                    if (refused != null)
                    {
                        // In the dialog's own error line.
                        error = refused;
                        d.Rebuild();
                    }
                }, true, T.ImportOpenFolderTooltip, UiGlyphs.External);
                d.FooterButton(T.ImportGo, UiButtonKind.Pink, () =>
                {
                    string source = pasted ?? (field != null ? field.text : text);
                    LibraryResult result = BlueprintLibrary.ImportText(source, dest, out LibraryEntry entry);
                    if (!result.Ok)
                    {
                        error = result.Message;
                        text = pasted == null ? source : text;
                        d.Rebuild();
                        return;
                    }
                    d.Close();
                    BpLibraryOps.SelectAndShow(entry);
                    LibraryEntry imported = entry;
                    BpHost.Status(string.Format(T.StatusImportedFormat, entry.Name), false, T.Open, () => BpHost.OpenBlueprint(imported));
                }, false);
                d.FooterButton(T.Cancel, UiButtonKind.Blue, d.Close, false);
                UiKit.Focus(field, false);
            }

            dialog.Open(Build, null, () =>
            {
                dest = BlueprintLibrary.Find(dest.RelativePath) as LibraryFolder ?? BlueprintLibrary.Root;
            });
        }

        // ---- Move to -----------------------------------------------------------------------------------

        public static void ShowMove(LibraryNode node)
        {
            BpDialog dialog = BpHost.GetDialog();
            if (dialog == null || node == null || node.Parent == null)
            {
                return;
            }
            string nodePath = node.RelativePath;
            string nodeName = node.Name;
            LibraryFolder selected = node.Parent;
            string folderError = null;

            void Build(BpDialog d)
            {
                LibraryNode current = BlueprintLibrary.Find(nodePath);
                if (current == null || current.Parent == null)
                {
                    d.Close();
                    return;
                }
                d.Frame(T.MoveTitle, nodeName, 420f);
                float w = d.BodyWidth;
                RectTransform box = UiKit.Rect(d.Body, "Tree");
                UiKit.Place(box, 0f, 0f, w, 260f);
                UiKit.Panel(box, UiPalette.Well, true);
                RectTransform clip = UiKit.Fill(box, "Clip", 4f, 4f, 4f, 4f);
                UiScroll scroll = UiScroll.Create(clip, "Scroll");
                float y = 0f;
                List<LibraryFolder> folders = new List<LibraryFolder>();
                BpLibraryOps.AllFolders(BlueprintLibrary.Root, folders);
                foreach (LibraryFolder folder in folders)
                {
                    bool disabled = current.IsFolder && BpLibraryOps.IsInside((LibraryFolder)current, folder);
                    RectTransform row = UiKit.Rect(scroll.Content, "Folder");
                    UiKit.Place(row, 0f, y, w - 18f, 24f);
                    UiButton button = row.gameObject.AddComponent<UiButton>();
                    button.Background = UiKit.Panel(row, Color.clear, true);
                    button.Kind = UiButtonKind.Flat;
                    button.On = folder == selected;
                    button.Disabled = disabled;
                    LibraryFolder captured = folder;
                    button.OnClick = () =>
                    {
                        selected = captured;
                        d.Rebuild();
                    };
                    float indent = 6f + folder.Depth * 16f;
                    UiKit.Icon(row, "Icon", folder.Depth == 0 ? BpIcons.Blueprint : BpIcons.Folder, Color.white, indent, 4f, 16f);
                    string label = BpLibraryOps.FolderName(folder) + (folder == current.Parent ? "  " + T.MoveNow : string.Empty);
                    LocText text = UiKit.Text(row, "Name", label, UiText.Body(13, UiPalette.Text));
                    UiKit.Place(text.rectTransform, indent + 22f, 0f, w - indent - 44f, 24f);
                    button.Refresh();
                    y += 25f;
                }
                scroll.ContentHeight = y;
                UiButton.Create(d.Body, "NewFolder", T.MoveNewFolder, BpIcons.Folder, 0f, 268f, 230f, 24f, () =>
                {
                    LibraryFolder parent = selected ?? BlueprintLibrary.Root;
                    LibraryResult result = BlueprintLibrary.CreateFolder(parent, BlueprintLibrary.UniqueName(parent, T.NewFolderName, true), out LibraryFolder created);
                    if (!result.Ok)
                    {
                        // Beside the button, in space the dialog keeps for it.
                        folderError = result.Message;
                        d.Rebuild();
                        return;
                    }
                    folderError = null;
                    selected = created;
                    d.Rebuild();
                }, null, UiButtonKind.Blue, 12);
                LocText folderErrorText = UiKit.Text(d.Body, "FolderError", folderError ?? string.Empty, UiText.Body(11, BpColors.BadText));
                UiKit.Place(folderErrorText.rectTransform, 238f, 268f, Mathf.Max(10f, w - 238f), 24f);
                d.Finish(294f);
                d.FooterButton(T.Back, UiButtonKind.Blue, d.Close, true);
                UiButton go = d.FooterButton(T.MoveGo, UiButtonKind.Pink, () =>
                {
                    LibraryNode moving = BlueprintLibrary.Find(nodePath);
                    LibraryFolder target = selected;
                    d.Close();
                    if (moving != null && target != null)
                    {
                        BpLibraryOps.Move(moving, target);
                    }
                }, false);
                go.Disabled = selected == current.Parent;
            }

            dialog.Open(Build, null, () =>
            {
                selected = selected != null ? BlueprintLibrary.Find(selected.RelativePath) as LibraryFolder ?? BlueprintLibrary.Root : BlueprintLibrary.Root;
            });
        }

        // ---- Delete a folder with things in it ---------------------------------------------------------

        public static void ShowDeleteFolder(LibraryFolder folder)
        {
            BpDialog dialog = BpHost.GetDialog();
            if (dialog == null || folder == null)
            {
                return;
            }
            string path = folder.RelativePath;

            void Build(BpDialog d)
            {
                LibraryFolder current = BlueprintLibrary.Find(path) as LibraryFolder;
                if (current == null)
                {
                    d.Close();
                    return;
                }
                d.Frame(T.DeleteFolderTitle, null, 440f);
                float w = d.BodyWidth;
                int folders = BpLibraryOps.CountFolders(current);
                string message = folders > 0
                    ? string.Format(T.DeleteFolderFormat, current.Name, current.TotalBlueprints, folders)
                    : string.Format(T.DeleteFolderNoSubFormat, current.Name, current.TotalBlueprints);
                LocText text = UiKit.Text(d.Body, "Text", message, UiText.Body(13, UiPalette.Soft), TextAlignmentOptions.TopLeft, true);
                float h = UiText.WrappedHeight(text, w);
                UiKit.Place(text.rectTransform, 0f, 0f, w, h);
                RectTransform note = UiKit.Rect(d.Body, "Note");
                UiKit.Place(note, 0f, h + 8f, w, 28f);
                UiKit.Panel(note, BpColors.NoteShade);
                UiKit.Rule(note, "Edge", 0f, 0f, 3f, 28f, UiPalette.Warn);
                LocText noteText = UiKit.Text(note, "Text", T.DeleteFilesNote, UiText.Body(12, UiPalette.Soft));
                UiKit.Stretch(noteText.rectTransform, 12f, 0f, 6f, 0f);
                d.Finish(h + 40f);
                d.FooterButton(T.Back, UiButtonKind.Blue, d.Close, true);
                d.FooterButton(T.DeleteGo, UiButtonKind.Red, () =>
                {
                    LibraryNode target = BlueprintLibrary.Find(path);
                    d.Close();
                    if (target != null)
                    {
                        BpLibraryOps.Delete(target);
                    }
                }, false);
            }

            dialog.Open(Build);
        }
    }
}
