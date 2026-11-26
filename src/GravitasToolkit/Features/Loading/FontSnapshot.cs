using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;

namespace GravitasToolkit.Features.Loading
{
    /// <summary>Copies game textures into plain memory. Main thread only.</summary>
    internal static class TextureReader
    {
        /// <summary>
        /// Reads any texture, readable or not, by drawing it to a temporary render target first.
        /// Rows come back bottom-up, as Unity stores them.
        /// </summary>
        public static Color32[] ReadPixels(Texture texture, bool linear)
        {
            int width = texture.width, height = texture.height;
            RenderTexture target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32,
                linear ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.Default);
            RenderTexture previous = RenderTexture.active;
            Texture2D copy = null;
            try
            {
                Graphics.Blit(texture, target);
                RenderTexture.active = target;
                copy = new Texture2D(width, height, TextureFormat.RGBA32, false, linear);
                copy.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                return copy.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                if (copy != null)
                {
                    UnityEngine.Object.Destroy(copy);
                }
            }
        }

        /// <summary>Converts Unity pixels (bottom-up, straight alpha) to a top-down premultiplied image.</summary>
        public static Bitmap32 ToBitmap(Color32[] pixels, int width, int height, bool opaque)
        {
            Bitmap32 bitmap = new Bitmap32(width, height);
            uint[] dst = bitmap.Pixels;
            for (int y = 0; y < height; y++)
            {
                int srcRow = (height - 1 - y) * width;
                int dstRow = y * width;
                for (int x = 0; x < width; x++)
                {
                    Color32 c = pixels[srcRow + x];
                    uint a = opaque ? 255u : c.a;
                    uint r = c.r * a / 255, g = c.g * a / 255, b = c.b * a / 255;
                    dst[dstRow + x] = (a << 24) | (r << 16) | (g << 8) | b;
                }
            }
            return bitmap;
        }

        public static Bitmap32 Read(Texture texture)
        {
            return ToBitmap(ReadPixels(texture, false), texture.width, texture.height, false);
        }
    }

    /// <summary>
    /// What the loading-screen thread needs to write text in the game's own font: the font's glyph
    /// atlas (a signed distance field) and the measurements of the characters that will be used.
    /// Captured on the main thread, then read-only.
    /// </summary>
    internal sealed class FontSnapshot
    {
        private struct GlyphInfo
        {
            public float X, Y, W, H;            // rectangle in the atlas, top-down, without padding
            public float BearingX, BearingY;    // from the pen position to the glyph's top-left, in font units
            public float Advance;
            public float Scale;
        }

        private readonly Dictionary<char, GlyphInfo> glyphs = new Dictionary<char, GlyphInfo>();
        private byte[] atlas;
        private int atlasWidth, atlasHeight;
        private float pointSize;
        private float padding;

        /// <summary>Distance from the top of a line to its baseline, per unit of text size.</summary>
        public float Ascent { get; private set; }

        private FontSnapshot() { }

        /// <summary>Returns null when the font cannot be used this way (not a distance-field font, unreadable atlas).</summary>
        public static FontSnapshot Capture(TMP_FontAsset font, IEnumerable<string> texts)
        {
            if (font == null || font.atlasTexture == null || font.faceInfo.pointSize <= 0)
            {
                return null;
            }
            Texture2D texture = font.atlasTexture;
            FontSnapshot snapshot = new FontSnapshot
            {
                atlasWidth = texture.width,
                atlasHeight = texture.height,
                pointSize = font.faceInfo.pointSize,
                padding = font.atlasPadding,
                Ascent = font.faceInfo.ascentLine / font.faceInfo.pointSize,
            };

            // A dynamic font only has the characters it has drawn so far: ask for the ones needed.
            HashSet<char> wanted = new HashSet<char>();
            foreach (string text in texts)
            {
                foreach (char c in text)
                {
                    wanted.Add(c);
                }
            }
            font.HasCharacters(new string(new List<char>(wanted).ToArray()), out uint[] _, false, true);

            foreach (char c in wanted)
            {
                if (!font.characterLookupTable.TryGetValue(c, out TMP_Character character) || character.glyph == null
                    || character.glyph.atlasIndex != 0)
                {
                    continue;
                }
                Glyph glyph = character.glyph;
                GlyphRect rect = glyph.glyphRect;
                GlyphMetrics metrics = glyph.metrics;
                snapshot.glyphs[c] = new GlyphInfo
                {
                    X = rect.x,
                    Y = snapshot.atlasHeight - (rect.y + rect.height),
                    W = rect.width,
                    H = rect.height,
                    BearingX = metrics.horizontalBearingX,
                    BearingY = metrics.horizontalBearingY,
                    Advance = metrics.horizontalAdvance,
                    Scale = character.scale * glyph.scale,
                };
            }

            // Read after the characters were added, so new glyphs are in the copy.
            Color32[] pixels = TextureReader.ReadPixels(texture, true);
            bool inRed = texture.format == TextureFormat.R8 || texture.format == TextureFormat.R16;
            byte[] field = new byte[pixels.Length];
            int width = snapshot.atlasWidth, height = snapshot.atlasHeight;
            bool any = false;
            for (int y = 0; y < height; y++)
            {
                int srcRow = (height - 1 - y) * width;
                int dstRow = y * width;
                for (int x = 0; x < width; x++)
                {
                    Color32 c = pixels[srcRow + x];
                    byte value = inRed ? c.r : c.a;
                    field[dstRow + x] = value;
                    any |= value > 16 && value < 240;
                }
            }
            if (!any)
            {
                // No intermediate values: not a distance field (or the channel guess is wrong).
                return null;
            }
            snapshot.atlas = field;
            return snapshot;
        }

        public bool CanDraw(string text)
        {
            foreach (char c in text)
            {
                if (!glyphs.ContainsKey(c))
                {
                    return false;
                }
            }
            return true;
        }

        public float Measure(string text, float size)
        {
            float width = 0f;
            foreach (char c in text)
            {
                if (glyphs.TryGetValue(c, out GlyphInfo glyph))
                {
                    width += glyph.Advance * glyph.Scale * size / pointSize;
                }
            }
            return width;
        }

        /// <summary>Draws one line. (x, top) is the top-left of the line box; size is the text size in screen pixels.</summary>
        public void Draw(Canvas canvas, string text, float x, float top, float size, uint argb)
        {
            float baseline = top + Ascent * size;
            float pen = x;
            foreach (char c in text)
            {
                if (!glyphs.TryGetValue(c, out GlyphInfo glyph))
                {
                    continue;
                }
                float scale = glyph.Scale * size / pointSize;
                if (glyph.W > 0f && glyph.H > 0f)
                {
                    // The field extends "padding" atlas pixels around the glyph; include it so edges are not clipped.
                    canvas.DrawSdfGlyph(atlas, atlasWidth, atlasHeight,
                        glyph.X - padding, glyph.Y - padding, glyph.W + 2f * padding, glyph.H + 2f * padding,
                        pen + (glyph.BearingX - padding) * scale, baseline - (glyph.BearingY + padding) * scale,
                        (glyph.W + 2f * padding) * scale, (glyph.H + 2f * padding) * scale,
                        (padding + 1f) * scale / 255f, argb);
                }
                pen += glyph.Advance * scale;
            }
        }
    }
}
