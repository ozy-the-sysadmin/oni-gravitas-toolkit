using System.Collections.Generic;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The panel shapes of the PC interface, painted once per size and 9-sliced: a rounded rectangle (radius from the
    /// theme), the same with two cut corners (Gravitas: top-left and bottom-right), their outlines, a pill and a disc.
    /// Painted at twice the design size (200 pixels per unit) so edges stay sharp at 4K; one texture pixel row of
    /// anti-aliasing.
    /// </summary>
    internal static class PcShapes
    {
        private const int Oversample = 2;
        private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        /// <summary>The filled panel shape of radius <paramref name="radius"/> (or cut corners of size <paramref name="cut"/>).</summary>
        public static Sprite Fill(float radius, float cut) => Shape(Corner(radius), cut, 0f);

        /// <summary>The outline of the same shape, <paramref name="width"/> design units wide.</summary>
        public static Sprite Outline(float radius, float cut, float width) => Shape(Corner(radius), cut, Mathf.Max(0.5f, width));

        /// <summary>A shape with round ends in every theme: a switch, a badge.</summary>
        public static Sprite Round(float radius) => Shape(radius, 0f, 0f);

        /// <summary>The largest corner that is not meant as round.</summary>
        private const float LargestCorner = 12f;

        private static float Corner(float radius)
        {
            float most = PcTheme.Current.Corner;
            return most > 0f && radius <= LargestCorner ? Mathf.Min(radius, most) : radius;
        }

        /// <summary>A pill (fully round ends): the speed buttons.</summary>
        public static Sprite Pill => Shape(24f, 0f, 0f);

        private static Sprite Shape(float radius, float cut, float outline)
        {
            radius = Mathf.Max(0f, Mathf.Round(radius * 2f) / 2f);
            cut = Mathf.Max(0f, Mathf.Round(cut));
            string key = radius + "/" + cut + "/" + outline;
            if (cache.TryGetValue(key, out Sprite sprite) && sprite != null)
            {
                return sprite;
            }
            float corner = Mathf.Max(radius, cut);
            int border = Mathf.CeilToInt((corner + 2f) * Oversample);
            int size = border * 2 + 4;
            float r = radius * Oversample, c = cut * Oversample, w = outline * Oversample;
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Signed distance to the shape's edge (negative inside), pixel centres.
                    float d = Distance(x + 0.5f, y + 0.5f, size, r, c);
                    float a = outline > 0f ? Mathf.Clamp01(0.5f - d) * Mathf.Clamp01(0.5f + d + w) : Mathf.Clamp01(0.5f - d);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "PcHudShape_" + key,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            sprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f * Oversample, 0u,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            sprite.name = tex.name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            cache[key] = sprite;
            return sprite;
        }

        /// <summary>
        /// Distance from (px, py) to the edge of a size x size box with rounded corners of radius r, or with the top-left
        /// and bottom-right corners cut by c (texture y is up: top-left is high y).
        /// </summary>
        private static float Distance(float px, float py, int size, float r, float c)
        {
            float half = size / 2f;
            float qx = Mathf.Abs(px - half) - half, qy = Mathf.Abs(py - half) - half;
            float box;
            if (r > 0f)
            {
                float ax = qx + r, ay = qy + r;
                float outside = new Vector2(Mathf.Max(ax, 0f), Mathf.Max(ay, 0f)).magnitude;
                box = outside + Mathf.Min(Mathf.Max(ax, ay), 0f) - r;
            }
            else
            {
                box = Mathf.Max(qx, qy);
            }
            if (c > 0f)
            {
                // Top-left (x small, y large) and bottom-right (x large, y small) cuts: the line x' + y' = c from the corner.
                bool topLeft = px < half && py > half;
                bool bottomRight = px > half && py < half;
                if (topLeft || bottomRight)
                {
                    float cx = topLeft ? px : size - px;
                    float cy = topLeft ? size - py : py;
                    float diag = (c - cx - cy) / 1.41421356f;
                    box = Mathf.Max(box, diag);
                }
            }
            return box;
        }
    }
}
