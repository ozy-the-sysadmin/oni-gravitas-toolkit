using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.Blueprints.Ui
{
    /// <summary>
    /// The marker of our box tools on the cell under the cursor: the brackets of the game's own tool markers around the
    /// icon of the tool's button. A white mask, as the game's are; the marker's material colours it.
    /// </summary>
    internal static class BpToolMarker
    {
        private const int Size = 256;
        private const int IconSize = 164;

        // The brackets of the game's markers, in pixels of their 256x256 texture.
        private const int FrameStart = 3;
        private const int FrameEnd = 253;
        private const int FrameWidth = 8;
        private const int CornerLength = 32;
        private const int DashStart = 112;
        private const int DashEnd = 144;

        // Brightness of the icon's outlines (cut out of the mask) and of its paper (kept).
        private const float OutlineBrightness = 0.3f;
        private const float PaperBrightness = 0.55f;

        private static readonly Dictionary<Sprite, Texture2D> textures = new Dictionary<Sprite, Texture2D>();

        /// <summary>Shows the marker on the tool's own copy of a game marker. Without a texture nothing is shown.</summary>
        public static void Apply(GameObject visualizer, Sprite icon)
        {
            if (visualizer == null || icon == null)
            {
                return;
            }
            Texture2D texture = null;
            try
            {
                if (!textures.TryGetValue(icon, out texture))
                {
                    textures[icon] = texture = Make(icon);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.Ui.ToolMarker", e);
            }
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            foreach (MeshRenderer renderer in visualizer.GetComponentsInChildren<MeshRenderer>(true))
            {
                renderer.enabled = texture != null;
                if (texture != null)
                {
                    renderer.GetPropertyBlock(block);
                    block.SetTexture("_MainTex", texture);
                    renderer.SetPropertyBlock(block);
                }
            }
        }

        private static Texture2D Make(Sprite icon)
        {
            Texture2D source = Read(icon);
            float scale = IconSize / (float)Mathf.Max(source.width, source.height);
            int width = Mathf.RoundToInt(source.width * scale);
            int height = Mathf.RoundToInt(source.height * scale);
            Color32[] pixels = new Color32[Size * Size];
            int left = (Size - width) / 2;
            int bottom = (Size - height) / 2;
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    byte alpha = InFrame(x, y) || InFrame(y, x) ? byte.MaxValue : (byte)0;
                    int ix = x - left;
                    int iy = y - bottom;
                    if (ix >= 0 && ix < width && iy >= 0 && iy < height)
                    {
                        Color colour = source.GetPixelBilinear((ix + 0.5f) / width, (iy + 0.5f) / height);
                        alpha = (byte)(255f * colour.a * Mathf.InverseLerp(OutlineBrightness, PaperBrightness, colour.grayscale));
                    }
                    pixels[y * Size + x] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, alpha);
                }
            }
            UnityEngine.Object.Destroy(source);
            Texture2D made = new Texture2D(Size, Size, TextureFormat.RGBA32, true)
            {
                name = "GravitasToolkitToolMarker",
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            made.SetPixels32(pixels);
            made.Apply(true, true);
            return made;
        }

        /// <summary>The left and right edges' brackets; with the coordinates swapped, the bottom and top ones.</summary>
        private static bool InFrame(int across, int along)
        {
            bool onEdge = (across >= FrameStart && across < FrameStart + FrameWidth) || (across >= FrameEnd - FrameWidth && across < FrameEnd);
            return onEdge && ((along >= FrameStart && along < FrameStart + CornerLength)
                || (along >= DashStart && along < DashEnd)
                || (along >= FrameEnd - CornerLength && along < FrameEnd));
        }

        /// <summary>
        /// A readable copy of a sprite's part of its atlas, which itself is not readable. The atlas is copied whole and the
        /// part cut from the copy: a blit's own scale and offset are not honoured everywhere.
        /// </summary>
        private static Texture2D Read(Sprite sprite)
        {
            Texture atlas = sprite.texture;
            Rect part = sprite.textureRect;
            RenderTexture target = RenderTexture.GetTemporary(atlas.width, atlas.height, 0, RenderTextureFormat.ARGB32);
            RenderTexture previous = RenderTexture.active;
            try
            {
                Graphics.Blit(atlas, target);
                RenderTexture.active = target;
                Texture2D copy = new Texture2D((int)part.width, (int)part.height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                copy.ReadPixels(new Rect((int)part.x, (int)part.y, copy.width, copy.height), 0, 0, false);
                copy.Apply(false);
                return copy;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }
    }
}
