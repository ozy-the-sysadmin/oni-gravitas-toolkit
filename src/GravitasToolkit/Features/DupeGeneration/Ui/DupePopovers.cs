using System.Collections.Generic;
using GravitasToolkit.Core.Ui;
using GravitasToolkit.Features.NewColony.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using T = GravitasToolkit.Features.Dupes.Ui.DupeText;

namespace GravitasToolkit.Features.Dupes.Ui
{
    internal enum DupePopoverKind
    {
        None,
        Outfit,
        Stress,
        Joy,
        Booster,
        Bug,
        Breakdown,
    }

    /// <summary>A popover option row: icon, name, one short effect line (or the bug's chips); the current one outlined.</summary>
    internal sealed class DupeListRow : MonoBehaviour
    {
        private Image back;
        private Image border;
        private Image icon;
        private LocText nameText;
        private LocText line;
        private DupeChips chips;
        private DupeClickArea area;
        public System.Action Click;
        public object Value;

        public static DupeListRow Create(Transform parent)
        {
            RectTransform rt = UiKit.Rect(parent, "Option");
            DupeListRow row = rt.gameObject.AddComponent<DupeListRow>();
            row.back = UiKit.Image(rt, Color.clear, UiGlyphs.Rounded, true);
            row.border = UiKit.Image(UiKit.Fill(rt, "Border"), Color.clear, UiGlyphs.Outline);
            row.area = DupeClickArea.Attach(rt, row.back, row.border);
            row.area.Click = () => row.Click?.Invoke();
            row.icon = DupeUi.GameIcon(rt, "Icon", 6f, 6f, 22f);
            row.nameText = DupeUi.Styled(rt, "Name", "", DupeStyles.RowName);
            row.line = DupeUi.Styled(rt, "Line", "", DupeStyles.Fx);
            row.chips = DupeChips.Create(rt);
            return row;
        }

        public float Bind(Sprite sprite, string label, Color nameColour, string lineText, List<DupeFx> fx, bool current, float y, float w)
        {
            icon.sprite = sprite;
            UiKit.SetText(this.nameText, label);
            this.nameText.color = nameColour;
            float tx = 36f;
            DupeUi.At(this.nameText, tx, 5f + UiText.Metrics(DupeStyles.RowName).x);
            float h = 5f + 19f;
            DupeUi.Show(line, fx == null && !string.IsNullOrEmpty(lineText));
            DupeUi.Show(chips, fx != null);
            if (fx != null)
            {
                Vector3 used = chips.Bind(fx, w - tx - 8f, 22f, true);
                UiKit.Place((RectTransform)chips.transform, tx, h, used.x, used.y);
                h += used.y;
            }
            else if (!string.IsNullOrEmpty(lineText))
            {
                UiKit.SetText(line, lineText);
                float lh = DupeUi.Wrapped(line, tx, h + UiText.Metrics(DupeStyles.Fx).x, w - tx - 8f);
                h += lh;
            }
            h += 5f;
            UiKit.Place((RectTransform)transform, 0f, y, w, h);
            UiKit.Place(icon.rectTransform, 6f, Mathf.Min(6f, (h - 22f) / 2f) + (h > 40f ? 4f : 0f), 22f, 22f);
            area.Rest = current ? DupeColors.Current : Color.clear;
            area.RestBorder = current ? DupeColors.PinkActive : Color.clear;
            area.Refresh();
            return h;
        }

        public void Press() => area.Press();
    }

    /// <summary>
    /// An outfit tile: the Duplicant wearing the outfit (the card's own preview kanim, built once per tile and re-dressed
    /// when the tile shows another outfit), the name under it. Falls back to the outfit's top item without a card.
    /// </summary>
    internal sealed class DupeOutfitTile : MonoBehaviour
    {
        private Image icon;
        private DupePortrait figure;
        private LocText nameText;
        private DupeClickArea area;
        public System.Action Click;
        public string OutfitId;

        /// <summary>The live figure (tests), or null.</summary>
        public DupePortrait Figure => figure;

        /// <summary>Shows the Duplicant in the outfit instead of the item icon.</summary>
        public void ShowFigure(CharacterContainer card, IDupeSession s, DupeOutfitInfo outfit, float w)
        {
            var pic = (RectTransform)icon.transform.parent;
            if (figure == null && card != null)
            {
                figure = DupePortrait.Create(pic, card, true);
            }
            if (figure == null)
            {
                return;
            }
            figure.Place(0f, 0f, w - 8f, 70f);
            figure.Show(s.State.Source, outfit, s.Bionic);
            icon.gameObject.SetActive(figure.Anim == null);
        }

        public static DupeOutfitTile Create(Transform parent)
        {
            RectTransform rt = DupeUi.Framed(parent, "Outfit", 0f, 0f, 10f, 10f, DupeColors.SlotBorder, DupeColors.Slot);
            DupeOutfitTile tile = rt.gameObject.AddComponent<DupeOutfitTile>();
            tile.area = DupeClickArea.Attach(rt, rt.Find("Inner").GetComponent<Image>(), rt.GetComponent<Image>());
            tile.area.Rest = DupeColors.Slot;
            tile.area.HoverColour = DupeColors.SlotHover;
            tile.area.RestBorder = DupeColors.SlotBorder;
            tile.area.Click = () => tile.Click?.Invoke();
            RectTransform pic = DupeUi.Box(rt, "Picture", 4f, 5f, 10f, 70f, DupeColors.PictureBack, UiGlyphs.Rounded);
            tile.icon = DupeUi.GameIcon(pic, "Icon", 0f, 0f, 52f);
            tile.nameText = DupeUi.Styled(rt, "Name", "", UiText.Body(12, DupeColors.Text, true));
            return tile;
        }

        public void Bind(Sprite sprite, string text, bool current, float x, float y, float w, float h)
        {
            UiKit.Place((RectTransform)transform, x, y, w, h);
            var pic = (RectTransform)icon.transform.parent;
            UiKit.Place(pic, 4f, 5f, w - 8f, 70f);
            icon.sprite = sprite;
            UiKit.Place(icon.rectTransform, (w - 8f - 52f) / 2f, 9f, 52f, 52f);
            UiKit.SetText(nameText, text);
            nameText.alignment = TextAlignmentOptions.Top;
            nameText.textWrappingMode = TextWrappingModes.Normal;
            // A name that needs a third line ("Regal Neutronium Uniform") gets a smaller size instead of being cut.
            if (!nameText.enableAutoSizing)
            {
                nameText.fontSizeMax = nameText.fontSize;
                nameText.fontSizeMin = Mathf.Floor(nameText.fontSize * 0.75f);
                nameText.enableAutoSizing = true;
            }
            UiKit.Place(nameText.rectTransform, 4f, 79f, w - 8f, h - 82f);
            area.Rest = current ? DupeColors.Current : DupeColors.Slot;
            area.RestBorder = current ? DupeColors.PinkActive : DupeColors.SlotBorder;
            area.Refresh();
        }

        public void Press() => area.Press();
    }

    /// <summary>The anchored popovers: outfit grid, stress / overjoyed / booster / bug lists, and the points ledger ("?").</summary>
    internal sealed partial class DupeEditor
    {
        private const float PopHeadH = 26f;
        private const float HoverGrace = 0.15f;
        private RectTransform popLayer;
        private DupePopoverPanel popover;
        private DupePopoverKind popKind;
        private bool popHoverOnly;
        private bool overHelp;
        private float leftHelpAt = -1f;

        /// <summary>The open popover's kind (None when closed).</summary>
        public DupePopoverKind PopoverKind => popKind;

        public bool PopoverOpen => popKind != DupePopoverKind.None;

        /// <summary>The breakdown opened by pointing at "?" (not pinned by a click).</summary>
        public bool PopoverHoverOnly => popHoverOnly;

        public DupePopoverPanel Popover => popover;

        private bool PopoverIs(DupePopoverKind kind) => popKind == kind;

        private void BuildPopoverLayer()
        {
            popLayer = UiKit.Fill(inner, "Popovers");
            popover = DupePopoverPanel.Create(popLayer, this);
            popover.gameObject.SetActive(false);
            popKind = DupePopoverKind.None;
        }

        /// <summary>Opens a popover at its control, or closes it when it is the open one (a click on its control toggles it).</summary>
        public void TogglePopover(DupePopoverKind kind, RectTransform anchor, bool pinned)
        {
            if (popKind == kind)
            {
                if (kind == DupePopoverKind.Breakdown && popHoverOnly && pinned)
                {
                    // Pointing opened it; the click pins it.
                    popHoverOnly = false;
                    return;
                }
                ClosePopover();
                return;
            }
            if (kind != DupePopoverKind.Breakdown && Chooser != null)
            {
                return;
            }
            EndEdits();
            popKind = kind;
            popHoverOnly = !pinned;
            popover.Anchor = anchor;
            popover.gameObject.SetActive(true);
            popover.transform.SetAsLastSibling();
            Refresh();
        }

        public void ClosePopover()
        {
            if (popKind == DupePopoverKind.None)
            {
                return;
            }
            popKind = DupePopoverKind.None;
            popHoverOnly = false;
            if (popover != null)
            {
                popover.gameObject.SetActive(false);
                popover.Anchor = null;
            }
            if (!refreshing)
            {
                Refresh();
            }
        }

        private void HelpHover(bool over)
        {
            overHelp = over;
            if (over && popKind == DupePopoverKind.None)
            {
                TogglePopover(DupePopoverKind.Breakdown, (RectTransform)HelpButton.transform, false);
            }
            leftHelpAt = over ? -1f : Time.unscaledTime;
        }

        /// <summary>A breakdown opened by pointing closes shortly after the pointer left both the "?" and the popover.</summary>
        private void LateUpdate()
        {
            if (!popHoverOnly || popKind != DupePopoverKind.Breakdown || overHelp || popover.PointerOver)
            {
                return;
            }
            if (leftHelpAt < 0f)
            {
                leftHelpAt = Time.unscaledTime;
            }
            else if (Time.unscaledTime - leftHelpAt > HoverGrace)
            {
                ClosePopover();
            }
        }

        private void RebindPopover()
        {
            if (popKind == DupePopoverKind.None || popover == null)
            {
                return;
            }
            IDupeSession s = Session;
            float width;
            string titleText;
            switch (popKind)
            {
                case DupePopoverKind.Outfit:
                    width = 380f;
                    titleText = T.Outfit;
                    break;
                case DupePopoverKind.Breakdown:
                    width = 250f;
                    titleText = T.LedgerTitle;
                    break;
                case DupePopoverKind.Stress:
                    width = 330f;
                    titleText = T.StressReaction;
                    break;
                case DupePopoverKind.Joy:
                    width = 330f;
                    titleText = T.OverjoyedResponse;
                    break;
                case DupePopoverKind.Booster:
                    width = 330f;
                    titleText = T.StartingBooster;
                    break;
                default:
                    width = 330f;
                    titleText = T.BionicBug;
                    break;
            }
            float contentW = width - 4f - 12f - DupeScroll.BarWidth - 2f;
            float contentH = popover.Fill(popKind, s, contentW);
            Rect a = AnchorRect(popover.Anchor);
            float top0 = ToolY - 2f + ToolH + 4f;
            float bot0 = WinH - 4f - FootH - 4f;
            float full = PopHeadH + 2f + 6f + contentH + 6f + 4f;
            float h = Mathf.Min(full, bot0 - top0);
            float x;
            float y;
            if (popKind == DupePopoverKind.Breakdown)
            {
                x = a.xMax - width;
                y = a.yMax + 4f;
                h = Mathf.Min(h, bot0 - y);
            }
            else if (popover.Anchor != null && IsLeftColumn(a))
            {
                // Beside its row in the left column: the whole body height is available.
                x = Pad + (ShortLayout ? ShortColW : ColW) + 6f;
                y = Mathf.Max(top0, Mathf.Min(a.yMin, bot0 - h));
            }
            else if (a.yMin - top0 >= bot0 - a.yMax)
            {
                x = a.xMin;
                float b = a.yMin - 4f;
                y = Mathf.Max(top0, b - h);
                h = Mathf.Min(h, b - y);
            }
            else
            {
                x = a.xMin;
                y = a.yMax + 4f;
                h = Mathf.Min(h, bot0 - y);
            }
            x = Mathf.Clamp(x, 4f, InnerW - width - 4f);
            popover.Layout(titleText, x, y, width, h, contentH);
        }

        private bool IsLeftColumn(Rect a) => a.xMax <= Pad + (ShortLayout ? ShortColW : ColW) + 1f;

        /// <summary>A control's rect in the window's inner coordinates (x right, y down).</summary>
        private Rect AnchorRect(RectTransform anchor)
        {
            if (anchor == null)
            {
                return new Rect(InnerW / 2f, BodyY, 0f, 0f);
            }
            var corners = new Vector3[4];
            anchor.GetWorldCorners(corners);
            Vector3 tl = inner.InverseTransformPoint(corners[1]);
            Vector3 br = inner.InverseTransformPoint(corners[3]);
            Rect r = inner.rect;
            return Rect.MinMaxRect(tl.x - r.xMin, r.yMax - tl.y, br.x - r.xMin, r.yMax - br.y);
        }

        // ------------------------------------------------------------------------------------------------ picks

        public bool PickOutfit(string id)
        {
            ClosePopover();
            return Act(Session.SetOutfit(id));
        }

        public bool PickStress(DupeTraitInfo t)
        {
            ClosePopover();
            return Act(Session.SetStress(t));
        }

        public bool PickJoy(DupeTraitInfo t)
        {
            ClosePopover();
            return Act(Session.SetJoy(t));
        }

        public bool PickBooster(DupeTraitInfo t)
        {
            ClosePopover();
            return Act(Session.SetBooster(t));
        }

        public bool PickBug(DupeTraitInfo t)
        {
            ClosePopover();
            return Act(Session.SetBug(t));
        }
    }

    /// <summary>The popover panel: pink header with title and ✕, a scrolling body (bar shown when it does not fit).</summary>
    internal sealed class DupePopoverPanel : MonoBehaviour
    {
        private DupeEditor ed;
        public RectTransform Anchor;
        private RectTransform frame;
        private RectTransform head;
        private LocText title;
        private NcInline close;
        private DupeScroll scroll;
        private UiPool<DupeListRow> rows;
        private UiPool<DupeOutfitTile> outfits;
        private UiPool<LocText> labels;
        private UiPool<RectTransform> rules;
        private DupeHover hover;

        public RectTransform Panel => frame;

        public bool PointerOver => hover != null && hover.Over;

        public List<DupeListRow> Rows
        {
            get
            {
                var list = new List<DupeListRow>();
                for (int i = 0; i < rows.Count; i++)
                {
                    list.Add(rows[i]);
                }
                return list;
            }
        }

        public List<DupeOutfitTile> OutfitTiles
        {
            get
            {
                var list = new List<DupeOutfitTile>();
                for (int i = 0; i < outfits.Count; i++)
                {
                    list.Add(outfits[i]);
                }
                return list;
            }
        }

        public static DupePopoverPanel Create(RectTransform layer, DupeEditor ed)
        {
            RectTransform frame = DupeUi.Framed(layer, "Popover", 0f, 0f, 10f, 10f, DupeColors.Black, DupeColors.Win, 2f, true);
            DupePopoverPanel p = frame.gameObject.AddComponent<DupePopoverPanel>();
            p.ed = ed;
            p.frame = frame;
            p.hover = frame.gameObject.AddComponent<DupeHover>();
            p.head = DupeUi.Box(frame, "Head", 2f, 2f, 10f, 26f, DupeColors.Pink);
            DupeUi.Box(frame, "HeadRule", 2f, 28f, 10f, 2f, DupeColors.Black);
            p.title = DupeUi.Styled(p.head, "Title", "", UiText.Head(14, DupeColors.Text));
            p.close = NcUi.Inline(p.head, "Close", NcGlyphs.Close, 0f, 3f, () => ed.ClosePopover(), T.Close, 20f, 12f);
            p.scroll = DupeScroll.Create(frame, "Body", 8f, 34f, 10f, 10f);
            RectTransform content = p.scroll.Content;
            p.rows = new UiPool<DupeListRow>(() => DupeListRow.Create(content));
            p.outfits = new UiPool<DupeOutfitTile>(() => DupeOutfitTile.Create(content));
            p.labels = new UiPool<LocText>(() => DupeUi.Styled(content, "Text", "", UiText.Body(13, DupeColors.Text)));
            p.rules = new UiPool<RectTransform>(() => DupeUi.Box(content, "Rule", 0f, 0f, 1f, 1f, DupeColors.Separator));
            return p;
        }

        /// <summary>Fills the body for a kind; returns the content height.</summary>
        public float Fill(DupePopoverKind kind, IDupeSession s, float w)
        {
            rows.Begin();
            outfits.Begin();
            labels.Begin();
            rules.Begin();
            float y = 0f;
            switch (kind)
            {
                case DupePopoverKind.Outfit:
                    y = FillOutfits(s, w);
                    break;
                case DupePopoverKind.Breakdown:
                    y = FillLedger(s, w);
                    break;
                case DupePopoverKind.Stress:
                    foreach (DupeTraitInfo t in s.StressChoices())
                    {
                        DupeListRow row = rows.Next();
                        DupeTraitInfo pick = t;
                        row.Value = t;
                        row.Click = () => ed.PickStress(pick);
                        y += row.Bind(DupeArt.Reaction(t, false), t.Name, DupeColors.Text, DupeEffects.OneLine(t), null, t == s.State.Stress, y, w) + 2f;
                    }
                    break;
                case DupePopoverKind.Joy:
                    foreach (DupeTraitInfo t in s.JoyChoices())
                    {
                        DupeListRow row = rows.Next();
                        DupeTraitInfo pick = t;
                        row.Value = t;
                        row.Click = () => ed.PickJoy(pick);
                        y += row.Bind(DupeArt.Reaction(t, true), t.Name, DupeColors.Text, DupeEffects.OneLine(t), null, t == s.State.Joy, y, w) + 2f;
                    }
                    break;
                case DupePopoverKind.Booster:
                    foreach (DupeTraitInfo t in s.BoosterChoices())
                    {
                        DupeListRow row = rows.Next();
                        DupeTraitInfo pick = t;
                        row.Value = t;
                        row.Click = () => ed.PickBooster(pick);
                        y += row.Bind(DupeArt.Trait(t), t.Name, DupeColors.Positive, DupeEffects.OneLine(t), null, t == s.Booster, y, w) + 2f;
                    }
                    break;
                case DupePopoverKind.Bug:
                    foreach (DupeTraitInfo t in s.BugChoices())
                    {
                        DupeListRow row = rows.Next();
                        DupeTraitInfo pick = t;
                        row.Value = t;
                        row.Click = () => ed.PickBug(pick);
                        y += row.Bind(DupeArt.Trait(t), DupeEffects.ShortName(t), DupeColors.Negative, null, DupeEffects.Of(t), t == s.Bug, y, w) + 2f;
                    }
                    break;
            }
            rows.End();
            outfits.End();
            labels.End();
            rules.End();
            return y;
        }

        private float FillOutfits(IDupeSession s, float w)
        {
            IReadOnlyList<DupeOutfitInfo> list = s.OutfitChoices();
            const int cols = 3;
            const float gap = 6f;
            const float tileH = 112f;
            float tw = (w - (cols - 1) * gap) / cols;
            for (int i = 0; i < list.Count; i++)
            {
                DupeOutfitInfo o = list[i];
                DupeOutfitTile tile = outfits.Next();
                string id = o.Id;
                tile.OutfitId = id;
                tile.Click = () => ed.PickOutfit(id);
                tile.Bind(DupeArt.Outfit(o, s.Personality), o.Name, o.Id == s.State.Outfit, (i % cols) * (tw + gap), (i / cols) * (tileH + gap), tw, tileH);
                tile.ShowFigure(s.Card, s, o, tw);
            }
            int rowsN = (list.Count + cols - 1) / cols;
            return rowsN * (tileH + gap) - gap;
        }

        /// <summary>The "?" ledger: every line adds up to the points left.</summary>
        private float FillLedger(IDupeSession s, float w)
        {
            DupeBreakdown b = s.Breakdown;
            float y = 0f;
            Line(T.Rolled, b.Rolled.ToString(), ref y, w, false);
            if (b.Changed != 0)
            {
                Line(T.Changed, T.SignedNumber(b.Changed), ref y, w, false);
            }
            Line(T.PositiveTraits, T.SignedNumber(b.PositiveTraits), ref y, w, false);
            Line(T.NegativeTraits, T.SignedNumber(b.NegativeTraits), ref y, w, false);
            if (b.TraitsPast4 != 0)
            {
                Line(string.Format(T.TraitsPast, DupeRules.GameMaxTraits), T.SignedNumber(b.TraitsPast4), ref y, w, false);
            }
            Line(T.InterestPoints, T.SignedNumber(b.InterestPoints), ref y, w, false);
            if (b.InterestsPast3 != 0)
            {
                Line(string.Format(T.InterestsPast, DupeRules.GameMaxInterests), T.SignedNumber(b.InterestsPast3), ref y, w, false);
            }
            RectTransform rule = rules.Next();
            UiKit.Place(rule, 2f, y + 3f, w - 4f, 1f);
            y += 6f;
            Line(T.Left, b.Left.ToString(), ref y, w, true);
            return y + 2f;
        }

        private void Line(string label, string value, ref float y, float w, bool bold)
        {
            TextStyleSetting style = UiText.Body(13, DupeColors.Text, bold);
            float baseline = DupeRow.Baseline(style, y, 22f);
            LocText l = labels.Next();
            DupeUi.Restyle(l, style);
            UiKit.SetText(l, label);
            DupeUi.At(l, 2f, baseline);
            LocText v = labels.Next();
            DupeUi.Restyle(v, style);
            UiKit.SetText(v, value);
            float vw = UiText.Width(value, style);
            DupeUi.At(v, w - 2f - vw, baseline, vw);
            y += 22f;
        }

        public void Layout(string titleText, float x, float y, float w, float h, float contentH)
        {
            UiKit.Place(frame, x, y, w, h);
            UiKit.Place(head, 2f, 2f, w - 4f, PopHead);
            ((RectTransform)frame.Find("HeadRule")).sizeDelta = new Vector2(w - 4f, 2f);
            UiKit.SetText(title, titleText.ToUpperInvariant());
            DupeUi.At(title, 8f, DupeRow.Baseline(UiText.Head(14, DupeColors.Text), 0f, PopHead));
            UiKit.Place((RectTransform)close.transform, w - 4f - 3f - 20f, (PopHead - 20f) / 2f, 20f, 20f);
            scroll.Resize(8f, 2f + PopHead + 2f + 6f, w - 16f + 2f, Mathf.Max(10f, h - (2f + PopHead + 2f + 6f) - 8f));
            scroll.ContentHeight = contentH;
        }

        private const float PopHead = 26f;
    }
}
