using System.Collections.Generic;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Tells the game's one-colour white pictures (drawn for dark buttons) from its coloured ones: on a white page a theme
    /// draws the white ones dark (<see cref="PcTheme.WhiteIcons"/>). Each picture is looked at once, small.
    /// </summary>
    internal static class PcWhite
    {
        private const int Size = 32;
        private const float Solid = 0.47f;
        private const float Light = 0.8f;
        private const float Grey = 0.1f;

        private static readonly Dictionary<Sprite, bool> known = new Dictionary<Sprite, bool>();
        private static Texture2D small;

        public static bool Is(Sprite sprite)
        {
            if (sprite == null)
            {
                return false;
            }
            if (!known.TryGetValue(sprite, out bool white))
            {
                known[sprite] = white = Look(sprite);
            }
            return white;
        }

        private static bool Look(Sprite sprite)
        {
            Texture2D from = sprite.texture;
            // The signs drawn by the mod get the colour their place gives them.
            if (from == null || sprite.name.StartsWith("UiGlyph_", System.StringComparison.Ordinal))
            {
                return false;
            }
            Rect part = sprite.packed && sprite.packingMode == SpritePackingMode.Tight ? sprite.rect : sprite.textureRect;
            RenderTexture before = RenderTexture.active;
            RenderTexture target = RenderTexture.GetTemporary(Size, Size, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(from, target, new Vector2(part.width / from.width, part.height / from.height), new Vector2(part.x / from.width, part.y / from.height));
            RenderTexture.active = target;
            if (small == null)
            {
                small = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            }
            small.ReadPixels(new Rect(0f, 0f, Size, Size), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(target);
            int solid = 0, white = 0;
            foreach (Color c in small.GetPixels())
            {
                if (c.a > Solid)
                {
                    solid++;
                    float least = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
                    white += least > Light && Mathf.Max(c.r, Mathf.Max(c.g, c.b)) - least < Grey ? 1 : 0;
                }
            }
            return solid > 0 && white > 0.9f * solid;
        }
    }
}
