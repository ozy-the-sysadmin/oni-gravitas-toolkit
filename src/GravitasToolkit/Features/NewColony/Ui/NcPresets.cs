using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using GravitasToolkit.Features.Blueprints.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using T = GravitasToolkit.Features.NewColony.Ui.NcText;

namespace GravitasToolkit.Features.NewColony.Ui
{
    /// <summary>
    /// The footer's Presets list (opens upwards from its button, drawn as the window's menus are): saved presets (a click
    /// loads one as one undo step; hover shows copy, rename, delete), then Save this setup…, Import…, Open folder. Save,
    /// rename and import are dialogs on the window's sheet. Files: <see cref="ColonyPresets"/>.
    /// </summary>
    internal sealed class NcPresets
    {
        private const float ItemH = 22f;
        private const float HeaderH = 20f;
        private const float SeparatorH = 7f;
        private const float Pad = 3f;
        private const float TextX = 25f;
        private const float ActionsW = 3f * 20f + 4f;
        private const int MaxRows = 12;

        private readonly NcWindow host;
        private RectTransform layer;
        private readonly Dictionary<string, string> metaByCode = new Dictionary<string, string>();

        /// <summary>The presets the open list shows (tests).</summary>
        public List<ColonyPreset> Listed { get; private set; } = new List<ColonyPreset>();

        public bool IsOpen => layer != null;

        public NcPresets(NcWindow host)
        {
            this.host = host;
        }

        private ColonyService S => host.Service;

        private UiSheet M => host.Modal;

        public void Toggle()
        {
            if (IsOpen)
            {
                Close();
            }
            else
            {
                Open();
            }
        }

        public void Close()
        {
            if (layer != null)
            {
                UiKit.Destroy(layer);
                layer = null;
            }
        }

        public void Open()
        {
            Close();
            Listed = ColonyPresets.List();
            RectTransform window = host.WindowRect;
            layer = UiKit.Fill(window, "PresetsLayer");
            UiKit.Image(layer, Color.clear, null, true);
            layer.gameObject.AddComponent<UiPointer>().Down = e => Close();

            TextStyleSetting labelStyle = UiText.Body(12, UiPalette.Text);
            TextStyleSetting metaStyle = UiText.Body(11, UiPalette.Faint);
            float maxLabel = Math.Max(UiText.Width(T.PresetSave, labelStyle), Math.Max(UiText.Width(T.PresetImport, labelStyle), UiText.Width(T.PresetOpenFolder, labelStyle)));
            float maxMeta = 0f;
            foreach (ColonyPreset preset in Listed)
            {
                maxLabel = Math.Max(maxLabel, UiText.Width(preset.Name, labelStyle));
                maxMeta = Math.Max(maxMeta, UiText.Width(Meta(preset), metaStyle));
            }
            float width = Mathf.Clamp(TextX + maxLabel + 10f + maxMeta + 8f + ActionsW, 220f, 420f);
            int shown = Math.Min(Listed.Count, MaxRows);
            float listH = shown * ItemH;
            float height = Pad + (Listed.Count > 0 ? HeaderH + listH + SeparatorH : 0f) + 3f * ItemH + Pad + 2f;

            RectTransform panel = UiKit.Rect(layer, "PresetsPanel");
            UiKit.Panel(panel, UiPalette.Border, true);
            RectTransform inner = UiKit.Fill(panel, "Inner", 1f, 1f, 1f, 1f);
            UiKit.Panel(inner, UiPalette.MenuBack, true);
            // A press inside the list is its own; only one outside closes it.
            panel.gameObject.AddComponent<UiPointer>();
            Rect anchor = UiStage.RectOf(window, (RectTransform)host.PresetsButton.transform);
            UiKit.Place(panel, Mathf.Max(4f, anchor.xMax - width), Mathf.Max(4f, anchor.yMin - height - 2f), width, height);

            float rowW = width - 2f * Pad - 2f;
            float y = Pad;
            if (Listed.Count > 0)
            {
                LocText head = UiKit.Text(inner, "Header", T.PresetsSaved, UiText.Body(10, UiPalette.Caption, true));
                UiKit.Place(head.rectTransform, 10f, y, width - 20f, HeaderH);
                y += HeaderH;
                Transform rowsParent = inner;
                float rowY = y;
                if (Listed.Count > MaxRows)
                {
                    UiScroll scroll = UiScroll.Create(inner, "Scroll", Pad, y, rowW, listH);
                    scroll.ContentHeight = Listed.Count * ItemH;
                    rowsParent = scroll.Content;
                    rowY = 0f;
                    rowW -= UiScroll.BarWidth;
                }
                foreach (ColonyPreset preset in Listed)
                {
                    NcPresetRow.Create(rowsParent, this, preset, Meta(preset), rowsParent == inner ? Pad : 0f, rowY, rowW);
                    rowY += ItemH;
                }
                y += listH;
                UiKit.Rule(inner, "Separator", 2f, y + 3f, width - 6f, 1f, UiPalette.Separator);
                y += SeparatorH;
                rowW = width - 2f * Pad - 2f;
            }
            Action(inner, T.PresetSave, UiGlyphs.Plus, null, y, rowW, ShowSave);
            y += ItemH;
            Action(inner, T.PresetImport, BpGlyphs.Import, null, y, rowW, () => ShowImport(null));
            y += ItemH;
            Action(inner, T.PresetOpenFolder, BpIcons.Folder, T.PresetOpenFolderTooltip, y, rowW, ColonyPresets.OpenFolder);
        }

        private void Action(RectTransform parent, string label, Sprite icon, string tooltip, float y, float w, System.Action onClick)
        {
            RectTransform row = UiKit.Rect(parent, "Item");
            UiKit.Place(row, Pad, y, w, ItemH);
            UiButton button = row.gameObject.AddComponent<UiButton>();
            button.Background = UiKit.Panel(row, Color.clear, true);
            button.Kind = UiButtonKind.Flat;
            button.OnClick = () =>
            {
                Close();
                onClick();
            };
            UiKit.Icon(row, "Icon", icon, UiPalette.Soft, 7f, (ItemH - 12f) / 2f, 12f);
            LocText text = UiKit.Text(row, "Label", label, UiText.Body(12, UiPalette.Text));
            UiKit.Place(text.rectTransform, TextX - Pad, 0f, w - TextX, ItemH);
            button.Label = text;
            UiKit.Tip(row.gameObject, tooltip);
        }

        /// <summary>"23 asteroids", or that the file holds no settings code; parsed once per code.</summary>
        private string Meta(ColonyPreset preset)
        {
            if (!metaByCode.TryGetValue(preset.Code, out string meta))
            {
                meta = S.TryParseCode(preset.Code, out ColonySetup setup, out _) ? string.Format(T.PresetAsteroidsFormat, setup.Asteroids.Count) : (string)T.PresetUnreadable;
                metaByCode[preset.Code] = meta;
            }
            return meta;
        }

        // ------------------------------------------------------------------------------------------------
        // Row actions
        // ------------------------------------------------------------------------------------------------

        public void Load(ColonyPreset preset)
        {
            Close();
            if (S.TryParseCode(preset.Code, out ColonySetup setup, out string error))
            {
                host.Replace(string.Format(T.StepPresetFormat, preset.Name), setup);
            }
            else
            {
                host.Message(error ?? T.PresetUnreadable);
            }
        }

        public void Copy(ColonyPreset preset)
        {
            Close();
            try
            {
                GUIUtility.systemCopyBuffer = preset.Code;
                host.Message(T.Copied);
            }
            catch (Exception e)
            {
                Log.WarnOnce("NewColony.Ui.PresetCopy", e);
            }
        }

        public void Delete(ColonyPreset preset)
        {
            Close();
            if (ColonyPresets.Delete(preset))
            {
                host.Message(string.Format(T.PresetDeletedFormat, preset.Name), T.Undo, () =>
                {
                    ColonyPresets.Save(preset.Name, preset.Code);
                    host.Message(null);
                });
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Dialogs
        // ------------------------------------------------------------------------------------------------

        private const float DialogW = 380f;

        private void OpenSheet(string title)
        {
            M.Open(title, DialogW);
            M.Escape = M.Close;
            M.Outside = M.Close;
        }

        /// <summary>A name field and the line under it; returns the field.</summary>
        private TMP_InputField NameField(string name, float y, out LocText hint)
        {
            float w = M.BodyWidth;
            TMP_InputField field = UiField.Plain(M.Body, name, T.PresetName, ColonyPresets.MaxNameLength, 0f, y, w, 26f);
            hint = UiKit.Text(M.Body, "Hint", "", UiText.Body(12, UiPalette.Dim));
            UiKit.Place(hint.rectTransform, 0f, y + 30f, w, 18f);
            return field;
        }

        public void ShowSave()
        {
            OpenSheet(T.PresetSaveTitle);
            TMP_InputField field = NameField(string.Empty, 0f, out LocText hint);
            UiButton save = null;
            void Check()
            {
                string name = field.text.Trim();
                bool exists = ColonyPresets.Exists(name);
                UiKit.SetText(hint, exists ? (string)T.PresetReplaces : string.Empty);
                hint.color = UiPalette.Warn;
                save.Disabled = ColonyPresets.SafeName(name) == null;
            }
            void Save()
            {
                if (save.Disabled)
                {
                    return;
                }
                string saved = ColonyPresets.Save(field.text, S.ToCode(host.Setup));
                M.Close();
                host.Message(saved != null ? string.Format(T.PresetSavedFormat, saved) : (string)T.PresetFailed);
            }
            save = M.FooterButton(T.Save, UiButtonKind.Pink, Save, false);
            M.FooterButton(T.Cancel, UiButtonKind.Blue, M.Close, false);
            field.onValueChanged.AddListener(_ => Check());
            field.onSubmit.AddListener(_ => Save());
            M.Finish(52f);
            Check();
            field.ActivateInputField();
        }

        public void ShowRename(ColonyPreset preset)
        {
            Close();
            OpenSheet(T.PresetRenameTitle);
            TMP_InputField field = NameField(preset.Name, 0f, out LocText hint);
            UiButton rename = null;
            void Check()
            {
                string name = field.text.Trim();
                bool taken = ColonyPresets.Exists(name) && !string.Equals(ColonyPresets.SafeName(name), preset.Name, StringComparison.OrdinalIgnoreCase);
                UiKit.SetText(hint, taken ? (string)T.PresetNameTaken : string.Empty);
                hint.color = UiPalette.Bad;
                rename.Disabled = taken || ColonyPresets.SafeName(name) == null;
            }
            void Rename()
            {
                if (rename.Disabled)
                {
                    return;
                }
                bool ok = ColonyPresets.Rename(preset, field.text);
                M.Close();
                if (!ok)
                {
                    host.Message(T.PresetFailed);
                }
            }
            rename = M.FooterButton(T.Rename, UiButtonKind.Pink, Rename, false);
            M.FooterButton(T.Cancel, UiButtonKind.Blue, M.Close, false);
            field.onValueChanged.AddListener(_ => Check());
            field.onSubmit.AddListener(_ => Rename());
            M.Finish(52f);
            Check();
            field.ActivateInputField();
        }

        /// <summary>Paste a preset or settings code, name it, import: it is saved as a preset and loaded.</summary>
        public void ShowImport(string text)
        {
            OpenSheet(T.PresetImportTitle);
            float w = M.BodyWidth;
            TMP_InputField code = UiField.Plain(M.Body, text ?? string.Empty, T.PresetImportPlaceholder, 20000, 0f, 0f, w - 72f, 26f);
            UiButton.Create(M.Body, "Paste", T.Paste, null, w - 64f, 0f, 64f, 26f, () =>
            {
                try
                {
                    code.text = (GUIUtility.systemCopyBuffer ?? string.Empty).Trim();
                }
                catch (Exception)
                {
                    // No clipboard: nothing pasted.
                }
            }, null, UiButtonKind.Blue, 13);
            TMP_InputField name = NameField(T.PresetImportedName, 34f, out LocText hint);
            LocText summary = UiKit.Text(M.Body, "Summary", "", UiText.Body(12, UiPalette.Dim));
            UiKit.Place(summary.rectTransform, 0f, 34f + 30f + 18f, w, 18f);
            UiButton import = null;
            ColonySetup parsed = null;
            void Check()
            {
                string error = null;
                parsed = null;
                string pasted = code.text.Trim();
                if (pasted.Length > 0 && !S.TryParseCode(pasted, out parsed, out error))
                {
                    parsed = null;
                }
                ClusterInfo cluster = parsed != null ? S.Cluster(parsed.ClusterId) : null;
                UiKit.SetText(summary, parsed != null
                    ? string.Format(T.PresetSummaryFormat, cluster != null ? UiText.Plain(cluster.Name) : parsed.ClusterId, parsed.Asteroids.Count, S.MapPoiCount(parsed))
                    : pasted.Length > 0 ? error ?? T.PresetUnreadable : string.Empty);
                summary.color = parsed != null || pasted.Length == 0 ? UiPalette.Dim : UiPalette.Bad;
                bool exists = ColonyPresets.Exists(name.text.Trim());
                UiKit.SetText(hint, exists ? (string)T.PresetReplaces : string.Empty);
                hint.color = UiPalette.Warn;
                import.Disabled = parsed == null || ColonyPresets.SafeName(name.text) == null;
            }
            void Import()
            {
                if (import.Disabled)
                {
                    return;
                }
                string saved = ColonyPresets.Save(name.text, code.text.Trim());
                ColonySetup setup = parsed;
                M.Close();
                if (saved == null)
                {
                    host.Message(T.PresetFailed);
                    return;
                }
                host.Replace(string.Format(T.StepPresetFormat, saved), setup);
                host.Message(string.Format(T.PresetSavedFormat, saved));
            }
            UiButton folder = M.FooterButton(T.PresetOpenFolder, UiButtonKind.Flat, ColonyPresets.OpenFolder, true, T.PresetOpenFolderTooltip);
            folder.Label.color = WindowColors.Link;
            import = M.FooterButton(T.Import, UiButtonKind.Pink, Import, false);
            M.FooterButton(T.Cancel, UiButtonKind.Blue, M.Close, false);
            code.onValueChanged.AddListener(_ => Check());
            name.onValueChanged.AddListener(_ => Check());
            M.Finish(34f + 30f + 18f + 18f);
            Check();
        }
    }

    /// <summary>One preset in the list: a click loads it; hover shows copy, rename and delete.</summary>
    internal sealed class NcPresetRow : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler,
        IPointerClickHandler
    {
        private Image back;
        private UiInline[] actions;
        private NcPresets owner;
        private ColonyPreset preset;

        public static NcPresetRow Create(Transform parent, NcPresets owner, ColonyPreset preset, string meta, float x, float y, float w)
        {
            const float h = 22f;
            RectTransform rt = UiKit.Rect(parent, "Preset");
            UiKit.Place(rt, x, y, w, h);
            NcPresetRow row = rt.gameObject.AddComponent<NcPresetRow>();
            row.owner = owner;
            row.preset = preset;
            row.back = UiKit.Image(rt, Color.clear, UiGlyphs.Rounded, true);
            float aw = 3f * 20f;
            LocText name = UiKit.Text(rt, "Name", preset.Name, UiText.Body(12, UiPalette.Text));
            float nw = Mathf.Min(UiText.Width(name) + 2f, w - 22f - aw - 40f);
            UiKit.Place(name.rectTransform, 22f, 0f, nw, h);
            LocText metaText = UiKit.Text(rt, "Meta", meta, UiText.Body(11, UiPalette.Faint));
            UiKit.Place(metaText.rectTransform, 22f + nw + 10f, 0f, Mathf.Max(10f, w - 22f - nw - 10f - aw - 4f), h);
            row.actions = new[]
            {
                UiInline.Create(rt, "Copy", NcGlyphs.Copy, w - aw - 2f, 1f, () => owner.Copy(preset), T.PresetCopyTooltip, 20f, 12f),
                UiInline.Create(rt, "Rename", NcGlyphs.Rename, w - 2f * 20f - 2f, 1f, () => owner.ShowRename(preset), T.PresetRenameTooltip, 20f, 12f),
                UiInline.Create(rt, "Delete", UiGlyphs.Close, w - 20f - 2f, 1f, () => owner.Delete(preset), T.PresetDeleteTooltip, 20f, 12f),
            };
            row.actions[2].HoverColour = UiPalette.Bad;
            row.Show(false);
            return row;
        }

        private void Show(bool hover)
        {
            back.color = hover ? UiPalette.FlatHover : Color.clear;
            foreach (UiInline action in actions)
            {
                action.gameObject.SetActive(hover);
            }
        }

        public void OnPointerEnter(PointerEventData e) => Show(true);

        public void OnPointerExit(PointerEventData e) => Show(false);

        // Taken here so the press does not reach the list's backdrop, which closes the list before the click lands.
        public void OnPointerDown(PointerEventData e)
        {
        }

        public void OnPointerUp(PointerEventData e)
        {
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left)
            {
                return;
            }
            UiKit.Click();
            owner.Load(preset);
        }
    }
}
