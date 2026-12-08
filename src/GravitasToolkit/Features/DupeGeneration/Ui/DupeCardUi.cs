using System;
using GravitasToolkit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using T = GravitasToolkit.Features.DupeGeneration.Ui.DupeText;

namespace GravitasToolkit.Features.DupeGeneration.Ui
{
    /// <summary>
    /// The customiser's interface on the game's selection cards (colony start and Printing Pod): it adds only the gear
    /// (in place of the rename pencil), the click-to-rename name with its thin underline, the "n pts" chip when the
    /// points were changed, and the care-package ▾. Everything else on those screens stays the game's. The feature calls
    /// it after every redraw of a card (CharacterContainer.SetInfoText and OnCmpEnable for Duplicants). Main thread only.
    /// </summary>
    internal static class DupeCardUi
    {
        /// <summary>A Duplicant card was (re)drawn. <paramref name="editable"/>: the option allows editing on this screen (gear and rename shown).</summary>
        public static void OnCharacterCard(CharacterContainer card, bool editable)
        {
            try
            {
                if (card == null)
                {
                    return;
                }
                if (!card.TryGetComponent(out DupeCardDecor decor))
                {
                    if (!editable)
                    {
                        return;
                    }
                    decor = card.gameObject.AddComponent<DupeCardDecor>();
                    decor.Card = card;
                }
                decor.Refresh(editable);
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeUi.Card", e);
            }
        }

        /// <summary>A care-package card was (re)drawn. <paramref name="choosable"/>: the "choose care packages" option is on.</summary>
        public static void OnCarePackageCard(CarePackageContainer card, bool choosable)
        {
            try
            {
                if (card == null)
                {
                    return;
                }
                if (!card.TryGetComponent(out DupeCarePackageDecor decor))
                {
                    if (!choosable)
                    {
                        return;
                    }
                    decor = card.gameObject.AddComponent<DupeCarePackageDecor>();
                    decor.Card = card;
                }
                decor.Refresh(choosable);
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeUi.CarePackageCard", e);
            }
        }
    }

    /// <summary>Our additions to one Duplicant card. Built once, shown or hidden on every redraw of the card.</summary>
    internal sealed class DupeCardDecor : MonoBehaviour
    {
        public CharacterContainer Card;
        private EditableTitleBar titleBar;
        private LocText titleText;
        private GameObject pencil;
        private bool pencilHidden;
        private KButton gear;
        private RectTransform nameClick;
        private Image underline;
        private TMP_InputField nameField;
        private DupeKeyGuard guard;
        private RectTransform chip;
        private LocText chipText;
        private bool built;
        private bool editing;

        public KButton Gear => gear;

        public Image Underline => underline;

        public LocText TitleText => titleText;

        public RectTransform NameClick => nameClick;

        public TMP_InputField RenameField => nameField;

        public RectTransform Chip => chip;

        public bool Editing => editing;

        public void Refresh(bool editable)
        {
            if (!built)
            {
                Build();
            }
            FitInterests();
            if (!editable)
            {
                FinishRename(false);
                Show(gear, false);
                Show(nameClick, false);
                Show(underline, false);
                Show(chip, false);
                if (pencilHidden && pencil != null)
                {
                    pencil.SetActive(true);
                }
                pencilHidden = false;
                return;
            }
            if (pencil != null && pencil.activeSelf)
            {
                pencil.SetActive(false);
                pencilHidden = true;
            }
            Show(gear, gear != null);
            Show(nameClick, nameClick != null && !editing);
            Show(underline, underline != null && !editing);
            PlaceName();
            BindChip();
        }

        private LayoutElement aptitudeLayout;
        private float aptitudeMin;
        private float aptitudePref;

        /// <summary>
        /// The game's INTERESTS box has a fixed height (LayoutElement 124) for its three rows: a 4th-6th interest from the
        /// editor sat behind the TRAITS box, hidden. It grows by one row per interest past 3 (the card already scrolls), and
        /// is the game's again for 1-3.
        /// </summary>
        private void FitInterests()
        {
            GameObject box = Card.aptitudeContainer;
            if (box == null || Card.stats == null)
            {
                return;
            }
            if (aptitudeLayout == null)
            {
                aptitudeLayout = box.GetComponent<LayoutElement>();
                if (aptitudeLayout == null)
                {
                    return;
                }
                aptitudeMin = aptitudeLayout.minHeight;
                aptitudePref = aptitudeLayout.preferredHeight;
            }
            int n = 0;
            foreach (var p in Card.stats.skillAptitudes)
            {
                if (p.Value > 0f)
                {
                    n++;
                }
            }
            float extra = 0f;
            if (n > 3)
            {
                var group = box.GetComponent<VerticalLayoutGroup>();
                float row = Card.aptitudeEntry != null ? ((RectTransform)Card.aptitudeEntry.transform).rect.height : 21.76f;
                extra = (n - 3) * (row + (group != null ? group.spacing : 4f));
            }
            if (!Mathf.Approximately(aptitudeLayout.minHeight, aptitudeMin + extra))
            {
                aptitudeLayout.minHeight = aptitudeMin + extra;
                if (aptitudePref >= 0f)
                {
                    aptitudeLayout.preferredHeight = aptitudePref + extra;
                }
            }
        }

        private static void Show(Component c, bool show)
        {
            if (c != null && c.gameObject.activeSelf != show)
            {
                c.gameObject.SetActive(show);
            }
        }

        private void Build()
        {
            built = true;
            titleBar = Card.characterNameTitle;
            titleText = titleBar != null ? titleBar.titleText : null;
            KButton pen = titleBar != null ? titleBar.editNameButton : null;
            pencil = pen != null ? pen.gameObject : null;
            if (pen != null)
            {
                // The gear wears the pencil's own chrome (same size, background, hover) and takes its place.
                GameObject clone = Instantiate(pen.gameObject, pen.transform.parent);
                clone.name = "GravitasToolkitCustomize";
                clone.transform.SetSiblingIndex(pen.transform.GetSiblingIndex() + 1);
                gear = clone.GetComponent<KButton>();
                Image glyph = gear.fgImage;
                if (glyph == null)
                {
                    foreach (Image img in clone.GetComponentsInChildren<Image>(true))
                    {
                        if (img.gameObject != clone && (gear.bgImage == null || img != (Image)gear.bgImage))
                        {
                            glyph = img;
                            break;
                        }
                    }
                }
                if (glyph != null)
                {
                    glyph.sprite = DupeArt.Gear;
                    glyph.preserveAspect = true;
                }
                if (clone.TryGetComponent(out ToolTip tip))
                {
                    tip.UseFixedStringKey = false;
                    tip.SetSimpleTooltip(T.Customize);
                }
                else
                {
                    UiKit.Tip(clone, T.Customize);
                }
                gear.onClick += OpenEditor;
            }
            if (titleText != null)
            {
                nameClick = UiKit.Rect(titleText.transform, "GravitasToolkitRename");
                Image hit = UiKit.Image(nameClick, Color.clear, null, true);
                nameClick.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                UiPointer hover = nameClick.gameObject.AddComponent<UiPointer>();
                hover.Clicked = BeginRename;
                hover.Hovered = over =>
                {
                    if (underline != null)
                    {
                        underline.color = over ? DupeColors.UnderlineHover : DupeColors.Underline;
                    }
                };
                UiKit.Tip(nameClick.gameObject, T.ClickToRename);
                underline = DupeUi.Dotted(titleText.transform, "GravitasToolkitUnderline");
                underline.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                titleText.gameObject.AddComponent<UiResize>().Changed = PlaceName;
            }
            if (titleBar != null && titleBar.inputField != null)
            {
                // A copy of the game's own name field: same look; ours renames the card's Duplicant only (the game's
                // field also renames the personality resource, CharacterContainer.OnNameChanged).
                GameObject copy = Instantiate(titleBar.inputField.gameObject, titleBar.inputField.transform.parent);
                copy.name = "GravitasToolkitRenameField";
                copy.SetActive(false);
                nameField = copy.GetComponent<TMP_InputField>();
                nameField.onEndEdit = new TMP_InputField.SubmitEvent();
                nameField.onSubmit = new TMP_InputField.SubmitEvent();
                nameField.onDeselect = new TMP_InputField.SelectionEvent();
                nameField.onEndEdit.AddListener(v => FinishRename(!nameField.wasCanceled));
            }
            BuildChip();
        }

        private void BuildChip()
        {
            Transform portrait = Card.bgAnimController != null ? Card.bgAnimController.transform : Card.contentBody != null ? Card.contentBody.transform : null;
            if (portrait == null)
            {
                return;
            }
            chip = UiKit.Rect(portrait, "GravitasToolkitPoints");
            chip.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            chip.anchorMin = chip.anchorMax = chip.pivot = new Vector2(0f, 0f);
            UiKit.Image(chip, DupeColors.ChipBack, UiGlyphs.Pill, true);
            RectTransform outline = UiKit.Fill(chip, "Outline");
            UiKit.Image(outline, DupeColors.ChipOutline, UiGlyphs.Outline);
            chipText = DupeUi.Styled(chip, "Text", "", UiText.Body(12, UiPalette.Text, true));
            chip.gameObject.SetActive(false);
        }

        private void BindChip()
        {
            if (chip == null)
            {
                return;
            }
            bool changed = DupeCustomiser.PointsChanged(Card.stats, out int budget, out int rolled) && Card.stats.personality.model != GameTags.Minions.Models.Bionic;
            Show(chip, changed);
            if (!changed)
            {
                return;
            }
            string text = string.Format(T.PointsChip, budget);
            UiKit.SetText(chipText, text);
            TextStyleSetting style = UiText.Body(12, UiPalette.Text, true);
            float tw = UiText.Width(text, style);
            chip.sizeDelta = new Vector2(tw + 14f, 20f);
            chip.anchoredPosition = new Vector2(5f, 5f);
            DupeUi.At(chipText, 7f, DupeRow.Baseline(style, 0f, 20f), tw);
            UiKit.Tip(chip.gameObject, string.Format(T.PointsChanged, rolled));
        }

        /// <summary>The click target and the underline follow the name's own glyphs (from TMP's layout), so the underline is exactly as wide as the text.</summary>
        private void PlaceName()
        {
            if (titleText == null || underline == null || nameClick == null)
            {
                return;
            }
            try
            {
                titleText.ForceMeshUpdate(true, false);
                TMP_TextInfo info = titleText.textInfo;
                if (info == null || info.lineCount == 0 || info.characterCount == 0)
                {
                    return;
                }
                TMP_LineInfo line = info.lineInfo[0];
                int first = Mathf.Clamp(line.firstVisibleCharacterIndex, 0, info.characterCount - 1);
                int last = Mathf.Clamp(line.lastVisibleCharacterIndex, first, info.characterCount - 1);
                float x0 = info.characterInfo[first].origin;
                float x1 = info.characterInfo[last].xAdvance;
                Vector2 pivot = titleText.rectTransform.pivot;
                float hair = DupeUi.Hairline(underline);
                Place(underline.rectTransform, pivot, x0, line.baseline - 2f * hair, x1 - x0, hair);
                Place(nameClick, pivot, x0 - 3f, line.ascender + 2f, x1 - x0 + 6f, line.ascender - line.descender + 4f);
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeUi.CardName", e);
            }
        }

        /// <summary>Places a child of the title in the title's own text space (TMP's local coordinates, origin at the pivot).</summary>
        private static void Place(RectTransform rt, Vector2 parentPivot, float x, float top, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = parentPivot;
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, top);
            rt.sizeDelta = new Vector2(Mathf.Max(0f, w), Mathf.Max(0f, h));
        }

        private void OpenEditor()
        {
            try
            {
                FinishRename(true);
                DupeEditor.Open(Card);
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeUi.OpenEditor", e);
            }
        }

        // ------------------------------------------------------------------------------------------------ rename on the card

        public void BeginRename()
        {
            if (nameField == null || titleText == null || editing || !DupeCustomiser.CanEdit(Card))
            {
                return;
            }
            editing = true;
            titleText.gameObject.SetActive(false);
            nameField.gameObject.SetActive(true);
            nameField.text = Card.stats.Name;
            UiKit.Focus(nameField, true);
            guard = DupeKeyGuard.Start(Card, () => FinishRename(false));
        }

        /// <summary>Ends the card's rename: Enter or a click away keeps it (empty is refused), Esc reverts.</summary>
        public void FinishRename(bool keep)
        {
            if (!editing)
            {
                return;
            }
            editing = false;
            string text = nameField != null ? nameField.text : null;
            if (nameField != null)
            {
                if (nameField.isFocused)
                {
                    nameField.DeactivateInputField();
                }
                nameField.gameObject.SetActive(false);
            }
            if (titleText != null)
            {
                titleText.gameObject.SetActive(true);
            }
            guard?.EndSoon();
            guard = null;
            if (keep && !string.IsNullOrEmpty(text?.Trim()) && text.Trim() != Card.stats.Name)
            {
                // Redraws the card (and through it this decor).
                DupeCustomiser.Rename(Card, text);
            }
            else
            {
                Refresh(DupeCustomiser.CanEdit(Card));
            }
        }
    }

    /// <summary>
    /// Holds the keyboard while a name is typed on a card: the card itself sends Esc to the screen's Back, so Esc here only
    /// ends the rename. Ends one frame after the edit, so the Esc that ended it in TMP does not reach the screen either.
    /// </summary>
    internal sealed class DupeKeyGuard : KScreen
    {
        private System.Action escape;
        private int endFrame = -1;

        public static DupeKeyGuard Start(Component near, System.Action escape)
        {
            RectTransform root = UiStage.Layer(near, "GravitasToolkitKeyGuard");
            if (root == null)
            {
                return null;
            }
            DupeKeyGuard guard = root.gameObject.AddComponent<DupeKeyGuard>();
            guard.escape = escape;
            guard.Activate();
            return guard;
        }

        public override float GetSortKey() => 140f;

        public void EndSoon()
        {
            escape = null;
            endFrame = Time.frameCount;
        }

        private void Update()
        {
            if (endFrame >= 0 && Time.frameCount > endFrame + 1 && isActive)
            {
                Deactivate();
            }
        }

        public override void OnKeyDown(KButtonEvent e)
        {
            if (e.TryConsume(Action.Escape))
            {
                escape?.Invoke();
                return;
            }
            e.Consumed = true;
        }

        public override void OnKeyUp(KButtonEvent e)
        {
            e.Consumed = true;
        }
    }

    /// <summary>The care-package card's ▾ in its name bar: opens the chooser of every package the pod could offer now.</summary>
    internal sealed class DupeCarePackageDecor : MonoBehaviour
    {
        public CarePackageContainer Card;
        private RectTransform button;

        public RectTransform Button => button;

        public void Refresh(bool choosable)
        {
            if (button == null && choosable)
            {
                Build();
            }
            if (button != null && button.gameObject.activeSelf != choosable)
            {
                button.gameObject.SetActive(choosable);
            }
        }

        private void Build()
        {
            Transform bar = Card.characterName != null ? Card.characterName.transform.parent : null;
            if (bar == null)
            {
                return;
            }
            button = UiKit.Rect(bar, "GravitasToolkitChoosePackage");
            button.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            button.anchorMin = button.anchorMax = new Vector2(1f, 0.5f);
            button.pivot = new Vector2(1f, 0.5f);
            button.sizeDelta = new Vector2(27f, 25f);
            button.anchoredPosition = new Vector2(-4f, 0f);
            UiKit.Image(button, DupeColors.CardBorder, UiGlyphs.Rounded, true);
            RectTransform inner = UiKit.Fill(button, "Inner", 1f, 1f, 1f, 1f);
            Image back = UiKit.Image(inner, DupeColors.CaretBack, UiGlyphs.Rounded, true);
            UiKit.Icon(button, "Caret", UiGlyphs.ChevronDown, DupeColors.Caret, 8.5f, 7.5f, 10f);
            DupeClickArea area = DupeClickArea.Attach(button, back);
            area.Rest = DupeColors.CaretBack;
            area.HoverColour = DupeColors.SortHover;
            area.Refresh();
            area.Click = () => DupeCarePackageWindow.Open(Card);
            UiKit.Tip(button.gameObject, T.ChooseCarePackage);
        }
    }
}
