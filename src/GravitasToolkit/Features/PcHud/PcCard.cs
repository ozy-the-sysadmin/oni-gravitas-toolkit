using System;
using System.Collections.Generic;
using GravitasToolkit.Features.SteamDeck;
using OniKit.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Bottom-left, above the category row, while a building is in hand: the building card (mock "building card", final
    /// form with the picker inside). From top to bottom: the header (icon, name in the title font, category and size, a
    /// fold chevron), the one-line effect, what it Takes → Makes / Does · Around it, the materials (sort chips, a filter,
    /// the grid of materials in an inset, the chosen one first, out of stock greyed at the end), the stats of the chosen
    /// material (the ones that matter for this building lit), the look, and the build priority with rotate.
    /// When the full card would rise above the alerts it turns compact (title with the needs as one line, one row of
    /// materials, three columns of stats, look, priority and rotate on one line). Folded, only the header shows.
    /// The card drives the game's own build screen, which keeps running hidden: the material through its selectors, the
    /// look through its facade panel, the priority through its priority screen. Nothing is rebuilt per frame: the card
    /// polls those four times a second and redraws only the piece that changed.
    /// Replaces: the game's build screen (ProductInfoScreen) while the card is shown; it is given back otherwise.
    /// </summary>
    internal sealed partial class PcCard : PcPart
    {
        // Card geometry (design units, the mock's numbers).
        private const float X = PcLayout.Margin;
        private const float W = 680f;
        private const float Pad = 20f;
        private const float Inner = W - 2f * Pad;
        private const float GridW = 628f;
        private const float LabelW = 108f;
        private const float ContentX = Pad + LabelW + 12f;
        private const float ContentRight = W - Pad;
        private const float AboveBar = 10f;
        private const float BelowAlerts = 14f;
        private const float PollSeconds = 0.25f;
        private const float StockSeconds = 1f;

        /// <summary>Folded by the player: only the header shows (kept for the session).</summary>
        private static bool folded;

        private RectTransform holder;
        private RectTransform card;
        private BuildingDef shownDef;
        private PcCardData data;
        private bool compact;
        private float shownBottom = -1f;
        private float shownAlerts = -1f;
        private float nextPoll;
        private float nextStock;
        private Transform hiddenInfo;
        private Vector3 infoScale = Vector3.one;
        private bool infoWasShown;
        private Action<Component> hider;

        public override string Name => "Card";

        public override PcSurface Surface => PcSurface.Page;

        public override bool Stands => !PcLayout.StarmapOpen;

        private static ProductInfoScreen Info => PlanScreen.Instance != null ? PlanScreen.Instance.ProductInfoScreen : null;

        private bool Shown => card != null;

        public override void HideGameParts(Action<Component> hide)
        {
            hider = hide;
            if (Shown)
            {
                HideInfo();
            }
        }

        public override void Build(RectTransform root)
        {
            holder = root;
            shownDef = null;
            card = null;
        }

        public override void Tick()
        {
            BuildingDef def = PcHudLayer.DefInHand;
            if (def == null)
            {
                if (shownDef != null)
                {
                    Close();
                }
                return;
            }
            if (def != shownDef)
            {
                Open(def);
                return;
            }
            float now = Time.unscaledTime;
            if (now < nextPoll)
            {
                return;
            }
            nextPoll = now + PollSeconds;
            if (!Mathf.Approximately(Bottom, shownBottom) || !Mathf.Approximately(PcLayout.AlertsBottom, shownAlerts) || CandidatesChanged())
            {
                LoadMaterials();
                Compose();
                return;
            }
            PollMaterial();
            PollLook();
            PollPriority();
            if (now >= nextStock)
            {
                nextStock = now + StockSeconds;
                RefreshStock();
            }
        }

        public override void Forget()
        {
            PcLayout.AlertsShort = false;
            GiveBackInfo();
            ClosePopup();
            card = null;
            holder = null;
            shownDef = null;
            data = null;
            hider = null;
            hiddenInfo = null;
            ForgetMaterials();
        }

        private static float Bottom => PcLayout.LeftStackTop - AboveBar;

        private void Open(BuildingDef def)
        {
            shownDef = def;
            data = PcCardData.For(def);
            ingredient = 0;
            filter = string.Empty;
            LoadMaterials();
            Compose();
            HideInfo();
        }

        private void Close()
        {
            PcLayout.AlertsShort = false;
            ClosePopup();
            if (card != null)
            {
                UnityEngine.Object.Destroy(card.gameObject);
            }
            card = null;
            shownDef = null;
            data = null;
            ForgetMaterials();
            GiveBackInfo();
        }

        // ---- The game's build screen, hidden only while the card shows ----

        private void HideInfo()
        {
            ProductInfoScreen info = Info;
            Transform t = info != null ? info.transform.parent : null;
            if (t == null || hider == null)
            {
                return;
            }
            if (hiddenInfo != t)
            {
                // Another part may already hide the same piece: then it is not given back here.
                infoWasShown = t.localScale != Vector3.zero;
                infoScale = t.localScale;
            }
            hiddenInfo = t;
            hider(t);
        }

        private void GiveBackInfo()
        {
            if (hiddenInfo != null && infoWasShown)
            {
                hiddenInfo.localScale = infoScale;
            }
            hiddenInfo = null;
        }

        // ---- Layout ----

        /// <summary>
        /// Builds the card for the building in hand: the full card with the grid's rows following its content (one row up
        /// to six materials, two beyond, scrolling past twelve); one row if two do not fit under the alerts; the compact
        /// card if even that does not.
        /// </summary>
        private void Compose()
        {
            ClosePopup();
            shownBottom = Bottom;
            shownAlerts = PcLayout.AlertsBottom;
            float room = shownBottom - (shownAlerts + BelowAlerts);
            if (folded)
            {
                BuildCard(false, true, 0);
                return;
            }
            int rows = materials.Count > 6 ? 2 : 1;
            float h = BuildCard(false, false, rows);
            if (h > room && rows > 1)
            {
                h = BuildCard(false, false, 1);
            }
            if (h > room && !PcLayout.AlertsShort)
            {
                // The card never covers the alerts: they give up rows first (the card is composed again when they
                // have), and the card goes compact only if that is not enough.
                PcLayout.AlertsShort = true;
            }
            if (h > room)
            {
                BuildCard(true, false, 1);
            }
        }

        /// <summary>Draws the card in one form and returns its height.</summary>
        private float BuildCard(bool compactForm, bool foldedForm, int rows)
        {
            using PcTheme.Scope onPage = PcTheme.On(PcSurface.Page);
            if (card != null)
            {
                UnityEngine.Object.Destroy(card.gameObject);
            }
            ForgetDrawn();
            compact = compactForm;
            card = PcKit.Panel(holder, "BuildingCard", X, 0f, W, 100f, PcPanelKind.Solid);
            RectTransform band = PcKit.Band(card, W, 100f);
            float y = 16f;
            using (PcTheme.On(band != null ? PcSurface.Title : PcSurface.Page))
            {
                y = Header(y, foldedForm);
            }
            if (band != null)
            {
                y += 6f;
                band.sizeDelta = new Vector2(band.sizeDelta.x, y - PcKit.T.Edge);
            }
            if (!foldedForm)
            {
                if (!compact)
                {
                    y += 6f;
                    LocText effect = Text(card, "Effect", string.Empty, Pad, y, Inner, 24f, 16.5f, PcKit.T.T2);
                    PcKit.SetFitted(effect, data.Effect, Inner, 16.5f, 15f, 44f);
                    float effectH = Mathf.Max(24f, Mathf.Ceil(effect.GetPreferredValues(data.Effect, Inner, 0f).y));
                    effect.rectTransform.sizeDelta = new Vector2(Inner, effectH);
                    y += effectH;
                    y = Divider(y);
                    y = Facts(y);
                }
                y = Divider(y);
                y = MaterialSection(y, rows);
                y = Divider(y);
                y = Stats(y);
                y = Divider(y);
                if (compact)
                {
                    y = CompactFooter(y);
                }
                else
                {
                    y = LookRow(y);
                    y = Divider(y);
                    y = PriorityRow(y);
                }
            }
            float h = y + 16f;
            UiKit.Place(card, X, shownBottom - h, W, h);
            return h;
        }

        private float Divider(float y)
        {
            float gap = compact ? 5f : 6f;
            PcKit.Rule(card, "Divider", Pad, y + gap, Inner, 1f);
            return y + 2f * gap + 1f;
        }

        /// <summary>A section's label in the left column (small capitals).</summary>
        private void SectionLabel(Transform parent, string text, float y, float h)
        {
            LocText label = Text(parent, "Label", text, Pad, y, LabelW, h, 13f, PcKit.T.T3, true);
            label.characterSpacing = 6f;
        }

        // ---- Header and needs ----

        private float Header(float y, bool foldedForm)
        {
            PcTheme t = PcKit.T;
            bool strip = compact && !foldedForm;
            float h = strip ? 46f : compact ? 40f : 52f;
            float iconSize = compact ? 40f : 52f;
            PcKit.Icon(card, "Icon", shownDef.GetUISprite(), Pad, y + (h - iconSize) / 2f, iconSize, iconSize);
            float nameX = Pad + iconSize + 14f;
            float foldX = ContentRight - 32f;
            PcButton fold = Clickable(card, "Fold", foldX, y + (strip ? 0f : (h - 32f) / 2f), 32f, 32f, false, ToggleFold,
                folded ? PcCardText.Unfold : PcCardText.Fold);
            Image chevron = PcKit.Icon(fold.transform, "Chevron", PcGlyphs.Chevron, 10f, 10f, 12f, 12f, t.T2);
            if (folded)
            {
                chevron.rectTransform.localEulerAngles = new Vector3(0f, 0f, 180f);
            }
            float nameRight = foldX - 14f;
            if (strip)
            {
                Text(card, "Name", data.Name, nameX, y - 2f, nameRight - nameX, 28f, 24f, t.T0, false, TextAlignmentOptions.Left, true);
                stripBox = PcKit.Rect(card, "Strip", nameX, y + 27f, nameRight - nameX, 20f);
                DrawTakes();
            }
            else
            {
                // Name and category share a baseline (two fonts centred on one line do not), a little under the middle.
                float baseY = y + Mathf.Round(h * 0.18f);
                LocText category = Text(card, "Category", data.Category, nameX, baseY, nameRight - nameX, h, 15.5f, t.T3, false, TextAlignmentOptions.BaselineRight);
                float cw = PcKit.Width(category, data.Category);
                Text(card, "Name", data.Name, nameX, baseY, Mathf.Max(40f, nameRight - nameX - cw - 14f), h, compact ? 26f : 30f, t.T0, false,
                    TextAlignmentOptions.BaselineLeft, true);
            }
            return y + h;
        }

        private void ToggleFold()
        {
            folded = !folded;
            Compose();
        }

        /// <summary>Takes → Makes / Does · Around it, on the grid's thirds.</summary>
        private float Facts(float y)
        {
            float cw = (GridW - 12f) / 3f;
            string outs = data.Makes ? PcCardText.Makes : PcCardText.Does;
            float h = 18f + Mathf.Max(data.FactRows, Ingredients + data.Takes.Count) * 22f;
            takesBox = PcKit.Rect(card, "Takes", Pad, y, cw, h);
            DrawTakes();
            FactColumn(card, Pad + cw + 6f, y, cw, outs, data.Outs);
            FactColumn(card, Pad + 2f * (cw + 6f), y, cw, PcCardText.AroundIt, data.Around);
            return y + h;
        }

        /// <summary>The materials it is built from come first: drawn again when another one is picked.</summary>
        private void DrawTakes()
        {
            if (takesBox != null)
            {
                UiKit.DestroyChildren(takesBox);
                FactColumn(takesBox, 0f, 0f, takesBox.sizeDelta.x, PcCardText.Takes, Takes());
            }
            if (stripBox != null)
            {
                UiKit.DestroyChildren(stripBox);
                FactsStrip(stripBox.sizeDelta.x);
            }
        }

        private List<PcCardFact> Takes()
        {
            var takes = new List<PcCardFact>();
            for (int i = 0; i < Ingredients; i++)
            {
                Tag tag = Picked(i);
                Color tint = Color.white;
                Sprite icon = tag.IsValid ? DeckMaterialCard.Icon(tag, out tint) : null;
                string name = tag.IsValid ? tag.ProperNameStripLink() : (string)PcCardText.AnyMaterial;
                string value = PcCardData.Amount(tag, BuildMass(i));
                takes.Add(new PcCardFact { Key = name, Value = value, Icon = icon, Tint = tint, Tip = name + ", " + value });
            }
            takes.AddRange(data.Takes);
            return takes;
        }

        private void FactColumn(Transform parent, float x, float y, float w, string title, List<PcCardFact> facts)
        {
            PcTheme t = PcKit.T;
            Text(parent, "Head", title, x, y, w, 18f, 12.5f, t.T3, true);
            float ry = y + 18f;
            if (facts.Count == 0)
            {
                Text(parent, "None", "—", x, ry, w, 22f, 15f, t.T3);
                return;
            }
            float textX = facts.Exists(fact => fact.Icon != null) ? 26f : 0f;
            foreach (PcCardFact fact in facts)
            {
                RectTransform row = PcKit.Rect(parent, "Fact", x, ry, w, 22f);
                if (!string.IsNullOrEmpty(fact.Tip))
                {
                    UiKit.Image(row, Color.clear, null, true);
                    PcKit.Tip(row.gameObject, fact.Tip);
                }
                if (fact.Icon != null)
                {
                    PcKit.Icon(row, "Icon", fact.Icon, 1f, 2f, 18f, 18f, fact.Tint);
                }
                float valueW = 0f;
                if (fact.Value.Length > 0)
                {
                    LocText value = Text(row, "Value", fact.Value, textX, 0f, w - 10f - textX, 22f, 16f, Tone(fact.Tone), true, TextAlignmentOptions.Right);
                    valueW = Mathf.Min(PcKit.Width(value, fact.Value), w - 80f);
                }
                Text(row, "Key", fact.Key, textX, 0f, Mathf.Max(20f, w - 10f - textX - valueW - 6f), 22f, 15f, t.T2);
                ry += 22f;
            }
        }

        private static Color Tone(int tone)
        {
            PcTheme t = PcKit.T;
            return tone == 1 ? t.Pos : tone == 2 ? t.Att : t.T1;
        }

        /// <summary>The compact card's needs: one line under the name, takes → makes · around it.</summary>
        private void FactsStrip(float right)
        {
            bool first = true;
            float x = StripGroup(Takes(), 0f, 0f, right, ref first, null);
            x = StripGroup(data.Outs, x, 0f, right, ref first, "→");
            StripGroup(data.Around, x, 0f, right, ref first, "·");
        }

        private float StripGroup(List<PcCardFact> facts, float x, float y, float right, ref bool first, string separator)
        {
            PcTheme t = PcKit.T;
            if (facts.Count == 0)
            {
                return x;
            }
            if (!first && separator != null)
            {
                x = StripText(separator, x, y, right, t.T3, false) + 4f;
            }
            first = false;
            foreach (PcCardFact fact in facts)
            {
                if (x + 40f > right)
                {
                    return right;
                }
                if (fact.Icon != null)
                {
                    PcKit.Icon(stripBox, "Icon", fact.Icon, x, y + 1f, 15f, 15f, fact.Tint);
                    x += 19f;
                }
                bool named = fact.Value.Length == 0;
                x = StripText(named ? fact.Key : fact.Value, x, y, right, named ? t.T2 : Tone(fact.Tone), !named) + 10f;
            }
            return x;
        }

        private float StripText(string text, float x, float y, float right, Color colour, bool bold)
        {
            LocText label = Text(stripBox, "Strip", text, x, y, Mathf.Max(10f, right - x), 17f, 13.5f, colour, bold);
            float w = Mathf.Min(PcKit.Width(label, text), right - x);
            UiKit.Place((RectTransform)label.transform, x, y - 1.5f, w + 2f, 20f);
            return x + w;
        }

        // ---- Drawing helpers ----

        private static LocText Text(Transform parent, string name, string text, float x, float y, float w, float h, float size, Color colour,
            bool bold = false, TextAlignmentOptions align = TextAlignmentOptions.Left, bool title = false)
        {
            return PcKit.Label(parent, name, text, x, y, w, h, size, colour, bold, title, align);
        }

        /// <summary>A clickable area with the theme's hover and on looks: a plate (radius-s) or a chip.</summary>
        private static PcButton Clickable(Transform parent, string name, float x, float y, float w, float h, bool chip, System.Action click, string tip)
        {
            PcTheme t = PcKit.T;
            RectTransform rt = PcKit.Rect(parent, name, x, y, w, h);
            PcButton button = rt.gameObject.AddComponent<PcButton>();
            button.Back = UiKit.Image(rt, Color.clear, PcShapes.Fill(chip ? t.RadiusChip : t.RadiusS, 0f), true);
            button.Ring = UiKit.Image(UiKit.Fill(rt, "Ring"), Color.clear, PcShapes.Outline(chip ? t.RadiusChip : t.RadiusS, 0f, chip ? 1.5f : 2f));
            button.Clicked = click;
            if (!string.IsNullOrEmpty(tip))
            {
                PcKit.Tip(rt.gameObject, tip);
            }
            button.Refresh();
            return button;
        }
    }
}
