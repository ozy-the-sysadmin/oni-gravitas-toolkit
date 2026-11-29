using System.Collections.Generic;
using GravitasToolkit.Core.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.SteamDeck
{
    /// <summary>Draws one build category as a grid of buildings with the highlighted one named below.</summary>
    internal sealed class DeckGridView
    {
        public const int Columns = 6;
        private const float Tile = 72f;
        private const float Gap = 8f;
        private const float Pad = 14f;
        private const float Head = 38f;
        private const float Foot = 40f;

        private static readonly Color TileColour = UiPalette.Hex(0x303443);
        private static readonly Color TileHot = UiPalette.Hex(0x5a6487);

        private readonly GameObject root;
        private readonly List<Image> tiles = new List<Image>();
        private readonly LocText name;
        private readonly LocText state;

        public DeckGridView(Sprite categoryIcon, string title, IList<BuildingDef> defs)
        {
            Transform canvas = GameScreenManager.Instance.ssOverlayCanvas.transform;
            root = new GameObject("GravitasToolkitDeckGrid", typeof(RectTransform));
            root.SetActive(false);
            RectTransform layer = (RectTransform)root.transform;
            layer.SetParent(canvas, false);
            layer.SetAsLastSibling();
            UiKit.Stretch(layer);
            root.layer = canvas.gameObject.layer;
            UiKit.Image(UiKit.Fill(layer, "Veil"), UiPalette.WithAlpha(Color.black, DeckWheelView.VeilAlpha));

            int rows = Mathf.Max(1, (defs.Count + Columns - 1) / Columns);
            float width = Pad * 2f + Columns * Tile + (Columns - 1) * Gap;
            float height = Pad + Head + rows * Tile + (rows - 1) * Gap + Foot;
            RectTransform panel = UiKit.Rect(layer, "Panel");
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(width, height);
            panel.anchoredPosition = Vector2.zero;
            UiKit.Panel(panel, UiPalette.Win);

            UiKit.Icon(panel, "CategoryIcon", categoryIcon, Color.white, Pad, Pad, 26f);
            LocText heading = UiKit.Text(panel, "Title", title, UiText.Head(15, UiPalette.Text), TextAlignmentOptions.Left);
            UiKit.Place(heading.rectTransform, Pad + 36f, Pad + 2f, width - Pad * 2f - 36f, 24f);

            for (int i = 0; i < defs.Count; i++)
            {
                RectTransform tile = UiKit.Rect(panel, "Tile" + i);
                UiKit.Place(tile, Pad + (i % Columns) * (Tile + Gap), Pad + Head + (i / Columns) * (Tile + Gap), Tile, Tile);
                tiles.Add(UiKit.Panel(tile, TileColour));
                UiKit.Icon(tile, "Icon", DeckWheels.BuildingSprite(defs[i]), Color.white, Tile * 0.15f, Tile * 0.15f, Tile * 0.7f);
            }

            float footY = height - Foot + 8f;
            name = UiKit.Text(panel, "Name", string.Empty, UiText.Head(15, UiPalette.Text), TextAlignmentOptions.Left);
            UiKit.Place(name.rectTransform, Pad, footY, width * 0.55f, 24f);
            state = UiKit.Text(panel, "State", string.Empty, UiText.Body(13, UiPalette.Dim), TextAlignmentOptions.Right);
            UiKit.Place(state.rectTransform, width * 0.45f, footY, width * 0.55f - Pad, 24f);
            root.SetActive(true);
        }

        public void SetHot(int index, string buildingName, string note)
        {
            for (int i = 0; i < tiles.Count; i++)
            {
                tiles[i].color = i == index ? TileHot : TileColour;
            }
            UiKit.SetText(name, buildingName);
            UiKit.SetText(state, note);
        }

        public void Destroy()
        {
            if (root != null)
            {
                Object.Destroy(root);
            }
        }
    }
}
