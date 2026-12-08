using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using GravitasToolkit.Features.NewColony.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using T = GravitasToolkit.Features.DupeGeneration.Ui.DupeText;

namespace GravitasToolkit.Features.DupeGeneration.Ui
{
    /// <summary>The trait chooser's sort: grouped by type (the default), by name, or by points.</summary>
    internal enum DupeSort
    {
        Type,
        Name,
        Points,
    }

    /// <summary>A trait tile: icon, name, the true change of points left, the effect chips; dim with the one-line reason when refused.</summary>
    internal sealed class DupeTile : MonoBehaviour
    {
        public const float MinHeight = 46f;
        private Image back;
        private Image icon;
        private LocText nameText;
        private DupePill pill;
        private DupeChips chips;
        private CanvasGroup group;
        private DupeClickArea area;

        public DupeTraitInfo Trait { get; private set; }

        public bool Allowed { get; private set; }

        public string PillText => pill.Text;

        public static DupeTile Create(Transform parent, DupeEditor ed)
        {
            RectTransform rt = UiKit.Rect(parent, "Tile");
            DupeTile tile = rt.gameObject.AddComponent<DupeTile>();
            tile.back = UiKit.Image(rt, Color.clear, UiGlyphs.Rounded, true);
            tile.group = rt.gameObject.AddComponent<CanvasGroup>();
            tile.area = DupeClickArea.Attach(rt, tile.back);
            tile.area.Click = () => ed.PickTrait(tile.Trait);
            tile.icon = DupeUi.GameIcon(rt, "Icon", 5f, 7f, 30f);
            tile.nameText = DupeUi.Styled(rt, "Name", "", UiText.Body(13, UiPalette.Text, true));
            tile.pill = DupePill.Create(rt);
            tile.chips = DupeChips.Create(rt);
            return tile;
        }

        /// <summary>Binds and lays out at width <paramref name="w"/>; returns the tile's height.</summary>
        public float Bind(DupeTraitInfo t, DupePreview preview, string displayName, float w, bool compact = false, bool underTierHeader = false)
        {
            Trait = t;
            Allowed = preview.Allowed;
            icon.sprite = DupeArt.Trait(t);
            float pillW = pill.Set(T.PillText(preview.LeftChange), SurchargeTip(t, preview.LeftChange));
            if (compact)
            {
                return BindCompact(t, preview, displayName, w, underTierHeader);
            }
            UiKit.Place(icon.rectTransform, 5f, 7f, 30f, 30f);
            float tx = 42f;
            float full = w - tx - 6f;
            float beside = full - pillW - 6f;
            UiKit.SetText(nameText, displayName);
            // The pill always sits top right, so pills line up per grid column; the name takes the rest of the line, a size
            // smaller when needed. The grid picks a column count at which every name fits (NameFits); two lines only as a
            // last resort in a single column.
            TextStyleSetting style = UiText.Body(13, UiPalette.Text, true);
            TextStyleSetting use = UiText.Width(displayName, style) <= beside ? style : NameSmall;
            DupeUi.Restyle(nameText, use);
            nameText.color = DupeUi.TraitColour(t);
            float nameH;
            if (UiText.Width(displayName, use) <= beside)
            {
                nameText.textWrappingMode = TextWrappingModes.NoWrap;
                DupeUi.At(nameText, tx, 3f + UiText.Metrics(style).x + 1f);
                nameH = 17f;
            }
            else
            {
                nameH = DupeUi.Wrapped(nameText, tx, 3f + UiText.Metrics(style).x + 1f, beside);
            }
            float lineH = 20f;
            Vector3 used = chips.Bind(DupeEffects.Of(t), full, lineH, true, 7f);
            float chipsTop = 3f + Mathf.Max(17f, nameH) + 1f;
            UiKit.Place((RectTransform)chips.transform, tx, chipsTop, used.x, used.y);
            float h = Mathf.Max(MinHeight, chipsTop + used.y + 4f);
            pill.PlaceRight(w - 6f, 3f, 17f);
            ((RectTransform)transform).sizeDelta = new Vector2(w, h);
            group.alpha = Allowed ? 1f : 0.6f;
            pill.SetInDimmed(!Allowed);
            area.Disabled = !Allowed;
            area.Refresh();
            UiKit.Tip(gameObject, Allowed ? null : preview.Reason.ToString());
            return h;
        }

        // ---- one-line tile: icon, name, the effect chips inline (dim), the pill at the right; the editor's row height ----

        public const float CompactHeight = 30f;
        private const float CompactTx = 32f;
        private const float CompactGap = 8f;
        private const float ChipGap = 7f;

        /// <summary>The one-line tiles' name size for the whole grid: 13, or 12 when that is what makes every tile fit.</summary>
        public static int CompactSize = 13;

        private static TextStyleSetting NameStyle => UiText.Body(CompactSize, UiPalette.Text, true);

        /// <summary>
        /// Width a one-line tile needs for this trait (icon, name, chips, pill and paddings), measured with the same rules
        /// DupeChip.Bind lays them out with; the grid uses one-line tiles only when every tile fits.
        /// </summary>
        public static float CompactNeed(DupeTraitInfo t, string displayName, string pillText, bool underTierHeader)
        {
            float chipsW = 0f;
            foreach (DupeFx fx in CompactEffects(t, underTierHeader))
            {
                float c;
                if (fx.Kind == DupeFx.TextKind)
                {
                    c = UiText.Width(fx.Text, DupeStyles.Fx);
                }
                else if (fx.Kind == DupeFx.PairKind)
                {
                    c = UiText.Width(DupeText.SignedNumber(fx.Amount), DupeStyles.Pair) + 3f + (fx.Icon != null ? 20f : 0f);
                }
                else
                {
                    c = 12f + (fx.Icon != null ? 23f : 0f) + UiText.Width(fx.Text, DupeStyles.Fx);
                }
                chipsW += c + (chipsW > 0f ? ChipGap : 0f);
            }
            float pillW = Mathf.Max(DupePill.MinWidth, UiText.Width(pillText, DupeStyles.Pill) + 12f);
            return CompactTx + UiText.Width(displayName, NameStyle) + (chipsW > 0f ? CompactGap + chipsW : 0f) + 6f + pillW + 4f + 2f;
        }

        private static readonly List<DupeFx> compactFx = new List<DupeFx>();

        /// <summary>
        /// The chips of a one-line tile. Under a "Skills · Tier n" header the "Tier n skill" chip only repeats the header and
        /// is left out (it stays in two-line tiles and in the A–Z / pt lists, which have no headers).
        /// </summary>
        public static List<DupeFx> CompactEffects(DupeTraitInfo t, bool underTierHeader)
        {
            List<DupeFx> all = DupeEffects.Of(t);
            if (!underTierHeader || t.Group != DupeTraitGroup.Skill)
            {
                return all;
            }
            compactFx.Clear();
            string tier = string.Format(DupeText.TierSkill, t.SkillTier);
            foreach (DupeFx fx in all)
            {
                if (fx.Kind != DupeFx.TextKind || fx.Text != tier)
                {
                    compactFx.Add(fx);
                }
            }
            return compactFx;
        }

        private float BindCompact(DupeTraitInfo t, DupePreview preview, string displayName, float w, bool underTierHeader)
        {
            float h = CompactHeight;
            UiKit.Place(icon.rectTransform, 6f, (h - 22f) / 2f, 22f, 22f);
            UiKit.SetText(nameText, displayName);
            DupeUi.Restyle(nameText, NameStyle);
            nameText.color = DupeUi.TraitColour(t);
            nameText.textWrappingMode = TextWrappingModes.NoWrap;
            float baseline = DupeRow.Baseline(NameStyle, 0f, h);
            float nameW = DupeUi.At(nameText, CompactTx, baseline);
            float pillW = ((RectTransform)pill.transform).sizeDelta.x;
            float cx = CompactTx + nameW + CompactGap;
            float avail = w - 4f - pillW - 6f - cx;
            Vector3 used = chips.Bind(CompactEffects(t, underTierHeader), Mathf.Max(0f, avail), h, false, ChipGap, baseline);
            UiKit.Place((RectTransform)chips.transform, cx, 0f, used.x, h);
            pill.PlaceRight(w - 4f, 0f, h);
            ((RectTransform)transform).sizeDelta = new Vector2(w, h);
            group.alpha = Allowed ? 1f : 0.6f;
            pill.SetInDimmed(!Allowed);
            area.Disabled = !Allowed;
            area.Refresh();
            UiKit.Tip(gameObject, Allowed ? null : preview.Reason.ToString());
            return h;
        }

        private static TextStyleSetting NameSmall => UiText.Body(12, UiPalette.Text, true);

        /// <summary>The name fits on one line beside its pill (at the smaller size) in a tile of width <paramref name="w"/>.</summary>
        public static bool NameFits(string displayName, string pillText, float w)
        {
            float pillW = Mathf.Max(DupePill.MinWidth, UiText.Width(pillText, DupeStyles.Pill) + 12f);
            return UiText.Width(displayName, NameSmall) <= w - 42f - 6f - pillW - 6f;
        }

        private static string SurchargeTip(DupeTraitInfo t, int leftChange)
        {
            int own = -t.Price;
            if (leftChange == own)
            {
                return null;
            }
            return string.Format(T.TileSurcharge, T.PillText(own), T.SignedNumber(leftChange - own), DupeRules.GameMaxTraits);
        }

        public void Press() => area.Press();
    }

    /// <summary>An interest option: icon, interest, its attribute's level after adding it, the change of points left.</summary>
    internal sealed class DupeOptionRow : MonoBehaviour
    {
        public const float Height = 30f;
        private Image icon;
        private LocText nameText;
        private Image attrIcon;
        private LocText attr;
        private DupePill pill;
        private CanvasGroup group;
        private DupeClickArea area;

        public DupeInterestInfo Interest { get; private set; }

        public bool Allowed { get; private set; }

        public string PillText => pill.Text;

        public static DupeOptionRow Create(Transform parent, DupeEditor ed)
        {
            RectTransform rt = UiKit.Rect(parent, "Option");
            DupeOptionRow row = rt.gameObject.AddComponent<DupeOptionRow>();
            Image back = UiKit.Image(rt, Color.clear, UiGlyphs.Rounded, true);
            row.group = rt.gameObject.AddComponent<CanvasGroup>();
            row.area = DupeClickArea.Attach(rt, back);
            row.area.Click = () => ed.PickInterest(row.Interest);
            row.icon = DupeUi.GameIcon(rt, "Icon", 6f, 4f, 22f);
            row.nameText = DupeUi.Styled(rt, "Name", "", DupeStyles.RowName);
            row.attrIcon = DupeUi.GameIcon(rt, "AttrIcon", 0f, 6f, 18f);
            row.attr = DupeUi.Styled(rt, "Attr", "", UiText.Body(12, UiPalette.Soft, true));
            row.pill = DupePill.Create(rt);
            return row;
        }

        public void Bind(IDupeSession s, DupeInterestInfo info, float y, float w)
        {
            Interest = info;
            DupePreview p = s.PreviewAddInterest(info);
            Allowed = p.Allowed;
            UiKit.Place((RectTransform)transform, 0f, y, w, Height);
            icon.sprite = DupeArt.Interest(info);
            UiKit.SetText(nameText, info.Name);
            float baseline = DupeRow.Baseline(DupeStyles.RowName, 0f, Height);
            float x = 36f + DupeUi.At(nameText, 36f, baseline) + 8f;
            int a = info.MainAttribute;
            attrIcon.sprite = DupeArt.Attribute(s.Catalog, a);
            UiKit.Place(attrIcon.rectTransform, x, 6f, 18f, 18f);
            // Each option shows its attribute's level after adding it (the base for the new count, the extra kept).
            UiKit.SetText(attr, string.Format(T.AttributeLevel, s.Catalog.Attributes[a].Name, s.LevelAfterAdding(info, a)));
            DupeUi.At(attr, x + 21f, baseline);
            bool showPill = s.State.Interests.Count < DupeRules.MaxInterests;
            DupeUi.Show(pill, showPill);
            if (showPill)
            {
                pill.Set(T.PillText(p.LeftChange));
                pill.PlaceRight(w - 6f, 0f, Height);
            }
            group.alpha = Allowed ? 1f : 0.42f;
            pill.SetInDimmed(!Allowed);
            area.Disabled = !Allowed;
            area.Refresh();
            UiKit.Tip(gameObject, Allowed ? null : p.Reason.ToString());
        }

        public void Press() => area.Press();
    }

    /// <summary>The choosers inside the editor's body: traits (tabs, filter, sort, tiles) and interests (filter, rows).</summary>
    internal sealed partial class DupeEditor
    {
        private const float TileMinW = 214f;
        private const float TileGap = 6f;
        private RectTransform chooserPanel;
        private RectTransform chooserHead;
        private Image chooserHeadBack;
        private LocText chooserTitle;
        private UiButton tabPositive;
        private UiButton tabNegative;
        private Image tabLine;
        private TMP_InputField filterField;
        private UiInline filterClear;
        private Image filterIcon;
        private UiButton[] sortButtons;
        private UiScroll chooserScroll;
        private LocText noMatch;
        private UiPool<DupeTile> tiles;
        private UiPool<DupeOptionRow> options;
        private UiPool<LocText> groupLabels;
        private UiPool<RectTransform> groupRules;
        private bool settingFilter;

        /// <summary>The trait chooser's tab: positive (true) or negative traits.</summary>
        public bool PositiveTab { get; private set; } = true;

        public DupeSort Sort { get; private set; } = DupeSort.Type;

        public string Filter { get; private set; } = string.Empty;

        public TMP_InputField FilterField => filterField;

        /// <summary>The tiles / option rows currently shown (tests).</summary>
        public List<DupeTile> Tiles
        {
            get
            {
                var list = new List<DupeTile>();
                for (int i = 0; tiles != null && i < tiles.Count; i++)
                {
                    list.Add(tiles[i]);
                }
                return list;
            }
        }

        public List<DupeOptionRow> Options
        {
            get
            {
                var list = new List<DupeOptionRow>();
                for (int i = 0; options != null && i < options.Count; i++)
                {
                    list.Add(options[i]);
                }
                return list;
            }
        }

        private void ForgetChooser()
        {
            chooserPanel = null;
            tiles = null;
            options = null;
            groupLabels = null;
            noMatch = null;
            groupRules = null;
            sortButtons = null;
        }

        private void HideChooser()
        {
            if (chooserPanel != null && Chooser == null)
            {
                chooserPanel.gameObject.SetActive(false);
            }
        }

        /// <summary>Opens a chooser (a visit: Back reverts everything since, OK keeps).</summary>
        public void OpenChooser(string kind)
        {
            if (Chooser != null || Session.Bionic)
            {
                return;
            }
            if (kind == TraitsChooser && !Session.AddTraitReason.IsNone)
            {
                return;
            }
            if (kind == InterestsChooser && Session.State.Interests.Count >= DupeRules.MaxInterests)
            {
                return;
            }
            EndEdits();
            ClosePopover();
            Session.BeginChooser();
            Chooser = kind;
            Filter = string.Empty;
            Refresh();
            FocusFilter();
        }

        public void ChooserOk() => EndChooser(true);

        public void ChooserBack() => EndChooser(false);

        private void EndChooser(bool keep)
        {
            if (Chooser == null)
            {
                return;
            }
            Chooser = null;
            Filter = string.Empty;
            ClosePopover();
            Session.EndChooser(keep);
            Refresh();
        }

        public void SetTab(bool positive)
        {
            PositiveTab = positive;
            chooserScroll?.SetOffset(0f);
            Refresh();
        }

        public void SetSort(DupeSort sort)
        {
            Sort = sort;
            chooserScroll?.SetOffset(0f);
            Refresh();
        }

        /// <summary>Filters both tabs by name and effect text.</summary>
        public void SetFilter(string text)
        {
            Filter = text ?? string.Empty;
            if (filterField != null && filterField.text != Filter)
            {
                settingFilter = true;
                filterField.text = Filter;
                settingFilter = false;
            }
            chooserScroll?.SetOffset(0f);
            Refresh();
            FocusFilter();
        }

        private void FocusFilter()
        {
            if (filterField != null && filterField.gameObject.activeInHierarchy && !filterField.isFocused)
            {
                UiKit.Focus(filterField, false);
                filterField.caretPosition = filterField.text.Length;
            }
        }

        public bool PickTrait(DupeTraitInfo t)
        {
            if (t == null || Chooser != TraitsChooser)
            {
                return false;
            }
            bool done = Act(Session.AddTrait(t));
            FocusFilter();
            return done;
        }

        public bool PickInterest(DupeInterestInfo i)
        {
            if (i == null || Chooser != InterestsChooser)
            {
                return false;
            }
            bool done = Act(Session.AddInterest(i));
            // The chooser closes itself when no further interest can be added.
            if (done && Session.State.Interests.Count >= DupeRules.MaxInterests)
            {
                EndChooser(true);
            }
            else
            {
                FocusFilter();
            }
            return done;
        }

        // ------------------------------------------------------------------------------------------------ building

        private void EnsureChooser()
        {
            if (chooserPanel != null)
            {
                return;
            }
            chooserPanel = DupeUi.Framed(body, "Chooser", 0f, 0f, 10f, 10f, UiPalette.Border, UiPalette.Win, 1f, true);
            chooserHead = UiKit.Rect(chooserPanel, "Head");
            chooserHeadBack = UiKit.Image(chooserHead, WindowColors.SectionHead);
            chooserTitle = DupeUi.Styled(chooserHead, "Title", ((string)T.AddInterestTitle).ToUpperInvariant(), DupeStyles.Title);
            tabPositive = TabButton(T.Positive, () => SetTab(true));
            tabNegative = TabButton(T.Negative, () => SetTab(false));
            tabLine = WindowUi.Box(chooserHead, "TabLine", 0f, 0f, 10f, 2f, UiPalette.PinkActive).GetComponent<Image>();
            filterField = UiField.Plain(chooserHead, "", T.Filter, 40, 0f, 0f, 170f, 22f, null);
            filterField.restoreOriginalTextOnEscape = false;
            if (filterField.TryGetComponent(out Image border))
            {
                border.color = UiPalette.PinkActive;
            }
            foreach (TMP_Text t in new[] { filterField.textComponent, filterField.placeholder as TMP_Text })
            {
                if (t != null)
                {
                    t.margin = new Vector4(24f, 0f, 22f, 0f);
                }
            }
            filterField.onValueChanged.AddListener(v =>
            {
                if (!settingFilter && v != Filter)
                {
                    Filter = v;
                    chooserScroll?.SetOffset(0f);
                    Refresh();
                }
            });
            filterField.onSubmit.AddListener(v => SubmitFilter());
            filterIcon = UiKit.Icon(filterField.transform, "Search", UiGlyphs.Search, UiPalette.Dim, 7f, 4f, 14f);
            filterClear = UiInline.Create(filterField.transform, "Clear", UiGlyphs.Close, 0f, 2f, () => SetFilter(string.Empty), T.Clear, 18f, 11f);
            sortButtons = new[]
            {
                SortButton(T.SortType, T.SortTypeTip, DupeSort.Type),
                SortButton(T.SortAz, T.SortAzTip, DupeSort.Name),
                SortButton(T.SortPoints, T.SortPointsTip, DupeSort.Points),
            };
            chooserScroll = UiScroll.Create(chooserPanel, "List", 8f, 40f, 10f, 10f);
            RectTransform content = chooserScroll.Content;
            tiles = new UiPool<DupeTile>(() => DupeTile.Create(content, this));
            options = new UiPool<DupeOptionRow>(() => DupeOptionRow.Create(content, this));
            groupLabels = new UiPool<LocText>(() => DupeUi.Styled(content, "Group", "", UiText.Head(13, UiPalette.Dim)));
            groupRules = new UiPool<RectTransform>(() => WindowUi.Box(content, "Rule", 0f, 0f, 1f, 1f, UiPalette.Separator));
            noMatch = DupeUi.Styled(content, "NoMatch", T.NoMatch, DupeStyles.Fx);
        }

        private UiButton TabButton(string label, System.Action click)
        {
            UiButton b = UiButton.Create(chooserHead, label, null, null, 0f, 0f, 10f, 36f, click, null, UiButtonKind.Flat);
            LocText t = DupeUi.Styled(b.transform, "Label", label, UiText.Body(14, UiPalette.Dim));
            b.Label = t;
            return b;
        }

        private UiButton SortButton(string label, string tip, DupeSort sort)
        {
            TextStyleSetting style = UiText.Body(12, UiPalette.Text, true);
            float w = Mathf.Max(28f, UiText.Width(label, style) + 12f);
            UiButton b = UiButton.Create(chooserHead, "Sort" + sort, null, null, 0f, 0f, w, 22f, () => SetSort(sort), tip, UiButtonKind.Blue);
            LocText t = DupeUi.Styled(b.transform, "Label", label, style);
            DupeUi.At(t, (w - UiText.Width(label, style)) / 2f, DupeRow.Baseline(style, 0f, 22f));
            b.Label = t;
            RectTransform outline = UiKit.Fill(b.transform, "On");
            UiKit.Image(outline, UiPalette.PinkActive, UiGlyphs.Outline);
            return b;
        }

        /// <summary>Enter in the interest filter picks the one option left.</summary>
        private void SubmitFilter()
        {
            if (Chooser == InterestsChooser && options != null && options.Count == 1 && options[0].Allowed)
            {
                PickInterest(options[0].Interest);
            }
            FocusFilter();
        }

        // ------------------------------------------------------------------------------------------------ binding

        private void BindChooser(float x, float y, float w, float h)
        {
            EnsureChooser();
            chooserPanel.gameObject.SetActive(true);
            UiKit.Place(chooserPanel, x, y, w, h);
            bool traits = Chooser == TraitsChooser;
            float headH = traits ? 36f : 30f;
            UiKit.Place(chooserHead, 1f, 1f, w - 2f, headH);
            chooserHeadBack.color = traits ? DupeColors.ChooserHead : UiPalette.Pink;
            DupeUi.Show(chooserTitle, !traits);
            DupeUi.Show(tabPositive, traits);
            DupeUi.Show(tabNegative, traits);
            DupeUi.Show(tabLine, traits && Filter.Length == 0);
            foreach (UiButton b in sortButtons)
            {
                DupeUi.Show(b, traits);
            }
            float right = w - 2f - 6f;
            if (traits)
            {
                for (int i = sortButtons.Length - 1; i >= 0; i--)
                {
                    var rt = (RectTransform)sortButtons[i].transform;
                    float bw = rt.sizeDelta.x;
                    UiKit.Place(rt, right - bw, (headH - 22f) / 2f, bw, 22f);
                    bool on = (int)Sort == i;
                    sortButtons[i].On = on;
                    // The sort labels sit on the tabs' baseline (one line through the header).
                    LocText sl = sortButtons[i].Label;
                    DupeUi.At(sl, sl.rectTransform.anchoredPosition.x, DupeRow.Baseline(UiText.Body(14, UiPalette.Dim), 0f, headH) - (headH - 22f) / 2f,
                        sl.rectTransform.sizeDelta.x);
                    rt.Find("On").gameObject.SetActive(on);
                    right -= bw + 4f;
                }
                right -= 4f;
            }
            float fw = Mathf.Clamp(right - 8f - (traits ? 220f : 180f), 64f, 170f);
            UiKit.Place((RectTransform)filterField.transform, right - fw, (headH - 22f) / 2f, fw, 22f);
            UiKit.Place((RectTransform)filterClear.transform, fw - 20f, 2f, 18f, 18f);
            DupeUi.Show(filterClear, Filter.Length > 0);
            if (!traits)
            {
                DupeUi.At(chooserTitle, 12f, DupeRow.Baseline(DupeStyles.Title, 0f, headH));
            }
            chooserScroll.Resize(8f, 1f + headH + 4f, w - 16f, h - headH - 2f - 10f);
            float contentW = w - 16f - UiScroll.BarWidth - 4f;
            float contentH = traits ? BindTraitTiles(contentW, headH) : BindInterestOptions(contentW);
            bool none = Filter.Trim().Length > 0 && tiles.Count == 0 && options.Count == 0;
            DupeUi.Show(noMatch, none);
            if (none)
            {
                DupeUi.At(noMatch, 8f, DupeRow.Baseline(DupeStyles.Fx, 4f, 24f));
                contentH = Mathf.Max(contentH, 32f);
            }
            chooserScroll.ContentHeight = contentH;
            if (filterField.text != Filter)
            {
                settingFilter = true;
                filterField.text = Filter;
                settingFilter = false;
            }
        }

        private void LayoutTabs(float headH, int positiveCount, int negativeCount, bool filtering)
        {
            float x = 4f;
            TextStyleSetting style = UiText.Body(14, UiPalette.Dim);
            UiButton[] tabs = { tabPositive, tabNegative };
            string[] labels =
            {
                filtering ? string.Format(T.TabCount, T.Positive, positiveCount) : T.Positive,
                filtering ? string.Format(T.TabCount, T.Negative, negativeCount) : T.Negative,
            };
            for (int i = 0; i < 2; i++)
            {
                UiButton b = tabs[i];
                UiKit.SetText(b.Label, labels[i]);
                float tw = UiText.Width(labels[i], style);
                float bw = tw + 28f;
                UiKit.Place((RectTransform)b.transform, x, 0f, bw, headH);
                DupeUi.At(b.Label, 14f, DupeRow.Baseline(style, 0f, headH), tw);
                bool on = !filtering && (i == 0) == PositiveTab;
                b.Label.color = on ? UiPalette.Text : UiPalette.Dim;
                // While filtering, the tabs only count the matches; clearing the filter brings the active tab back.
                b.Disabled = false;
                b.enabled = !filtering;
                b.Background.color = Color.clear;
                if (on)
                {
                    UiKit.Place(tabLine.rectTransform, x, headH - 2f, bw, 2f);
                }
                x += bw;
            }
        }

        private float BindTraitTiles(float w, float headH)
        {
            IDupeSession s = Session;
            string q = Filter.Trim().ToLowerInvariant();
            bool filtering = q.Length > 0;
            List<DupeTraitInfo> pos = Matching(s.TraitChoices(true), q);
            List<DupeTraitInfo> neg = Matching(s.TraitChoices(false), q);
            LayoutTabs(headH, pos.Count, neg.Count, filtering);
            int cols = Math.Max(1, (int)((w + TileGap) / (TileMinW + TileGap)));
            float tileW = (w - (cols - 1) * TileGap) / cols;
            // Fewer, wider columns when a shown name would not fit beside its pill on one line.
            while (cols > 1 && !AllNamesFit(pos, tileW) || cols > 1 && !AllNamesFit(neg, tileW))
            {
                cols--;
                tileW = (w - (cols - 1) * TileGap) / cols;
            }
            // One-line tiles when every trait shown in this view fits on one line at this width; else all take two lines.
            bool byType = !filtering && Sort == DupeSort.Type;
            bool compact = false;
            foreach (int size in CompactSizes)
            {
                DupeTile.CompactSize = size;
                compact = filtering ? AllCompact(pos, tileW, false) && AllCompact(neg, tileW, false) : AllCompact(PositiveTab ? pos : neg, tileW, byType);
                if (compact)
                {
                    break;
                }
            }
            tiles.Begin();
            groupLabels.Begin();
            groupRules.Begin();
            float y = 4f;
            if (filtering)
            {
                // A filter searches both tabs: positive matches, a rule, negative matches.
                SortList(pos, Sort == DupeSort.Type ? DupeSort.Name : Sort);
                SortList(neg, Sort == DupeSort.Type ? DupeSort.Name : Sort);
                y = TileGrid(pos, y, w, cols, tileW, compact);
                if (pos.Count > 0 && neg.Count > 0)
                {
                    RectTransform rule = groupRules.Next();
                    UiKit.Place(rule, 6f, y + 2f, w - 12f, 1f);
                    y += 8f;
                }
                y = TileGrid(neg, y, w, cols, tileW, compact);
            }
            else
            {
                List<DupeTraitInfo> list = PositiveTab ? pos : neg;
                if (Sort == DupeSort.Type)
                {
                    bool first = true;
                    foreach (KeyValuePair<string, List<DupeTraitInfo>> group in Groups(list, PositiveTab))
                    {
                        y = GroupLabel(group.Key, y, w, first);
                        first = false;
                        y = TileGrid(group.Value, y, w, cols, tileW, compact, true);
                    }
                }
                else
                {
                    SortList(list, Sort);
                    y = TileGrid(list, y, w, cols, tileW, compact);
                }
            }
            tiles.End();
            groupLabels.End();
            groupRules.End();
            options.Begin();
            options.End();
            return y + 6f;
        }

        private static List<DupeTraitInfo> Matching(IReadOnlyList<DupeTraitInfo> all, string q)
        {
            var list = new List<DupeTraitInfo>(all.Count);
            foreach (DupeTraitInfo t in all)
            {
                if (q.Length == 0 || DupeEffects.Search(t).Contains(q))
                {
                    list.Add(t);
                }
            }
            return list;
        }

        private float GroupLabel(string text, float y, float w, bool first)
        {
            if (!first)
            {
                RectTransform rule = groupRules.Next();
                UiKit.Place(rule, 4f, y + 6f, w - 8f, 1f);
                y += 11f;
            }
            LocText label = groupLabels.Next();
            UiKit.SetText(label, text.ToUpperInvariant());
            TextStyleSetting style = UiText.Head(13, UiPalette.Dim);
            DupeUi.At(label, 4f, DupeRow.Baseline(style, y, 18f));
            return y + 18f + 2f;
        }

        private static readonly int[] CompactSizes = { 13, 12 };

        private readonly List<DupeTile> rowTiles = new List<DupeTile>();

        private bool AllCompact(List<DupeTraitInfo> list, float tileW, bool byType)
        {
            IDupeSession s = Session;
            foreach (DupeTraitInfo t in list)
            {
                if (DupeTile.CompactNeed(t, DisplayName(t), T.PillText(s.PreviewAddTrait(t).LeftChange), byType) > tileW)
                {
                    return false;
                }
            }
            return true;
        }

        private bool AllNamesFit(List<DupeTraitInfo> list, float tileW)
        {
            IDupeSession s = Session;
            foreach (DupeTraitInfo t in list)
            {
                if (!DupeTile.NameFits(DisplayName(t), T.PillText(s.PreviewAddTrait(t).LeftChange), tileW))
                {
                    return false;
                }
            }
            return true;
        }

        private float TileGrid(List<DupeTraitInfo> list, float y, float w, int cols, float tileW, bool compact, bool byType = false)
        {
            IDupeSession s = Session;
            int i = 0;
            while (i < list.Count)
            {
                float rowH = 0f;
                rowTiles.Clear();
                for (int c = 0; c < cols && i < list.Count; c++, i++)
                {
                    DupeTraitInfo t = list[i];
                    DupeTile tile = tiles.Next();
                    float h = tile.Bind(t, s.PreviewAddTrait(t), DisplayName(t), tileW, compact, byType);
                    UiKit.Place((RectTransform)tile.transform, c * (tileW + TileGap), y, tileW, h);
                    rowH = Mathf.Max(rowH, h);
                    rowTiles.Add(tile);
                }
                // Tiles of one row share its height (hover and dim backgrounds line up).
                foreach (DupeTile tile in rowTiles)
                {
                    ((RectTransform)tile.transform).sizeDelta = new Vector2(tileW, rowH);
                }
                y += rowH + 3f;
            }
            return y;
        }

        /// <summary>Skill traits are listed under "Skills · Tier n": their tile drops the game's "Skilled: " style prefix.</summary>
        private static string DisplayName(DupeTraitInfo t)
        {
            string nameText = t.Name;
            if (t.Group == DupeTraitGroup.Skill)
            {
                int colon = nameText.IndexOf(": ", StringComparison.Ordinal);
                if (colon > 0)
                {
                    return nameText.Substring(colon + 2);
                }
            }
            return nameText;
        }

        private List<KeyValuePair<string, List<DupeTraitInfo>>> Groups(List<DupeTraitInfo> list, bool positive)
        {
            var groups = new List<KeyValuePair<string, List<DupeTraitInfo>>>();
            void Add(string label, Predicate<DupeTraitInfo> test)
            {
                var items = list.FindAll(test);
                if (items.Count > 0)
                {
                    SortList(items, DupeSort.Type);
                    groups.Add(new KeyValuePair<string, List<DupeTraitInfo>>(label, items));
                }
            }
            Add(T.GroupAttributes, t => t.Group == DupeTraitGroup.Attributes);
            if (positive)
            {
                for (int tier = 1; tier <= 3; tier++)
                {
                    int k = tier;
                    Add(string.Format(T.GroupSkills, tier), t => t.Group == DupeTraitGroup.Skill && t.SkillTier == k);
                }
                Add(string.Format(T.GroupSkills, 4), t => t.Group == DupeTraitGroup.Skill && t.SkillTier > 3);
            }
            else
            {
                Add(T.GroupCannotDo, t => t.Group == DupeTraitGroup.CannotDo);
            }
            Add(T.GroupOther, t => t.Group == DupeTraitGroup.Other || (!positive && t.Group == DupeTraitGroup.Skill));
            return groups;
        }

        private void SortList(List<DupeTraitInfo> list, DupeSort sort)
        {
            DupeCatalog catalog = Session.Catalog;
            Comparison<DupeTraitInfo> byName = (a, b) => string.Compare(DisplayName(a), DisplayName(b), StringComparison.CurrentCulture);
            switch (sort)
            {
                case DupeSort.Name:
                    list.Sort(byName);
                    break;
                case DupeSort.Points:
                    list.Sort((a, b) =>
                    {
                        int c = Math.Abs(a.Price).CompareTo(Math.Abs(b.Price));
                        return c != 0 ? c : byName(a, b);
                    });
                    break;
                default:
                    list.Sort((a, b) =>
                    {
                        string ka = a.AttributeEffects.Count > 0 ? catalog.Attributes[a.AttributeEffects[0].Attribute].Name : "ï¿¿";
                        string kb = b.AttributeEffects.Count > 0 ? catalog.Attributes[b.AttributeEffects[0].Attribute].Name : "ï¿¿";
                        int c = string.Compare(ka, kb, StringComparison.CurrentCulture);
                        if (c == 0)
                        {
                            c = Math.Abs(a.Price).CompareTo(Math.Abs(b.Price));
                        }
                        return c != 0 ? c : byName(a, b);
                    });
                    break;
            }
        }

        private float BindInterestOptions(float w)
        {
            IDupeSession s = Session;
            string q = Filter.Trim().ToLowerInvariant();
            tiles.Begin();
            tiles.End();
            groupLabels.Begin();
            groupLabels.End();
            groupRules.Begin();
            groupRules.End();
            options.Begin();
            float y = 2f;
            foreach (DupeInterestInfo i in s.InterestChoices())
            {
                string attr = s.Catalog.Attributes[i.MainAttribute].Name;
                if (q.Length > 0 && !i.Name.ToLowerInvariant().Contains(q) && !attr.ToLowerInvariant().Contains(q))
                {
                    continue;
                }
                options.Next().Bind(s, i, y, w);
                y += DupeOptionRow.Height;
            }
            options.End();
            return y + 4f;
        }
    }
}
