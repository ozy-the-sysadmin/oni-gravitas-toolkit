using System;
using System.Collections.Generic;
using GravitasToolkit.Features.Blueprints;
using GravitasToolkit.Features.SteamDeck;
using OniKit.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The building card's material section: the sort chips (Name first and on by default, then the stats that matter
    /// for the building with their marks, then In store; remembered per building for the session), the filter, a row
    /// of ingredient tabs when the recipe has more than one, and the grid of six columns in its inset. The grid lists the
    /// materials the game offers for the ingredient: the chosen one first, then those in store in the sort's order, then
    /// those short of the amount at the end (also in that order), greyed with a red band that says "No stock" or "Only 50 kg". Picking a tile does not reorder: the order is
    /// made when the card opens, the sort changes or the filter changes.
    /// </summary>
    internal sealed partial class PcCard
    {
        private const int Columns = 6;
        private const float TileH = 122f;
        private const float TilePitch = TileH + 6f;
        private const float TileW = (GridW - 5f * 6f) / Columns;
        private const int TileStatLines = 2;

        /// <summary>The last sort chosen per building (the game's own picker keeps nothing; this lasts the session).</summary>
        private static readonly Dictionary<string, PcStat> sortOf = new Dictionary<string, PcStat>();

        private sealed class Tile
        {
            public PcCardMaterial Material;
            public PcButton Button;
            /// <summary>Icon, name and stats: dimmed as one when the material is short, the band stays bright.</summary>
            public CanvasGroup Body;
            public Image Icon;
            public Image Band;
            public LocText Stock;
            public float ShownStock;
            public bool ShownEnough;
        }

        private int ingredient;
        private string filter = string.Empty;
        private List<PcCardMaterial> materials = new List<PcCardMaterial>();
        private readonly List<Tile> tiles = new List<Tile>();
        private int shownCandidates;
        private int shownShort;
        private Tag[] shownSelected = Array.Empty<Tag>();
        private UiScroll grid;
        private RectTransform sortBox;
        private float sortRight;
        private RectTransform takesBox;
        private RectTransform stripBox;
        private RectTransform tabsBox;
        private TMP_InputField filterField;

        private MaterialSelector Selector(int index)
        {
            MaterialSelectionPanel panel = Info != null ? Info.materialSelectionPanel : null;
            return panel != null && index >= 0 && index < panel.materialSelectors.Count ? panel.materialSelectors[index] : null;
        }

        private int Ingredients
        {
            get
            {
                MaterialSelectionPanel panel = Info != null ? Info.materialSelectionPanel : null;
                Recipe recipe = panel != null ? panel.activeRecipe : null;
                return recipe != null && recipe.Ingredients != null ? Mathf.Min(recipe.Ingredients.Count, panel.materialSelectors.Count) : 1;
            }
        }

        private PcStat Sort
        {
            get => shownDef != null && sortOf.TryGetValue(shownDef.PrefabID, out PcStat s) ? s : PcStat.Name;
            set
            {
                if (shownDef != null)
                {
                    sortOf[shownDef.PrefabID] = value;
                }
            }
        }

        /// <summary>Name, the lit stats, In store: the sorts offered, in chip order.</summary>
        private List<PcStat> Sorts()
        {
            var list = new List<PcStat> { PcStat.Name };
            list.AddRange(data.Lit);
            list.Add(PcStat.Stock);
            return list;
        }

        private void LoadMaterials()
        {
            int count = Ingredients;
            if (ingredient >= count)
            {
                ingredient = 0;
            }
            MaterialSelector selector = Selector(ingredient);
            materials = selector != null ? PcCardData.Materials(selector) : new List<PcCardMaterial>();
            shownCandidates = ActiveToggles(selector);
            if (shownSelected.Length != count)
            {
                shownSelected = new Tag[count];
            }
            for (int i = 0; i < count; i++)
            {
                MaterialSelector s = Selector(i);
                shownSelected[i] = s != null ? s.CurrentSelectedElement : Tag.Invalid;
            }
        }

        private static int ActiveToggles(MaterialSelector selector)
        {
            int n = 0;
            if (selector != null)
            {
                foreach (KeyValuePair<Tag, KToggle> toggle in selector.ElementToggles)
                {
                    if (toggle.Value != null && toggle.Value.gameObject.activeSelf)
                    {
                        n++;
                    }
                }
            }
            return n;
        }

        /// <summary>A material was discovered or the recipe changed: the grid is made again.</summary>
        private bool CandidatesChanged()
        {
            return shownSelected.Length != Ingredients || ActiveToggles(Selector(ingredient)) != shownCandidates;
        }

        private PcCardMaterial Chosen
        {
            get
            {
                MaterialSelector selector = Selector(ingredient);
                Tag tag = selector != null ? selector.CurrentSelectedElement : Tag.Invalid;
                foreach (PcCardMaterial m in materials)
                {
                    if (m.Tag == tag)
                    {
                        return m;
                    }
                }
                return materials.Count > 0 ? materials[0] : null;
            }
        }

        private Tag Picked(int index)
        {
            MaterialSelector selector = Selector(index);
            return selector != null ? selector.CurrentSelectedElement : Tag.Invalid;
        }

        private float BuildMass(int index)
        {
            float[] mass = shownDef.Mass;
            return mass != null && index < mass.Length ? mass[index] : 0f;
        }

        /// <summary>How many can be built from the stock of every picked material (one may serve for two ingredients).</summary>
        private int EnoughFor()
        {
            float least = float.MaxValue;
            for (int i = 0; i < Ingredients; i++)
            {
                Tag tag = Picked(i);
                float need = 0f;
                for (int j = 0; j < Ingredients; j++)
                {
                    need += Picked(j) == tag ? BuildMass(j) : 0f;
                }
                if (need > 0f)
                {
                    least = Mathf.Min(least, tag.IsValid ? BlueprintGame.Stock(tag) / need : 0f);
                }
            }
            return least < int.MaxValue ? Mathf.FloorToInt(least + 0.001f) : 0;
        }

        private float MaterialSection(float y, int rows)
        {
            PcTheme t = PcKit.T;
            const float h = 32f;
            SectionLabel(card, PcCardText.Material, y, h);
            sortBox = PcKit.Rect(card, "Sort", 0f, y, W, h);
            float filterW = compact ? 0f : data.Lit.Count > 1 ? 122f : 150f;
            if (!compact)
            {
                FilterField(ContentRight - filterW, y + 0f, filterW, 32f);
            }
            sortRight = ContentRight - filterW - 8f;
            DrawSort();
            y += h;
            if (Ingredients > 1)
            {
                y += compact ? 6f : 8f;
                tabsBox = PcKit.Rect(card, "Ingredients", 0f, y, W, 32f);
                DrawTabs();
                y += 32f;
            }
            y += compact ? 6f : 8f;
            float gh = rows * TilePitch - 6f;
            Image inset = PcKit.Plate(card, "Inset", 12f, y, W - 24f, gh + 12f, t.HollowOf(0.26f));
            inset.sprite = PcShapes.Fill(12f, 0f);
            UiKit.Image(UiKit.Fill(inset.transform, "Edge"), t.Line, PcShapes.Outline(12f, 0f, 1f));
            y += 6f;
            grid = UiScroll.Create(card, "Grid", Pad, y, GridW + 12f, gh);
            PcKit.ThemeScrollbar(grid);
            BuildTiles();
            return y + gh + 6f;
        }

        // ---- Sorting ----

        private void DrawSort()
        {
            float right = sortRight;
            UiKit.DestroyChildren(sortBox);
            PcTheme t = PcKit.T;
            PcStat current = Sort;
            if (compact)
            {
                PcButton button = Clickable(sortBox, "Sort", ContentRight - 60f, 0f, 60f, 32f, false, CycleSort, PcCardText.SortTip);
                Sprite glyph = PcCardGlyphs.Of(current);
                if (glyph != null)
                {
                    PcKit.Icon(button.transform, "Mark", glyph, 12f, 9f, 14f, 14f, t.Pos);
                }
                else
                {
                    Text(button.transform, "Sort", current == PcStat.Stock ? "kg" : "A–Z", 6f, 0f, 34f, 32f, 13f, t.T1, true, TextAlignmentOptions.Center);
                }
                PcKit.Icon(button.transform, "Chevron", PcGlyphs.Chevron, 40f, 11f, 10f, 10f, t.T2);
                return;
            }
            float x = ContentX;
            foreach (PcStat stat in Sorts())
            {
                bool lit = data.Lit.Contains(stat);
                bool on = stat == current;
                string text = PcCardData.StatName(stat);
                Sprite glyph = lit ? PcCardGlyphs.Of(stat) : null;
                float textW = UiText.Width(text, UiText.Body(14, t.T1));
                float w = 24f + textW + (glyph != null ? 17f : 0f);
                if (x + w > right)
                {
                    break;
                }
                PcStat chosen = stat;
                PcButton chip = Clickable(sortBox, "Chip", x, 1f, w, 30f, true, () => SetSort(chosen), null);
                chip.Plain = true;
                chip.On = on;
                Image back = PcKit.Chip(chip.transform, "Rest", 0f, 0f, w, 30f, on ? Color.clear : PcTheme.A(t.Ink, 0.06f));
                back.transform.SetAsFirstSibling();
                float cx = 12f;
                if (glyph != null)
                {
                    PcKit.Icon(chip.transform, "Mark", glyph, cx, 8f, 14f, 14f, on ? t.T0 : t.Pos);
                    cx += 17f;
                }
                Text(chip.transform, "Text", text, cx, 0f, textW + 4f, 30f, 14f, on ? t.T0 : lit ? t.Pos : t.T1, on);
                x += w + 6f;
            }
        }

        private void SetSort(PcStat stat)
        {
            if (Sort == stat)
            {
                return;
            }
            Sort = stat;
            DrawSort();
            BuildTiles();
        }

        private void CycleSort()
        {
            List<PcStat> sorts = Sorts();
            Sort = sorts[(sorts.IndexOf(Sort) + 1) % sorts.Count];
            DrawSort();
            BuildTiles();
        }

        /// <summary>In store first, then by the sort (best first; name for ties), the chosen material moved to the front.</summary>
        private List<PcCardMaterial> Ordered()
        {
            var list = new List<PcCardMaterial>(materials.Count);
            foreach (PcCardMaterial m in materials)
            {
                if (filter.Length == 0 || m.Name.IndexOf(filter, StringComparison.CurrentCultureIgnoreCase) >= 0)
                {
                    list.Add(m);
                }
            }
            PcStat key = Sort;
            list.Sort((a, b) =>
            {
                if (a.Enough != b.Enough)
                {
                    return a.Enough ? -1 : 1;
                }
                if (key != PcStat.Name)
                {
                    float na = data.Number(key, a), nb = data.Number(key, b);
                    na = float.IsNaN(na) ? float.MinValue : na;
                    nb = float.IsNaN(nb) ? float.MinValue : nb;
                    int c = nb.CompareTo(na);
                    if (c != 0)
                    {
                        return c;
                    }
                }
                return string.Compare(a.Name, b.Name, StringComparison.CurrentCulture);
            });
            PcCardMaterial chosen = Chosen;
            int at = list.IndexOf(chosen);
            if (at > 0)
            {
                list.RemoveAt(at);
                list.Insert(0, chosen);
            }
            return list;
        }

        // ---- The filter ----

        private void FilterField(float x, float y, float w, float h)
        {
            PcTheme t = PcKit.T;
            PcKit.Chip(card, "Filter", x, y + 1f, w, h - 2f, t.FieldBack(0.3f));
            RectTransform edge = PcKit.Rect(card, "FilterEdge", x, y + 1f, w, h - 2f);
            UiKit.Image(edge, t.EdgeOf(t.Line), PcShapes.Outline(t.RadiusChip, 0f, 1f));
            PcKit.Icon(card, "Lens", PcGlyphs.Lens, x + 11f, y + 9f, 14f, 14f, t.T3);
            filterField = UiField.Plain(card, filter, PcCardText.Filter, 24, x + 28f, y + 1f, w - 36f, h - 2f);
            foreach (Image image in filterField.GetComponentsInChildren<Image>(true))
            {
                image.color = Color.clear;
            }
            if (filterField.textComponent != null)
            {
                filterField.textComponent.fontSize = 14f;
                filterField.textComponent.color = t.T1;
            }
            if (filterField.placeholder is TMP_Text placeholder)
            {
                placeholder.fontSize = 14f;
                placeholder.color = t.T3;
            }
            filterField.caretColor = t.Acc;
            filterField.onValueChanged.Listen(OnFilter);
            PcKit.Clear(filterField);
        }

        private void OnFilter(string text)
        {
            try
            {
                filter = (text ?? string.Empty).Trim();
                BuildTiles();
            }
            catch (Exception e)
            {
                Log.WarnOnce("PcHud.Card.Filter", e);
            }
        }

        // ---- Ingredients ----

        /// <summary>One tab per ingredient (its chosen material), the one the grid edits on; a short one ends in a red triangle.</summary>
        private void DrawTabs()
        {
            UiKit.DestroyChildren(tabsBox);
            PcTheme t = PcKit.T;
            float x = ContentX;
            shownShort = ShortIngredients();
            for (int i = 0; i < Ingredients; i++)
            {
                MaterialSelector selector = Selector(i);
                Tag tag = selector != null ? selector.CurrentSelectedElement : Tag.Invalid;
                string name = tag.IsValid ? tag.ProperNameStripLink() : string.Empty;
                float textW = UiText.Width(name, UiText.Body(14, t.T1));
                bool lacks = (shownShort & (1 << i)) != 0;
                float markW = lacks ? 20f : 0f;
                float w = Mathf.Min(220f, 54f + textW + markW);
                if (x + w > ContentRight)
                {
                    break;
                }
                int index = i;
                PcButton tab = Clickable(tabsBox, "Tab", x, 1f, w, 30f, true, () => SetIngredient(index), null);
                tab.On = i == ingredient;
                Color tint = Color.white;
                Sprite icon = tag.IsValid ? DeckMaterialCard.Icon(tag, out tint) : null;
                if (icon != null)
                {
                    Image image = PcKit.Icon(tab.transform, "Icon", icon, 10f, 5f, 20f, 20f, tint);
                    if (lacks)
                    {
                        image.material = GlobalResources.Instance().AnimMaterialUIDesaturated;
                    }
                }
                Text(tab.transform, "Text", name, 34f, 0f, w - 42f - markW, 30f, 14f, lacks ? t.T2 : t.T1, i == ingredient);
                if (lacks)
                {
                    PcKit.Icon(tab.transform, "Short", PcGlyphs.Warn, w - 24f, 8f, 14f, 14f, t.Danger);
                }
                x += w + 6f;
            }
        }

        private void SetIngredient(int index)
        {
            if (index == ingredient)
            {
                return;
            }
            ingredient = index;
            filter = string.Empty;
            LoadMaterials();
            Compose();
        }

        // ---- The grid ----

        private void BuildTiles()
        {
            if (grid == null)
            {
                return;
            }
            UiKit.DestroyChildren(grid.Content);
            tiles.Clear();
            List<PcCardMaterial> ordered = Ordered();
            PcCardMaterial chosen = Chosen;
            for (int i = 0; i < ordered.Count; i++)
            {
                tiles.Add(MakeTile(ordered[i], (i % Columns) * (TileW + 6f), (i / Columns) * TilePitch, ordered[i] == chosen));
            }
            if (ordered.Count == 0)
            {
                // The game lists only materials the colony has found; early on that may be none.
                Text(grid.Content, "None", materials.Count == 0 ? PcCardText.NoMaterial : PcCardText.NoMatch, 14f, 12f, 520f, 22f, 15f,
                    PcKit.T.T3, false, TextAlignmentOptions.Left);
            }
            int rows = (ordered.Count + Columns - 1) / Columns;
            grid.ContentHeight = Mathf.Max(0f, rows * TilePitch - 6f);
            grid.SetOffset(0f);
        }

        private Tile MakeTile(PcCardMaterial m, float x, float y, bool on)
        {
            PcTheme t = PcKit.T;
            PcCardMaterial picked = m;
            PcButton button = Clickable(grid.Content, "Tile", x, y, TileW, TileH, false, () => Pick(picked), null);
            button.Plain = false;
            button.On = on;
            RectTransform body = PcKit.Rect(button.transform, "Body", 0f, 0f, TileW, TileH);
            var tile = new Tile { Material = m, Button = button, Body = body.gameObject.AddComponent<CanvasGroup>() };
            if (m.Icon != null)
            {
                tile.Icon = PcKit.Icon(body, "Icon", m.Icon, (TileW - 30f) / 2f, 5f, 30f, 30f, m.Tint);
            }
            LocText name = Text(body, "Name", m.Name, 3f, 36f, TileW - 6f, 32f, 12.5f, t.T1, true, TextAlignmentOptions.Center);
            name.textWrappingMode = TextWrappingModes.Normal;
            float ly = 68f;
            int lines = 0;
            foreach (PcStat stat in data.Lit)
            {
                if (lines++ >= TileStatLines)
                {
                    break;
                }
                data.Format(stat, m, out string value, out string unit);
                string text = unit.Length > 0 ? value + " " + unit : value;
                LocText label = Text(body, "Stat", text, 0f, ly, TileW, 16f, 13.5f, t.Pos, true, TextAlignmentOptions.Center);
                float tw = PcKit.Width(label, text);
                float gx = (TileW - tw - 16f) / 2f;
                PcKit.Icon(body, "Mark", PcCardGlyphs.Of(stat), gx, ly + 2f, 12f, 12f, t.Pos);
                UiKit.Place((RectTransform)label.transform, gx + 16f, ly - 1.5f, tw + 4f, 19f);
                label.alignment = TextAlignmentOptions.Left;
                ly += 16f;
            }
            tile.Band = PcKit.Plate(button.transform, "Band", 4f, TileH - 19f, TileW - 8f, 17f, t.DangerDeep);
            tile.Stock = Text(button.transform, "Stock", string.Empty, 6f, TileH - 19f, TileW - 12f, 16f, 12.5f, t.T3, true, TextAlignmentOptions.Center);
            NeverCut(tile.Stock);
            tile.ShownStock = -1f;
            PaintTile(tile);
            return tile;
        }

        private static void PaintTile(Tile tile)
        {
            PcTheme t = PcKit.T;
            PcCardMaterial m = tile.Material;
            tile.Body.alpha = m.Enough ? 1f : 0.45f;
            if (tile.Icon != null)
            {
                tile.Icon.material = m.Enough ? null : GlobalResources.Instance().AnimMaterialUIDesaturated;
            }
            tile.Band.enabled = !m.Enough;
            if (!Mathf.Approximately(tile.ShownStock, m.Stock) || tile.ShownEnough != m.Enough)
            {
                tile.ShownStock = m.Stock;
                tile.ShownEnough = m.Enough;
                string amount = PcCardData.Amount(m.Tag, m.Stock);
                UiKit.SetText(tile.Stock, m.Enough ? amount : m.Stock >= 0.5f ? string.Format(PcCardText.OnlyStock, amount) : PcCardText.NoStock.ToString());
            }
            tile.Stock.color = m.Enough ? t.T3 : t.OnDangerDeep;
        }

        private void Pick(PcCardMaterial m)
        {
            MaterialSelector selector = Selector(ingredient);
            if (selector == null || !selector.IsEnoughMass(m.Tag))
            {
                return;
            }
            DeckPlacing.Choose(selector, m.Tag, false);
            PollMaterial();
        }

        /// <summary>The material changed (picked here, or by the game when the stock ran short): highlight and stats follow.</summary>
        private void PollMaterial()
        {
            bool changed = false;
            for (int i = 0; i < shownSelected.Length; i++)
            {
                MaterialSelector selector = Selector(i);
                Tag tag = selector != null ? selector.CurrentSelectedElement : Tag.Invalid;
                if (tag != shownSelected[i])
                {
                    shownSelected[i] = tag;
                    changed = true;
                }
            }
            if (!changed)
            {
                return;
            }
            PcCardMaterial chosen = Chosen;
            foreach (Tile tile in tiles)
            {
                tile.Button.On = tile.Material == chosen;
            }
            if (tabsBox != null)
            {
                DrawTabs();
            }
            DrawTakes();
            DrawStats();
        }

        private void RefreshStock()
        {
            MaterialSelector selector = Selector(ingredient);
            if (selector == null)
            {
                return;
            }
            foreach (PcCardMaterial m in materials)
            {
                m.Stock = BlueprintGame.Stock(m.Tag);
                m.Enough = PcCardData.InStock(selector, m.Stock);
            }
            foreach (Tile tile in tiles)
            {
                PaintTile(tile);
            }
            RefreshStoreCell();
            if (tabsBox != null && ShortIngredients() != shownShort)
            {
                DrawTabs();
            }
        }

        /// <summary>The ingredients whose chosen material is short, one bit each.</summary>
        private int ShortIngredients()
        {
            int bits = 0;
            for (int i = 0; i < Ingredients; i++)
            {
                MaterialSelector selector = Selector(i);
                Tag tag = selector != null ? selector.CurrentSelectedElement : Tag.Invalid;
                if (tag.IsValid && !PcCardData.InStock(selector, BlueprintGame.Stock(tag)))
                {
                    bits |= 1 << i;
                }
            }
            return bits;
        }

        /// <summary>Drops what the last drawing made (the objects go with the card).</summary>
        private void ForgetDrawn()
        {
            filterField = null;
            grid = null;
            sortBox = null;
            tabsBox = null;
            takesBox = null;
            stripBox = null;
            tiles.Clear();
            ForgetRows();
        }

        private void ForgetMaterials()
        {
            ForgetDrawn();
            materials = new List<PcCardMaterial>();
            shownSelected = Array.Empty<Tag>();
            shownCandidates = 0;
        }
    }
}
