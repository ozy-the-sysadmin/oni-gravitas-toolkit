using System;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The clock icon's three sprites, made once per game run: the frame rate meter's circle (the game's icon_clock with
    /// its needle left out) and an hour and a minute hand, each pointing up from the centre on a canvas of the circle's
    /// size, so turning the hand's image about its centre sets the time. The hands are as wide as the circle's line, with
    /// round ends, like the needle they replace. Without the game's sprite the circle is drawn with the same proportions.
    /// </summary>
    internal static class ClockFace
    {
        private const string RingSprite = "icon_clock";
        /// <summary>The icons' size in pixels: shown at about 25, with mipmaps.</summary>
        private const int ReadSize = 64;
        private const int DefaultSize = ReadSize;
        /// <summary>The game's sprite's line width as a share of its size (30 of 256), for the drawn fallback.</summary>
        private const float DefaultLine = 30f / 256f;
        private const float HourLength = 0.48f;
        private const float MinuteLength = 0.70f;

        private static Sprite ring;
        private static Sprite hourHand;
        private static Sprite minuteHand;

        public static Sprite Ring
        {
            get
            {
                Build();
                return ring;
            }
        }

        public static Sprite HourHand
        {
            get
            {
                Build();
                return hourHand;
            }
        }

        public static Sprite MinuteHand
        {
            get
            {
                Build();
                return minuteHand;
            }
        }

        private static void Build()
        {
            if (ring != null && hourHand != null && minuteHand != null)
            {
                return;
            }
            Color32[] pixels = null;
            int size = DefaultSize;
            try
            {
                pixels = ReadSprite(Assets.GetSprite(RingSprite), out size);
            }
            catch (Exception e)
            {
                Log.WarnOnce("RealTimeClock.Ring", e);
            }
            float line;
            if (pixels != null && Measure(pixels, size, out line))
            {
                KeepRing(pixels, size, line);
            }
            else
            {
                size = DefaultSize;
                line = size * DefaultLine;
                pixels = DrawRing(size, line);
            }
            float radius = size / 2f - line / 2f;
            ring = MakeSprite(pixels, size);
            hourHand = MakeSprite(DrawHand(size, line, radius * HourLength), size);
            minuteHand = MakeSprite(DrawHand(size, line, radius * MinuteLength), size);
        }

        /// <summary>
        /// A square sprite's pixels at about <see cref="ReadSize"/> pixels: the game's atlases cannot be read, so the whole
        /// atlas is drawn into a render texture scaled to that (its mipmaps smooth the reduction) and the sprite's square
        /// read back. A plain full copy is the one form every renderer, Moono included, honours.
        /// </summary>
        private static Color32[] ReadSprite(Sprite sprite, out int size)
        {
            size = 0;
            if (sprite == null || sprite.texture == null)
            {
                return null;
            }
            Rect rect = sprite.textureRect;
            int full = (int)rect.width;
            if (full <= 0 || (int)rect.height != full)
            {
                return null;
            }
            int reduce = Mathf.Max(1, full / ReadSize);
            size = full / reduce;
            Texture2D atlas = sprite.texture;
            RenderTexture target = RenderTexture.GetTemporary(atlas.width / reduce, atlas.height / reduce, 0, RenderTextureFormat.ARGB32);
            RenderTexture previous = RenderTexture.active;
            try
            {
                Graphics.Blit(atlas, target);
                RenderTexture.active = target;
                Texture2D copy = new Texture2D(size, size, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(rect.x / reduce, rect.y / reduce, size, size), 0, 0);
                Color32[] pixels = copy.GetPixels32();
                UnityEngine.Object.Destroy(copy);
                return pixels;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }

        /// <summary>The circle's line width: the opaque run from its left edge along the middle row.</summary>
        private static bool Measure(Color32[] pixels, int size, out float line)
        {
            int row = size / 2 * size;
            int run = 0;
            bool started = false;
            for (int x = 0; x < size; x++)
            {
                bool opaque = pixels[row + x].a > 128;
                if (opaque)
                {
                    started = true;
                    run++;
                }
                else if (started)
                {
                    break;
                }
            }
            line = run;
            return run >= 2 && run < size / 4;
        }

        /// <summary>Clears everything inside the circle's line (the needle), and makes the rest white.</summary>
        private static void KeepRing(Color32[] pixels, int size, float line)
        {
            float centre = size / 2f;
            float inner = centre - line - 1.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - centre, dy = y + 0.5f - centre;
                    int i = y * size + x;
                    byte alpha = dx * dx + dy * dy > inner * inner ? pixels[i].a : (byte)0;
                    pixels[i] = new Color32(255, 255, 255, alpha);
                }
            }
        }

        private static Color32[] DrawRing(int size, float line)
        {
            Color32[] pixels = new Color32[size * size];
            float centre = size / 2f;
            float radius = centre - line / 2f - 1f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - centre, dy = y + 0.5f - centre;
                    float distance = Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - radius) - line / 2f;
                    pixels[y * size + x] = White(distance);
                }
            }
            return pixels;
        }

        /// <summary>A round-ended bar from the centre straight up, <paramref name="length"/> long.</summary>
        private static Color32[] DrawHand(int size, float line, float length)
        {
            Color32[] pixels = new Color32[size * size];
            float centre = size / 2f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - centre;
                    float dy = y + 0.5f - centre - Mathf.Clamp(y + 0.5f - centre, 0f, length);
                    pixels[y * size + x] = White(Mathf.Sqrt(dx * dx + dy * dy) - line / 2f);
                }
            }
            return pixels;
        }

        /// <summary>White, opaque inside a shape (<paramref name="distance"/> under 0), smoothed over one pixel at its edge.</summary>
        private static Color32 White(float distance)
        {
            return new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - distance) * 255f));
        }

        private static Sprite MakeSprite(Color32[] pixels, int size)
        {
            // Mipmaps: the icon is drawn about 10 times smaller than the texture.
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontUnloadUnusedAsset,
            };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return sprite;
        }
    }
}
