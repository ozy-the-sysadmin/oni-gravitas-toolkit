using System.Collections.Generic;
using OniKit.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Borrows one of the game's own side screens' bodies for the card: moved in, stretched to the card's width, its plain
    /// backs cleared so the card shows through; put back exactly as it was afterwards. The controls stay the game's (or
    /// another mod's), so every building keeps all its settings.
    /// </summary>
    internal sealed class PcEmbed
    {
        private readonly Dictionary<Image, Color> images = new Dictionary<Image, Color>();
        private readonly Dictionary<Mask, bool> masks = new Dictionary<Mask, bool>();
        private readonly Dictionary<LocText, Color> texts = new Dictionary<LocText, Color>();
        private readonly Dictionary<Transform, Vector3> hidden = new Dictionary<Transform, Vector3>();
        private readonly Dictionary<LayoutElement, bool> ignoring = new Dictionary<LayoutElement, bool>();
        private readonly List<RectTransform> plates = new List<RectTransform>();
        private readonly List<LayoutElement> added = new List<LayoutElement>();
        private static readonly Color PlateColour = new Color32(0xe6, 0xe8, 0xee, 0xff);

        /// <summary>How wide the game lays its side screens out.</summary>
        private const float GameWidth = 348f;

        private static readonly List<Mask> maskList = new List<Mask>();
        private static readonly List<Image> imageList = new List<Image>();
        private static readonly List<LocText> textList = new List<LocText>();

        private RectTransform piece;
        private Transform parent;
        private int index;
        private Vector2 anchorMin, anchorMax, pivot, position, size;
        private Vector3 scale;

        public RectTransform Piece => piece;

        /// <summary>Moves the piece into <paramref name="holder"/>, <paramref name="w"/> design units wide.</summary>
        public void Take(RectTransform game, RectTransform holder, float w)
        {
            if (piece == game && game.parent == holder)
            {
                return;
            }
            GiveBack();
            piece = game;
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
            float k = w / GameWidth;
            game.localScale = Vector3.one * k;
            game.anchorMin = game.anchorMax = game.pivot = new Vector2(0f, 1f);
            game.anchoredPosition = Vector2.zero;
            game.sizeDelta = new Vector2(GameWidth, game.sizeDelta.y);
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
            piece.sizeDelta = new Vector2(GameWidth, h);
            return h * piece.localScale.y;
        }

        /// <summary>
        /// Clears the game's plain panel backs and lightens the dark texts left without a light back. Called again and again:
        /// rows come later, and a chosen button gets its light back.
        /// </summary>
        public void Recolour()
        {
            if (piece == null)
            {
                return;
            }
            PcTheme t = PcTheme.Current;
            piece.GetComponentsInChildren(false, maskList);
            foreach (Mask mask in maskList)
            {
                if (!masks.ContainsKey(mask) && !OnControl(mask.transform))
                {
                    // Not by its colour: a mask drawn clear cuts everything in it.
                    masks[mask] = mask.showMaskGraphic;
                    mask.showMaskGraphic = false;
                }
            }
            piece.GetComponentsInChildren(false, imageList);
            foreach (Image image in imageList)
            {
                if (!images.ContainsKey(image) && IsBack(image))
                {
                    images[image] = image.color;
                    image.color = IsTitle(image) ? PcTheme.A(t.Ink, 0.08f) : Color.clear;
                }
            }
            piece.GetComponentsInChildren(false, textList);
            bool lightTheme = t.T1.grayscale < 0.5f;
            foreach (LocText text in textList)
            {
                bool changed = texts.TryGetValue(text, out Color own);
                bool readable = lightTheme || OnLight(text.transform);
                if (changed && readable)
                {
                    text.color = own;
                    texts.Remove(text);
                }
                else if (changed && !readable && text.color.grayscale < 0.45f)
                {
                    // The game writes this colour every frame: the text gets a light back instead.
                    AddPlate(text.transform);
                }
                else if (!readable && text.color.grayscale < 0.45f && text.color.a > 0f)
                {
                    texts[text] = text.color;
                    text.color = t.T1;
                }
            }
        }

        /// <summary>A light back under a text, inside the frame it stands in if there is one.</summary>
        private void AddPlate(Transform text)
        {
            Transform row = text.parent;
            for (Transform at = text; at.parent != null && at.parent != piece; at = at.parent)
            {
                bool framed = false;
                for (int i = 0; i < at.GetSiblingIndex(); i++)
                {
                    framed |= at.parent.GetChild(i).TryGetComponent(out Image image) && IsFrame(image.sprite);
                }
                if (framed)
                {
                    row = at.parent;
                    break;
                }
            }
            RectTransform plate = UiKit.Fill(row, "Plate");
            plate.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            UiKit.Image(plate, PlateColour);
            plate.SetAsFirstSibling();
            plates.Add(plate);
        }

        /// <summary>The nearest filled back under a text is a light one.</summary>
        private bool OnLight(Transform text)
        {
            for (Transform at = text; at != null && at != piece; at = at.parent)
            {
                Transform above = at.parent;
                for (int i = at.GetSiblingIndex() - 1; i >= 0; i--)
                {
                    if (above.GetChild(i).TryGetComponent(out Image beside) && Fills(beside, (RectTransform)text))
                    {
                        return beside.color.grayscale > 0.5f;
                    }
                }
                if (above != null && above.TryGetComponent(out Image behind) && Fills(behind, (RectTransform)text))
                {
                    return behind.color.grayscale > 0.5f;
                }
            }
            return false;
        }

        private static bool Fills(Image image, RectTransform text)
        {
            RectTransform rt = image.rectTransform;
            return image.isActiveAndEnabled && image.color.a > 0.5f && rt.rect.width > text.rect.width * 0.8f
                && rt.rect.Contains(rt.InverseTransformPoint(text.TransformPoint(text.rect.center)))
                && !(image.TryGetComponent(out Mask mask) && !mask.showMaskGraphic) && !IsFrame(image.sprite);
        }

        /// <summary>The game's sprites that are only an edge.</summary>
        private static bool IsFrame(Sprite sprite)
        {
            return sprite != null && (sprite.name.IndexOf("outline", System.StringComparison.OrdinalIgnoreCase) >= 0
                || sprite.name.StartsWith("iconSquareSplice", System.StringComparison.Ordinal));
        }

        private static bool IsBack(Image image)
        {
            return !OnControl(image.transform) && !image.TryGetComponent(out Mask _) && image.rectTransform.rect.width > 180f
                && (image.sprite == null || IsTitle(image) || image.sprite.name.StartsWith("web_box", System.StringComparison.Ordinal)
                    || image.sprite.name.StartsWith("web_rounded", System.StringComparison.Ordinal));
        }

        private static bool IsTitle(Image image) => image.sprite != null && (image.sprite.name == "web_title" || image.sprite.name == "web_stack");

        /// <summary>Part of something the player presses or types in.</summary>
        private static bool OnControl(Transform t)
        {
            return t.GetComponentInParent<KButton>() != null || t.GetComponentInParent<MultiToggle>() != null || t.GetComponentInParent<Selectable>() != null;
        }

        public void GiveBack()
        {
            foreach (KeyValuePair<Image, Color> image in images)
            {
                if (image.Key != null)
                {
                    image.Key.color = image.Value;
                }
            }
            foreach (KeyValuePair<Mask, bool> mask in masks)
            {
                if (mask.Key != null)
                {
                    mask.Key.showMaskGraphic = mask.Value;
                }
            }
            masks.Clear();
            foreach (RectTransform plate in plates)
            {
                UiKit.Destroy(plate);
            }
            plates.Clear();
            foreach (KeyValuePair<LocText, Color> text in texts)
            {
                if (text.Key != null)
                {
                    text.Key.color = text.Value;
                }
            }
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
                UnityEngine.Object.Destroy(element);
            }
            images.Clear();
            texts.Clear();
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
