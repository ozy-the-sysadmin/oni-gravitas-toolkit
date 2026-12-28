using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Borrows one of the game's own side screens' bodies for the card: moved in, stretched to the card's width, shown in the
    /// theme's colours (<see cref="PcSkin"/>); put back exactly as it was afterwards. The controls stay the game's (or
    /// another mod's), so every building keeps all its settings.
    /// </summary>
    internal sealed class PcEmbed
    {
        private readonly Dictionary<Transform, Vector3> hidden = new Dictionary<Transform, Vector3>();
        private readonly Dictionary<LayoutElement, bool> ignoring = new Dictionary<LayoutElement, bool>();
        private readonly List<LayoutElement> added = new List<LayoutElement>();

        /// <summary>How wide the game lays its side screens out.</summary>
        public const float GameWidth = 348f;

        private RectTransform piece;
        private Transform parent;
        private int index;
        private Vector2 anchorMin, anchorMax, pivot, position, size;
        private Vector3 scale;
        private float pieceWidth;

        /// <summary>The theme's colours on it.</summary>
        public readonly PcSkin Skin = new PcSkin();

        /// <summary>Moves the piece, <paramref name="gameWidth"/> wide in the game, into <paramref name="holder"/>, <paramref name="w"/> design units wide.</summary>
        public void Take(RectTransform game, RectTransform holder, float w, float gameWidth = GameWidth, bool page = false)
        {
            if (piece == game && game.parent == holder)
            {
                return;
            }
            GiveBack();
            piece = game;
            Skin.Take(game, page);
            pieceWidth = gameWidth;
            parent = game.parent;
            index = game.GetSiblingIndex();
            anchorMin = game.anchorMin;
            anchorMax = game.anchorMax;
            pivot = game.pivot;
            position = game.anchoredPosition;
            size = game.sizeDelta;
            scale = game.localScale;
            game.SetParent(holder, false);
            // The game's own layout, enlarged to the card's width.
            float k = w / gameWidth;
            game.localScale = Vector3.one * k;
            game.anchorMin = game.anchorMax = game.pivot = new Vector2(0f, 1f);
            game.anchoredPosition = Vector2.zero;
            game.sizeDelta = new Vector2(gameWidth, game.sizeDelta.y);
        }

        /// <summary>Takes a side screen that the card draws itself out of the borrowed body.</summary>
        public void Hide(Transform screen)
        {
            if (hidden.ContainsKey(screen))
            {
                return;
            }
            hidden[screen] = screen.localScale;
            screen.localScale = Vector3.zero;
            if (!screen.TryGetComponent(out LayoutElement element))
            {
                element = screen.gameObject.AddComponent<LayoutElement>();
                added.Add(element);
            }
            else
            {
                ignoring[element] = element.ignoreLayout;
            }
            element.ignoreLayout = true;
        }

        /// <summary>Fits the height to what is in it and returns it, in design units.</summary>
        public float Fit()
        {
            if (piece == null)
            {
                return 0f;
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(piece);
            float h = Mathf.Max(LayoutUtility.GetPreferredHeight(piece), LayoutUtility.GetMinHeight(piece));
            piece.sizeDelta = new Vector2(pieceWidth, h);
            return h * piece.localScale.y;
        }

        public void GiveBack()
        {
            Skin.GiveBack();
            foreach (KeyValuePair<Transform, Vector3> screen in hidden)
            {
                if (screen.Key != null)
                {
                    screen.Key.localScale = screen.Value;
                }
            }
            foreach (KeyValuePair<LayoutElement, bool> element in ignoring)
            {
                if (element.Key != null)
                {
                    element.Key.ignoreLayout = element.Value;
                }
            }
            foreach (LayoutElement element in added)
            {
                // At once: a screen hidden again in the same frame would take this one for its own.
                UnityEngine.Object.DestroyImmediate(element);
            }
            hidden.Clear();
            ignoring.Clear();
            added.Clear();
            if (piece != null && parent != null)
            {
                piece.SetParent(parent, false);
                piece.SetSiblingIndex(index);
                piece.anchorMin = anchorMin;
                piece.anchorMax = anchorMax;
                piece.pivot = pivot;
                piece.anchoredPosition = position;
                piece.sizeDelta = size;
                piece.localScale = scale;
            }
            piece = null;
            parent = null;
        }
    }
}
