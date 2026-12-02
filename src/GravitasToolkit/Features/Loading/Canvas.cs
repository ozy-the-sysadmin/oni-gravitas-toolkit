using System;

namespace GravitasToolkit.Features.Loading
{
    /// <summary>An image copied out of the game, ready for the software renderer: 0xAARRGGBB, colour premultiplied by alpha.</summary>
    internal sealed class Bitmap32
    {
        public readonly int Width;
        public readonly int Height;
        /// <summary>Row 0 is the top row.</summary>
        public readonly uint[] Pixels;

        public Bitmap32(int width, int height)
        {
            Width = width;
            Height = height;
            Pixels = new uint[width * height];
        }
    }

    /// <summary>
    /// A small software renderer over a 32-bit pixel buffer. It exists because the loading screen is
    /// drawn by a thread of its own while the game's main thread (and so all of Unity's rendering) is
    /// busy loading. Nothing here may touch a Unity object.
    ///
    /// The picture is kept in two layers: a fixed background, and the buffer shown on screen. Each
    /// frame only the area that changed (the "dirty" rectangle) is restored from the background and
    /// redrawn, so a 4K screen does not cost a full-screen copy per frame.
    /// </summary>
    internal sealed unsafe class Canvas
    {
        public readonly int Width;
        public readonly int Height;

        private readonly uint* front;
        private readonly uint[] background;

        /// <summary>A changed area of the current frame; X1 and Y1 are exclusive.</summary>
        public struct DirtyRect
        {
            public int X0, Y0, X1, Y1;
        }

        // The changed areas of the current frame. A few separate rectangles rather than one union:
        // a Duplicant at each end of the screen must not cost a full-width copy.
        private const int MaxDirty = 12;
        private readonly DirtyRect[] dirty = new DirtyRect[MaxDirty];
        private int dirtyCount;

        public Canvas(IntPtr pixels, int width, int height)
        {
            front = (uint*)pixels;
            Width = width;
            Height = height;
            background = new uint[width * height];
        }

        public int DirtyCount => dirtyCount;

        public DirtyRect GetDirty(int index)
        {
            return dirty[index];
        }

        // What the previous frame drew on: exactly the areas the next frame has to wipe before drawing again.
        private readonly DirtyRect[] last = new DirtyRect[MaxDirty];
        private int lastCount;

        /// <summary>Ends a frame: the changed areas are remembered for <see cref="RestoreLast"/>.</summary>
        public void ClearDirty()
        {
            Array.Copy(dirty, last, dirtyCount);
            lastCount = dirtyCount;
            dirtyCount = 0;
        }

        /// <summary>Starts a frame: puts the background back wherever the previous frame drew.</summary>
        public void RestoreLast()
        {
            for (int i = 0; i < lastCount; i++)
            {
                Restore(last[i].X0, last[i].Y0, last[i].X1, last[i].Y1);
            }
            lastCount = 0;
        }

        public void MarkDirty(int x0, int y0, int x1, int y1)
        {
            if (x0 < 0) x0 = 0;
            if (y0 < 0) y0 = 0;
            if (x1 > Width) x1 = Width;
            if (y1 > Height) y1 = Height;
            if (x1 <= x0 || y1 <= y0)
            {
                return;
            }
            // Grow a rectangle it touches; otherwise add one; when full, grow the first.
            int target = -1;
            for (int i = 0; i < dirtyCount; i++)
            {
                if (x0 <= dirty[i].X1 && x1 >= dirty[i].X0 && y0 <= dirty[i].Y1 && y1 >= dirty[i].Y0)
                {
                    target = i;
                    break;
                }
            }
            if (target < 0)
            {
                if (dirtyCount < MaxDirty)
                {
                    dirty[dirtyCount++] = new DirtyRect { X0 = x0, Y0 = y0, X1 = x1, Y1 = y1 };
                    return;
                }
                target = 0;
            }
            if (x0 < dirty[target].X0) dirty[target].X0 = x0;
            if (y0 < dirty[target].Y0) dirty[target].Y0 = y0;
            if (x1 > dirty[target].X1) dirty[target].X1 = x1;
            if (y1 > dirty[target].Y1) dirty[target].Y1 = y1;
        }

        public void MarkAllDirty()
        {
            MarkDirty(0, 0, Width, Height);
        }

        /// <summary>Fills the background from an image (scaled if the sizes differ), darkened by <paramref name="brightness"/> (0..1).</summary>
        public void SetBackground(Bitmap32 image, float brightness)
        {
            int scale = (int)(Math.Max(0f, Math.Min(1f, brightness)) * 256f);
            for (int y = 0; y < Height; y++)
            {
                int sy = image == null ? 0 : (int)((long)y * image.Height / Height);
                int row = y * Width;
                for (int x = 0; x < Width; x++)
                {
                    uint c = 0xFF101418;
                    if (image != null)
                    {
                        c = image.Pixels[sy * image.Width + (int)((long)x * image.Width / Width)];
                    }
                    uint r = (((c >> 16) & 0xFF) * (uint)scale) >> 8;
                    uint g = (((c >> 8) & 0xFF) * (uint)scale) >> 8;
                    uint b = ((c & 0xFF) * (uint)scale) >> 8;
                    background[row + x] = 0xFF000000 | (r << 16) | (g << 8) | b;
                }
            }
        }

        /// <summary>Puts the background back over a rectangle and marks it dirty.</summary>
        public void Restore(int x0, int y0, int x1, int y1)
        {
            if (x0 < 0) x0 = 0;
            if (y0 < 0) y0 = 0;
            if (x1 > Width) x1 = Width;
            if (y1 > Height) y1 = Height;
            if (x1 <= x0 || y1 <= y0)
            {
                return;
            }
            long bytes = (long)(x1 - x0) * 4;
            fixed (uint* src = background)
            {
                for (int y = y0; y < y1; y++)
                {
                    Buffer.MemoryCopy(src + y * Width + x0, front + y * Width + x0, bytes, bytes);
                }
            }
            MarkDirty(x0, y0, x1, y1);
        }

        public void RestoreAll()
        {
            Restore(0, 0, Width, Height);
        }

        /// <summary>A horizontal bar with rounded ends, anti-aliased.</summary>
        public void FillCapsule(float x0, float y0, float x1, float y1, uint argb)
        {
            float radius = (y1 - y0) * 0.5f;
            if (radius <= 0f || x1 - x0 < 2f * radius)
            {
                return;
            }
            float cy = (y0 + y1) * 0.5f;
            float left = x0 + radius;
            float right = x1 - radius;
            int ix0 = Math.Max(0, (int)Math.Floor(x0));
            int iy0 = Math.Max(0, (int)Math.Floor(y0));
            int ix1 = Math.Min(Width, (int)Math.Ceiling(x1));
            int iy1 = Math.Min(Height, (int)Math.Ceiling(y1));
            uint baseAlpha = argb >> 24;
            for (int y = iy0; y < iy1; y++)
            {
                float dy = y + 0.5f - cy;
                uint* p = front + y * Width + ix0;
                for (int x = ix0; x < ix1; x++, p++)
                {
                    float px = x + 0.5f;
                    float dx = px < left ? left - px : (px > right ? px - right : 0f);
                    float coverage = radius + 0.5f - (float)Math.Sqrt(dx * dx + dy * dy);
                    if (coverage <= 0f)
                    {
                        continue;
                    }
                    if (coverage > 1f) coverage = 1f;
                    uint a = (uint)(baseAlpha * coverage);
                    uint inv = 255 - a;
                    uint d = *p;
                    uint r = (((argb >> 16) & 0xFF) * a + ((d >> 16) & 0xFF) * inv + 127) / 255;
                    uint g = (((argb >> 8) & 0xFF) * a + ((d >> 8) & 0xFF) * inv + 127) / 255;
                    uint b = ((argb & 0xFF) * a + (d & 0xFF) * inv + 127) / 255;
                    *p = 0xFF000000 | (r << 16) | (g << 8) | b;
                }
            }
            MarkDirty(ix0, iy0, ix1, iy1);
        }

        /// <summary>
        /// Draws one glyph from a signed-distance-field atlas (one byte per pixel, 128 = the glyph's edge).
        /// The atlas rectangle is stretched over the destination rectangle; <paramref name="pixelsPerUnit"/>
        /// is how many screen pixels one step of 1/255 in the field is worth, which sets edge sharpness.
        /// </summary>
        public void DrawSdfGlyph(byte[] atlas, int atlasWidth, int atlasHeight, float srcX, float srcY, float srcW, float srcH,
            float dstX, float dstY, float dstW, float dstH, float pixelsPerUnit, uint argb)
        {
            if (dstW <= 0f || dstH <= 0f)
            {
                return;
            }
            int x0 = Math.Max(0, (int)Math.Floor(dstX));
            int y0 = Math.Max(0, (int)Math.Floor(dstY));
            int x1 = Math.Min(Width, (int)Math.Ceiling(dstX + dstW));
            int y1 = Math.Min(Height, (int)Math.Ceiling(dstY + dstH));
            if (x1 <= x0 || y1 <= y0)
            {
                return;
            }
            float stepU = srcW / dstW, stepV = srcH / dstH;
            uint baseAlpha = argb >> 24;
            uint cr = (argb >> 16) & 0xFF, cg = (argb >> 8) & 0xFF, cb = argb & 0xFF;
            int maxX = atlasWidth - 1, maxY = atlasHeight - 1;
            fixed (byte* src = atlas)
            {
                for (int y = y0; y < y1; y++)
                {
                    float v = srcY + (y + 0.5f - dstY) * stepV - 0.5f;
                    int iv = (int)Math.Floor(v);
                    float fv = v - iv;
                    int iv0 = iv < 0 ? 0 : (iv > maxY ? maxY : iv);
                    int iv1 = iv + 1 < 0 ? 0 : (iv + 1 > maxY ? maxY : iv + 1);
                    uint* p = front + y * Width + x0;
                    for (int x = x0; x < x1; x++, p++)
                    {
                        float u = srcX + (x + 0.5f - dstX) * stepU - 0.5f;
                        int iu = (int)Math.Floor(u);
                        float fu = u - iu;
                        int iu0 = iu < 0 ? 0 : (iu > maxX ? maxX : iu);
                        int iu1 = iu + 1 < 0 ? 0 : (iu + 1 > maxX ? maxX : iu + 1);
                        float top = src[iv0 * atlasWidth + iu0] * (1f - fu) + src[iv0 * atlasWidth + iu1] * fu;
                        float bottom = src[iv1 * atlasWidth + iu0] * (1f - fu) + src[iv1 * atlasWidth + iu1] * fu;
                        float field = top * (1f - fv) + bottom * fv;
                        float coverage = 0.5f + (field - 127.5f) * pixelsPerUnit;
                        if (coverage <= 0f)
                        {
                            continue;
                        }
                        if (coverage > 1f) coverage = 1f;
                        uint a = (uint)(baseAlpha * coverage);
                        uint inv = 255 - a;
                        uint d = *p;
                        uint r = (cr * a + ((d >> 16) & 0xFF) * inv + 127) / 255;
                        uint g = (cg * a + ((d >> 8) & 0xFF) * inv + 127) / 255;
                        uint b = (cb * a + (d & 0xFF) * inv + 127) / 255;
                        *p = 0xFF000000 | (r << 16) | (g << 8) | b;
                    }
                }
            }
            MarkDirty(x0, y0, x1, y1);
        }
    }
}
