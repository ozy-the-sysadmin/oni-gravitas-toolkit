using UnityEngine;

namespace GravitasToolkit.Core.Ui
{
    /// <summary>Colour helpers shared by the windows drawn in code.</summary>
    internal static class UiPalette
    {
        /// <summary>A colour from 0xRRGGBB.</summary>
        public static Color Hex(int rgb, float alpha = 1f)
        {
            return new Color(((rgb >> 16) & 0xff) / 255f, ((rgb >> 8) & 0xff) / 255f, (rgb & 0xff) / 255f, alpha);
        }

        public static Color WithAlpha(Color c, float a)
        {
            c.a = a;
            return c;
        }
    }
}
