using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The open category's buildings, in a panel above the build block (mock place.html, "sr"): the category's icon and
    /// key on the left, then its buildings in the game's order (sub-categories flattened), as tiles of icon and name that
    /// wrap to the block's width (six a row; icons only on a Deck-size screen), the one in hand lit, those the colony
    /// cannot build yet (materials, one per world...) faint; an accent mark at the panel's foot over the category's
    /// button. It follows the game's own state: open while the build menu has a category open (a click, the category's
    /// hotkey, a building in hand), closed when the game closes it (the category again, Escape, a right click). A tile
    /// selects through the game's build-menu toggle, so placement, materials and the card start as from the game's menu.
    /// The tiles show the game's tooltips (the building's description and costs).
    /// </summary>
    internal sealed class PcBuildDrawer
    {
        private const float TileH = 50f;
        private const float TileGap = 5f;
        private const float Left = 88f;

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
        public void Refresh(PlanScreen.ToggleEntry entry, float blockX, float blockWidth, float buttonX, float buttonW, Sprite icon, string key)
        {
            if (entry == null)
            {
                Close();
                return;
            }
            int structure = Structure(entry);
            if (panel == null || !ReferenceEquals(shownCategory, entry) || structure != shownKey)
            {
                Draw(entry, structure, blockX, blockWidth, buttonX, buttonW, icon, key);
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
            int n = entry.buildingDefs.Count;
            foreach (BuildingDef def in entry.buildingDefs)
            {
                n = n * 31 + (PcBuildBlock.Offered(def) ? 1 : 0);
            }
            return n;
        }

        private void Draw(PlanScreen.ToggleEntry entry, int structure, float blockX, float blockWidth, float buttonX, float buttonW, Sprite icon, string key)
        {
            Close();
            PcTheme t = PcKit.T;
            shownCategory = entry;
            shownKey = structure;
            foreach (BuildingDef def in entry.buildingDefs)
            {
                if (PcBuildBlock.Offered(def))
                {
                    defs.Add(def);
                }
            }
            bool tight = PcLayout.Tight;
            float area = blockWidth - Left - 10f;
            float tileW = tight ? 50f : Mathf.Floor((blockWidth - 98f - 5f * TileGap) / 6f) - 2f;
            int perRow = Mathf.Max(1, Mathf.FloorToInt((area + TileGap) / (tileW + TileGap)));
            int rowCount = Mathf.Max(1, (defs.Count + perRow - 1) / perRow);
            float h = 8f + rowCount * TileH + (rowCount - 1) * TileGap + 8f;
            h = Mathf.Max(h, 64f);
            float top = PcLayout.BarTop - 10f - h;
            panel = PcKit.Panel(holder, "BuildDrawer", blockX, top, blockWidth, h);
            Top = top;
            PcKit.Icon(panel, "CategoryIcon", icon, 14f, 14f, 28f, 28f);
            if (!string.IsNullOrEmpty(key))
            {
                PcKit.KeyCap(panel, key, 48f, 16f);
            }
            // The accent mark at the foot, over the category's button in the block below.
            UnityEngine.UI.Image mark = PcKit.Plate(panel, "Mark", buttonX, h - 2f, buttonW, 3f, t.Acc);
            mark.sprite = null;
            for (int i = 0; i < defs.Count; i++)
            {
                BuildingDef def = defs[i];
                int row = i / perRow, col = i % perRow;
                float x = Left + col * (tileW + TileGap);
                float y = 8f + row * (TileH + TileGap);
                PcButton tile = PcKit.Button(panel, "Tile" + i, x, y, tileW, TileH, null, 0f, null, null, () => PcBuildBlock.Select(def));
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
                    LocText name = PcKit.Label(rt, "Name", PcBuildBlock.PlainName(def), 47f, 4f, tileW - 53f, TileH - 8f, 13.5f, t.T1, true);
                    name.textWrappingMode = TextWrappingModes.Normal;
                    name.overflowMode = TextOverflowModes.Ellipsis;
                    name.maxVisibleLines = 2;
                    name.lineSpacing = -12f;
                }
                ToolTip gameTip = PcBuildBlock.GameTip(def);
                if (gameTip != null)
                {
                    PcMirror.Tip(rt.gameObject, gameTip);
                }
                tile.Refresh();
                tiles.Add(tile);
            }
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
