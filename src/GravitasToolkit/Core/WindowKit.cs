using TMPro;
using UnityEngine;

namespace GravitasToolkit.Core
{
    /// <summary>
    /// Colours the mod's own windows (New colony, Duplicant customiser, Blueprints) share and the kit's
    /// <see cref="UiPalette"/> does not have. A row's hover in their lists is <see cref="UiPalette.FlatHover"/>.
    /// </summary>
    internal static class WindowColors
    {
        /// <summary>A section's or a side panel's heading bar.</summary>
        public static readonly Color SectionHead = UiPalette.Hex(0x3a3f52);
        /// <summary>A text button that reads as a link (open folder, undo, clear).</summary>
        public static readonly Color Link = UiPalette.Hex(0x9fc6f5);
    }

    /// <summary>Builders the mod's own windows share (top-left placement, y down).</summary>
    internal static class WindowUi
    {
        public static RectTransform Box(Transform parent, string name, float x, float y, float w, float h, Color colour, Sprite sprite = null, bool raycast = false)
        {
            RectTransform rt = UiKit.Rect(parent, name);
            UiKit.Place(rt, x, y, w, h);
            UiKit.Image(rt, colour, sprite, raycast);
            return rt;
        }

        /// <summary>Makes a label wrap at a width with its top at <paramref name="top"/>; returns its height (at least <paramref name="minHeight"/>).</summary>
        public static float Wrapped(LocText t, float x, float top, float width, float minHeight = 0f)
        {
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            t.alignment = TextAlignmentOptions.TopLeft;
            float h = Mathf.Max(minHeight, UiText.WrappedHeight(t, width));
            UiKit.Place(t.rectTransform, x, top, width, h);
            return h;
        }
    }
}
