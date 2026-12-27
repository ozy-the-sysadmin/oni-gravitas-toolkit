using OniKit.Ui;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>The game's second side screen (a list to pick from, opened by a setting), in a card left of the one with the settings.</summary>
    internal sealed class PcSecondCard
    {
        private readonly PcEmbed piece = new PcEmbed();
        private RectTransform card;
        private float bottom;

        public RectTransform Card => card;

        /// <summary>Draws it left of <paramref name="x"/> if the game has one open, at the scale of what is borrowed <paramref name="borrowed"/> wide, down to <paramref name="lowest"/> at most.</summary>
        public void Draw(RectTransform root, float x, float borrowed, float lowest)
        {
            Drop();
            GameObject game = DetailsScreen.Instance.sideScreen2;
            if (!game.activeSelf)
            {
                return;
            }
            bottom = lowest;
            float gameWidth = ((RectTransform)game.transform).rect.width;
            float inner = gameWidth * borrowed / PcEmbed.GameWidth;
            float w = inner + 16f;
            card = PcKit.Panel(root, "Second", x - PcLayout.Gap - w, PcColumn.Top, w, 200f, PcPanelKind.Solid);
            PcHoverCard.Cover(card);
            piece.Take((RectTransform)game.transform, PcKit.Rect(card, "Holder", 8f, 8f, inner, 10f), inner, gameWidth);
            Fit();
        }

        public void Fit()
        {
            if (card != null)
            {
                card.sizeDelta = new Vector2(card.sizeDelta.x, Mathf.Min(piece.Fit() + 16f, bottom - PcColumn.Top));
                piece.Skin.Scan();
                piece.Skin.Tick();
            }
        }

        public void Tick() => piece.Skin.Tick();

        public void Drop()
        {
            piece.GiveBack();
            UiKit.Destroy(card);
            card = null;
        }
    }
}
