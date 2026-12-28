using OniKit.Ui;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>The game's second side screen (a list to pick from, opened by a setting), in a card beside the one with the settings: left of it, or right where the left has no room.</summary>
    internal sealed class PcSecondCard
    {
        private readonly PcEmbed piece = new PcEmbed();
        private RectTransform card;
        private RectTransform owner;
        private float bottom;

        public RectTransform Card => card;

        /// <summary>Draws it beside <paramref name="first"/> if the game has one open, at the scale of what is borrowed <paramref name="borrowed"/> wide, down to <paramref name="lowest"/> at most.</summary>
        public void Draw(RectTransform root, RectTransform first, float borrowed, float lowest)
        {
            Drop();
            GameObject game = DetailsScreen.Instance.sideScreen2;
            if (!game.activeSelf)
            {
                return;
            }
            owner = first;
            bottom = lowest;
            float gameWidth = ((RectTransform)game.transform).rect.width;
            float inner = gameWidth * borrowed / PcEmbed.GameWidth;
            float w = inner + 16f;
            card = PcKit.Panel(root, "Second", 0f, 0f, w, 200f, PcPanelKind.Solid);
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
                Follow();
            }
        }

        /// <summary>Beside the first card, wherever that was moved.</summary>
        public void Follow()
        {
            if (card == null || owner == null)
            {
                return;
            }
            Vector2 first = owner.anchoredPosition, size = card.sizeDelta;
            float x = first.x - PcLayout.Gap - size.x;
            if (x < 0f && first.x + owner.sizeDelta.x + PcLayout.Gap + size.x <= PcLayout.Width)
            {
                x = first.x + owner.sizeDelta.x + PcLayout.Gap;
            }
            float y = Mathf.Max(PcLayout.Margin, Mathf.Min(-first.y, bottom - size.y));
            card.anchoredPosition = new Vector2(Mathf.Max(0f, x), -y);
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
