using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using GravitasToolkit.Features.Blueprints;
using GravitasToolkit.Features.SteamDeck.Hud;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>
    /// With a building in hand, a card right of the Build tile: the building and its power, the material in hand and its
    /// stock, the values that matter for that kind of building (overheat with the headroom over the hottest cell under the
    /// ghost, melting point, heat capacity, conductivity as the building has it), each ranked among the materials the game
    /// offers for it, a second ingredient, a line's cost, and every material the game offers with its stock (touch picks one,
    /// L1 / R1 step through those in stock). Built again only when the building, a material, the priority or the offered
    /// materials change; the headroom, the cost and the stocks follow the ghost.
    /// </summary>
    internal static class DeckMaterialCard
    {
        private const float Width = 300f;
        private const float Pad = 10f;
        private const float ValueWidth = 92f;
        private const int Columns = 5;
        private const int MaxRows = 3;
        private const float CellHeight = 48f;
        private const float CellGap = 4f;
        private const float IconSize = 28f;
        private const float GridTop = 7f;
        private const float StripHeight = 32f;
        private const float StockSeconds = 1f;

        /// <summary>Buildings made to move heat, whose conductivity is best high even at the plain factor.</summary>
        private static readonly HashSet<string> HeatMovers = new HashSet<string>
        {
            "LiquidConditioner", "ThermalBlock", "LiquidHeater", "IceCooledFan", "MetalTile",
        };

        private static readonly Color BarTrack = UiPalette.Hex(0x3c4152);
        private static readonly Color BarFill = UiPalette.Hex(0x8f99bf);
        private static readonly Color Body = new Color32(30, 34, 45, 242);
        private static readonly Color FooterFill = new Color32(20, 22, 28, 242);
        private const string GreyHex = "aeb3c4";
        private const string RedSoftHex = "ff8a78";

        private static RectTransform card;
        private static LocText stockText;
        private static LocText headroomText;
        private static LocText costText;

        private static BuildingDef shownDef;
        private static Tag shownMaterial;
        private static Tag shownSecond;
        private static PrioritySetting shownPriority;
        private static bool shownLine;
        private static bool shownHeadroom;
        private static int shownCell = Grid.InvalidCell;
        private static Orientation shownOrientation;
        private static int shownLength = -1;
        private static float nextStock;

        private sealed class Entry
        {
            public Tag Tag;
            public Image Icon;
            public Color Tint;
            public LocText Amount;
            public bool Short;
        }

        private static readonly List<Entry> entries = new List<Entry>();
        private static int shownCandidates;

        public static void Tick()
        {
            if (!DeckHud.Shown || !DeckHud.BuildingInHand || DeckInput.Mode is WheelMode)
            {
                Hide();
                return;
            }
            try
            {
                Refresh();
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteamDeck.MaterialCard", e);
                Hide();
            }
        }

        private static void Hide()
        {
            if (card != null && card.gameObject.activeSelf)
            {
                card.gameObject.SetActive(false);
                shownDef = null;
            }
        }

        public static void Forget()
        {
            if (card != null)
            {
                UnityEngine.Object.Destroy(card.gameObject);
            }
            card = null;
            shownDef = null;
            entries.Clear();
        }

        /// <summary>The card is up (for tests).</summary>
        internal static bool Shown => card != null && card.gameObject.activeInHierarchy;

        /// <summary>The card's texts, top to bottom (for tests).</summary>
        internal static string Texts()
        {
            if (!Shown)
            {
                return string.Empty;
            }
            List<string> texts = new List<string>();
            foreach (LocText text in card.GetComponentsInChildren<LocText>())
            {
                if (!string.IsNullOrEmpty(text.text))
                {
                    texts.Add(text.text);
                }
            }
            return string.Join(" | ", texts.ToArray());
        }

        private static void Refresh()
        {
            ProductInfoScreen info = PlanScreen.Instance.ProductInfoScreen;
            MaterialSelectionPanel panel = info != null ? info.materialSelectionPanel : null;
            BuildingDef def = info != null ? info.currentDef : null;
            Recipe recipe = panel != null ? panel.activeRecipe : null;
            if (def == null || recipe == null || panel.materialSelectors.Count == 0)
            {
                Hide();
                return;
            }
            Tag material = panel.materialSelectors[0].CurrentSelectedElement;
            Tag second = recipe.Ingredients.Count > 1 && panel.materialSelectors.Count > 1 ? panel.materialSelectors[1].CurrentSelectedElement : Tag.Invalid;
            PrioritySetting priority = PlanScreen.Instance.GetBuildingPriority();
            InterfaceTool tool = PlayerController.Instance.ActiveTool;
            int cell = DeckPlacing.CursorCell();
            Orientation orientation = tool is BuildTool build ? build.GetBuildingOrientation : Orientation.Neutral;
            int length = tool is DragTool drag && drag.Dragging ? DeckPlacing.Length(drag, cell) : -1;
            float hottest = float.NaN;
            if (def.Overheatable && Grid.IsValidCell(cell) && DeckPlacing.TemperaturesUnder(def, cell, orientation, out _, out float high))
            {
                hottest = high;
            }
            bool line = length > 0;
            bool headroom = !float.IsNaN(hottest);
            if (card == null || shownDef != def || shownMaterial != material || shownSecond != second || shownPriority.priority_class != priority.priority_class || shownPriority.priority_value != priority.priority_value
                || shownLine != line || shownHeadroom != headroom)
            {
                shownDef = def;
                shownMaterial = material;
                shownSecond = second;
                shownPriority = priority;
                shownLine = line;
                shownHeadroom = headroom;
                Build(def, recipe, panel, material, second, priority, line, headroom);
                shownCell = Grid.InvalidCell;
            }
            card.gameObject.SetActive(true);
            if (cell == shownCell && orientation == shownOrientation && length == shownLength && Time.unscaledTime < nextStock)
            {
                return;
            }
            shownCell = cell;
            shownOrientation = orientation;
            shownLength = length;
            nextStock = Time.unscaledTime + StockSeconds;
            Follow(def, recipe, material, hottest, length);
        }

        // ---- The values ----

        private static float Overheat(BuildingDef def, Element element)
        {
            float value = def.OverheatTemperature;
            string id = Db.Get().BuildingAttributes.OverheatTemperature.Id;
            foreach (Klei.AI.AttributeModifier modifier in element.attributeModifiers)
            {
                if (modifier.AttributeId == id)
                {
                    value += modifier.Value;
                }
            }
            return value;
        }

        private static float Melting(Element element) => MaterialProperties.HasMeltingPoint(element) ? element.highTemp : float.NaN;

        private static float Conductivity(BuildingDef def, Element element) => element.thermalConductivity * def.ThermalConductivity;

        private enum Kind { Machine, Mover, Other }

        /// <summary>Tiles, pipes, wires and Drywall lead with conductivity; machines that overheat with their overheat.</summary>
        private static Kind KindOf(BuildingDef def)
        {
            if (def.IsTilePiece || def.isUtility || def.PrefabID == "ExteriorWall")
            {
                return Kind.Mover;
            }
            return def.Overheatable ? Kind.Machine : Kind.Other;
        }

        private enum Row { Overheat, Melting, HeatCapacity, Conductivity }

        private static Row[] RowsOf(BuildingDef def)
        {
            switch (KindOf(def))
            {
                case Kind.Machine: return new[] { Row.Overheat, Row.Melting, Row.HeatCapacity, Row.Conductivity };
                case Kind.Mover: return new[] { Row.Conductivity, Row.HeatCapacity, Row.Melting };
                default: return new[] { Row.Melting, Row.HeatCapacity, Row.Conductivity };
            }
        }

        private static float Value(Row row, BuildingDef def, Element element)
        {
            switch (row)
            {
                case Row.Overheat: return Overheat(def, element);
                case Row.Melting: return Melting(element);
                case Row.HeatCapacity: return element.specificHeatCapacity;
                default: return Conductivity(def, element);
            }
        }

        /// <summary>-1: lowest is best; 1: highest is best; 0: plain order, no bar.</summary>
        private static int Direction(Row row, BuildingDef def)
        {
            if (row != Row.Conductivity)
            {
                return 1;
            }
            if (def.ThermalConductivity > 1f || Mathf.Approximately(def.ThermalConductivity, 1f) && HeatMovers.Contains(def.PrefabID))
            {
                return 1;
            }
            return def.ThermalConductivity < 1f ? -1 : 0;
        }

        private static string Format(Row row, float value)
        {
            switch (row)
            {
                case Row.Overheat:
                case Row.Melting: return GameUtil.GetFormattedTemperature(value);
                case Row.HeatCapacity: return GameUtil.GetDisplaySHC(value).ToString("0.000");
                default: return MaterialProperties.FormatSmall(GameUtil.GetDisplayThermalConductivity(value));
            }
        }

        private static string Label(Row row)
        {
            switch (row)
            {
                case Row.Overheat: return DeckText.OVERHEAT;
                case Row.Melting: return DeckText.MELTING;
                case Row.HeatCapacity: return DeckText.HEAT_CAPACITY;
                default: return DeckText.CONDUCTIVITY;
            }
        }

        /// <summary>The elements among the materials the game offers, for the ranks.</summary>
        private static List<Element> Elements(List<Tag> candidates)
        {
            List<Element> elements = new List<Element>(candidates.Count);
            foreach (Tag tag in candidates)
            {
                Element element = ElementLoader.GetElement(tag);
                if (element != null)
                {
                    elements.Add(element);
                }
            }
            return elements;
        }

        /// <summary>The rank in words from the nearer end, and the bar's share (0 to 1); null with nothing to rank against.</summary>
        private static string Rank(Row row, BuildingDef def, Element element, List<Element> among, out float bar)
        {
            int direction = Direction(row, def);
            float value = Value(row, def, element);
            int n = 0, above = 0, below = 0;
            foreach (Element other in among)
            {
                float v = Value(row, def, other);
                if (float.IsNaN(v))
                {
                    continue;
                }
                n++;
                if (v > value)
                {
                    above++;
                }
                else if (v < value)
                {
                    below++;
                }
            }
            bar = 0f;
            if (n < 2)
            {
                return null;
            }
            bool lowFirst = direction < 0;
            int fromTop = 1 + (lowFirst ? below : above);
            int fromBottom = 1 + (lowFirst ? above : below);
            bar = Mathf.Max(0.06f, (n - fromTop) / (float)(n - 1));
            bool top = fromTop <= fromBottom;
            bool highWord = top != lowFirst;
            int place = top ? fromTop : fromBottom;
            if (place == 1)
            {
                return string.Format(highWord ? DeckText.RANK_HIGHEST : DeckText.RANK_LOWEST, n);
            }
            return string.Format(highWord ? DeckText.RANK_HIGH : DeckText.RANK_LOW, Ordinal(place), n);
        }

        private static string Ordinal(int k)
        {
            int tens = k % 100;
            LocString form = tens >= 11 && tens <= 13 ? DeckText.ORDINAL_TH
                : k % 10 == 1 ? DeckText.ORDINAL_ST : k % 10 == 2 ? DeckText.ORDINAL_ND : k % 10 == 3 ? DeckText.ORDINAL_RD : DeckText.ORDINAL_TH;
            return string.Format(form, k);
        }

        /// <summary>The building's factor: "1/20" when it is one over a whole number, else the number.</summary>
        private static string FactorText(float factor)
        {
            if (factor < 1f)
            {
                float over = 1f / factor;
                if (Mathf.Abs(over - Mathf.Round(over)) < 0.01f)
                {
                    return "1/" + Mathf.RoundToInt(over);
                }
            }
            return factor.ToString("0.##");
        }

        private static string PowerText(BuildingDef def)
        {
            Wire wire = def.BuildingComplete != null ? def.BuildingComplete.GetComponent<Wire>() : null;
            if (wire != null)
            {
                return string.Format(DeckText.WIRE_MAX, Watts(Wire.GetMaxWattageAsFloat(wire.MaxWattageRating)));
            }
            if (def.GeneratorWattageRating > 0f)
            {
                return string.Format(DeckText.MAKES_POWER, Watts(def.GeneratorWattageRating));
            }
            return def.EnergyConsumptionWhenActive > 0f ? string.Format(DeckText.USES_POWER, Watts(def.EnergyConsumptionWhenActive)) : null;
        }

        private static string Watts(float watts)
        {
            return GameUtil.GetFormattedWattage(watts, watts >= 1000f ? GameUtil.WattageFormatterUnit.Kilowatts : GameUtil.WattageFormatterUnit.Watts);
        }

        /// <summary>An ingredient's category in words ("Raw Mineral"; "A&amp;B" reads "A or B").</summary>
        private static string CategoryName(Tag ingredient)
        {
            string name = null;
            foreach (Tag tag in MaterialSelectionPanel.GetSplitMaterialCategoryTags(ingredient))
            {
                string part = tag.ProperNameStripLink();
                name = name == null ? part : string.Format(DeckText.OR, name, part);
            }
            return name ?? string.Empty;
        }

        private static Sprite Icon(Tag tag, out Color tint)
        {
            Element element = ElementLoader.GetElement(tag);
            GameObject prefab = element == null ? Assets.TryGetPrefab(tag) : null;
            Tuple<Sprite, Color> sprite = element != null ? Def.GetUISprite(element) : prefab != null ? Def.GetUISprite(prefab) : null;
            tint = sprite != null ? sprite.second : Color.white;
            return sprite != null ? sprite.first : null;
        }

        // ---- Drawing ----

        private static void Build(BuildingDef def, Recipe recipe, MaterialSelectionPanel panel, Tag material, Tag second, PrioritySetting priority,
            bool line, bool headroom)
        {
            if (card != null)
            {
                UnityEngine.Object.Destroy(card.gameObject);
            }
            card = DeckLook.BoxBottom(DeckHud.Root, "GravitasToolkitDeckCard", 108f, 36f, Width, 100f);
            card.SetSiblingIndex(1);
            Image body = DeckLook.Plate(UiKit.Rect(card, "Body"), Body);
            Element element = ElementLoader.GetElement(material);
            MaterialSelector selector = panel.materialSelectors[0];
            List<Tag> candidates = DeckPlacing.Candidates(selector);
            shownCandidates = candidates.Count;
            float y = 6f;

            // The building, its power and its priority when not 5.
            Image buildingIcon = UiKit.Image(DeckLook.Box(card, "BuildingIcon", Pad, y + 2f, 16f, 16f), Color.white, def.GetUISprite("ui", false));
            buildingIcon.preserveAspect = true;
            string power = PowerText(def);
            string head = UiText.Plain(def.Name) + (power != null ? " <color=#c8ccd8>· " + power + "</color>" : string.Empty);
            LocText headText = DeckLook.Text(DeckLook.Box(card, "Header", Pad + 22f, y, Width - 2 * Pad - 22f, 20f), head, false, 13, DeckLook.Grey);
            headText.richText = true;
            headText.textWrappingMode = TextWrappingModes.NoWrap;
            string tag = DeckPlacing.PriorityTag(priority);
            if (tag.Length > 0)
            {
                float x = Pad + 22f + headText.GetPreferredValues(head).x + 4f;
                RectTransform pill = DeckLook.Box(card, "Priority", Mathf.Min(x, Width - Pad - 30f), y + 2f, 30f, 16f);
                DeckLook.Plate(pill, DeckLook.Magenta);
                DeckLook.Text(UiKit.Fill(pill, "Text"), priority.priority_class == PriorityScreen.PriorityClass.topPriority ? "P!!" : "P" + priority.priority_value,
                    false, 12, Color.white, true, TextAlignmentOptions.Center);
            }
            y += 22f;

            // The material and its stock; with none chosen (none in stock), what the building takes.
            float nameX = Pad;
            if (material.IsValid)
            {
                Image icon = UiKit.Image(DeckLook.Box(card, "MaterialIcon", Pad, y + 2f, 26f, 26f), Color.white, Icon(material, out Color tint));
                icon.color = tint;
                icon.preserveAspect = true;
                nameX += 34f;
            }
            string named = material.IsValid ? material.ProperNameStripLink() : CategoryName(recipe.Ingredients[0].tag);
            LocText name = DeckLook.Text(DeckLook.Box(card, "Material", nameX, y, Width - Pad - 92f - nameX, 30f), named, true, 17, Color.white, true);
            name.overflowMode = TextOverflowModes.Ellipsis;
            name.textWrappingMode = TextWrappingModes.NoWrap;
            stockText = DeckLook.Text(DeckLook.BoxRight(card, "Stock", Pad, y, 90f, 30f), string.Empty, false, 14, DeckLook.Grey3, false, TextAlignmentOptions.Right);
            y += 32f;

            // The values, ranked.
            headroomText = null;
            if (element != null)
            {
                List<Element> among = Elements(candidates);
                foreach (Row row in RowsOf(def))
                {
                    if (row == Row.Overheat && !def.Overheatable)
                    {
                        continue;
                    }
                    float value = Value(row, def, element);
                    if (float.IsNaN(value))
                    {
                        continue;
                    }
                    y += ValueRow(row, def, element, among, value, y, headroom);
                }
            }

            // The first ingredient's materials, right under its values.
            y += 4f;
            y += Footer(selector, recipe.Ingredients[0].amount, material, candidates, y);
            bool below = false;

            // A second ingredient (a turbine's gaskets): its amount and stock, red when short.
            if (second.IsValid && recipe.Ingredients.Count > 1)
            {
                y += 3f;
                below = true;
                float need = recipe.Ingredients[1].amount;
                bool shortOf = BlueprintGame.Stock(second) < need;
                Color colour = shortOf ? DeckLook.Red : Color.white;
                Image secondIcon = UiKit.Image(DeckLook.Box(card, "SecondIcon", Pad, y + 3f, 22f, 22f), Color.white, Icon(second, out Color secondTint));
                secondIcon.color = secondTint;
                secondIcon.preserveAspect = true;
                string amount = "<size=13><color=#" + (shortOf ? RedSoftHex : GreyHex) + ">" + string.Format(DeckText.TIMES, GameUtil.GetFormattedByTag(second, need, false)) + "</color></size>";
                LocText secondText = DeckLook.Text(DeckLook.Box(card, "Second", Pad + 30f, y, 170f, 28f), second.ProperNameStripLink() + "  " + amount, false, 15, colour, true);
                secondText.richText = true;
                secondText.overflowMode = TextOverflowModes.Ellipsis;
                DeckLook.Text(DeckLook.BoxRight(card, "SecondStock", Pad, y, 80f, 28f), GameUtil.GetFormattedByTag(second, BlueprintGame.Stock(second)), false, 14,
                    shortOf ? DeckLook.Red : DeckLook.Grey3, false, TextAlignmentOptions.Right);
                y += 28f;
            }

            // A line's cost.
            costText = null;
            if (line)
            {
                if (below)
                {
                    Rule(y);
                }
                y += 3f;
                below = true;
                costText = DeckLook.Text(DeckLook.Box(card, "Cost", Pad, y, Width - 2 * Pad, 22f), string.Empty, false, 15, Color.white, true);
                costText.richText = true;
                costText.textWrappingMode = TextWrappingModes.NoWrap;
                y += 24f;
            }
            if (below)
            {
                y += 4f;
            }

            RectTransform bodyRect = (RectTransform)body.transform;
            UiKit.Stretch(bodyRect);
            card.sizeDelta = new Vector2(Width, y);
            foreach (Graphic graphic in card.GetComponentsInChildren<Graphic>(true))
            {
                graphic.raycastTarget = graphic.GetComponent<Button>() != null;
            }
        }

        /// <summary>One value with its bar, its label and its rank; returns the row's height.</summary>
        private static float ValueRow(Row row, BuildingDef def, Element element, List<Element> among, float value, float y, bool headroom)
        {
            bool withHeadroom = row == Row.Overheat && headroom;
            bool factor = row == Row.Conductivity && !Mathf.Approximately(def.ThermalConductivity, 1f);
            string rank = Rank(row, def, element, among, out float share);
            float height = withHeadroom ? 44f : factor ? 48f : rank != null ? 36f : 26f;
            DeckLook.Text(DeckLook.Box(card, "Value", Pad, y, ValueWidth, 18f), Format(row, value), false, 16, Color.white, true, TextAlignmentOptions.Right);
            float barY = y + 21f;
            if (withHeadroom)
            {
                headroomText = DeckLook.Text(DeckLook.Box(card, "Headroom", Pad - 20f, y + 18f, ValueWidth + 20f, 14f), string.Empty, false, 12, DeckLook.Soft, true,
                    TextAlignmentOptions.Right);
                barY = y + 34f;
            }
            if (rank != null && Direction(row, def) != 0)
            {
                RectTransform track = DeckLook.Box(card, "Bar", Pad, barY, ValueWidth, 5f);
                DeckLook.Plate(track, BarTrack);
                RectTransform fill = DeckLook.Box(track, "Fill", 0f, 0f, Mathf.Max(5f, ValueWidth * share), 5f);
                DeckLook.Plate(fill, BarFill);
            }
            float x = Pad + ValueWidth + 10f;
            float w = Width - Pad - x;
            DeckLook.Text(DeckLook.Box(card, "Label", x, y, w, 16f), Label(row), false, 14, DeckLook.Grey3);
            float rankY = y + 18f;
            if (factor)
            {
                string raw = MaterialProperties.FormatSmall(GameUtil.GetDisplayThermalConductivity(element.thermalConductivity));
                DeckLook.Text(DeckLook.Box(card, "Factor", x, y + 17f, w, 15f), string.Format(DeckText.FACTOR, raw, FactorText(def.ThermalConductivity)), false, 13,
                    DeckLook.Grey);
                rankY = y + 32f;
            }
            if (rank != null)
            {
                LocText words = DeckLook.Text(DeckLook.Box(card, "Rank", x, rankY, w, 14f), rank, false, 12, DeckLook.Grey4);
                words.textWrappingMode = TextWrappingModes.NoWrap;
            }
            return height;
        }

        private static void Rule(float y)
        {
            UiKit.Image(DeckLook.Box(card, "Rule", Pad, y, Width - 2 * Pad, 1f), DeckLook.Divider);
        }

        /// <summary>
        /// Every material the game offers for the first ingredient, as the game's selector shows them: icon and stock, the
        /// one in hand lit, the ones short of the amount greyed; a touch picks one. At most three rows show, scrolled to the
        /// one in hand. Under them L1 and the previous material, the next one and R1. Returns the footer's height.
        /// </summary>
        private static float Footer(MaterialSelector selector, float need, Tag material, List<Tag> candidates, float top)
        {
            entries.Clear();
            int rows = (candidates.Count + Columns - 1) / Columns;
            int shownRows = Mathf.Min(rows, MaxRows);
            float gridHeight = shownRows * (CellHeight + CellGap);
            float height = GridTop + gridHeight + StripHeight;
            RectTransform footer = DeckLook.Box(card, "Footer", 0f, top, Width, height);
            DeckLook.Plate(footer, FooterFill);
            UiKit.Image(DeckLook.Box(footer, "Rule", 0f, 0f, Width, 1f), new Color(1f, 1f, 1f, 0.1f));

            int index = candidates.IndexOf(material);
            int firstRow = rows <= MaxRows ? 0 : Mathf.Clamp((Mathf.Max(index, 0) / Columns) - 1, 0, rows - MaxRows);
            float cellWidth = (Width - 2f * Pad - (Columns - 1) * CellGap) / Columns;
            for (int i = firstRow * Columns; i < Mathf.Min(candidates.Count, (firstRow + shownRows) * Columns); i++)
            {
                int row = i / Columns - firstRow;
                int column = i % Columns;
                Cell(footer, selector, candidates[i], i == index, need, Pad + column * (cellWidth + CellGap), GridTop + row * (CellHeight + CellGap), cellWidth);
            }
            if (rows > MaxRows)
            {
                RectTransform track = DeckLook.Box(footer, "Scroll", Width - 6f, GridTop, 3f, gridHeight - CellGap);
                DeckLook.Plate(track, BarTrack);
                float share = MaxRows / (float)rows;
                DeckLook.Plate(DeckLook.Box(track, "Thumb", 0f, (gridHeight - CellGap) * firstRow / rows, 3f, (gridHeight - CellGap) * share), BarFill);
            }

            float strip = GridTop + gridHeight + StripHeight / 2f - 2f;
            DeckLook.Badge(footer, global::Action.ZoomOut, 8f + 12f, strip, true);
            DeckLook.Badge(footer, global::Action.ZoomIn, Width - 8f - 12f, strip, true);
            List<Tag> stocked = DeckPlacing.Materials(selector);
            if (stocked.Count >= 2)
            {
                // The material in hand may lack the stock to be chosen: L1 then goes to the last, R1 to the first.
                int at = stocked.IndexOf(material);
                Tag previous = stocked[at < 0 ? stocked.Count - 1 : (at - 1 + stocked.Count) % stocked.Count];
                Tag next = stocked[at < 0 ? 0 : (at + 1) % stocked.Count];
                float left = 8f + 28f;
                float right = Width - 8f - 28f;
                float half = (right - left - 8f) / 2f;
                Neighbour(footer, previous, left, half, strip, false);
                Neighbour(footer, next, right - half, half, strip, true);
            }
            return height;
        }

        private static void Cell(RectTransform footer, MaterialSelector selector, Tag tag, bool inHand, float need, float x, float y, float w)
        {
            RectTransform rt = DeckLook.Box(footer, "Cell", x, y, w, CellHeight);
            Image plate = DeckLook.Plate(rt, inHand ? DeckLook.Magenta : DeckLook.Focus);
            Entry entry = new Entry { Tag = tag, Short = BlueprintGame.Stock(tag) < need };
            entry.Icon = UiKit.Image(DeckLook.Box(rt, "Icon", (w - IconSize) / 2f, 3f, IconSize, IconSize), Color.white, Icon(tag, out entry.Tint));
            entry.Icon.preserveAspect = true;
            entry.Amount = DeckLook.Text(DeckLook.Box(rt, "Amount", 1f, IconSize + 3f, w - 2f, 16f), string.Empty, false, 12, Color.white, false, TextAlignmentOptions.Center);
            entry.Amount.textWrappingMode = TextWrappingModes.NoWrap;
            Paint(entry, BlueprintGame.Stock(tag));
            entries.Add(entry);
            if (inHand)
            {
                return;
            }
            Button button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = plate;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() =>
            {
                try
                {
                    DeckPlacing.Choose(selector, tag);
                }
                catch (Exception e)
                {
                    Log.WarnOnce("SteamDeck.MaterialCardTouch", e);
                }
            });
        }

        /// <summary>An entry's stock, greyed like the game's selector when short of the amount the building takes.</summary>
        private static void Paint(Entry entry, float stock)
        {
            UiKit.SetText(entry.Amount, ElementLoader.GetElement(entry.Tag) != null
                ? GameUtil.GetFormattedMass(stock, GameUtil.TimeSlice.None, stock >= 1000f ? GameUtil.MetricMassFormat.Tonne : GameUtil.MetricMassFormat.Kilogram, true,
                    stock >= 1000f && stock < 10000f ? "0.#" : "0")
                : GameUtil.GetFormattedByTag(entry.Tag, stock));
            entry.Amount.color = entry.Short ? DeckLook.Red : DeckLook.Grey3;
            entry.Icon.color = entry.Short ? new Color(entry.Tint.r * 0.5f, entry.Tint.g * 0.5f, entry.Tint.b * 0.5f, 0.45f) : entry.Tint;
        }

        private static void Neighbour(RectTransform footer, Tag tag, float x, float w, float cy, bool right)
        {
            Image swatch = UiKit.Image(DeckLook.Box(footer, "Swatch", right ? x + w - 18f : x, cy - 9f, 18f, 18f), Color.white, Icon(tag, out Color tint));
            swatch.color = new Color(tint.r, tint.g, tint.b, 0.8f);
            swatch.preserveAspect = true;
            LocText name = DeckLook.Text(DeckLook.Box(footer, "Name", right ? x : x + 22f, cy - 10f, w - 22f, 20f), tag.ProperNameStripLink(), false, 12, DeckLook.Grey, false,
                right ? TextAlignmentOptions.Right : TextAlignmentOptions.Left);
            name.overflowMode = TextOverflowModes.Ellipsis;
            name.textWrappingMode = TextWrappingModes.NoWrap;
        }

        /// <summary>
        /// The overview's stocks follow; a material discovered, or one crossing the amount the building takes, rebuilds the
        /// card (true).
        /// </summary>
        private static bool CandidatesChanged(float need)
        {
            MaterialSelector selector = DeckPlacing.Selector();
            int count = 0;
            if (selector != null)
            {
                foreach (KeyValuePair<Tag, KToggle> toggle in selector.ElementToggles)
                {
                    if (toggle.Value != null && toggle.Value.gameObject.activeSelf)
                    {
                        count++;
                    }
                }
            }
            if (count != shownCandidates)
            {
                return true;
            }
            foreach (Entry entry in entries)
            {
                float stock = BlueprintGame.Stock(entry.Tag);
                if (stock < need != entry.Short)
                {
                    return true;
                }
                Paint(entry, stock);
            }
            return false;
        }

        /// <summary>What follows the ghost and the stock: the stock, the overview, the headroom, the line's cost.</summary>
        private static void Follow(BuildingDef def, Recipe recipe, Tag material, float hottest, int length)
        {
            float stock = material.IsValid ? BlueprintGame.Stock(material) : 0f;
            // An L4 copy may put in hand a building not researched yet: that, not the stock, is what stops it.
            bool research = !Game.Instance.SandboxModeActive && !DebugHandler.InstantBuildMode && PlanScreen.Instance.GetBuildableState(def) == PlanScreen.RequirementsState.Tech;
            UiKit.SetText(stockText, research ? (string)DeckText.NEEDS_RESEARCH
                : material.IsValid ? GameUtil.GetFormattedMass(stock) : string.Format(DeckText.NEEDS, GameUtil.GetFormattedMass(recipe.Ingredients[0].amount)));
            stockText.color = material.IsValid && !research ? DeckLook.Grey3 : DeckLook.Red;
            if (CandidatesChanged(recipe.Ingredients[0].amount))
            {
                shownDef = null;
                return;
            }
            Element element = ElementLoader.GetElement(material);
            if (headroomText != null && element != null && !float.IsNaN(hottest))
            {
                float spare = Overheat(def, element) - hottest;
                // A difference: Fahrenheit degrees are 1.8 to the kelvin, Celsius and Kelvin degrees the same size.
                float scale = GameUtil.temperatureUnit == GameUtil.TemperatureUnit.Fahrenheit ? 1.8f : 1f;
                string degrees = GameUtil.GetFormattedInt(Mathf.Round(Mathf.Abs(spare) * scale));
                UiKit.SetText(headroomText, string.Format(spare >= 0f ? DeckText.TO_SPARE : DeckText.TOO_HOT, degrees));
                headroomText.color = spare >= 0f ? DeckLook.Soft : DeckLook.Red;
            }
            if (costText != null && length > 0)
            {
                float each = recipe.Ingredients[0].amount;
                float total = each * length;
                bool shortOf = total > stock;
                UiKit.SetText(costText, string.Format(DeckText.COST, length, GameUtil.GetFormattedMass(each), GameUtil.GetFormattedMass(total),
                    GameUtil.GetFormattedMass(stock), shortOf ? RedSoftHex : GreyHex));
                costText.color = shortOf ? DeckLook.Red : Color.white;
            }
        }
    }
}
