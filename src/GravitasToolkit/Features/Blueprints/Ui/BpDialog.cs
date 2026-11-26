using System;
using System.Collections.Generic;
using PeterHan.PLib.UI;
using GravitasToolkit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using T = GravitasToolkit.Features.Blueprints.Ui.BlueprintsUiText;

namespace GravitasToolkit.Features.Blueprints.Ui
{
    /// <summary>
    /// The modal frame of the mock-up's dialogs: a dimming veil (blocks clicks to the world), a window with a pink
    /// title bar and ✕, a body filled top-down by the caller and a footer of buttons. Escape runs Back. It does not
    /// pause the game. One dialog at a time; <see cref="Rebuild"/> re-runs the current builder (state lives in the
    /// builder's closure).
    /// </summary>
    internal sealed class BpDialog : MonoBehaviour
    {
        public const float BodyPadX = 14f;
        public const float BodyPadY = 12f;
        private RectTransform rootRt;
        private RectTransform window;
        private System.Action<BpDialog> builder;
        private System.Action back;
        private System.Action libraryChanged;
        private float width;

        public RectTransform Body { get; private set; }

        public RectTransform Footer { get; private set; }

        public bool IsOpen => builder != null;

        public float BodyWidth => width - 2f * BodyPadX;

        public static BpDialog Create(RectTransform root)
        {
            RectTransform rt = W.Fill(root, "Dialog");
            W.Image(rt, BpColors.Veil, null, true);
            BpDialog dialog = rt.gameObject.AddComponent<BpDialog>();
            dialog.rootRt = root;
            rt.gameObject.SetActive(false);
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
            if (window != null)
            {
                Destroy(window.gameObject);
                window = null;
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
            if (window != null)
            {
                Destroy(window.gameObject);
                window = null;
            }
            gameObject.SetActive(false);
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

        /// <summary>Starts the window: title bar and an empty body. Finish with <see cref="Finish"/>.</summary>
        public void Frame(string title, string subtitle, float dialogWidth)
        {
            width = dialogWidth;
            window = W.Rect(transform, "Window");
            W.Panel(window, Color.black, true);
            RectTransform inner = W.Fill(window, "Inner", 2f, 2f, 2f, 2f);
            W.Panel(inner, BpColors.Win, true);
            RectTransform bar = W.Rect(inner, "Title");
            bar.anchorMin = new Vector2(0f, 1f);
            bar.anchorMax = new Vector2(1f, 1f);
            bar.pivot = new Vector2(0f, 1f);
            bar.offsetMin = new Vector2(0f, -28f);
            bar.offsetMax = Vector2.zero;
            W.Image(bar, BpColors.Pink);
            LocText titleText = W.Text(bar, "Text", title.ToUpperInvariant(), BpStyle.Ui(15, BpColors.Text, true));
            W.Stretch(titleText.rectTransform, 10f, 0f, 36f, 0f);
            if (!string.IsNullOrEmpty(subtitle))
            {
                float tw = W.TextWidth(titleText);
                LocText sub = W.Text(bar, "Sub", subtitle, BpStyle.Body(12, BpColors.Text));
                W.Stretch(sub.rectTransform, 10f + tw + 8f, 0f, 36f, 0f);
            }
            BpButton close = W.Button(bar, "Close", null, BpGlyphs.Close, 0f, 4f, 26f, 20f, Close, T.Close);
            RectTransform closeRt = (RectTransform)close.transform;
            closeRt.anchorMin = new Vector2(1f, 1f);
            closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-4f, -4f);
            Body = W.Rect(inner, "Body");
            Footer = W.Rect(inner, "Footer");
        }

        /// <summary>Sizes and centres the window once the body is <paramref name="bodyHeight"/> tall.</summary>
        public void Finish(float bodyHeight)
        {
            float height = 28f + BodyPadY + bodyHeight + BodyPadY + 38f + 4f;
            float x = (rootRt.rect.width - width) / 2f;
            float y = Mathf.Max(10f, (rootRt.rect.height - height) / 2f);
            W.Place(window, x, y, width, height);
            W.Place(Body, BodyPadX, 28f + BodyPadY, width - 4f - 2f * BodyPadX, bodyHeight);
            Footer.anchorMin = new Vector2(0f, 0f);
            Footer.anchorMax = new Vector2(1f, 0f);
            Footer.pivot = new Vector2(0f, 0f);
            Footer.offsetMin = Vector2.zero;
            Footer.offsetMax = new Vector2(0f, 38f);
            if (Footer.GetComponent<Image>() == null)
            {
                W.Image(Footer, BpColors.Foot);
                W.Rule(Footer, "Rule", 0f, 0f, width, 1f, Color.black);
            }
        }

        /// <summary>A footer button; left-aligned ones go from the left, the others from the right, in call order.</summary>
        public BpButton FooterButton(string label, Sprite icon, System.Action onClick, bool pink, bool left, ref float cursor, string tooltip = null)
        {
            LocText probe = W.Text(Footer, "Probe", label, BpStyle.Ui(14, BpColors.Text));
            float w = Mathf.Max(64f, W.TextWidth(probe) + (icon != null ? 40f : 28f));
            Destroy(probe.gameObject);
            float x = left ? cursor : width - 4f - cursor - w;
            BpButton button = W.Button(Footer, label, label, icon, x, 7f, w, 24f, onClick, tooltip, pink, 14);
            cursor += w + 6f;
            return button;
        }

        // ---- Field helpers ----------------------------------------------------------------------------

        /// <summary>The mock-up's field caption (small caps, dim).</summary>
        public float Caption(string text, float y)
        {
            LocText caption = W.Text(Body, "Caption", text.ToUpperInvariant(), BpStyle.Ui(11, BpColors.Dim));
            W.Place(caption.rectTransform, 0f, y, BodyWidth, 16f);
            return y + 18f;
        }

        public static TMP_InputField TextField(RectTransform parent, string text, string placeholder, int maxLength, float x, float y, float w, float h,
            string tooltip = null)
        {
            PTextField field = new PTextField("Field")
            {
                Text = text ?? string.Empty,
                PlaceholderText = placeholder,
                MaxLength = maxLength,
                MinWidth = 40,
                TextAlignment = TextAlignmentOptions.MidlineLeft,
                TextStyle = BpStyle.Body(13, BpColors.Text),
                PlaceholderStyle = BpStyle.Body(13, BpColors.Faint),
                BackColor = BpColors.Well,
                ToolTip = tooltip ?? string.Empty,
            };
            GameObject go = field.Build();
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            W.Place(rt, x, y, w, h);
            if (go.TryGetComponent(out Image border))
            {
                border.color = BpColors.FieldBorder;
            }
            TMP_InputField input = go.GetComponent<TMP_InputField>();
            input.caretColor = Color.white;
            input.customCaretColor = true;
            return input;
        }

        public static void Focus(TMP_InputField field, bool selectAll)
        {
            if (field == null)
            {
                return;
            }
            try
            {
                field.Select();
                field.ActivateInputField();
                if (selectAll)
                {
                    field.selectionAnchorPosition = 0;
                    field.selectionFocusPosition = field.text.Length;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.Ui.Focus", e);
            }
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
            Blueprint bp = capture.Blueprint;
            LibraryFolder dest = BpLibraryOps.SelectedFolder();
            string name = BlueprintLibrary.UniqueName(dest, BlueprintLibrary.MakeSafeName(bp.Name, T.NewFolderName), false);
            string creator = bp.Creator ?? string.Empty;
            BlueprintAnalysis analysis = BlueprintAnalysis.For(bp);
            int[] counts = analysis.CountByLayer();
            byte included = analysis.PresentLayers();
            TMP_InputField nameField = null;
            TMP_InputField creatorField = null;
            string saveError = null;

            void Read()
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

            string Error()
            {
                LibraryError error = BlueprintLibrary.ValidateName(name);
                if (error == LibraryError.None && dest != null
                    && !string.Equals(BlueprintLibrary.UniqueName(dest, name.Trim(), false), name.Trim(), StringComparison.Ordinal))
                {
                    error = LibraryError.NameClash;
                }
                return error == LibraryError.None ? null : LibraryResult.MessageFor(error);
            }

            void Build(BpDialog d)
            {
                d.Frame(T.SaveTitle, null, 460f);
                float w = d.BodyWidth;
                float y = d.Caption(T.FieldName, 0f);
                nameField = BpDialog.TextField(d.Body, name, null, BlueprintLibrary.MaxNameLength, 0f, y, w, 26f);
                y += 28f;
                LocText error = W.Text(d.Body, "Error", Error() ?? saveError ?? string.Empty, BpStyle.Body(11, BpColors.BadText));
                W.Place(error.rectTransform, 0f, y, w, 16f);
                y += 22f;
                y = d.Caption(T.FieldCreatedBy, y);
                creatorField = BpDialog.TextField(d.Body, creator, T.FieldCreatedByPlaceholder, 64, 0f, y, w, 26f, T.FieldCreatedByTooltip);
                y += 36f;
                y = d.Caption(T.FieldFolder, y);
                BpButton folder = W.Button(d.Body, "Folder", BpLibraryOps.FolderLabel(dest), BpIcons.Folder, 0f, y, w, 26f, null, null, false, 13, false);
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
                y += 36f;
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
                    LocText none = W.Text(d.Body, "None", T.NoLayersLeft, BpStyle.Body(11, BpColors.BadText));
                    W.Place(none.rectTransform, 0f, y + 4f, w, 16f);
                    y += 20f;
                }
                d.Finish(y);
                float left = 8f;
                d.FooterButton(T.Back, BpGlyphs.Undo, () =>
                {
                    d.Close();
                    BpHost.StartCapture();
                }, false, true, ref left, T.BackTooltip);
                float right = 8f;
                BpButton save = d.FooterButton(T.Save, null, () =>
                {
                    Read();
                    if (Error() != null || included == 0)
                    {
                        d.Rebuild();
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
                        d.Rebuild();
                        return;
                    }
                    d.Close();
                    BpLibraryOps.SelectAndShow(entry);
                    LibraryEntry saved = entry;
                    BpHost.Status(string.Format(T.StatusSavedFormat, entry.Name), false, T.Open, () => BpHost.OpenBlueprint(saved));
                }, true, false, ref right);
                save.Disabled = Error() != null || included == 0;
                d.FooterButton(T.Cancel, null, d.Close, false, false, ref right);
                nameField.onValueChanged.AddListener(text =>
                {
                    name = text;
                    saveError = null;
                    string message = Error();
                    W.SetText(error, message ?? string.Empty);
                    save.Disabled = message != null || included == 0;
                });
                BpDialog.Focus(nameField, true);
            }

            dialog.Open(Build, () =>
            {
                dialog.Close();
                BpHost.StartCapture();
            }, () =>
            {
                // A refresh may replace the folder: find it again by its path.
                string path = dest != null ? dest.RelativePath : string.Empty;
                dest = BlueprintLibrary.Find(path) as LibraryFolder ?? BlueprintLibrary.Root;
            });
        }

        /// <summary>A layer chip (icon, short name, count); returns its width.</summary>
        private static float Chip(RectTransform parent, BlueprintLayer layer, int count, bool on, float x, float y, System.Action toggle)
        {
            RectTransform rt = W.Rect(parent, "Chip");
            LocText label = W.Text(rt, "Label", BpViewer.ShortName(layer), BpStyle.Body(12, BpColors.Text));
            LocText number = W.Text(rt, "Count", count.ToString(), BpStyle.Body(11, BpColors.Text), TextAlignmentOptions.Center);
            float lw = W.TextWidth(label);
            float nw = Mathf.Max(18f, W.TextWidth(number) + 10f);
            float width = 6f + 16f + 5f + lw + 5f + nw + 6f;
            W.Place(rt, x, y, width, 24f);
            Image back = W.Image(rt, on ? BpColors.Pink : BpColors.Blue, BpGlyphs.Pill, true);
            back.rectTransform.SetAsFirstSibling();
            BpButton button = rt.gameObject.AddComponent<BpButton>();
            button.Background = back;
            button.OnColour = BpColors.Pink;
            button.On = on;
            button.OnClick = toggle;
            W.Icon(rt, "Icon", BpIcons.Layer(layer), Color.white, 6f, 4f, 16f);
            W.Place(label.rectTransform, 27f, 0f, lw, 24f);
            RectTransform pill = W.Rect(rt, "CountBack");
            W.Place(pill, 27f + lw + 5f, 4f, nw, 16f);
            W.Image(pill, new Color(0f, 0f, 0f, 0.35f), BpGlyphs.Pill);
            number.rectTransform.SetParent(pill, false);
            W.Stretch(number.rectTransform);
            W.Tooltip(rt.gameObject, string.Format(T.LayerChipTooltipFormat, BlueprintLayers.DisplayName(layer)));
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
                field = BpDialog.TextField(d.Body, pasted != null ? string.Format(T.ImportPastedFormat, pasted.Length) : text,
                    T.ImportPlaceholder, 20000, 0f, 0f, w - 70f, 26f);
                field.onValueChanged.AddListener(value =>
                {
                    if (pasted != null && value != string.Format(T.ImportPastedFormat, pasted.Length))
                    {
                        pasted = null;
                    }
                    text = value;
                });
                W.Button(d.Body, "Paste", T.ImportPaste, null, w - 64f, 0f, 64f, 26f, () =>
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
                }, T.ImportPasteTooltip);
                LocText err = W.Text(d.Body, "Error", error ?? string.Empty, BpStyle.Body(12, BpColors.BadText), TextAlignmentOptions.TopLeft, true);
                W.Place(err.rectTransform, 0f, 32f, w, 34f);
                d.Finish(66f);
                float left = 8f;
                d.FooterButton(T.ImportOpenFolder, BpGlyphs.External, () =>
                {
                    string refused = BpLibraryOps.TryReveal(dest);
                    if (refused != null)
                    {
                        // In the dialog's own error line.
                        error = refused;
                        d.Rebuild();
                    }
                }, false, true, ref left, T.ImportOpenFolderTooltip);
                float right = 8f;
                d.FooterButton(T.ImportGo, null, () =>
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
                }, true, false, ref right);
                d.FooterButton(T.Cancel, null, d.Close, false, false, ref right);
                BpDialog.Focus(field, false);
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
                RectTransform box = W.Rect(d.Body, "Tree");
                W.Place(box, 0f, 0f, w, 260f);
                W.Panel(box, BpColors.Well, true);
                RectTransform clip = W.Fill(box, "Clip", 4f, 4f, 4f, 4f);
                BpScroll scroll = BpScroll.Create(clip, "Scroll");
                float y = 0f;
                List<LibraryFolder> folders = new List<LibraryFolder>();
                BpLibraryOps.AllFolders(BlueprintLibrary.Root, folders);
                foreach (LibraryFolder folder in folders)
                {
                    bool disabled = current.IsFolder && BpLibraryOps.IsInside((LibraryFolder)current, folder);
                    RectTransform row = W.Rect(scroll.Content, "Folder");
                    W.Place(row, 0f, y, w - 18f, 24f);
                    BpButton button = row.gameObject.AddComponent<BpButton>();
                    button.Background = W.Panel(row, Color.clear, true);
                    button.Flat = true;
                    button.On = folder == selected;
                    button.Disabled = disabled;
                    LibraryFolder captured = folder;
                    button.OnClick = () =>
                    {
                        selected = captured;
                        d.Rebuild();
                    };
                    float indent = 6f + folder.Depth * 16f;
                    W.Icon(row, "Icon", folder.Depth == 0 ? BpIcons.Blueprint : BpIcons.Folder, Color.white, indent, 4f, 16f);
                    string label = BpLibraryOps.FolderName(folder) + (folder == current.Parent ? "  " + T.MoveNow : string.Empty);
                    LocText text = W.Text(row, "Name", label, BpStyle.Body(13, BpColors.Text));
                    W.Place(text.rectTransform, indent + 22f, 0f, w - indent - 44f, 24f);
                    button.Refresh();
                    y += 25f;
                }
                scroll.ContentHeight = y;
                W.Button(d.Body, "NewFolder", T.MoveNewFolder, BpIcons.Folder, 0f, 268f, 230f, 24f, () =>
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
                }, null, false, 12, false);
                LocText folderErrorText = W.Text(d.Body, "FolderError", folderError ?? string.Empty, BpStyle.Body(11, BpColors.BadText));
                W.Place(folderErrorText.rectTransform, 238f, 268f, Mathf.Max(10f, w - 238f), 24f);
                d.Finish(294f);
                float left = 8f;
                d.FooterButton(T.Back, BpGlyphs.Undo, d.Close, false, true, ref left);
                float right = 8f;
                BpButton go = d.FooterButton(T.MoveGo, null, () =>
                {
                    LibraryNode moving = BlueprintLibrary.Find(nodePath);
                    LibraryFolder target = selected;
                    d.Close();
                    if (moving != null && target != null)
                    {
                        BpLibraryOps.Move(moving, target);
                    }
                }, true, false, ref right);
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
                LocText text = W.Text(d.Body, "Text", message, BpStyle.Body(13, BpColors.TextSoft), TextAlignmentOptions.TopLeft, true);
                float h = W.WrappedHeight(text, w);
                W.Place(text.rectTransform, 0f, 0f, w, h);
                RectTransform note = W.Rect(d.Body, "Note");
                W.Place(note, 0f, h + 8f, w, 28f);
                W.Panel(note, new Color(0f, 0f, 0f, 0.28f));
                W.Rule(note, "Edge", 0f, 0f, 3f, 28f, BpColors.Warn);
                LocText noteText = W.Text(note, "Text", T.DeleteFilesNote, BpStyle.Body(12, BpColors.TextSoft));
                W.Stretch(noteText.rectTransform, 12f, 0f, 6f, 0f);
                d.Finish(h + 40f);
                float left = 8f;
                d.FooterButton(T.Back, BpGlyphs.Undo, d.Close, false, true, ref left);
                float right = 8f;
                d.FooterButton(T.DeleteGo, null, () =>
                {
                    LibraryNode target = BlueprintLibrary.Find(path);
                    d.Close();
                    if (target != null)
                    {
                        BpLibraryOps.Delete(target);
                    }
                }, true, false, ref right);
            }

            dialog.Open(Build);
        }
    }
}
