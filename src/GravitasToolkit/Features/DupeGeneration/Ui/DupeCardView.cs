using System;
using System.Collections.Generic;
using GravitasToolkit.Features.Blueprints.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using T = GravitasToolkit.Features.Dupes.Ui.DupeText;

namespace GravitasToolkit.Features.Dupes.Ui
{
    /// <summary>
    /// The live card in the editor's left column: the game card's anatomy (name bar, blueprint-room portrait, INTERESTS with
    /// "+N Attribute", TRAITS with the game's effect lines) showing the Duplicant as it will print. With a chooser open its
    /// section becomes the chooser's interactive chosen list. When it does not fit it tightens step by step (effect lines,
    /// spacing, shorter portrait, no portrait), then scrolls with a visible bar. The name is the rename control.
    /// </summary>
    internal sealed class DupeCardView
    {
        private const float NameH = 28f;
        private static readonly float[] PortraitHeights = { 130f, 130f, 130f, 104f, 92f, 0f };
        private readonly DupeEditor ed;
        public RectTransform Root;
        private RectTransform nameBar;
        private LocText name;
        private Image underline;
        public DupeClickArea NameArea;
        public DupeField NameField;
        public DupePortrait Portrait;
        private Image portraitRule;
        private DupeScroll body;
        private DupePool<RectTransform> sections;
        private DupePool<LocText> labels;
        private DupePool<DupeChosenRow> chosen;
        private DupePool<DupePill> pills;

        /// <summary>How far the card had to tighten (0 = the full card, 5 = no portrait).</summary>
        public int Level { get; private set; }

        public bool Scrolling => body != null && body.Overflowing;

        public DupeCardView(Transform parent, DupeEditor ed)
        {
            this.ed = ed;
            Root = DupeUi.Framed(parent, "Card", 0f, 0f, 10f, 10f, DupeColors.CardBorder, DupeColors.CardBack, 2f, true);
            nameBar = DupeUi.Box(Root, "NameBar", 2f, 2f, 10f, NameH, DupeColors.CardPink);
            DupeUi.Box(nameBar, "Rule", 0f, NameH, 10f, 2f, DupeColors.CardBorder);
            RectTransform nameRt = W.Rect(nameBar, "Name");
            Image nameBack = W.Image(nameRt, Color.clear, BpGlyphs.Rounded, true);
            NameArea = DupeClickArea.Attach(nameRt, nameBack);
            NameArea.HoverColour = new Color(1f, 1f, 1f, 0.12f);
            NameArea.Click = BeginRename;
            nameRt.GetComponent<DupeHover>().Hovered += over => underline.color = over ? DupeColors.UnderlineHover : DupeColors.Underline;
            name = DupeUi.Styled(nameRt, "Text", "", DupeUi.Head(17, DupeColors.Text));
            underline = DupeUi.Dotted(nameRt, "Underline");
            NcTip(nameRt, T.ClickToRename);
            NameField = DupeField.Create(nameBar, "", DupeUi.Head(17, DupeColors.Text), 6f, 3f, 100f, 22f, false, 24);
            NameField.Committed = text =>
            {
                if (!ed.Rename(text))
                {
                    ed.Refresh();
                }
            };
            NameField.Cancelled = ed.Refresh;
            Portrait = DupePortrait.Create(Root, ed.Card);
            portraitRule = DupeUi.Box(Root, "PortraitRule", 2f, 0f, 10f, 2f, DupeColors.CardBorder).GetComponent<Image>();
            body = DupeScroll.Create(Root, "Body", 2f, 0f, 10f, 10f);
            RectTransform content = body.Content;
            sections = new DupePool<RectTransform>(() => DupeUi.Box(content, "Section", 0f, 0f, 1f, 1f, DupeColors.CardSection));
            labels = new DupePool<LocText>(() => DupeUi.Styled(content, "Line", "", DupeUi.Body(13, DupeColors.Text)));
            chosen = new DupePool<DupeChosenRow>(() => DupeChosenRow.Create(content, ed));
            pills = new DupePool<DupePill>(() => DupePill.Create(content));
        }

        private static void NcTip(Component c, string text) => DupeUi.Tip(c, text);

        public void BeginRename()
        {
            ed.EndAllEdits();
            NameField.Begin(ed.Session.Name);
            DupeUi.Show(NameArea, false);
        }

        public void Hide() => Root.gameObject.SetActive(false);

        /// <summary>Binds the whole card into (x, y, w, h); <paramref name="portraitOnly"/> = name bar and portrait (short screens).</summary>
        public void Bind(float x, float y, float w, float h, string chooser, bool portraitOnly)
        {
            IDupeSession s = ed.Session;
            Root.gameObject.SetActive(true);
            W.Place(Root, x, y, w, h);
            BindName(w);
            if (portraitOnly)
            {
                Level = 0;
                DupeUi.Show(body, false);
                PlacePortrait(w, h - NameH - 6f);
                return;
            }
            DupeUi.Show(body, true);
            for (int level = 0; level < PortraitHeights.Length; level++)
            {
                Level = level;
                float port = PortraitHeights[level];
                float top = PlacePortrait(w, port);
                body.Resize(2f, top, w - 4f, Mathf.Max(10f, h - 2f - top));
                float contentH = Fill(w - 4f, level, chooser);
                body.ContentHeight = contentH;
                if (contentH <= body.ViewHeight + 0.5f)
                {
                    break;
                }
            }
            // Not even the tightest card fits: it scrolls, with its bar shown.
        }

        private float PlacePortrait(float w, float port)
        {
            float top = 2f + NameH + 2f;
            bool show = port > 0f;
            DupeUi.Show(Portrait.Box, show);
            DupeUi.Show(portraitRule, show);
            if (show)
            {
                Portrait.Place(2f, top, w - 4f, port);
                IDupeSession s = ed.Session;
                Portrait.Show(s.State.Source, ed.CurrentOutfit(), s.Bionic);
                W.Place(portraitRule.rectTransform, 2f, top + port, w - 4f, 2f);
                top += port + 2f;
            }
            return top;
        }

        private void BindName(float w)
        {
            W.Place(nameBar, 2f, 2f, w - 4f, NameH);
            ((RectTransform)nameBar.Find("Rule")).sizeDelta = new Vector2(w - 4f, 2f);
            string text = ed.Session.Name ?? string.Empty;
            TextStyleSetting style = DupeUi.Head(17, DupeColors.Text);
            W.SetText(name, text);
            float tw = DupeUi.Width(text, style);
            var nameRt = (RectTransform)NameArea.transform;
            W.Place(nameRt, 5f, 2f, Mathf.Min(tw + 6f, w - 14f), NameH - 4f);
            float baseline = DupeRow.Baseline(style, 0f, NameH - 4f);
            DupeUi.At(name, 3f, baseline, tw);
            // The underline is the text's own width: a hairline of dots under the name, stronger on hover, 2 units under the
            // baseline TMP actually drew (the heading font's line metrics put the computed one lower).
            float drawn = baseline;
            name.ForceMeshUpdate();
            if (name.textInfo != null && name.textInfo.lineCount > 0)
            {
                drawn = name.rectTransform.anchoredPosition.y * -1f - name.textInfo.lineInfo[0].baseline;
            }
            W.Place(underline.rectTransform, 3f, drawn + 2f, tw, DupeUi.Hairline(underline));
            W.Place((RectTransform)NameField.Input.transform, 4f, 3f, w - 14f, NameH - 6f);
            DupeUi.Show(NameArea, !NameField.Active);
        }

        /// <summary>The underline and the name label, for the layout test.</summary>
        public Image NameUnderline => underline;

        public LocText NameLabel => name;

        // ------------------------------------------------------------------------------------------------ content

        private float Fill(float w, int level, string chooser)
        {
            IDupeSession s = ed.Session;
            sections.Begin();
            labels.Begin();
            chosen.Begin();
            pills.Begin();
            // Tightening order: spacing first (level 1), then the effect lines go to the hover (2), then the portrait shrinks.
            bool tight = level >= 1;
            float y = 5f;
            float x = 5f;
            float cw = w - 10f;
            if (s.Bionic)
            {
                y = TraitSection(x, y, cw, T.BionicSystems, s.State.Traits, level, null);
            }
            else
            {
                y = chooser == DupeEditor.InterestsChooser ? ChosenInterests(x, y, cw, tight) : InterestSection(x, y, cw, tight);
                y = chooser == DupeEditor.TraitsChooser ? ChosenTraits(x, y, cw, tight) : TraitSection(x, y, cw, T.Traits, s.State.Traits, level, chooser);
            }
            sections.End();
            labels.End();
            chosen.End();
            pills.End();
            return y;
        }

        private LocText Label(string text, TextStyleSetting style, bool rich = false)
        {
            LocText t = labels.Next();
            DupeUi.Restyle(t, style);
            t.richText = rich;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            W.SetText(t, text);
            DupeUi.Tip(t, null);
            t.raycastTarget = false;
            return t;
        }

        private static TextStyleSetting HeadStyle(bool tight) => DupeUi.Head(tight ? 15 : 16, DupeColors.Text);

        private static TextStyleSetting RowStyle(bool tight) => DupeUi.Body(13, DupeColors.Text);

        private static float RowH(bool tight) => tight ? 16f : 18f;

        /// <summary>Starts a section box; returns the y under its header.</summary>
        private float SectionHead(float x, float y, float w, string titleText, string count, bool tight, out RectTransform box)
        {
            box = sections.Next();
            box.SetAsFirstSibling();
            float padTop = tight ? 4f : 5f;
            TextStyleSetting head = HeadStyle(tight);
            float lineH = tight ? 18f : 20f;
            float baseline = DupeRow.Baseline(head, y + padTop, lineH);
            LocText t = Label(titleText.ToUpperInvariant(), head);
            float tw = DupeUi.At(t, x + 8f, baseline);
            if (count != null)
            {
                LocText c = Label(count, DupeUi.Head(13, DupeColors.Dim));
                DupeUi.At(c, x + 8f + tw + 6f, baseline);
            }
            return y + padTop + lineH + (tight ? 2f : 3f);
        }

        private float EndSection(RectTransform box, float x, float top, float bottom, float w, bool tight)
        {
            float end = bottom + (tight ? 5f : 6f);
            W.Place(box, x, top, w, end - top);
            return end + (tight ? 4f : 5f);
        }

        private float InterestSection(float x, float y, float w, bool tight)
        {
            IDupeSession s = ed.Session;
            DupeCatalog catalog = s.Catalog;
            float top = y;
            y = SectionHead(x, y, w, T.Interests, null, tight, out RectTransform box);
            List<DupeInterestInfo> list = s.State.Interests;
            bool two = list.Count > 3;
            float lineH = RowH(tight);
            var seen = new HashSet<int>();
            TextStyleSetting row = RowStyle(tight);
            TextStyleSetting val = DupeUi.Body(12, DupeColors.CardValue);
            float colW = two ? (w - 16f - 12f) / 2f : w - 16f;
            for (int i = 0; i < list.Count; i++)
            {
                DupeInterestInfo info = list[i];
                int a = info.MainAttribute;
                bool firstOnAttr = seen.Add(a);
                int col = two ? i % 2 : 0;
                float rx = x + 8f + col * (colW + 12f);
                float ry = y + (two ? i / 2 : i) * lineH;
                float baseline = DupeRow.Baseline(row, ry, lineH);
                LocText n = Label(info.Name, row);
                DupeUi.At(n, rx, baseline);
                // "+N Attribute": the starting level as the game's card shows it (without trait effects); once per attribute.
                string v = !firstOnAttr ? string.Empty : two ? string.Format(T.CardLevelShort, s.Level(a)) : string.Format(T.CardLevel, s.Level(a), catalog.Attributes[a].Name);
                if (v.Length > 0)
                {
                    LocText vt = Label(v, val);
                    float vw = DupeUi.Width(v, val);
                    DupeUi.At(vt, rx + colW - vw, baseline, vw);
                    if (two)
                    {
                        vt.raycastTarget = true;
                        DupeUi.Tip(vt, catalog.Attributes[a].Name);
                    }
                }
            }
            int rows = two ? (list.Count + 1) / 2 : list.Count;
            return EndSection(box, x, top, y + rows * lineH, w, tight);
        }

        private float TraitSection(float x, float y, float w, string titleText, List<DupeTraitInfo> traits, int level, string chooser)
        {
            bool tight = level >= 1;
            float top = y;
            y = SectionHead(x, y, w, titleText, null, tight, out RectTransform box);
            TextStyleSetting row = RowStyle(tight);
            TextStyleSetting sub = DupeUi.Body(12, DupeColors.CardSub);
            float lineH = RowH(tight);
            bool many = traits.Count > 4;
            if (many)
            {
                // Past 4 traits: names only, two columns (a long name takes both); effects on hover.
                float colW = (w - 16f - 8f) / 2f;
                int col = 0;
                foreach (DupeTraitInfo t in traits)
                {
                    float nw = DupeUi.Width(t.Name, row);
                    bool wide = nw > colW;
                    if (wide && col == 1)
                    {
                        col = 0;
                        y += lineH;
                    }
                    LocText n = Label(t.Name, row);
                    n.color = DupeUi.TraitColour(t);
                    DupeUi.At(n, x + 8f + col * (colW + 8f), DupeRow.Baseline(row, y, lineH));
                    n.raycastTarget = true;
                    DupeUi.Tip(n, DupeEffects.Summary(t));
                    if (wide || col == 1)
                    {
                        col = 0;
                        y += lineH;
                    }
                    else
                    {
                        col = 1;
                    }
                }
                if (col == 1)
                {
                    y += lineH;
                }
            }
            else
            {
                foreach (DupeTraitInfo t in traits)
                {
                    LocText n = Label(t.Name, row);
                    n.color = DupeUi.TraitColour(t);
                    DupeUi.At(n, x + 8f, DupeRow.Baseline(row, y, lineH));
                    y += lineH;
                    if (level >= 2)
                    {
                        n.raycastTarget = true;
                        DupeUi.Tip(n, DupeEffects.Summary(t));
                        continue;
                    }
                    foreach (string line in DupeEffects.CardLines(t))
                    {
                        LocText l = Label(line, sub, true);
                        float subH = tight ? 14f : 15f;
                        float lh = DupeUi.Wrapped(l, x + 8f + 12f, DupeRow.Baseline(sub, y, subH), w - 16f - 12f);
                        y += Mathf.Max(subH, lh - 1f);
                    }
                }
            }
            return EndSection(box, x, top, y, w, tight);
        }

        private float ChosenTraits(float x, float y, float w, bool tight)
        {
            IDupeSession s = ed.Session;
            float top = y;
            y = SectionHead(x, y, w, T.Traits, string.Format(T.Count, s.State.Traits.Count, DupeRules.MaxTraits), tight, out RectTransform box);
            if (s.TraitSurcharge > 0)
            {
                // The surcharge chip sits on the header line, after the count.
                DupePill p = pills.Next();
                float pw = p.Set(T.PillText(-s.TraitSurcharge), string.Format(T.Surcharge, DupeRules.GameMaxTraits));
                float lineH = tight ? 18f : 20f;
                float countEnd = x + 8f + DupeUi.Width(((string)T.Traits).ToUpperInvariant(), HeadStyle(tight)) + 6f
                    + DupeUi.Width(string.Format(T.Count, s.State.Traits.Count, DupeRules.MaxTraits), DupeUi.Head(13, DupeColors.Dim)) + 8f;
                W.Place((RectTransform)p.transform, countEnd, y - (tight ? 2f : 3f) - lineH + (lineH - DupePill.Height) / 2f, pw, DupePill.Height);
            }
            foreach (DupeTraitInfo t in s.State.Traits)
            {
                y += chosen.Next().BindTrait(t, x + 4f, y, w - 8f, 28f);
            }
            return EndSection(box, x, top, y, w, tight);
        }

        private float ChosenInterests(float x, float y, float w, bool tight)
        {
            IDupeSession s = ed.Session;
            float top = y;
            y = SectionHead(x, y, w, T.Interests, string.Format(T.Count, s.State.Interests.Count, DupeRules.MaxInterests), tight, out RectTransform box);
            foreach (DupeInterestInfo i in s.State.Interests)
            {
                y += chosen.Next().BindInterest(i, x + 4f, y, w - 8f, 28f);
            }
            return EndSection(box, x, top, y, w, tight);
        }
    }
}
