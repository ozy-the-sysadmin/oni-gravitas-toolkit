using System;
using System.Collections.Generic;
using System.Text;
using GravitasToolkit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using T = GravitasToolkit.Features.Blueprints.Ui.BlueprintsUiText;

namespace GravitasToolkit.Features.Blueprints.Ui
{
    /// <summary>
    /// The viewer's side bar: tabs Details, Steps, Materials, Place over one scrolling pane.
    /// The pane is rebuilt on change only (a click, a layer change); nothing runs between events.
    /// </summary>
    internal sealed class BpViewerSide
    {
        private const float TabsHeight = 26f;
        private const float Pad = 5f;
        private readonly BpViewer viewer;
        private readonly RectTransform panel;
        private readonly RectTransform tabs;
        private readonly List<UiButton> tabButtons = new List<UiButton>(4);
        private readonly List<Image> tabUnderlines = new List<Image>(4);
        private static readonly string[] TabIds = { "details", "steps", "mats", "place" };
        private UiScroll scroll;
        private RectTransform content;
        private float width;
        private bool built;

        public BpViewerSide(BpViewer viewer, RectTransform panel)
        {
            this.viewer = viewer;
            this.panel = panel;
            tabs = UiKit.Rect(panel, "Tabs");
            UiKit.Image(tabs, UiPalette.Toolbar);
            string[] labels = { T.TabDetails, T.TabSteps, T.TabMaterials, T.TabPlace };
            for (int i = 0; i < labels.Length; i++)
            {
                string id = TabIds[i];
                UiButton b = UiButton.Create(tabs, "Tab", labels[i], null, 0f, 0f, 50f, TabsHeight, () => viewer.SetTab(id), null, UiButtonKind.Blue, 12);
                b.Kind = UiButtonKind.Flat;
                b.FlatHover = Color.clear;
                b.OnColour = Color.clear;
                tabButtons.Add(b);
                tabUnderlines.Add(UiKit.Rule(b.transform, "Underline", 0f, TabsHeight - 3f, 50f, 3f, UiPalette.PinkActive));
            }
            RectTransform paneArea = UiKit.Rect(panel, "Pane");
            scroll = UiScroll.Create(paneArea, "Scroll");
            content = scroll.Content;
        }

        public void Layout(float height)
        {
            width = BpViewer.SideWidth;
            UiKit.Place(tabs, 1f, 0f, width - 1f, TabsHeight);
            float x = 0f;
            float tabW = (width - 1f) / 4f;
            for (int i = 0; i < tabButtons.Count; i++)
            {
                UiKit.Place((RectTransform)tabButtons[i].transform, x, 0f, tabW, TabsHeight);
                UiKit.Place(tabUnderlines[i].rectTransform, 2f, TabsHeight - 3f, tabW - 4f, 3f);
                x += tabW;
            }
            RectTransform pane = (RectTransform)scroll.Viewport.parent;
            UiKit.Place(pane, 1f, TabsHeight + 1f, width - 1f, Mathf.Max(20f, height - TabsHeight - 1f));
            if (!built)
            {
                Rebuild();
            }
            else
            {
                scroll.SetOffset(scroll.Offset);
            }
        }

        private float ContentWidth => width - 1f - 2f * Pad - 8f;

        public void Rebuild()
        {
            built = true;
            for (int i = 0; i < tabButtons.Count; i++)
            {
                bool on = viewer.Tab == TabIds[i];
                tabUnderlines[i].gameObject.SetActive(on);
                if (tabButtons[i].Label != null)
                {
                    tabButtons[i].Label.color = on ? UiPalette.Text : UiPalette.Dim;
                }
            }
            float keep = scroll.Offset;
            UiKit.DestroyChildren(content);
            float y = Pad;
            try
            {
                switch (viewer.Tab)
                {
                    case "steps":
                        y = Steps(y);
                        break;
                    case "mats":
                        y = MaterialsTab(y);
                        break;
                    case "place":
                        y = PlaceTab(y);
                        break;
                    default:
                        y = Details(y);
                        break;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.Ui.SideBar." + viewer.Tab, e);
            }
            scroll.ContentHeight = y + 10f;
            scroll.SetOffset(keep);
        }

        // ---- Small builders -------------------------------------------------------------------------------

        private float Text(string text, TextStyleSetting style, float y, float x = 0f, float w = -1f, bool wrap = true, Transform parent = null)
        {
            if (w < 0f)
            {
                w = ContentWidth - x;
            }
            LocText label = UiKit.Text(parent ?? content, "Text", text, style, TextAlignmentOptions.TopLeft, wrap);
            float h = wrap ? UiText.WrappedHeight(label, w) : 16f;
            UiKit.Place(label.rectTransform, Pad + x, y, w, h);
            return y + h;
        }

        private RectTransform Card(float y, Color back, Color border)
        {
            RectTransform card = UiKit.Rect(content, "Card");
            UiKit.Place(card, Pad, y, ContentWidth, 10f);
            UiKit.Panel(card, border);
            RectTransform inner = UiKit.Fill(card, "Inner", 1f, 1f, 1f, 1f);
            UiKit.Panel(inner, back);
            return card;
        }

        private static void SizeCard(RectTransform card, float height)
        {
            card.sizeDelta = new Vector2(card.sizeDelta.x, height);
        }

        /// <summary>A label/value row of a facts card: muted glyph and label, value right-aligned, optional small line.</summary>
        private float FactRow(RectTransform card, float cy, Sprite glyph, string label, string value, string sub, Color? valueColour = null,
            bool first = false, System.Action onClick = null, bool chevronOpen = false)
        {
            float w = ContentWidth;
            if (!first)
            {
                UiKit.Rule(card, "Rule", 7f, cy, w - 14f, 1f, BpColors.Rule);
            }
            float x = 7f;
            if (glyph != null)
            {
                Image g = UiKit.Icon(card, "Glyph", glyph, UiPalette.WithAlpha(Color.white, 0.55f), 7f, cy + 7f, 12f);
                g.preserveAspect = true;
                x = 25f;
            }
            LocText l = UiKit.Text(card, "Label", label, UiText.Body(11, UiPalette.Faint));
            float lw = Mathf.Min(90f, UiText.Width(l));
            UiKit.Place(l.rectTransform, x, cy + 4f, lw, 18f);
            if (onClick != null)
            {
                Image chevron = UiKit.Icon(card, "Chevron", chevronOpen ? UiGlyphs.ChevronDown : UiGlyphs.ChevronRight, BpColors.Muted, x + lw + 4f, cy + 9f, 8f);
                chevron.preserveAspect = true;
            }
            float vx = x + lw + (onClick != null ? 16f : 8f);
            LocText v = UiKit.Text(card, "Value", value, UiText.Body(12, valueColour ?? BpColors.Value), TextAlignmentOptions.TopRight, true);
            float vw = Mathf.Max(30f, w - vx - 7f);
            float vh = Mathf.Max(16f, UiText.WrappedHeight(v, vw));
            UiKit.Place(v.rectTransform, vx, cy + 4f, vw, vh);
            float h = vh + 8f;
            if (!string.IsNullOrEmpty(sub))
            {
                LocText s = UiKit.Text(card, "Sub", sub, UiText.Body(11, UiPalette.Faint), TextAlignmentOptions.TopRight, true);
                float sh = UiText.WrappedHeight(s, vw);
                UiKit.Place(s.rectTransform, vx, cy + 4f + vh, vw, sh);
                h += sh;
            }
            if (onClick != null)
            {
                RectTransform hit = UiKit.Rect(card, "Hit");
                UiKit.Place(hit, 0f, cy, w, h);
                UiButton b = hit.gameObject.AddComponent<UiButton>();
                b.Background = UiKit.Image(hit, Color.clear, null, true);
                b.Kind = UiButtonKind.Flat;
                b.FlatHover = BpColors.FaintHover;
                b.OnClick = onClick;
                b.Refresh();
            }
            return cy + h;
        }

        private float Bar(float y, string text, bool warn, Transform parent = null, float x = 0f, float w = -1f)
        {
            if (w < 0f)
            {
                w = ContentWidth;
            }
            RectTransform bar = UiKit.Rect(parent ?? content, "Bar");
            UiKit.Place(bar, (parent == null ? Pad : 0f) + x, y, w, 20f);
            UiKit.Panel(bar, warn ? BpColors.WarnBar : WindowColors.SectionHead);
            LocText t = UiKit.Text(bar, "Text", text, UiText.Head(12, warn ? BpColors.WarnBarText : UiPalette.Text));
            UiKit.Stretch(t.rectTransform, 7f, 0f, 7f, 0f);
            return y + 20f;
        }

        private static string MaterialName(string saved)
        {
            return BlueprintGame.MaterialDisplayName(saved) ?? BlueprintsText.UnknownMaterial;
        }

        // ---- Details ---------------------------------------------------------------------------------------

        private float Details(float y)
        {
            Blueprint bp = viewer.Blueprint;
            BlueprintAnalysis analysis = viewer.Analysis;
            if (viewer.SelectedCell.HasValue)
            {
                y = PartCard(y, viewer.SelectedCell.Value) + 10f;
            }
            // Name (path in its tooltip) and notes.
            LocText name = UiKit.Text(content, "Name", viewer.DisplayName, UiText.Head(17, UiPalette.Text), TextAlignmentOptions.TopLeft, true);
            float nh = UiText.WrappedHeight(name, ContentWidth - 4f);
            UiKit.Place(name.rectTransform, Pad + 2f, y + 2f, ContentWidth - 4f, nh);
            name.raycastTarget = true;
            if (viewer.Entry != null)
            {
                UiKit.Tip(name.gameObject, viewer.Entry.FullPath);
            }
            y += nh + 6f;
            if (!string.IsNullOrEmpty(bp.Notes))
            {
                y = Text(bp.Notes, UiText.Body(12, BpColors.TextMid), y, 2f, ContentWidth - 4f) + 9f;
            }

            // Facts card.
            RectTransform facts = Card(y, UiPalette.Well, BpColors.CardBorder);
            float cy = 1f;
            cy = FactRow(facts, cy, BpGlyphs.FactSize, T.FactSize, string.Format(T.SizeFormat, bp.Width, bp.Height), null, null, true);
            cy = FactRow(facts, cy, BpGlyphs.FactParts, T.FactParts, bp.Parts.Count.ToString(), null);
            if (!string.IsNullOrEmpty(bp.Creator))
            {
                cy = FactRow(facts, cy, BpGlyphs.FactWho, T.FactCreatedBy, bp.Creator, null);
            }
            string asteroid = !string.IsNullOrEmpty(bp.StartAsteroidId) ? BlueprintGame.AsteroidName(bp.StartAsteroidId) : null;
            if (string.IsNullOrEmpty(asteroid))
            {
                asteroid = bp.StartAsteroid;
            }
            if (!string.IsNullOrEmpty(asteroid))
            {
                cy = FactRow(facts, cy, BpGlyphs.FactAsteroid, T.FactAsteroid, asteroid, null);
            }
            if (bp.SavedCycle >= 0 || bp.SavedUtc.HasValue)
            {
                string cycle = bp.SavedCycle >= 0 ? string.Format(T.SavedCycleFormat, bp.SavedCycle) : string.Empty;
                string date = bp.SavedUtc.HasValue ? bp.SavedUtc.Value.ToLocalTime().ToString("d MMM yyyy") : null;
                cy = FactRow(facts, cy, BpGlyphs.FactWhen, T.FactSaved, cycle.Length > 0 ? cycle : date, cycle.Length > 0 ? date : null);
            }
            SizeCard(facts, cy + 1f);
            y += cy + 1f + 9f;

            // Needs & makes (nominal).
            y = FlowCard(y, analysis);

            if (viewer.Entry != null)
            {
                y = RevealRow(y);
            }

            // Parts the file held that could not be read.
            if (viewer.DroppedParts > 0)
            {
                y = Text(string.Format(T.DroppedPartsFormat, viewer.DroppedParts), UiText.Body(11, BpColors.WarnText), y, 2f, ContentWidth - 4f) + 8f;
            }

            // Can't build here yet.
            IReadOnlyList<AvailabilityLine> lines = analysis.Availability;
            if (lines.Count > 0)
            {
                y = Bar(y, T.CantBuildYet, true) + 4f;
                foreach (AvailabilityLine line in lines)
                {
                    Sprite icon = line.Kind == PartAvailability.Unresearched ? UiGlyphs.Lock : UiGlyphs.Question;
                    Image i = UiKit.Icon(content, "Icon", icon, line.Kind == PartAvailability.Unresearched ? UiPalette.WithAlpha(Color.white, 0.85f) : UiPalette.Warn, Pad + 4f, y + 3f, 12f);
                    i.preserveAspect = true;
                    y = Text(line.Text, UiText.Body(11, BpColors.WarnText), y + 1f, 20f, ContentWidth - 20f) + 4f;
                }
                y += 5f;
            }
            return y;
        }

        private float FlowCard(float y, BlueprintAnalysis analysis)
        {
            FlowSummary flows = analysis.Flows;
            bool power = flows.PowerUsedW > 0f || flows.PowerMadeW > 0f;
            HashSet<string> perUseElements = new HashSet<string>();
            foreach (PerUseRow row in flows.PerUse)
            {
                perUseElements.Add(row.InElement ?? string.Empty);
                perUseElements.Add(row.OutElement ?? string.Empty);
            }
            List<FlowRow> elements = new List<FlowRow>();
            foreach (FlowRow row in flows.Elements)
            {
                if (Mathf.Abs(row.KgPerSecond) > 1e-6f && !perUseElements.Contains(row.Element))
                {
                    elements.Add(row);
                }
            }
            elements.Sort((a, b) => a.KgPerSecond.CompareTo(b.KgPerSecond));
            if (!power && elements.Count == 0 && flows.PerUse.Count == 0 && flows.HeatKDTUPerSecond <= 0f)
            {
                return y;
            }
            RectTransform card = Card(y, UiPalette.Well, BpColors.CardBorder);
            float cy = 1f;
            LocText header = UiKit.Text(card, "Header", T.NeedsMakes, UiText.Head(11, UiPalette.Faint));
            UiKit.Place(header.rectTransform, 7f, cy + 3f, 120f, 16f);
            RectTransform nominal = UiKit.Rect(card, "Nominal");
            UiKit.Place(nominal, ContentWidth - 7f - 52f, cy + 3f, 52f, 15f);
            UiKit.Image(nominal, BpColors.Edge, UiGlyphs.Pill, true);
            RectTransform nominalInner = UiKit.Fill(nominal, "Inner", 1f, 1f, 1f, 1f);
            UiKit.Image(nominalInner, UiPalette.Well, UiGlyphs.Pill);
            LocText nominalText = UiKit.Text(nominal, "Text", T.Nominal, UiText.Body(10, UiPalette.Faint), TextAlignmentOptions.Center);
            UiKit.Stretch(nominalText.rectTransform);
            UiKit.Tip(nominal.gameObject, T.NominalTooltip);
            cy += 22f;
            if (power)
            {
                float net = flows.NetPowerW;
                if (flows.PowerMadeW > 0f)
                {
                    string value = (net >= 0f ? "+" : "−") + GameUtil.GetFormattedWattage(Mathf.Abs(net));
                    cy = FactRow(card, cy, null, T.FlowPower, value, string.Format(T.FlowPowerUsedMadeFormat, GameUtil.GetFormattedWattage(flows.PowerUsedW), GameUtil.GetFormattedWattage(flows.PowerMadeW)),
                        net >= 0f ? UiPalette.Positive : UiPalette.Negative, false, TogglePower, viewer.PowerOpen);
                }
                else
                {
                    cy = FactRow(card, cy, null, T.FlowPower, string.Format(T.FlowInFormat, GameUtil.GetFormattedWattage(flows.PowerUsedW)), null, null, false, TogglePower, viewer.PowerOpen);
                }
                if (viewer.PowerOpen)
                {
                    cy = Circuits(card, cy, analysis, flows);
                }
            }
            foreach (FlowRow row in elements)
            {
                string name = BlueprintGame.MaterialKindName(row.Element) ?? MaterialName(row.Element);
                cy = FactRow(card, cy, UiGlyphs.Dot, name, string.Format(row.KgPerSecond < 0f ? T.FlowInFormat : T.FlowOutFormat, GameUtil.GetFormattedMass(Mathf.Abs(row.KgPerSecond), GameUtil.TimeSlice.PerSecond)), null);
                TintLastGlyph(card, BlueprintDrawing.ElementColour(row.Element));
            }
            foreach (PerUseRow row in flows.PerUse)
            {
                string label = row.Count > 1 ? row.Name + " " + string.Format(T.CountFormat, row.Count) : row.Name;
                string sub = row.FormsLoop ? string.Format(T.FlowPerUseLoopFormat, GameUtil.GetFormattedMass(row.OutKg - row.InKg)) : T.FlowPerUse;
                cy = FactRow(card, cy, null, label, string.Format(T.FlowPerUseFormat, GameUtil.GetFormattedMass(row.InKg), GameUtil.GetFormattedMass(row.OutKg)), sub);
            }
            if (flows.HeatKDTUPerSecond > 0f)
            {
                cy = FactRow(card, cy, null, T.FlowHeat, string.Format(T.FlowHeatFormat, flows.HeatKDTUPerSecond), null);
            }
            if (flows.SkippedParts > 0)
            {
                UiKit.Rule(card, "Rule", 7f, cy, ContentWidth - 14f, 1f, BpColors.Rule);
                LocText skipped = UiKit.Text(card, "Skipped", string.Format(T.FlowSkippedFormat, flows.SkippedParts), UiText.Body(11, UiPalette.Faint), TextAlignmentOptions.TopLeft, true);
                float sh = UiText.WrappedHeight(skipped, ContentWidth - 14f);
                UiKit.Place(skipped.rectTransform, 7f, cy + 4f, ContentWidth - 14f, sh);
                cy += sh + 8f;
            }
            SizeCard(card, cy + 1f);
            return y + cy + 1f + 9f;
        }

        private static void TintLastGlyph(RectTransform card, Color colour)
        {
            for (int i = card.childCount - 1; i >= 0; i--)
            {
                Transform child = card.GetChild(i);
                if (child.name == "Glyph" && child.TryGetComponent(out Image image))
                {
                    image.color = colour;
                    UiKit.Place(image.rectTransform, 9f, image.rectTransform.anchoredPosition.y * -1f + 2f, 8f, 8f);
                    return;
                }
            }
        }

        private void TogglePower()
        {
            viewer.PowerOpen = !viewer.PowerOpen;
            Rebuild();
        }

        private float Circuits(RectTransform card, float cy, BlueprintAnalysis analysis, FlowSummary flows)
        {
            float x = 12f;
            float w = ContentWidth - x - 8f;
            float top = cy;
            int index = 0;
            foreach (Circuit circuit in flows.Circuits)
            {
                index++;
                string head = flows.Circuits.Count > 1 ? string.Format(T.CircuitFormat, index) : T.Circuit;
                string limit = !float.IsInfinity(circuit.WireLimitW) ? string.Format(T.WireMaxFormat, GameUtil.GetFormattedWattage(circuit.WireLimitW)) : string.Empty;
                cy = Line(card, cy, x, w, head, limit, BpColors.TextLight, UiPalette.Faint);
                Dictionary<string, KeyValuePair<int, int>> groups = new Dictionary<string, KeyValuePair<int, int>>();
                List<string> order = new List<string>();
                foreach (int member in circuit.Members)
                {
                    ResolvedPart r = analysis.Parts[member];
                    string key = r.Part.PrefabId;
                    if (!groups.TryGetValue(key, out KeyValuePair<int, int> g))
                    {
                        order.Add(key);
                        g = new KeyValuePair<int, int>(member, 0);
                    }
                    groups[key] = new KeyValuePair<int, int>(g.Key, g.Value + 1);
                }
                foreach (string key in order)
                {
                    KeyValuePair<int, int> g = groups[key];
                    ResolvedPart r = analysis.Parts[g.Key];
                    DefFacts facts = r.Def != null ? DefFacts.Of(r.Def) : null;
                    string label = g.Value > 1 ? r.DisplayName + " " + string.Format(T.CountFormat, g.Value) : r.DisplayName;
                    string value = string.Empty;
                    if (facts != null)
                    {
                        if (facts.GeneratorW > 0f)
                        {
                            value = "+" + GameUtil.GetFormattedWattage(facts.GeneratorW * g.Value);
                        }
                        else if (facts.BatteryJ > 0f)
                        {
                            value = GameUtil.GetFormattedJoules(facts.BatteryJ * g.Value);
                        }
                        else
                        {
                            value = GameUtil.GetFormattedWattage(facts.ConsumerW * g.Value) + (facts.Intermittent ? T.MovingOnly : string.Empty);
                        }
                    }
                    cy = Line(card, cy, x, w, label, value, BpColors.TextMid, UiPalette.Dim);
                }
                if (circuit.FromOutside)
                {
                    float need = circuit.NeedW;
                    cy = Line(card, cy, x, w, T.FromOutside, need > 0f ? GameUtil.GetFormattedWattage(need) : "—", BpColors.TextMid, UiPalette.Dim);
                }
                string load = string.Format(T.LoadFormat, GameUtil.GetFormattedWattage(circuit.LoadW), float.IsInfinity(circuit.WireLimitW) ? "—" : GameUtil.GetFormattedWattage(circuit.WireLimitW))
                    + (circuit.Overloaded ? T.Overload : string.Empty);
                cy = Line(card, cy, x, w, T.Load, load, BpColors.TextMid, circuit.Overloaded ? UiPalette.Negative : UiPalette.Dim);
                cy += 3f;
            }
            foreach (int loose in flows.Unwired)
            {
                cy = Line(card, cy, x, w, analysis.Parts[loose].DisplayName, T.NoWire, UiPalette.Faint, UiPalette.Faint);
            }
            UiKit.Rule(card, "CircuitEdge", 9f, top + 2f, 2f, Mathf.Max(0f, cy - top - 4f), BpColors.Edge);
            return cy + 4f;
        }

        private static float Line(RectTransform card, float cy, float x, float w, string left, string right, Color leftColour, Color rightColour)
        {
            LocText l = UiKit.Text(card, "L", left, UiText.Body(11, leftColour));
            LocText r = UiKit.Text(card, "R", right, UiText.Body(11, rightColour), TextAlignmentOptions.MidlineRight);
            float rw = Mathf.Min(w * 0.55f, UiText.Width(r));
            UiKit.Place(l.rectTransform, x, cy, w - rw - 4f, 16f);
            UiKit.Place(r.rectTransform, x + w - rw, cy, rw, 16f);
            return cy + 16f;
        }

        /// <summary>The clicked part's card: every part in the cell in the selected layers.</summary>
        private float PartCard(float y, Vector2I cell)
        {
            BlueprintAnalysis analysis = viewer.Analysis;
            Blueprint bp = viewer.Blueprint;
            List<int> parts = viewer.VisiblePartsAt(cell);
            RectTransform card = Card(y, UiPalette.Well, BpColors.SelCardBorder);
            RectTransform bar = UiKit.Rect(card, "Bar");
            UiKit.Place(bar, 1f, 1f, ContentWidth - 2f, 20f);
            UiKit.Image(bar, UiPalette.Selected);
            LocText head = UiKit.Text(bar, "Text", string.Format(T.PartCardCellFormat, cell.x, cell.y), UiText.Head(12, UiPalette.Text));
            UiKit.Stretch(head.rectTransform, 7f, 0f, 26f, 0f);
            UiButton clear = UiButton.Create(bar, "Clear", null, UiGlyphs.Close, ContentWidth - 2f - 22f, 2f, 18f, 16f, () => viewer.ClearSelectedPart(), T.Clear, UiButtonKind.Blue, 12);
            clear.Kind = UiButtonKind.Flat;
            clear.Refresh();
            float cy = 22f;
            float w = ContentWidth;
            foreach (int index in parts)
            {
                ResolvedPart r = analysis.Parts[index];
                if (cy > 22f)
                {
                    UiKit.Rule(card, "Rule", 1f, cy, w - 2f, 1f, BpColors.Rule);
                }
                Image swatch = UiKit.Icon(card, "Swatch", UiGlyphs.Rounded, BpColors.Layer[(int)r.Layer], 7f, cy + 8f, 8f);
                swatch.preserveAspect = false;
                LocText layer = UiKit.Text(card, "Layer", BpViewer.ShortName(r.Layer), UiText.Body(11, UiPalette.Faint), TextAlignmentOptions.MidlineRight);
                float lw = UiText.Width(layer);
                UiKit.Place(layer.rectTransform, w - 7f - lw, cy + 3f, lw, 18f);
                LocText name = UiKit.Text(card, "Name", r.DisplayName, UiText.Body(12, UiPalette.Text, true));
                UiKit.Place(name.rectTransform, 20f, cy + 3f, w - 20f - lw - 12f, 18f);
                cy += 23f;
                if (!r.MayShow || r.Availability == PartAvailability.ModMissing)
                {
                    cy = Note(card, cy, r.MayShow ? T.ModNotInstalled : T.ContentNotActive, UiPalette.Warn);
                    continue;
                }
                BlueprintPart part = r.Part;
                string[] materials = new string[part.Materials.Length];
                for (int k = 0; k < materials.Length; k++)
                {
                    materials[k] = MaterialName(part.Materials[k]);
                }
                cy = Small(card, cy, T.RowMaterial, string.Join(", ", materials));
                if (r.Def != null && r.Def.isUtility && r.Def.WidthInCells == 1 && r.Def.HeightInCells == 1)
                {
                    cy = Small(card, cy, T.RowJoins, Joins(part.Connections));
                }
                else if (r.Cells.Length > 1)
                {
                    int bw = r.Def != null ? r.Def.WidthInCells : part.Width;
                    int bh = r.Def != null ? r.Def.HeightInCells : part.Height;
                    cy = Small(card, cy, T.RowBase, string.Format(T.BaseFormat, part.X, part.Y, bw, bh));
                }
                if (part.Orientation != Orientation.Neutral)
                {
                    cy = Small(card, cy, T.RowTurned, Turned(part.Orientation));
                }
                string flow = FlowNote(viewer, index, cell, out string flowLabel);
                if (!string.IsNullOrEmpty(flow))
                {
                    cy = Small(card, cy, flowLabel, flow);
                }
                if (analysis.Flows.Unwired.Contains(index))
                {
                    cy = Note(card, cy, T.NoWireAtPort, UiPalette.Dim);
                }
                EdgePort port = PortAt(bp, cell, r.Layer);
                if (port != null)
                {
                    cy = Small(card, cy, T.RowEdge, string.IsNullOrEmpty(port.Label) ? T.OpenEnd : port.Label);
                }
                if (r.Availability == PartAvailability.Unresearched)
                {
                    cy = Note(card, cy, string.Format(BlueprintsText.NeedsResearchFormat, r.TechName), UiPalette.Warn);
                }
                else if (r.Availability == PartAvailability.NotBuildable)
                {
                    cy = Note(card, cy, BlueprintsText.NotBuildable, UiPalette.Warn);
                }
                if (part.Planned)
                {
                    cy = Note(card, cy, T.PlannedPart, UiPalette.Dim);
                }
                if (part.Settings != null && part.Settings.Count > 0)
                {
                    foreach (string line in SettingsConverters.DescribeAll(part.Settings))
                    {
                        cy = Note(card, cy, line, BpColors.OkNote);
                    }
                }
                cy += 3f;
            }
            string context = bp.ContextAt(cell.x, cell.y);
            if (context != null)
            {
                string element = BlueprintGame.MaterialDisplayName(context);
                if (element != null)
                {
                    cy = Note(card, cy + 2f, string.Format(T.HadContextFormat, element), UiPalette.Dim) + 3f;
                }
            }
            SizeCard(card, cy + 2f);
            return y + cy + 2f;
        }

        private float Small(RectTransform card, float cy, string label, string value)
        {
            float w = ContentWidth;
            LocText l = UiKit.Text(card, "Label", label, UiText.Body(11, UiPalette.Faint));
            UiKit.Place(l.rectTransform, 20f, cy, 56f, 16f);
            LocText v = UiKit.Text(card, "Value", value, UiText.Body(11, BpColors.Value), TextAlignmentOptions.TopRight, true);
            float vw = w - 20f - 60f - 7f;
            float vh = Mathf.Max(16f, UiText.WrappedHeight(v, vw));
            UiKit.Place(v.rectTransform, 80f, cy + 1f, vw, vh);
            return cy + vh + 1f;
        }

        private float Note(RectTransform card, float cy, string text, Color colour)
        {
            LocText t = UiKit.Text(card, "Note", text, UiText.Body(11, colour), TextAlignmentOptions.TopLeft, true);
            float w = ContentWidth - 20f - 7f;
            float h = UiText.WrappedHeight(t, w);
            UiKit.Place(t.rectTransform, 20f, cy + 1f, w, h);
            return cy + h + 2f;
        }

        private static string Joins(int mask)
        {
            List<string> parts = new List<string>(4);
            if ((mask & 1) != 0)
            {
                parts.Add(T.JoinLeft);
            }
            if ((mask & 2) != 0)
            {
                parts.Add(T.JoinRight);
            }
            if ((mask & 4) != 0)
            {
                parts.Add(T.JoinUp);
            }
            if ((mask & 8) != 0)
            {
                parts.Add(T.JoinDown);
            }
            return parts.Count == 0 ? T.JoinNone : string.Join(", ", parts.ToArray());
        }

        private static string Turned(Orientation orientation)
        {
            switch (orientation)
            {
                case Orientation.R90:
                    return T.TurnedR90;
                case Orientation.R180:
                    return T.TurnedR180;
                case Orientation.R270:
                    return T.TurnedR270;
                case Orientation.FlipH:
                    return T.TurnedFlipH;
                case Orientation.FlipV:
                    return T.TurnedFlipV;
                default:
                    return string.Empty;
            }
        }

        private static EdgePort PortAt(Blueprint bp, Vector2I cell, BlueprintLayer layer)
        {
            foreach (EdgePort port in bp.Ports)
            {
                if (port.X == cell.x && port.Y == cell.y && port.Layer == layer)
                {
                    return port;
                }
            }
            return null;
        }

        /// <summary>One short phrase about what flows through a part: a pipe's contents when saved, a
        /// wire's circuit load, a building's power.</summary>
        private static string FlowNote(BpViewer viewer, int index, Vector2I cell, out string label)
        {
            BlueprintAnalysis analysis = viewer.Analysis;
            ResolvedPart r = analysis.Parts[index];
            label = T.RowPower;
            if (r.Def == null)
            {
                return null;
            }
            if (BlueprintLayers.IsNetworked(r.Layer))
            {
                UtilityNetwork net = analysis.NetworkAt(r.Layer, cell.x, cell.y);
                if (net == null)
                {
                    return null;
                }
                if (r.Layer == BlueprintLayer.PowerWires)
                {
                    label = T.RowCircuit;
                    foreach (Circuit c in analysis.Flows.Circuits)
                    {
                        if (c.Network == net)
                        {
                            return string.Format(T.CircuitLoadFormat, GameUtil.GetFormattedWattage(c.LoadW), float.IsInfinity(c.WireLimitW) ? "—" : GameUtil.GetFormattedWattage(c.WireLimitW));
                        }
                    }
                    return null;
                }
                if (r.Layer == BlueprintLayer.Automation || net.Carried == null)
                {
                    return null;
                }
                label = T.RowContents;
                return net.Carried.Length == 0 ? T.EmptyWhenSaved : string.Format(T.CarriedFormat, MaterialName(net.Carried));
            }
            DefFacts facts = DefFacts.Of(r.Def);
            if (facts.GeneratorW > 0f)
            {
                return string.Format(T.MakesFormat, GameUtil.GetFormattedWattage(facts.GeneratorW));
            }
            if (facts.ConsumerW > 0f)
            {
                return GameUtil.GetFormattedWattage(facts.ConsumerW) + (facts.Intermittent ? T.WhileMoving : string.Empty);
            }
            return null;
        }

        /// <summary>The footer's one-line hover strip ("x 14, y 1  Wire · Copper Ore · 120 W of 1 kW  +1").</summary>
        public static string HoverLine(BpViewer viewer, Vector2I? cell)
        {
            Blueprint bp = viewer.Blueprint;
            if (!cell.HasValue)
            {
                return string.Format(T.HoverSizeFormat, bp.Width, bp.Height);
            }
            Vector2I c = cell.Value;
            StringBuilder text = new StringBuilder();
            text.Append(string.Format(T.HoverCellFormat, c.x, c.y));
            List<int> parts = viewer.VisiblePartsAt(c);
            if (parts.Count == 0)
            {
                return text.ToString();
            }
            ResolvedPart r = viewer.Analysis.Parts[parts[0]];
            text.Append("   ").Append(r.DisplayName);
            if ((r.Availability == PartAvailability.Ok || r.Availability == PartAvailability.Unresearched) && r.Part.Materials.Length > 0)
            {
                text.Append(" · ").Append(MaterialName(r.Part.Materials[0]));
            }
            string flow = FlowNote(viewer, parts[0], c, out string _);
            if (!string.IsNullOrEmpty(flow))
            {
                text.Append(" · ").Append(flow);
            }
            EdgePort port = PortAt(bp, c, r.Layer);
            if (port != null)
            {
                text.Append(" · ").Append(string.IsNullOrEmpty(port.Label) ? T.OpenEnd : port.Label);
            }
            if (parts.Count > 1)
            {
                text.Append("  ").Append(string.Format(T.HoverMoreFormat, parts.Count - 1));
            }
            return text.ToString();
        }

        /// <summary>Show in Explorer, with the reason under it when it failed.</summary>
        private float RevealRow(float y)
        {
            UiButton reveal = UiButton.Create(content, "Reveal", BlueprintLibrary.RevealLabel, UiGlyphs.External, 0f, y, 10f, 18f,
                () =>
                {
                    viewer.RevealError = BpLibraryOps.TryReveal(viewer.Entry);
                    Rebuild();
                }, viewer.Entry.FullPath, UiButtonKind.Blue, 11, true);
            reveal.Kind = UiButtonKind.Flat;
            reveal.FlatHover = Color.clear;
            reveal.Label.color = UiPalette.Dim;
            float rw = UiText.Width(reveal.Label) + 26f;
            UiKit.Place((RectTransform)reveal.transform, Pad + ContentWidth - rw, y, rw, 18f);
            UiKit.Place(reveal.IconImage.rectTransform, 4f, 3f, 12f, 12f);
            UiKit.Stretch(reveal.Label.rectTransform, 20f, 0f, 2f, 0f);
            reveal.Refresh();
            y += 18f + 9f;
            if (!string.IsNullOrEmpty(viewer.RevealError))
            {
                y = Text(viewer.RevealError, UiText.Body(11, BpColors.BadText), y - 5f, 2f, ContentWidth - 4f) + 8f;
            }
            return y;
        }

        // ---- Steps -------------------------------------------------------------------------------------------

        private float Steps(float y)
        {
            BlueprintAnalysis analysis = viewer.Analysis;
            string path = viewer.LibraryPath;
            if (!BpHost.StepTicks.TryGetValue(path, out HashSet<string> done))
            {
                done = new HashSet<string>();
                BpHost.StepTicks[path] = done;
            }
            int step = 0;
            foreach (BlueprintLayer layer in BlueprintLayers.BuildOrder)
            {
                // Group parts of the layer by building and first material.
                Dictionary<string, List<int>> groups = new Dictionary<string, List<int>>();
                List<string> order = new List<string>();
                foreach (ResolvedPart r in analysis.Parts)
                {
                    if (r.Layer != layer)
                    {
                        continue;
                    }
                    string key = r.Part.PrefabId + "|" + (r.Part.Materials.Length > 0 ? r.Part.Materials[0] : string.Empty);
                    if (!groups.TryGetValue(key, out List<int> list))
                    {
                        list = new List<int>();
                        groups[key] = list;
                        order.Add(key);
                    }
                    list.Add(r.Index);
                }
                if (order.Count == 0)
                {
                    continue;
                }
                step++;
                int ticked = 0;
                foreach (string key in order)
                {
                    if (done.Contains(key))
                    {
                        ticked++;
                    }
                }
                bool open = !viewer.AllSelected && BlueprintLayers.Contains(viewer.Selection, layer);
                RectTransform box = UiKit.Rect(content, "Step");
                UiKit.Place(box, Pad, y, ContentWidth, 26f);
                UiKit.Panel(box, BpColors.CardBorder);
                RectTransform boxInner = UiKit.Fill(box, "Inner", 1f, 1f, 1f, 1f);
                UiKit.Panel(boxInner, UiPalette.Well);
                RectTransform head = UiKit.Rect(box, "Head");
                UiKit.Place(head, 1f, 1f, ContentWidth - 2f, 24f);
                UiButton headButton = head.gameObject.AddComponent<UiButton>();
                headButton.Background = UiKit.Panel(head, WindowColors.SectionHead, true);
                headButton.Kind = UiButtonKind.Flat;
                headButton.FlatHover = BpColors.HeadHover;
                headButton.OnColour = WindowColors.SectionHead;
                BlueprintLayer captured = layer;
                headButton.OnClick = () => viewer.ToggleLayer(captured);
                UiKit.Icon(head, "Icon", BpIcons.Layer(layer), Color.white, 6f, 3f, 18f);
                LocText title = UiKit.Text(head, "Title", string.Format(T.StepHeaderFormat, step, BpViewer.ShortName(layer)), UiText.Head(14, UiPalette.Text));
                UiKit.Place(title.rectTransform, 30f, 0f, ContentWidth - 80f, 24f);
                LocText count = UiKit.Text(head, "Count", string.Format(T.StepCountFormat, ticked, order.Count),
                    UiText.Body(11, ticked == order.Count ? UiPalette.Ok : UiPalette.Dim), TextAlignmentOptions.MidlineRight);
                UiKit.Place(count.rectTransform, ContentWidth - 50f, 0f, 42f, 24f);
                headButton.Background.color = WindowColors.SectionHead;
                float by = 26f;
                if (open)
                {
                    foreach (string key in order)
                    {
                        by = StepItem(box, by, key, groups[key], done);
                    }
                    by += 2f;
                }
                box.sizeDelta = new Vector2(ContentWidth, by);
                y += by + 4f;
            }
            return y;
        }

        private float StepItem(RectTransform box, float by, string key, List<int> parts, HashSet<string> done)
        {
            ResolvedPart r = viewer.Analysis.Parts[parts[0]];
            bool ticked = done.Contains(key);
            RectTransform row = UiKit.Rect(box, "Item");
            UiKit.Place(row, 1f, by, ContentWidth - 2f, 22f);
            UiButton rowButton = row.gameObject.AddComponent<UiButton>();
            rowButton.Background = UiKit.Image(row, Color.clear, null, true);
            rowButton.Kind = UiButtonKind.Flat;
            rowButton.FlatHover = UiPalette.MenuBack;
            rowButton.OnColour = BpColors.RowSelected;
            rowButton.On = viewer.HighlightKey == key;
            rowButton.OnClick = () =>
            {
                if (viewer.HighlightKey == key)
                {
                    viewer.SetHighlight(null, null);
                }
                else
                {
                    viewer.SetHighlight(parts, key);
                }
                Rebuild();
            };
            UiKit.Rule(row, "Rule", 0f, 0f, ContentWidth - 2f, 1f, BpColors.RowRule);
            // Tick box (this session only).
            RectTransform tick = UiKit.Rect(row, "Tick");
            UiKit.Place(tick, 6f, 4f, 14f, 14f);
            UiButton tickButton = tick.gameObject.AddComponent<UiButton>();
            tickButton.Background = UiKit.Panel(tick, ticked ? UiPalette.Pink : BpColors.Muted, true);
            RectTransform tickInner = UiKit.Fill(tick, "Inner", 2f, 2f, 2f, 2f);
            UiKit.Panel(tickInner, ticked ? UiPalette.Pink : UiPalette.Well);
            if (ticked)
            {
                UiKit.Image(UiKit.Fill(tick, "Check", 1f, 1f, 1f, 1f), Color.white, UiGlyphs.Check);
            }
            tickButton.Kind = UiButtonKind.Flat;
            tickButton.FlatHover = ticked ? UiPalette.Pink : BpColors.Muted;
            tickButton.OnColour = ticked ? UiPalette.PinkActive : BpColors.Muted;
            tickButton.On = true;
            tickButton.OnClick = () =>
            {
                if (!done.Remove(key))
                {
                    done.Add(key);
                }
                Rebuild();
            };
            UiKit.Tip(tick.gameObject, T.StepTickTooltip);
            bool showIcon = r.MayShow && r.Availability != PartAvailability.ModMissing && r.Def != null && !r.Def.isUtility;
            Sprite icon = showIcon ? BpIcons.Building(r.Def, out Color _) : null;
            if (icon != null)
            {
                UiKit.Icon(row, "Icon", icon, Color.white, 25f, 2f, 18f);
            }
            else
            {
                Color swatch = r.Availability == PartAvailability.Ok && r.Def != null
                    ? (r.Def.isUtility ? BpColors.Layer[(int)r.Layer] : BlueprintDrawing.ElementColour(r.Part.Materials.Length > 0 ? r.Part.Materials[0] : null))
                    : BpColors.NoSwatch;
                UiKit.Icon(row, "Swatch", UiGlyphs.Rounded, swatch, 28f, 5f, 12f).preserveAspect = false;
            }
            string material = r.MayShow && r.Part.Materials.Length > 0 && r.Availability != PartAvailability.ModMissing ? "  " + MaterialName(r.Part.Materials[0]) : string.Empty;
            Color nameColour = r.CanPlace ? (ticked ? UiPalette.Dim : UiPalette.Text) : UiPalette.Faint;
            LocText name = UiKit.Text(row, "Name", r.DisplayName + material, UiText.Body(12, nameColour));
            if (ticked)
            {
                name.fontStyle = FontStyles.Strikethrough;
            }
            UiKit.Place(name.rectTransform, 48f, 0f, ContentWidth - 48f - 40f, 22f);
            LocText count = UiKit.Text(row, "Count", string.Format(T.CountFormat, parts.Count), UiText.Body(11, UiPalette.Dim), TextAlignmentOptions.MidlineRight);
            UiKit.Place(count.rectTransform, ContentWidth - 2f - 38f, 0f, 32f, 22f);
            tickButton.transform.SetAsLastSibling();
            rowButton.Refresh();
            return by + 22f;
        }

        // ---- Materials ----------------------------------------------------------------------------

        private byte Mask => viewer.AllSelected ? BlueprintLayers.All : viewer.Selection;

        /// <summary>The material a row is placed with: a manual swap, else the best-stocked (Most in stock), else the
        /// automatic substitute when the saved one cannot be used, else the saved one.</summary>
        private Tag Effective(MaterialRow row, BlueprintAnalysis analysis, out bool manual, out bool auto)
        {
            manual = false;
            auto = false;
            if (viewer.Materials.Swaps.TryGetValue(row.Saved, out Tag swap))
            {
                manual = true;
                return swap;
            }
            if (viewer.Materials.Mode == MaterialMode.MostInStock)
            {
                List<SubstituteOption> options = analysis.Substitutes(row);
                Tag best = row.Discovered ? row.Tag : Tag.Invalid;
                float stock = row.Discovered ? row.Stock : -1f;
                foreach (SubstituteOption option in options)
                {
                    if (option.Stock > stock)
                    {
                        best = option.Tag;
                        stock = option.Stock;
                    }
                }
                if (best.IsValid)
                {
                    auto = best != row.Tag;
                    return best;
                }
            }
            if (row.AutoSubstitute.IsValid)
            {
                auto = true;
                return row.AutoSubstitute;
            }
            return row.Tag;
        }

        private float MaterialsTab(float y)
        {
            BlueprintAnalysis analysis = viewer.Analysis;
            List<MaterialRow> rows = analysis.MaterialTotals(Mask);
            // As saved / Most in stock.
            bool saved = viewer.Materials.Mode == MaterialMode.AsSaved && viewer.Materials.Swaps.Count == 0;
            bool best = viewer.Materials.Mode == MaterialMode.MostInStock && viewer.Materials.Swaps.Count == 0;
            UiButton a = UiButton.Create(content, "AsSaved", T.AsSaved, null, Pad + 2f, y + 2f, 72f, 22f, () =>
            {
                viewer.Materials.Mode = MaterialMode.AsSaved;
                viewer.Materials.Swaps.Clear();
                viewer.ChooserOpen = null;
                Rebuild();
            }, T.AsSavedTooltip, UiButtonKind.Blue, 12);
            a.On = saved;
            UiButton b = UiButton.Create(content, "MostInStock", T.MostInStock, null, Pad + 2f + 72f, y + 2f, 92f, 22f, () =>
            {
                viewer.Materials.Mode = MaterialMode.MostInStock;
                viewer.Materials.Swaps.Clear();
                viewer.ChooserOpen = null;
                Rebuild();
            }, T.MostInStockTooltip, UiButtonKind.Blue, 12);
            b.On = best;
            y += 32f;
            if (rows.Count == 0)
            {
                return Text(T.MaterialsNone, UiText.Body(12, UiPalette.Faint), y, 2f) + 6f;
            }
            foreach (MaterialRow row in rows)
            {
                y = MaterialRowUi(y, row, analysis);
            }
            return y;
        }

        private float MaterialRowUi(float y, MaterialRow row, BlueprintAnalysis analysis)
        {
            Tag use = Effective(row, analysis, out bool manual, out bool auto);
            bool swapped = manual || (use.IsValid && use != row.Tag) || !row.Known;
            string savedName = row.DisplayName ?? T.Undiscovered;
            string useName = BlueprintGame.MaterialDisplayName(use.Name) ?? use.Name;
            float have = use.IsValid ? BlueprintGame.Stock(use) : 0f;
            bool open = viewer.ChooserOpen == row.Saved;
            RectTransform rt = UiKit.Rect(content, "Material");
            UiKit.Place(rt, Pad, y, ContentWidth, 28f);
            UiButton button = rt.gameObject.AddComponent<UiButton>();
            button.Background = UiKit.Image(rt, Color.clear, null, true);
            button.Kind = UiButtonKind.Flat;
            button.FlatHover = BpColors.RowMenuOpen;
            button.OnColour = BpColors.RowSelected;
            button.On = open;
            button.OnClick = () =>
            {
                viewer.ChooserOpen = open ? null : row.Saved;
                viewer.SetHighlight(open ? null : row.Parts, open ? null : "el:" + row.Saved);
                Rebuild();
            };
            UiKit.Rule(rt, "Rule", 0f, 0f, ContentWidth, 1f, BpColors.Rule);
            UiKit.Icon(rt, "Swatch", UiGlyphs.Rounded, BlueprintDrawing.ElementColour(swapped ? use.Name : row.Saved), 6f, 7.5f, 13f).preserveAspect = false;
            string label = swapped ? savedName + " → " + useName : savedName;
            LocText name = UiKit.Text(rt, "Name", label, UiText.Body(12, UiPalette.Text));
            LocText kg = UiKit.Text(rt, "Kg", GameUtil.GetFormattedMass(row.Kg), UiText.Body(11, UiPalette.Dim), TextAlignmentOptions.MidlineRight);
            float kw = UiText.Width(kg);
            float right = ContentWidth - 6f;
            if (manual)
            {
                UiButton revert = UiButton.Create(rt, "Revert", null, UiGlyphs.Close, right - 14f, 7f, 14f, 14f, () =>
                {
                    viewer.Materials.Swaps.Remove(row.Saved);
                    Rebuild();
                }, string.Format(T.RevertTooltipFormat, savedName), UiButtonKind.Blue, 12);
                revert.Kind = UiButtonKind.Flat;
                revert.Refresh();
            }
            else
            {
                UiKit.Icon(rt, "Swap", BpGlyphs.Swap, UiPalette.Faint, right - 14f, 7f, 14f);
            }
            right -= 20f;
            UiKit.Place(kg.rectTransform, right - kw, 0f, kw, 28f);
            right -= kw + 4f;
            bool shortOf = have < row.Kg;
            if (shortOf)
            {
                LocText warn = UiKit.Text(rt, "Short", "!", UiText.Body(12, UiPalette.Warn, true), TextAlignmentOptions.Center);
                UiKit.Place(warn.rectTransform, right - 10f, 0f, 10f, 28f);
                warn.raycastTarget = true;
                UiKit.Tip(warn.gameObject, string.Format(T.ShortTooltipFormat, GameUtil.GetFormattedMass(have)));
                right -= 14f;
            }
            UiKit.Place(name.rectTransform, 25f, 0f, Mathf.Max(20f, right - 25f), 28f);
            string tip = manual ? string.Format(T.SwapManualTooltipFormat, savedName)
                : auto || !row.Known ? string.Format(T.SwapAutoTooltipFormat, savedName, useName)
                : string.Format(T.SwapClickTooltipFormat, GameUtil.GetFormattedMass(have));
            UiKit.Tip(rt.gameObject, tip);
            button.Refresh();
            y += 28f;
            if (open)
            {
                y = Chooser(y, row, use, analysis);
            }
            return y;
        }

        private float Chooser(float y, MaterialRow row, Tag current, BlueprintAnalysis analysis)
        {
            List<SubstituteOption> options = analysis.Substitutes(row);
            RectTransform box = UiKit.Rect(content, "Chooser");
            float bx = Pad + 4f;
            float bw = ContentWidth - 8f;
            UiKit.Panel(box, BpColors.SelCardBorder, true);
            RectTransform inner = UiKit.Fill(box, "Inner", 1f, 1f, 1f, 1f);
            UiKit.Panel(inner, UiPalette.Well);
            float cy = 3f;
            if (row.MixedCategories)
            {
                LocText note = UiKit.Text(box, "Note", T.ChooserCommon, UiText.Body(10, UiPalette.Faint), TextAlignmentOptions.TopLeft, true);
                float nh = UiText.WrappedHeight(note, bw - 12f);
                UiKit.Place(note.rectTransform, 6f, cy, bw - 12f, nh);
                cy += nh + 2f;
            }
            if (row.Known && row.Discovered)
            {
                cy = Option(box, cy, bw, row, row.Tag, row.DisplayName, row.Stock, current == row.Tag, true);
            }
            foreach (SubstituteOption option in options)
            {
                cy = Option(box, cy, bw, row, option.Tag, option.DisplayName, option.Stock, current == option.Tag, false);
            }
            if (options.Count == 0 && !(row.Known && row.Discovered))
            {
                LocText none = UiKit.Text(box, "None", T.ChooserNone, UiText.Body(11, UiPalette.Faint), TextAlignmentOptions.TopLeft, true);
                UiKit.Place(none.rectTransform, 6f, cy, bw - 12f, 30f);
                cy += 30f;
            }
            cy += 3f;
            UiKit.Place(box, bx, y, bw, cy);
            return y + cy + 6f;
        }

        private float Option(RectTransform box, float cy, float bw, MaterialRow row, Tag tag, string name, float stock, bool current, bool isSaved)
        {
            RectTransform rt = UiKit.Rect(box, "Option");
            UiKit.Place(rt, 3f, cy, bw - 6f, 22f);
            UiButton b = rt.gameObject.AddComponent<UiButton>();
            b.Background = UiKit.Panel(rt, Color.clear, true);
            b.Kind = UiButtonKind.Flat;
            b.OnColour = BpColors.RowSelected;
            b.On = current;
            b.OnClick = () =>
            {
                if (isSaved)
                {
                    viewer.Materials.Swaps.Remove(row.Saved);
                }
                else
                {
                    viewer.Materials.Swaps[row.Saved] = tag;
                }
                viewer.ChooserOpen = null;
                viewer.SetHighlight(null, null);
                Rebuild();
            };
            UiKit.Icon(rt, "Swatch", UiGlyphs.Rounded, BlueprintDrawing.ElementColour(tag.Name), 5f, 4.5f, 13f).preserveAspect = false;
            LocText label = UiKit.Text(rt, "Name", name + (isSaved ? "  " + T.ChooserSaved : string.Empty), UiText.Body(12, UiPalette.Text));
            LocText amount = UiKit.Text(rt, "Stock", GameUtil.GetFormattedMass(stock), UiText.Body(11, stock < row.Kg ? UiPalette.Warn : UiPalette.Dim), TextAlignmentOptions.MidlineRight);
            float aw = UiText.Width(amount);
            UiKit.Place(amount.rectTransform, bw - 6f - 6f - aw, 0f, aw, 22f);
            UiKit.Place(label.rectTransform, 24f, 0f, bw - 6f - 30f - aw - 24f, 22f);
            b.Refresh();
            return cy + 22f;
        }

        // ---- Place ------------------------------------------------------------------------------

        private float PlaceTab(float y)
        {
            BlueprintAnalysis analysis = viewer.Analysis;
            y = PlaceOptions(analysis, y);
            y = MaterialsSummary(analysis, y);
            y = LeftOutWarning(analysis, y);
            y = LastPlacement(y);
            y = ClearOutlinesButton(y);
            return UndoButton(y);
        }

        /// <summary>The place error, if any, then the card of placement switches (Mirror greyed when it cannot mirror).</summary>
        private float PlaceOptions(BlueprintAnalysis analysis, float y)
        {
            BpPlaceOptions o = BpHost.PlaceOptions;
            MirrorReport mirror = analysis.MirrorCheck(Mask);
            if (!mirror.Feasible)
            {
                o.Mirror = false;
            }
            if (!string.IsNullOrEmpty(viewer.PlaceError))
            {
                y = Text(viewer.PlaceError, UiText.Body(11, BpColors.BadText), y, 2f, ContentWidth - 4f) + 6f;
            }
            RectTransform card = Card(y, UiPalette.Well, BpColors.CardBorder);
            float cy = 1f;
            cy = Switch(card, cy, T.ApplySettings, T.ApplySettingsTooltip, o.ApplySettings, v => o.ApplySettings = v, false, true);
            cy = Switch(card, cy, T.DigOpenSpace, T.DigOpenSpaceTooltip, o.DigOpenSpace, v => o.DigOpenSpace = v, false, false);
            cy = Switch(card, cy, T.OutlineOnly, T.OutlineOnlyTooltip, o.OutlineOnly, v => o.OutlineOnly = v, false, false);
            string mirrorTip = mirror.Feasible ? string.Format(T.MirrorTooltipFormat, RotateKey()) : string.Format(T.MirrorBlockedFormat, string.Join(", ", mirror.BlockingNames.ToArray()));
            cy = Switch(card, cy, T.Mirror, mirrorTip, o.Mirror, v => o.Mirror = v, !mirror.Feasible, false);
            cy = Switch(card, cy, T.KeepPlacing, T.KeepPlacingTooltip, o.KeepPlacing, v => o.KeepPlacing = v, false, false);
            SizeCard(card, cy + 1f);
            return y + cy + 1f + 8f;
        }

        /// <summary>One line: how many materials differ from the saved ones, and whether any is short; opens the Materials tab.</summary>
        private float MaterialsSummary(BlueprintAnalysis analysis, float y)
        {
            int swapped = 0;
            bool anyShort = false;
            foreach (MaterialRow row in analysis.MaterialTotals(Mask))
            {
                Tag use = Effective(row, analysis, out bool _, out bool _);
                if (use != row.Tag || !row.Known)
                {
                    swapped++;
                }
                if (BlueprintGame.Stock(use) < row.Kg)
                {
                    anyShort = true;
                }
            }
            string summary = (swapped > 0 ? string.Format(T.MaterialsSummarySwappedFormat, swapped) : T.MaterialsSummaryAsSaved) + (anyShort ? "  !" : string.Empty) + "  ›";
            UiButton mats = UiButton.Create(content, "MaterialsSummary", summary, null, Pad, y, ContentWidth, 22f, () => viewer.SetTab("mats"), T.MaterialsSummaryTooltip, UiButtonKind.Blue, 12, true);
            mats.Kind = UiButtonKind.Flat;
            mats.FlatHover = Color.clear;
            mats.Label.alignment = TextAlignmentOptions.MidlineLeft;
            mats.Label.color = UiPalette.Dim;
            mats.Refresh();
            return y + 26f;
        }

        /// <summary>The parts this colony cannot build, counted, with the reasons in the tooltip.</summary>
        private float LeftOutWarning(BlueprintAnalysis analysis, float y)
        {
            int bad = analysis.UnavailableCount(Mask);
            if (bad > 0)
            {
                List<string> lines = new List<string>();
                foreach (AvailabilityLine line in analysis.Availability)
                {
                    lines.Add(line.Text);
                }
                UiKit.Icon(content, "Warn", BpGlyphs.Warning, UiPalette.Warn, Pad + 3f, y + 2f, 11f);
                LocText warn = UiKit.Text(content, "LeftOut", string.Format(T.LeftOutFormat, bad), UiText.Body(11, BpColors.WarnText), TextAlignmentOptions.TopLeft, true);
                float wh = UiText.WrappedHeight(warn, ContentWidth - 20f);
                UiKit.Place(warn.rectTransform, Pad + 18f, y, ContentWidth - 20f, wh);
                warn.raycastTarget = true;
                UiKit.Tip(warn.gameObject, string.Join("\n", lines.ToArray()));
                y += wh + 8f;
            }
            return y;
        }

        /// <summary>
        /// The last placement's counts in one calm line, and its left-out parts with the reasons on demand (texts come
        /// from the plan's availability lines and never name unowned-DLC content).
        /// </summary>
        private float LastPlacement(float y)
        {
            PlacementResult last = BpHost.LastResult;
            if (last != null && string.Equals(BpHost.LastResultPath, viewer.LibraryPath, StringComparison.OrdinalIgnoreCase))
            {
                // One quiet line with the counts.
                string counts = BpHost.LastResultOutline ? T.LastPlacementOutline : string.Format(T.LastPlacementFormat, last.Placed);
                if (!BpHost.LastResultOutline && last.SkippedAlreadyThere > 0)
                {
                    counts += string.Format(T.LastPlacementSkippedFormat, last.SkippedAlreadyThere);
                }
                if (last.Blocked > 0)
                {
                    counts += string.Format(T.LastPlacementBlockedFormat, last.Blocked);
                }
                y = Text(counts, UiText.Body(11, UiPalette.Dim), y, 2f, ContentWidth - 4f) + 4f;
                int left = 0;
                foreach (PlacementReasonLine line in last.Reasons)
                {
                    left += line.Parts;
                }
                if (left > 0)
                {
                    UiButton why = UiButton.Create(content, "LastLeftOut", string.Format(T.LastPlacementLeftOutFormat, left) + (viewer.ReasonsOpen ? "  ▾" : "  ›"),
                        null, Pad, y, ContentWidth, 20f, () =>
                        {
                            viewer.ReasonsOpen = !viewer.ReasonsOpen;
                            Rebuild();
                        }, T.LeftOutDetails, UiButtonKind.Blue, 11, true);
                    why.Kind = UiButtonKind.Flat;
                    why.FlatHover = Color.clear;
                    why.Label.alignment = TextAlignmentOptions.MidlineLeft;
                    why.Label.color = BpColors.WarnText;
                    why.Refresh();
                    y += 22f;
                    if (viewer.ReasonsOpen)
                    {
                        foreach (PlacementReasonLine line in last.Reasons)
                        {
                            string text = string.IsNullOrEmpty(line.Text) ? line.Reason.ToString() : line.Text;
                            y = Text(text + "  " + string.Format(T.CountFormat, line.Parts), UiText.Body(11, BpColors.WarnText), y, 10f, ContentWidth - 10f) + 3f;
                        }
                        y += 4f;
                    }
                }
            }
            return y;
        }

        private float ClearOutlinesButton(float y)
        {
            int outlines = BlueprintPlacement.Placer != null ? BlueprintPlacement.OutlineCount : 0;
            if (outlines > 0)
            {
                UiButton clearOutlines = UiButton.Create(content, "ClearOutlines", string.Format(T.ClearOutlinesFormat, outlines), null, Pad, y, ContentWidth, 20f, () =>
                {
                    try
                    {
                        BlueprintPlacement.ClearOutlines();
                    }
                    catch (Exception e)
                    {
                        Log.WarnOnce("Blueprints.Ui.ClearOutlines", e);
                    }
                    Rebuild();
                }, T.ClearOutlinesTooltip, UiButtonKind.Blue, 12, true);
                clearOutlines.Kind = UiButtonKind.Flat;
                clearOutlines.FlatHover = Color.clear;
                clearOutlines.Label.alignment = TextAlignmentOptions.MidlineLeft;
                clearOutlines.Label.color = WindowColors.Link;
                clearOutlines.Refresh();
                y += 24f;
            }
            return y;
        }

        private float UndoButton(float y)
        {
            BlueprintPlacer placer = BlueprintPlacement.Placer;
            if (placer != null && placer.CanUndoLast && BpHost.LastPlacementWas(viewer.LibraryPath))
            {
                UiButton undo = UiButton.Create(content, "Undo", T.UndoLastPlacement, UiGlyphs.Undo, Pad, y, 170f, 20f, () =>
                {
                    BlueprintPlacement.Placer?.UndoLast();
                    Rebuild();
                }, null, UiButtonKind.Blue, 12, true);
                undo.Kind = UiButtonKind.Flat;
                undo.FlatHover = Color.clear;
                undo.Label.color = WindowColors.Link;
                undo.Refresh();
                y += 26f;
            }
            return y;
        }

        /// <summary>The game's rotate key, which mirrors while placing, as the player has bound it.</summary>
        private static string RotateKey()
        {
            try
            {
                string key = GameUtil.GetActionString(Action.RotateBuilding);
                return string.IsNullOrEmpty(key) ? "O" : key;
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.Ui.RotateKey", e);
                return "O";
            }
        }

        private float Switch(RectTransform card, float cy, string label, string tooltip, bool on, System.Action<bool> changed, bool disabled, bool first)
        {
            float w = ContentWidth;
            if (!first)
            {
                UiKit.Rule(card, "Rule", 7f, cy, w - 14f, 1f, BpColors.Rule);
            }
            RectTransform row = UiKit.Rect(card, "Row");
            UiKit.Place(row, 0f, cy, w, 28f);
            UiKit.Image(row, Color.clear, null, true);
            LocText text = UiKit.Text(row, "Label", label, UiText.Body(12, disabled ? UiPalette.Faint : UiPalette.Soft));
            UiKit.Place(text.rectTransform, 7f, 0f, w - 50f, 28f);
            UiSwitch sw = UiSwitch.Create(row, w - 7f - 28f, 6.5f);
            sw.Disabled = disabled;
            sw.On = on && !disabled;
            sw.Changed = changed;
            UiKit.Tip(row.gameObject, tooltip);
            return cy + 28f;
        }
    }
}
