using System.Collections.Generic;
using GravitasToolkit.Features.SteamDeck;
using OniKit.Ui;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The open category's buildings, in a panel above the build block (mock place.html, "sr"): one section per group of the game's build
    /// menu (Ladders, Tiles, Doors...), its name on the left and its buildings on the right as tiles of icon and name that
    /// wrap to the block's width (six a row; icons only on a Deck-size screen); it scrolls when the screen is too short; the one in hand lit, those the colony
    /// cannot build yet (materials, one per world...) faint; an accent mark at the panel's foot over the category's
    /// button. It follows the game's own state: open while the build menu has a category open (a click or the
    /// category's hotkey) and no building is in hand (the card then stands in its place), closed when the game closes it
    /// (the category again, Escape, a right click). A tile selects through the game's build-menu toggle, so placement,
    /// materials and the card start as from the game's menu.
    /// The tiles show the game's tooltips (the building's description and costs).
    /// </summary>
    internal sealed class PcBuildDrawer
    {
        private const float TileH = 50f;
        private const float TileGap = 5f;
        private const float SectionGap = 11f;
        private const float Pad = 8f;
        private const float TitleX = 14f;
        private const float Left = 116f;

        private readonly List<BuildingDef> defs = new List<BuildingDef>();
        private readonly List<PcButton> tiles = new List<PcButton>();
        private RectTransform holder;
        private RectTransform panel;
        private object shownCategory;
        private int shownKey;

        /// <summary>The top of the panel when it is open, else NaN.</summary>
        public float Top { get; private set; } = float.NaN;

        public void Build(RectTransform root)
        {
            holder = root;
            shownCategory = null;
            shownKey = 0;
            Top = float.NaN;
        }

        /// <summary>
        /// Four times a second: rebuilds the panel when the game's open category or its list of buildings changes,
        /// lights the one in hand. <paramref name="buttonX"/> is the category button's x in the block (for the mark).
        /// </summary>
        public void Refresh(PlanScreen.ToggleEntry entry, float blockX, float blockWidth, float buttonX, float buttonW)
        {
            if (entry == null)
            {
                Close();
                return;
            }
            int structure = Structure(entry);
            if (panel == null || !ReferenceEquals(shownCategory, entry) || structure != shownKey)
            {
                Draw(entry, structure, blockX, blockWidth, buttonX, buttonW);
            }
            BuildingDef inHand = PcHudLayer.DefInHand;
            for (int i = 0; i < tiles.Count; i++)
            {
                tiles[i].On = defs[i] == inHand;
                tiles[i].Dim = !PcBuildBlock.Buildable(defs[i]);
            }
        }

        /// <summary>Which buildings show and which can be built, as one number (the panel is redrawn when it changes).</summary>
        private static int Structure(PlanScreen.ToggleEntry entry)
        {
            List<BuildingDef> all = DeckWheels.Buildings(entry);
            int n = all.Count;
            foreach (BuildingDef def in all)
            {
                n = n * 31 + (PcBuildBlock.Offered(def) ? 1 : 0);
            }
            return n;
        }

        private void Draw(PlanScreen.ToggleEntry entry, int structure, float blockX, float blockWidth, float buttonX, float buttonW)
        {
            Close();
            using PcTheme.Scope onPage = PcTheme.On(PcSurface.Page);
            PcTheme t = PcKit.T;
            shownCategory = entry;
            shownKey = structure;
            List<Section> sections = Sections(entry);
            bool tight = PcLayout.Tight;
            float area = blockWidth - Left - Pad - UiScroll.BarWidth - 2f;
            float tileW = tight ? 50f : Mathf.Floor((area - 5f * TileGap) / 6f);
            int perRow = Mathf.Max(1, Mathf.FloorToInt((area + TileGap) / (tileW + TileGap)));
            float content = 0f;
            foreach (Section section in sections)
            {
                content += section.Height(perRow) + SectionGap;
            }
            content = Mathf.Max(content - SectionGap, TileH);
            float view = Mathf.Min(content, PcLayout.BarTop - 10f - 2f * Pad - PcLayout.TopRowBottom - PcLayout.Gap);
            float h = view + 2f * Pad;
            float top = PcLayout.BarTop - 10f - h;
            panel = PcKit.Panel(holder, "BuildDrawer", blockX, top, blockWidth, h);
            Top = top;
            // The accent mark at the foot, over the category's button in the block below.
            UnityEngine.UI.Image mark = PcKit.Plate(panel, "Mark", buttonX, h - 2f, buttonW, 3f, t.Acc);
            mark.sprite = null;
            UiScroll scroll = UiScroll.Create(panel, "List", 0f, Pad, blockWidth - 4f, view);
            PcKit.ThemeScrollbar(scroll);
            scroll.ContentHeight = content;
            float y = 0f;
            foreach (Section section in sections)
            {
                if (y > 0f)
                {
                    PcKit.Rule(scroll.Content, "Rule", TitleX, y - (SectionGap + 1f) / 2f, blockWidth - TitleX - Pad - UiScroll.BarWidth - 2f, 1f);
                }
                LocText title = PcKit.Label(scroll.Content, "Section", string.Empty, TitleX, y, Left - TitleX - 8f, TileH, 13f, t.T2, true);
                PcKit.SetFitted(title, section.Title, Left - TitleX - 8f, 13f, 13f, TileH, false);
                for (int i = 0; i < section.Defs.Count; i++)
                {
                    AddTile(scroll.Content, section.Defs[i], Left + i % perRow * (tileW + TileGap), y + i / perRow * (TileH + TileGap), tileW, tight);
                }
                y += section.Height(perRow) + SectionGap;
            }
        }

        private void AddTile(Transform parent, BuildingDef def, float x, float y, float tileW, bool tight)
        {
            PcButton tile = PcKit.Button(parent, "Tile" + defs.Count, x, y, tileW, TileH, null, 0f, null, null, () => PcBuildBlock.Select(def));
            tile.Silent = true;
            RectTransform rt = (RectTransform)tile.transform;
            if (tight)
            {
                tile.IconImage = PcKit.Icon(rt, "Icon", PcBuildBlock.Sprite(def), 7f, 7f, 36f, 36f);
                PcKit.Tip(rt.gameObject, PcBuildBlock.PlainName(def));
            }
            else
            {
                tile.IconImage = PcKit.Icon(rt, "Icon", PcBuildBlock.Sprite(def), 6f, 8f, 34f, 34f);
                LocText name = PcKit.Label(rt, "Name", string.Empty, 45f, 4f, tileW - 49f, TileH - 8f, 13.5f, PcKit.T.T1, true);
                name.lineSpacing = -12f;
                PcKit.SetFitted(name, PcBuildBlock.PlainName(def), tileW - 49f, 13.5f, 13.5f, TileH - 6f, false);
            }
            ToolTip gameTip = PcBuildBlock.GameTip(def);
            if (gameTip != null)
            {
                // The game writes it again only when the building's state changes, not when another material runs short.
                PlanBuildingToggle toggle = gameTip.GetComponent<PlanBuildingToggle>();
                PcMirror.Tip(rt.gameObject, gameTip, () =>
                {
                    if (toggle != null)
                    {
                        toggle.tooltipDirty = true;
                        toggle.PositionTooltip();
                    }
                });
            }
            tile.Refresh();
            defs.Add(def);
            tiles.Add(tile);
        }

        private sealed class Section
        {
            public string Title;
            public readonly List<BuildingDef> Defs = new List<BuildingDef>();

            public float Height(int perRow)
            {
                int rows = (Defs.Count + perRow - 1) / perRow;
                return rows * (TileH + TileGap) - TileGap;
            }
        }

        /// <summary>
        /// The category's offered buildings in the build menu's own groups and order (<c>PLANORDER</c>); buildings of a mod
        /// that names no known group come last, under "Other".
        /// </summary>
        private static List<Section> Sections(PlanScreen.ToggleEntry entry)
        {
            List<Section> sections = new List<Section>();
            List<BuildingDef> all = DeckWheels.Buildings(entry);
            Dictionary<string, Section> byTitle = new Dictionary<string, Section>();
            Section other = new Section { Title = PcBuildText.OtherSection };
            foreach (PlanScreen.PlanInfo info in TUNING.BUILDINGS.PLANORDER)
            {
                if (info.category != entry.planCategory)
                {
                    continue;
                }
                foreach (KeyValuePair<string, string> item in info.buildingAndSubcategoryData)
                {
                    BuildingDef def = Assets.GetBuildingDef(item.Key);
                    if (def == null || !all.Contains(def) || !PcBuildBlock.Offered(def))
                    {
                        continue;
                    }
                    Section section = other;
                    if (PlanScreen.TryGetNewSubCategoryName(item.Value, out StringEntry title))
                    {
                        string name = UiText.Plain(title.String);
                        if (!byTitle.TryGetValue(name, out section))
                        {
                            section = new Section { Title = name };
                            byTitle.Add(name, section);
                            sections.Add(section);
                        }
                    }
                    section.Defs.Add(def);
                }
            }
            if (other.Defs.Count > 0)
            {
                sections.Add(other);
            }
            return sections;
        }

        public void Close()
        {
            defs.Clear();
            tiles.Clear();
            if (panel != null)
            {
                Object.Destroy(panel.gameObject);
            }
            panel = null;
            shownCategory = null;
            Top = float.NaN;
        }

        public void Forget()
        {
            defs.Clear();
            tiles.Clear();
            panel = null;
            holder = null;
            shownCategory = null;
            Top = float.NaN;
        }
    }
}
