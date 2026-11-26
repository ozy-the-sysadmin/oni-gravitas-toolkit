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

        /// <summary>Makes what is currently drawn part of the background (used once, for the fixed scenery).</summary>
        public void CommitToBackground()
        {
            fixed (uint* dst = background)
            {
                Buffer.MemoryCopy(front, dst, (long)background.Length * 4, (long)background.Length * 4);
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

        /// <summary>Blends a colour (straight alpha 0..255 in the top byte) over a rectangle.</summary>
        public void FillRect(int x0, int y0, int x1, int y1, uint argb)
        {
            if (x0 < 0) x0 = 0;
            if (y0 < 0) y0 = 0;
            if (x1 > Width) x1 = Width;
            if (y1 > Height) y1 = Height;
            if (x1 <= x0 || y1 <= y0)
            {
                return;
            }
            uint a = argb >> 24;
            uint pr = ((argb >> 16) & 0xFF) * a / 255;
            uint pg = ((argb >> 8) & 0xFF) * a / 255;
            uint pb = (argb & 0xFF) * a / 255;
            uint inv = 255 - a;
            for (int y = y0; y < y1; y++)
            {
                uint* p = front + y * Width + x0;
                for (int x = x0; x < x1; x++, p++)
                {
                    uint d = *p;
                    uint r = pr + (((d >> 16) & 0xFF) * inv + 127) / 255;
                    uint g = pg + (((d >> 8) & 0xFF) * inv + 127) / 255;
                    uint b = pb + ((d & 0xFF) * inv + 127) / 255;
                    *p = 0xFF000000 | (r << 16) | (g << 8) | b;
                }
            }
            MarkDirty(x0, y0, x1, y1);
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
        /// Draws a rectangle of an image through an affine transform, with bilinear filtering.
        /// A point (u, v) of the source rectangle, in source pixels from its top-left corner, lands at
        /// screen (m00*u + m01*v + tx, m10*u + m11*v + ty).
        /// <paramref name="tint"/> is a straight-alpha colour multiplier (0xAARRGGBB; 0xFFFFFFFF = unchanged).
        /// </summary>
        public void DrawImage(Bitmap32 image, int srcX, int srcY, int srcW, int srcH,
            float m00, float m01, float m10, float m11, float tx, float ty, uint tint)
        {
            if (image == null || srcW <= 0 || srcH <= 0)
            {
                return;
            }
            float det = m00 * m11 - m01 * m10;
            if (det > -1e-6f && det < 1e-6f)
            {
                return;
            }
            // Screen bounds of the four corners.
            float ax = tx, ay = ty;
            float bx = m00 * srcW + tx, by = m10 * srcW + ty;
            float cx = m01 * srcH + tx, cy = m11 * srcH + ty;
            float dx = bx + cx - tx, dy = by + cy - ty;
            int x0 = Math.Max(0, (int)Math.Floor(Math.Min(Math.Min(ax, bx), Math.Min(cx, dx))));
            int y0 = Math.Max(0, (int)Math.Floor(Math.Min(Math.Min(ay, by), Math.Min(cy, dy))));
            int x1 = Math.Min(Width, (int)Math.Ceiling(Math.Max(Math.Max(ax, bx), Math.Max(cx, dx))));
            int y1 = Math.Min(Height, (int)Math.Ceiling(Math.Max(Math.Max(ay, by), Math.Max(cy, dy))));
            if (x1 <= x0 || y1 <= y0)
            {
                return;
            }
            // Inverse: screen -> source.
            float i00 = m11 / det, i01 = -m01 / det;
            float i10 = -m10 / det, i11 = m00 / det;

            uint ta = tint >> 24, tr = (tint >> 16) & 0xFF, tg = (tint >> 8) & 0xFF, tb = tint & 0xFF;
            bool tinted = tint != 0xFFFFFFFF;
            int maxX = srcW - 1, maxY = srcH - 1;
            int stride = image.Width;

            fixed (uint* src = image.Pixels)
            {
                uint* origin = src + srcY * stride + srcX;
                for (int y = y0; y < y1; y++)
                {
                    float sy0 = y + 0.5f - ty;
                    uint* p = front + y * Width + x0;
                    for (int x = x0; x < x1; x++, p++)
                    {
                        float sx0 = x + 0.5f - tx;
                        float u = i00 * sx0 + i01 * sy0 - 0.5f;
                        float v = i10 * sx0 + i11 * sy0 - 0.5f;
                        if (u < -0.5f || v < -0.5f || u > maxX + 0.5f || v > maxY + 0.5f)
                        {
                            continue;
                        }
                        if (u < 0f) u = 0f; else if (u > maxX) u = maxX;
                        if (v < 0f) v = 0f; else if (v > maxY) v = maxY;
                        int iu = (int)u, iv = (int)v;
                        uint fu = (uint)((u - iu) * 256f), fv = (uint)((v - iv) * 256f);
                        int iu1 = iu < maxX ? iu + 1 : iu;
                        int iv1 = iv < maxY ? iv + 1 : iv;
                        uint c00 = origin[iv * stride + iu], c10 = origin[iv * stride + iu1];
                        uint c01 = origin[iv1 * stride + iu], c11 = origin[iv1 * stride + iu1];
                        if ((c00 | c10 | c01 | c11) >> 24 == 0)
                        {
                            continue;
                        }
                        uint w00 = (256 - fu) * (256 - fv), w10 = fu * (256 - fv), w01 = (256 - fu) * fv, w11 = fu * fv;
                        uint a = ((c00 >> 24) * w00 + (c10 >> 24) * w10 + (c01 >> 24) * w01 + (c11 >> 24) * w11) >> 16;
                        if (a == 0)
                        {
                            continue;
                        }
                        uint r = (((c00 >> 16) & 0xFF) * w00 + ((c10 >> 16) & 0xFF) * w10 + ((c01 >> 16) & 0xFF) * w01 + ((c11 >> 16) & 0xFF) * w11) >> 16;
                        uint g = (((c00 >> 8) & 0xFF) * w00 + ((c10 >> 8) & 0xFF) * w10 + ((c01 >> 8) & 0xFF) * w01 + ((c11 >> 8) & 0xFF) * w11) >> 16;
                        uint b = ((c00 & 0xFF) * w00 + (c10 & 0xFF) * w10 + (c01 & 0xFF) * w01 + (c11 & 0xFF) * w11) >> 16;
                        if (tinted)
                        {
                            // Premultiplied source: colour scales by tint colour and tint alpha, alpha by tint alpha.
                            r = r * tr * ta / 65025;
                            g = g * tg * ta / 65025;
                            b = b * tb * ta / 65025;
                            a = a * ta / 255;
                        }
                        uint inv = 255 - a;
                        uint d = *p;
                        r += (((d >> 16) & 0xFF) * inv + 127) / 255;
                        g += (((d >> 8) & 0xFF) * inv + 127) / 255;
                        b += ((d & 0xFF) * inv + 127) / 255;
                        if (r > 255) r = 255;
                        if (g > 255) g = 255;
                        if (b > 255) b = 255;
                        *p = 0xFF000000 | (r << 16) | (g << 8) | b;
                    }
                }
            }
            MarkDirty(x0, y0, x1, y1);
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
