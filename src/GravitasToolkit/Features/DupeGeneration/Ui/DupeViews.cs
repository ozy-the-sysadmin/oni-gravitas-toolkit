using System.Collections.Generic;
using GravitasToolkit.Core.Ui;
using GravitasToolkit.Features.NewColony.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.DupeGeneration.Ui
{
    /// <summary>Text styles of the window (sizes in window units; heading font for titles, buttons and the points line).</summary>
    internal static class DupeStyles
    {
        public static TextStyleSetting Title => UiText.Head(16, UiPalette.Text);
        public static TextStyleSetting Section => UiText.Head(15, UiPalette.Text);
        public static TextStyleSetting Count => UiText.Head(14, UiPalette.Dim);   // beside a section title: same font as the title
        public static TextStyleSetting RowName => UiText.Body(14, UiPalette.Text, true);
        public static TextStyleSetting Small => UiText.Body(12, UiPalette.Dim);
        public static TextStyleSetting Pill => UiText.Body(12, DupeColors.PillText);
        public static TextStyleSetting Pair => UiText.Body(13, UiPalette.Soft, true);
        public static TextStyleSetting Fx => UiText.Body(12, DupeColors.FxText);
        public static TextStyleSetting Button => UiText.Head(15, UiPalette.Text);
        // The points read-out is body text with the numbers bold (the game's heading font only for real headings).
        public static TextStyleSetting Points => UiText.Body(15, UiPalette.Soft);
        public static TextStyleSetting PointsValue => UiText.Body(15, UiPalette.Text, true);
    }

    /// <summary>Common placement helpers for rows of the window.</summary>
    internal static class DupeRow
    {
        /// <summary>The baseline of one line of <paramref name="style"/> centred in a band [top, top + height].</summary>
        public static float Baseline(TextStyleSetting style, float top, float height)
        {
            Vector2 m = UiText.Metrics(style);
            return top + (height - m.y) / 2f + m.x;
        }

        public static UiInline Inline(Transform parent, string name, Sprite icon, System.Action click, string tip, bool remove = false)
        {
            UiInline inline = UiInline.Create(parent, name, icon, 0f, 0f, click, tip, 24f, 14f);
            if (remove)
            {
                inline.HoverColour = DupeColors.RemoveHoverIcon;
            }
            return inline;
        }

        public static void Place(Component c, float x, float y, float w, float h) => UiKit.Place((RectTransform)c.transform, x, y, w, h);

        /// <summary>A text button sized to its text in the heading font (the footer's and the toolbar's).</summary>
        public static UiButton TextButton(Transform parent, string name, string label, UiButtonKind kind, System.Action click, float h, out float width, float minWidth = 86f,
            Sprite icon = null, int size = 15)
        {
            TextStyleSetting style = UiText.Head(size, UiPalette.Text);
            float tw = UiText.Width(label, style);
            float iconW = icon != null ? 20f + 6f : 0f;
            width = Mathf.Max(minWidth, tw + iconW + 28f);
            UiButton button = UiButton.Create(parent, name, null, null, 0f, 0f, width, h, click, null, kind);
            LocText text = DupeUi.Styled(button.transform, "Label", label, style);
            float x = (width - tw - iconW) / 2f;
            if (icon != null)
            {
                button.IconImage = UiKit.Icon(button.transform, "Icon", icon, Color.white, x, (h - 20f) / 2f, 20f);
            }
            DupeUi.At(text, x + iconW, Baseline(style, 0f, h), tw);
            button.Label = text;
            button.Refresh();
            return button;
        }
    }

    /// <summary>The "−3 pt" chip: what an action does to the points left (or a chosen item's own price).</summary>
    internal sealed class DupePill : MonoBehaviour
    {
        public const float Height = 19f;
        public const float MinWidth = 46f;
        private LocText label;

        public static DupePill Create(Transform parent)
        {
            RectTransform rt = UiKit.Rect(parent, "Pill");
            UiKit.Image(rt, DupeColors.PillBack, UiGlyphs.Pill, true);
            DupePill pill = rt.gameObject.AddComponent<DupePill>();
            pill.label = DupeUi.Styled(rt, "Text", "", DupeStyles.Pill);
            return pill;
        }

        public string Text => label.text;

        private CanvasGroup group;

        /// <summary>
        /// In a dimmed row or tile the cost stays readable: the pill ignores the row's fade and keeps 85 % (the row's name and
        /// icon still dim, so the refusal reads at a glance).
        /// </summary>
        public void SetInDimmed(bool dimmed)
        {
            if (group == null)
            {
                if (!dimmed)
                {
                    return;
                }
                group = gameObject.AddComponent<CanvasGroup>();
            }
            group.ignoreParentGroups = dimmed;
            group.alpha = dimmed ? 0.85f : 1f;
        }

        /// <summary>Sets the text and tooltip; returns the pill's width.</summary>
        public float Set(string text, string tip = null)
        {
            UiKit.SetText(label, text);
            float tw = UiText.Width(text, DupeStyles.Pill);
            float w = Mathf.Max(MinWidth, tw + 12f);
            DupeUi.At(label, (w - tw) / 2f, DupeRow.Baseline(DupeStyles.Pill, 0f, Height), tw);
            ((RectTransform)transform).sizeDelta = new Vector2(w, Height);
            UiKit.Tip(gameObject, tip);
            return w;
        }

        public void PlaceRight(float right, float rowTop, float rowH)
        {
            var rt = (RectTransform)transform;
            UiKit.Place(rt, right - rt.sizeDelta.x, rowTop + (rowH - Height) / 2f, rt.sizeDelta.x, Height);
        }
    }

    /// <summary>One effect chip: "+3 [icon]", "▲ [icon] word" or a short phrase.</summary>
    internal sealed class DupeChip : MonoBehaviour
    {
        private LocText first;
        private Image arrow;
        private Image icon;
        private LocText word;

        public static DupeChip Create(Transform parent)
        {
            RectTransform rt = UiKit.Rect(parent, "Chip");
            DupeChip chip = rt.gameObject.AddComponent<DupeChip>();
            chip.first = DupeUi.Styled(rt, "Text", "", DupeStyles.Pair);
            chip.arrow = UiKit.Icon(rt, "Arrow", UiGlyphs.ChevronDown, UiPalette.Soft, 0f, 0f, 9f);
            chip.icon = DupeUi.GameIcon(rt, "Icon", 0f, 0f, 20f);
            chip.word = DupeUi.Styled(rt, "Word", "", DupeStyles.Fx);
            UiKit.Image(rt, Color.clear, null, true);
            return chip;
        }

        /// <summary>Binds and lays out the chip on a line of <paramref name="lineH"/>; returns its width.</summary>
        public float Bind(DupeFx fx, float lineH, float baseline = -1f, int iconSize = 20)
        {
            float x = 0f;
            DupeUi.Show(arrow, fx.Kind == DupeFx.ArrowKind);
            DupeUi.Show(icon, fx.Kind != DupeFx.TextKind && fx.Icon != null);
            DupeUi.Show(word, fx.Kind == DupeFx.ArrowKind);
            DupeUi.Show(first, fx.Kind != DupeFx.ArrowKind);
            if (fx.Kind == DupeFx.TextKind)
            {
                DupeUi.Restyle(first, DupeStyles.Fx);
                UiKit.SetText(first, fx.Text);
                x = DupeUi.At(first, 0f, baseline >= 0f ? baseline : DupeRow.Baseline(DupeStyles.Fx, 0f, lineH));
            }
            else if (fx.Kind == DupeFx.PairKind)
            {
                DupeUi.Restyle(first, DupeStyles.Pair);
                UiKit.SetText(first, DupeText.SignedNumber(fx.Amount));
                x = DupeUi.At(first, 0f, baseline >= 0f ? baseline : DupeRow.Baseline(DupeStyles.Pair, 0f, lineH)) + 3f;
                if (fx.Icon != null)
                {
                    icon.sprite = fx.Icon;
                    UiKit.Place(icon.rectTransform, x, (lineH - iconSize) / 2f, iconSize, iconSize);
                    x += iconSize;
                }
            }
            else
            {
                arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, fx.Up ? 180f : 0f);
                UiKit.Place(arrow.rectTransform, 0f, (lineH - 9f) / 2f, 9f, 9f);
                x = 12f;
                if (fx.Icon != null)
                {
                    icon.sprite = fx.Icon;
                    UiKit.Place(icon.rectTransform, x, (lineH - iconSize) / 2f, iconSize, iconSize);
                    x += iconSize + 3f;
                }
                UiKit.SetText(word, fx.Text);
                x += DupeUi.At(word, x, baseline >= 0f ? baseline : DupeRow.Baseline(DupeStyles.Fx, 0f, lineH));
            }
            ((RectTransform)transform).sizeDelta = new Vector2(x, lineH);
            UiKit.Tip(gameObject, fx.Line);
            return x;
        }
    }

    /// <summary>A trait's chips in a box: on one line (rows; what does not fit is left out and the row's hover has all) or wrapped (tiles).</summary>
    internal sealed class DupeChips : MonoBehaviour
    {
        private UiPool<DupeChip> chips;

        public static DupeChips Create(Transform parent)
        {
            RectTransform rt = UiKit.Rect(parent, "Effects");
            DupeChips c = rt.gameObject.AddComponent<DupeChips>();
            c.chips = new UiPool<DupeChip>(() => DupeChip.Create(rt));
            return c;
        }

        /// <summary>Lays the chips out; returns (width used, height used, all shown).</summary>
        public Vector3 Bind(List<DupeFx> list, float maxW, float lineH, bool wrap, float gap = 8f, float baseline = -1f)
        {
            chips.Begin();
            float x = 0f;
            float y = 0f;
            float used = 0f;
            bool all = true;
            foreach (DupeFx fx in list)
            {
                DupeChip chip = chips.Next();
                float w = chip.Bind(fx, lineH, baseline);
                if (x > 0f && x + w > maxW)
                {
                    if (!wrap)
                    {
                        chip.gameObject.SetActive(false);
                        all = false;
                        continue;
                    }
                    x = 0f;
                    y += lineH;
                }
                if (!wrap && w > maxW)
                {
                    chip.gameObject.SetActive(false);
                    all = false;
                    continue;
                }
                var rt = (RectTransform)chip.transform;
                UiKit.Place(rt, x, y, w, lineH);
                x += w + gap;
                used = Mathf.Max(used, x - gap);
            }
            chips.End();
            float h = list.Count == 0 ? 0f : y + lineH;
            ((RectTransform)transform).sizeDelta = new Vector2(used, h);
            return new Vector3(used, h, all ? 1f : 0f);
        }
    }

    /// <summary>A light-on-hover clickable area (tiles, rows, slots) with an optional pressed/open look.</summary>
    internal sealed class DupeClickArea : MonoBehaviour
    {
        public Image Back;
        public Image Border;
        public Color Rest = Color.clear;
        public Color HoverColour = DupeColors.RowHover;
        public Color RestBorder = Color.clear;
        public System.Action Click;
        public bool Disabled;
        private bool open;
        private UiPointer hover;

        public static DupeClickArea Attach(RectTransform rt, Image back, Image border = null)
        {
            DupeClickArea area = rt.gameObject.AddComponent<DupeClickArea>();
            area.Back = back;
            area.Border = border;
            area.hover = rt.gameObject.AddComponent<UiPointer>();
            area.hover.Hovered = over => area.Refresh();
            area.hover.Clicked = () =>
            {
                if (!area.Disabled)
                {
                    area.Click?.Invoke();
                }
            };
            return area;
        }

        public bool Open
        {
            get => open;
            set
            {
                open = value;
                Refresh();
            }
        }

        public void Refresh()
        {
            bool over = hover != null && hover.Over && !Disabled;
            if (Back != null)
            {
                Back.color = over || open ? HoverColour : Rest;
            }
            if (Border != null)
            {
                Border.color = open ? UiPalette.PinkActive : RestBorder;
            }
        }

        /// <summary>Test entry: the same as a click.</summary>
        public void Press()
        {
            if (!Disabled)
            {
                Click?.Invoke();
            }
        }
    }

    /// <summary>A framed section of the right column: header bar with title, count, an optional pill and reroll.</summary>
    internal sealed class DupeSection : MonoBehaviour
    {
        public const float HeadH = 30f;
        public RectTransform Body;
        private RectTransform head;
        private LocText title;
        private LocText count;
        private DupePill pill;
        public UiInline Reroll;

        public static DupeSection Create(Transform parent, string name, string titleText, System.Action reroll, string rerollTip)
        {
            RectTransform rt = DupeUi.Framed(parent, name, 0f, 0f, 10f, 10f, DupeColors.WellBorder, UiPalette.Well, 1f, true);
            DupeSection s = rt.gameObject.AddComponent<DupeSection>();
            s.head = UiKit.Rect(rt, "Head");
            UiKit.Image(s.head, DupeColors.SectionHead, UiGlyphs.Rounded);
            s.title = DupeUi.Styled(s.head, "Title", titleText.ToUpperInvariant(), DupeStyles.Section);
            s.count = DupeUi.Styled(s.head, "Count", "", DupeStyles.Count);
            s.pill = DupePill.Create(s.head);
            s.pill.gameObject.SetActive(false);
            if (reroll != null)
            {
                s.Reroll = DupeRow.Inline(s.head, "Reroll", UiGlyphs.Roll, reroll, rerollTip);
            }
            s.Body = UiKit.Rect(rt, "Body");
            return s;
        }

        public void SetTitle(string text) => UiKit.SetText(title, text.ToUpperInvariant());

        public void Bind(float x, float y, float w, float h, string countText, string pillText = null, string pillTip = null, bool showReroll = true)
        {
            UiKit.Place((RectTransform)transform, x, y, w, h);
            UiKit.Place(head, 1f, 1f, w - 2f, HeadH - 1f);
            float baseline = DupeRow.Baseline(DupeStyles.Section, 0f, HeadH - 1f);
            float tx = 9f;
            tx += DupeUi.At(title, tx, baseline) + 8f;
            DupeUi.Show(count, !string.IsNullOrEmpty(countText));
            if (!string.IsNullOrEmpty(countText))
            {
                UiKit.SetText(count, countText);
                // One row, two fonts: both labels sit on the title's baseline.
                tx += DupeUi.At(count, tx, baseline) + 8f;
            }
            DupeUi.Show(pill, pillText != null);
            if (pillText != null)
            {
                float pw = pill.Set(pillText, pillTip);
                UiKit.Place((RectTransform)pill.transform, tx, (HeadH - 1f - DupePill.Height) / 2f, pw, DupePill.Height);
            }
            if (Reroll != null)
            {
                DupeUi.Show(Reroll, showReroll);
                UiKit.Place((RectTransform)Reroll.transform, w - 2f - 6f - 24f, (HeadH - 1f - 24f) / 2f, 24f, 24f);
            }
            UiKit.Place(Body, 0f, HeadH, w, Mathf.Max(0f, h - HeadH));
        }
    }

    /// <summary>"+ Add trait" / "+ Add interest": a dashed row, its pill when every option costs the same, disabled with the reason.</summary>
    internal sealed class DupeAddRow : MonoBehaviour
    {
        public const float Height = 30f;
        private Image dash;
        private LocText label;
        private DupePill pill;
        private DupeClickArea area;
        private CanvasGroup group;

        public DupeClickArea Area => area;

        public static DupeAddRow Create(Transform parent, string text, System.Action click)
        {
            RectTransform rt = UiKit.Rect(parent, "Add");
            Image back = UiKit.Image(rt, Color.clear, UiGlyphs.Rounded, true);
            DupeAddRow row = rt.gameObject.AddComponent<DupeAddRow>();
            RectTransform dashRt = UiKit.Fill(rt, "Dash");
            row.dash = UiKit.Image(dashRt, DupeColors.DashLine, UiGlyphs.Dashed);
            row.label = DupeUi.Styled(rt, "Label", text, UiText.Body(13, UiPalette.Dim));
            row.pill = DupePill.Create(rt);
            row.group = rt.gameObject.AddComponent<CanvasGroup>();
            row.area = DupeClickArea.Attach(rt, back, row.dash);
            row.area.Rest = Color.clear;
            row.area.HoverColour = Color.clear;
            row.area.RestBorder = DupeColors.DashLine;
            row.area.Click = click;
            rt.GetComponent<UiPointer>().Hovered += over => row.Hover(over);
            return row;
        }

        private void Hover(bool over)
        {
            bool lit = over && !area.Disabled || area.Open;
            label.color = lit ? UiPalette.Text : UiPalette.Dim;
            dash.color = lit ? UiPalette.PinkActive : DupeColors.DashLine;
        }

        public void Bind(float x, float y, float w, string pillText, string disabledReason, bool open)
        {
            UiKit.Place((RectTransform)transform, x, y, w, Height);
            area.Disabled = disabledReason != null;
            group.alpha = area.Disabled ? 0.55f : 1f;
            pill.SetInDimmed(area.Disabled);
            area.Open = open;
            Hover(false);
            float tw = UiText.Width(label.text, UiText.Body(13, UiPalette.Dim));
            float pw = 0f;
            DupeUi.Show(pill, pillText != null);
            if (pillText != null)
            {
                pw = pill.Set(pillText) + 8f;
            }
            float x0 = (w - tw - pw) / 2f;
            DupeUi.At(label, x0, DupeRow.Baseline(UiText.Body(13, UiPalette.Dim), 0f, Height), tw);
            if (pillText != null)
            {
                pill.PlaceRight(x0 + tw + pw, 0f, Height);
            }
            UiKit.Tip(gameObject, disabledReason);
        }
    }
}
