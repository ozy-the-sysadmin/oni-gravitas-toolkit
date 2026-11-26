using System;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The build-menu icon of the natural backwall order. The building borrows Drywall's animation
    /// (walls_kanim), and the game takes every building icon from the "ui" symbol of the first anim file,
    /// so without this it would show Drywall's panel. Instead the icon is painted once, at run time,
    /// from the texture the game itself uses to draw igneous rock terrain and natural backwall: a rough-edged
    /// slab of that rock, darkened like the backwall is, recessed behind a dark outline in the style of
    /// the game's icons. Main thread only; the result is cached for the session.
    /// </summary>
    internal static class BuildableBackwallIcon
    {
        // Rocks tried in order. Igneous rock's irregular stones read as a rough rock face at menu size;
        // sandstone, tried first originally, looked like brickwork in game (its layers read as courses).
        private static readonly SimHashes[] SourceRocks =
        {
            SimHashes.IgneousRock, SimHashes.Granite, SimHashes.SandStone, SimHashes.SedimentaryRock,
        };

        private const int Size = 128;
        private const float MenuPixelsPerUnit = 62f;

        // Part of the 1024-pixel terrain texture used, from its centre: four or five stones across,
        // coarse enough to read at build-menu size.
        private const float CropFraction = 0.5f;

        // Shape, in units of the icon's width, centred on 0.
        private const float HalfSize = 0.455f;
        private const float CornerRadius = 0.1f;
        private const float OutlineWidth = 0.035f;
        private const float BevelWidth = 0.08f;

        // Backwall is drawn darker than the same rock in the foreground.
        private const float BackwallBrightness = 0.85f;

        private static readonly Color OutlineColor = new Color32(38, 33, 40, 255);

        private static Sprite cornerPivot;
        private static Sprite centrePivot;
        private static bool failed;

        /// <summary>The icon, or null when it cannot be made (the caller then keeps the game's own icon).</summary>
        public static Sprite Get(bool centered)
        {
            if (cornerPivot == null && !failed)
            {
                Create();
            }
            return centered ? centrePivot : cornerPivot;
        }

        private static void Create()
        {
            try
            {
                Texture rock = FindRockTexture();
                if (rock == null)
                {
                    // Elements are loaded before any building icon is asked for; if not, keep Drywall's.
                    failed = true;
                    Log.Warn("BuildableBackwall: no rock texture found for the build-menu icon; using the Drywall icon.");
                    return;
                }
                Texture2D texture = Paint(ReadCentre(rock, Size * 2));
                cornerPivot = MakeSprite(texture, Vector2.zero);
                centrePivot = MakeSprite(texture, new Vector2(0.5f, 0.5f));
            }
            catch (Exception e)
            {
                failed = true;
                cornerPivot = null;
                centrePivot = null;
                Log.WarnOnce("BuildableBackwall.Icon", e);
            }
        }

        private static Sprite MakeSprite(Texture2D texture, Vector2 pivot)
        {
            // The build menu sizes icons by SetNativeSize (pixels / pixelsPerUnit * 100) then divides by 4; the
            // game's own icons are native 225-284 (Tile: 142 px at 50, Drywall: 112 px at 49.8). 62 gives native 206,
            // which leaves room for the two-line name below it, as Plastic Ladder's icon does (seen in game:
            // 128 drew it at a third of its neighbours' size, 50 ran into the name).
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, Size, Size), pivot, MenuPixelsPerUnit, 0u, SpriteMeshType.FullRect);
            sprite.name = texture.name;
            sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return sprite;
        }

        private static Texture FindRockTexture()
        {
            foreach (SimHashes id in SourceRocks)
            {
                Element element = ElementLoader.FindElementByHash(id);
                Material material = element?.substance?.material;
                // The terrain materials keep the rock image in _MainTex.
                if (material != null && material.HasProperty("_MainTex") && material.mainTexture != null)
                {
                    return material.mainTexture;
                }
            }
            return null;
        }

        /// <summary>
        /// Copies the centre of a texture, scaled to <paramref name="size"/> square. The terrain textures
        /// are compressed and not readable, so they are drawn to a render target and read back; the GPU
        /// picks the right mip level for the reduction. Rows are bottom-up, as Unity stores them.
        /// </summary>
        private static Color32[] ReadCentre(Texture source, int size)
        {
            RenderTexture target = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            RenderTexture previous = RenderTexture.active;
            Texture2D copy = null;
            try
            {
                float offset = (1f - CropFraction) * 0.5f;
                Graphics.Blit(source, target, new Vector2(CropFraction, CropFraction), new Vector2(offset, offset));
                RenderTexture.active = target;
                copy = new Texture2D(size, size, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, size, size), 0, 0, false);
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

        /// <summary>Paints the icon from rock pixels at twice the icon's resolution.</summary>
        private static Texture2D Paint(Color32[] rock)
        {
            int rockSize = Size * 2;
            Color32[] pixels = new Color32[Size * Size];
            float pixel = 1f / Size;
            float eps = pixel * 0.5f;
            // Light from the upper left. A recessed slab is shaded on the edges that face the light
            // (the rim above casts onto them) and lit on the opposite edges.
            Vector2 light = new Vector2(-0.6f, 0.8f);

            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float px = (x + 0.5f) * pixel - 0.5f;
                    float py = (y + 0.5f) * pixel - 0.5f;
                    float d = Distance(px, py);

                    float alpha = Mathf.Clamp01(0.5f - d * Size);
                    if (alpha <= 0f)
                    {
                        pixels[y * Size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    Color fill = AverageRock(rock, rockSize, x * 2, y * 2) * BackwallBrightness;

                    // Bevel: depth below the outline's inner edge, and which way this edge faces.
                    float depth = -d - OutlineWidth;
                    // (Mathf.SmoothStep interpolates between its first two arguments; it is not a step function of the third.)
                    float edge = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(depth / BevelWidth));
                    if (edge > 0f)
                    {
                        Vector2 normal = new Vector2(Distance(px + eps, py) - Distance(px - eps, py),
                            Distance(px, py + eps) - Distance(px, py - eps));
                        float facing = normal.sqrMagnitude > 0f ? Vector2.Dot(normal.normalized, light) : 0f;
                        float shade = facing > 0f ? 1f - 0.5f * edge * facing : 1f - 0.3f * edge * facing;
                        fill *= shade;
                    }

                    // Outline over the rim, with an anti-aliased inner edge.
                    float outline = Mathf.Clamp01(0.5f + (d + OutlineWidth) * Size);
                    Color c = Color.Lerp(fill, OutlineColor, outline);
                    c.a = alpha;
                    pixels[y * Size + x] = c;
                }
            }

            Texture2D texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true)
            {
                name = "GravitasToolkit_NaturalBackwall_ui",
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontUnloadUnusedAsset,
            };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        private static Color AverageRock(Color32[] rock, int stride, int x, int y)
        {
            Color32 a = rock[y * stride + x], b = rock[y * stride + x + 1];
            Color32 c = rock[(y + 1) * stride + x], d = rock[(y + 1) * stride + x + 1];
            const float scale = 1f / (4f * 255f);
            return new Color((a.r + b.r + c.r + d.r) * scale, (a.g + b.g + c.g + d.g) * scale,
                (a.b + b.b + c.b + d.b) * scale, 1f);
        }

        /// <summary>
        /// Signed distance to the icon's edge (negative inside): a rounded square whose edge wanders
        /// by a few pixels, so it reads as broken rock rather than a manufactured panel.
        /// </summary>
        private static float Distance(float x, float y)
        {
            float qx = Mathf.Abs(x) - HalfSize + CornerRadius;
            float qy = Mathf.Abs(y) - HalfSize + CornerRadius;
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
            float box = outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - CornerRadius;

            float angle = Mathf.Atan2(y, x);
            float rough = 0.004f * Mathf.Sin(5f * angle + 0.7f)
                + 0.006f * Mathf.Sin(11f * angle + 2.1f)
                + 0.005f * Mathf.Sin(23f * angle + 4.0f);
            return box + rough;
        }
    }
}
