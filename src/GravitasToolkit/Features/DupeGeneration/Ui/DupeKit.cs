using System;
using GravitasToolkit.Core;
using GravitasToolkit.Core.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features.DupeGeneration.Ui
{
    /// <summary>Colours only the Duplicant customiser draws (the shared ones are in <see cref="UiPalette"/>).</summary>
    internal static class DupeColors
    {
        public static readonly Color WellBorder = UiPalette.Hex(0x23262f);
        public static readonly Color SectionHead = UiPalette.Hex(0x3a3f52);
        public static readonly Color RowHover = UiPalette.Hex(0x262935);
        public static readonly Color Slot = UiPalette.Hex(0x262935);
        public static readonly Color SlotBorder = UiPalette.Hex(0x1a1c23);
        public static readonly Color SlotHover = UiPalette.Hex(0x303444);
        public static readonly Color Current = UiPalette.Hex(0x2a2533);
        public static readonly Color CardPink = UiPalette.Hex(0x8b4a6b);
        public static readonly Color CardBorder = UiPalette.Hex(0x0d0f15);
        public static readonly Color CardBack = UiPalette.Hex(0x1d2230);
        public static readonly Color CardSection = UiPalette.Hex(0x2c3242);
        public static readonly Color CardValue = UiPalette.Hex(0xa3a8b9);
        public static readonly Color CardSub = UiPalette.Hex(0xb9bdcb);
        public static readonly Color PortraitBlue = UiPalette.Hex(0x1f64b4);
        public static readonly Color PortraitBionic = UiPalette.Hex(0x5a3778);
        public static readonly Color FxText = UiPalette.Hex(0xc0c3d0);
        public static readonly Color PillBack = new Color(1f, 1f, 1f, 0.08f);
        public static readonly Color PillText = UiPalette.Hex(0xe2e4ec);
        public static readonly Color DashLine = UiPalette.Hex(0x4b5064);
        public static readonly Color SortHover = UiPalette.Hex(0x5a3046);
        public static readonly Color Underline = new Color(1f, 1f, 1f, 0.45f);
        public static readonly Color UnderlineHover = new Color(1f, 1f, 1f, 0.85f);
        public static readonly Color Hover = new Color(1f, 1f, 1f, 0.08f);
        public static readonly Color RemoveHoverIcon = UiPalette.Hex(0xff8a8a);
        public static readonly Color ChipBack = new Color(0.08f, 0.09f, 0.16f, 0.6f);
        public static readonly Color ChipOutline = new Color(1f, 1f, 1f, 0.45f);
        public static readonly Color CaretBack = UiPalette.Hex(0x2b2f3c);
        public static readonly Color Caret = UiPalette.Hex(0xcfd3e0);
        public static readonly Color NameHover = new Color(1f, 1f, 1f, 0.12f);
        public static readonly Color ValueHover = new Color(1f, 1f, 1f, 0.05f);
        public static readonly Color ChooserHead = UiPalette.Hex(0x2c2f3c);
        public static readonly Color PointsOpen = new Color(0.79f, 0.45f, 0.62f, 0.22f);
        public static readonly Color PictureBack = UiPalette.Hex(0x24497a);
    }

    /// <summary>
    /// Builders with absolute top-left placement (x right, y down, in the window's units) and text placed by its
    /// baseline: every label is top-aligned and positioned so that its first baseline lands on the row's baseline,
    /// measured from TMP's own layout (so labels of one row share a baseline at any UI scale and any size).
    /// </summary>
    internal static class DupeUi
    {
        private static Sprite dots;

        /// <summary>A one-line label, never cut: top-aligned, no ellipsis; place it with <see cref="At"/>.</summary>
        public static LocText Text(Transform parent, string name, string text, TextStyleSetting style, bool rich = false)
        {
            LocText t = UiKit.Text(parent, name, text, style, TextAlignmentOptions.TopLeft);
            t.overflowMode = TextOverflowModes.Overflow;
            t.richText = rich;
            return t;
        }

        /// <summary>Places a label so its first baseline is at <paramref name="baseline"/>; the width fits the text unless given.</summary>
        public static float At(LocText t, float x, float baseline, float width = -1f, TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
        {
            TextStyleSetting style = StyleOf(t);
            Vector2 m = style != null ? UiText.MetricsFor(style, t.text) : new Vector2(t.fontSize * 0.8f, t.fontSize * 1.25f);
            float w = width >= 0f ? width : UiText.Width(t);
            t.alignment = align;
            UiKit.Place(t.rectTransform, x, baseline - m.x, w, m.y + 2f);
            return w;
        }

        /// <summary>A wrapping label at a width; returns its height (the first baseline at <paramref name="baseline"/>).</summary>
        public static float Wrapped(LocText t, float x, float baseline, float width)
        {
            TextStyleSetting style = StyleOf(t);
            Vector2 m = style != null ? UiText.MetricsFor(style, t.text) : new Vector2(t.fontSize * 0.8f, t.fontSize * 1.25f);
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            t.alignment = TextAlignmentOptions.TopLeft;
            float h = Mathf.Max(m.y, UiText.WrappedHeight(t, width));
            UiKit.Place(t.rectTransform, x, baseline - m.x, width, h);
            return h;
        }

        /// <summary>Applies a style to an existing label (font, size, weight, colour) and remembers it for placement.</summary>
        public static void Restyle(LocText t, TextStyleSetting style)
        {
            t.font = style.sdfFont;
            t.fontSize = style.fontSize;
            t.fontStyle = style.style;
            t.color = style.textColor;
            if (!t.TryGetComponent(out DupeLabelStyle tag))
            {
                tag = t.gameObject.AddComponent<DupeLabelStyle>();
            }
            tag.Style = style;
        }

        /// <summary>A label that remembers its style, so <see cref="At"/> can place it by its baseline.</summary>
        public static LocText Styled(Transform parent, string name, string text, TextStyleSetting style, bool rich = false)
        {
            LocText t = Text(parent, name, text, style, rich);
            t.gameObject.AddComponent<DupeLabelStyle>().Style = style;
            return t;
        }

        private static TextStyleSetting StyleOf(LocText t)
        {
            return t != null && t.TryGetComponent(out DupeLabelStyle tag) ? tag.Style : null;
        }

        /// <summary>A square box for a game sprite, drawn by <see cref="UiIcon"/> so the art itself (not its padded rect) fills it.</summary>
        public static Image GameIcon(Transform parent, string name, float x, float y, float size)
        {
            RectTransform rt = UiKit.Rect(parent, name);
            UiKit.Place(rt, x, y, size, size);
            rt.gameObject.AddComponent<CanvasRenderer>();
            UiIcon icon = rt.gameObject.AddComponent<UiIcon>();
            icon.color = Color.white;
            icon.raycastTarget = false;
            return icon;
        }

        public static RectTransform Box(Transform parent, string name, float x, float y, float w, float h, Color colour, Sprite sprite = null, bool raycast = false)
        {
            RectTransform rt = UiKit.Rect(parent, name);
            UiKit.Place(rt, x, y, w, h);
            UiKit.Image(rt, colour, sprite, raycast);
            return rt;
        }

        /// <summary>A bordered rounded panel: an outer border colour and an inner fill inset by <paramref name="border"/>.</summary>
        public static RectTransform Framed(Transform parent, string name, float x, float y, float w, float h, Color border, Color fill, float inset = 1f, bool raycast = true)
        {
            RectTransform rt = Box(parent, name, x, y, w, h, border, UiGlyphs.Rounded, raycast);
            RectTransform inner = UiKit.Fill(rt, "Inner", inset, inset, inset, inset);
            UiKit.Image(inner, fill, UiGlyphs.Rounded, raycast);
            return rt;
        }

        /// <summary>A thin dotted line (the rename and points underline), tiled so the dots keep their size at any width.</summary>
        public static Image Dotted(Transform parent, string name)
        {
            RectTransform rt = UiKit.Rect(parent, name);
            Image image = UiKit.Image(rt, DupeColors.Underline, DotSprite());
            image.type = Image.Type.Tiled;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>
        /// Prepares a <see cref="Dotted"/> line for placing: returns its thickness in its own local units, one canvas unit
        /// (1 px at 100 % UI scale on 1080p, scaling with the UI scale), and sizes the tiled dots to 2 canvas units on, 2 off.
        /// Without this the dot sprite's 2 px-per-unit tiled against the canvas' 100 reference units into long dashes, and a
        /// line inside a scaled text (the card title) came out several pixels thick.
        /// </summary>
        public static float Hairline(Image line)
        {
            Canvas canvas = line.canvas != null ? line.canvas.rootCanvas : null;
            Transform parent = line.transform.parent != null ? line.transform.parent : line.transform;
            float local = parent.lossyScale.y;
            float h = canvas != null && local > 0f ? canvas.transform.lossyScale.y / local : 1f;
            float basePpu = line.sprite != null && canvas != null ? line.sprite.pixelsPerUnit / canvas.referencePixelsPerUnit : 0.02f;
            line.pixelsPerUnitMultiplier = 1f / Mathf.Max(0.0001f, basePpu * h);
            return h;
        }

        private static Sprite DotSprite()
        {
            if (dots != null)
            {
                return dots;
            }
            // 4 x 1 texels: two lit, two clear; 2 texels per unit so a dot is one unit long and the line one unit thick.
            var tex = new Texture2D(4, 2, TextureFormat.RGBA32, false)
            {
                name = "GravitasToolkitDupeDots",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var px = new Color32[8];
            for (int y = 0; y < 2; y++)
            {
                for (int x = 0; x < 4; x++)
                {
                    px[y * 4 + x] = new Color32(255, 255, 255, (byte)(x < 2 ? 255 : 0));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            dots = Sprite.Create(tex, new Rect(0f, 0f, 4f, 2f), new Vector2(0f, 1f), 2f, 0u, SpriteMeshType.FullRect);
            dots.hideFlags = HideFlags.HideAndDontSave;
            return dots;
        }

        public static void Show(Component c, bool show)
        {
            if (c != null && c.gameObject.activeSelf != show)
            {
                c.gameObject.SetActive(show);
            }
        }

        /// <summary>The trait or interest colour of the game's card.</summary>
        public static Color TraitColour(DupeTraitInfo t) => t != null && t.Positive ? UiPalette.Positive : UiPalette.Negative;
    }

    /// <summary>The text style a label was made with (its line metrics place it by baseline).</summary>
    internal sealed class DupeLabelStyle : MonoBehaviour
    {
        public TextStyleSetting Style;
    }
}
