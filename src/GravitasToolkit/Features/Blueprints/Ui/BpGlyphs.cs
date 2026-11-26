using System;
using System.Collections.Generic;
using PeterHan.PLib.UI;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.Blueprints.Ui
{
    /// <summary>
    /// Small white line icons drawn by our own code once (32 px, anti-aliased distance coverage), for the controls the
    /// game has no sprite for: new folder, import, external link, sort, more, chevrons, close, search, grip, check,
    /// knobs and the rounded 9-slice panels. Tinted by the Image colour. No art is copied from anywhere; the game's
    /// own sprites are preferred wherever one exists (<see cref="BpIcons"/>). Kept for the session (a few KB).
    /// </summary>
    internal static class BpGlyphs
    {
        private const int Size = 32;
        private static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

        private struct Seg
        {
            public Vector2 A;
            public Vector2 B;
            public float Half;
        }

        private sealed class Painter
        {
            private readonly float[] alpha;
            private readonly int size;

            public Painter(int size)
            {
                this.size = size;
                alpha = new float[size * size];
            }

            // Coordinates in a 16-unit box, y down (as an SVG viewBox), scaled to the texture.
            public void Line(float x0, float y0, float x1, float y1, float width)
            {
                float k = size / 16f;
                Seg s = new Seg { A = new Vector2(x0 * k, y0 * k), B = new Vector2(x1 * k, y1 * k), Half = width * k / 2f };
                for (int py = 0; py < size; py++)
                {
                    for (int px = 0; px < size; px++)
                    {
                        Vector2 p = new Vector2(px + 0.5f, py + 0.5f);
                        float d = Distance(p, s.A, s.B);
                        Cover(px, py, Mathf.Clamp01(s.Half + 0.5f - d));
                    }
                }
            }

            public void Poly(float width, params float[] xy)
            {
                for (int i = 0; i + 3 < xy.Length; i += 2)
                {
                    Line(xy[i], xy[i + 1], xy[i + 2], xy[i + 3], width);
                }
            }

            public void Disc(float cx, float cy, float r)
            {
                float k = size / 16f;
                Vector2 c = new Vector2(cx * k, cy * k);
                float rr = r * k;
                for (int py = 0; py < size; py++)
                {
                    for (int px = 0; px < size; px++)
                    {
                        float d = Vector2.Distance(new Vector2(px + 0.5f, py + 0.5f), c);
                        Cover(px, py, Mathf.Clamp01(rr + 0.5f - d));
                    }
                }
            }

            public void Ring(float cx, float cy, float r, float width)
            {
                float k = size / 16f;
                Vector2 c = new Vector2(cx * k, cy * k);
                float rr = r * k;
                float half = width * k / 2f;
                for (int py = 0; py < size; py++)
                {
                    for (int px = 0; px < size; px++)
                    {
                        float d = Mathf.Abs(Vector2.Distance(new Vector2(px + 0.5f, py + 0.5f), c) - rr);
                        Cover(px, py, Mathf.Clamp01(half + 0.5f - d));
                    }
                }
            }

            public void Box(float x0, float y0, float x1, float y1)
            {
                float k = size / 16f;
                for (int py = 0; py < size; py++)
                {
                    for (int px = 0; px < size; px++)
                    {
                        float x = px + 0.5f;
                        float y = py + 0.5f;
                        float cx = Mathf.Clamp01(Mathf.Min(x - x0 * k + 0.5f, x1 * k - x + 0.5f));
                        float cy = Mathf.Clamp01(Mathf.Min(y - y0 * k + 0.5f, y1 * k - y + 0.5f));
                        Cover(px, py, cx * cy);
                    }
                }
            }

            public void Triangle(float x0, float y0, float x1, float y1, float x2, float y2)
            {
                float k = size / 16f;
                Vector2 a = new Vector2(x0 * k, y0 * k);
                Vector2 b = new Vector2(x1 * k, y1 * k);
                Vector2 c = new Vector2(x2 * k, y2 * k);
                for (int py = 0; py < size; py++)
                {
                    for (int px = 0; px < size; px++)
                    {
                        Vector2 p = new Vector2(px + 0.5f, py + 0.5f);
                        bool inside = Side(p, a, b) >= 0 == Side(p, b, c) >= 0 && Side(p, b, c) >= 0 == Side(p, c, a) >= 0;
                        float edge = Mathf.Min(Distance(p, a, b), Mathf.Min(Distance(p, b, c), Distance(p, c, a)));
                        Cover(px, py, inside ? Mathf.Clamp01(0.5f + edge) : Mathf.Clamp01(0.5f - edge));
                    }
                }
            }

            private static float Side(Vector2 p, Vector2 a, Vector2 b)
            {
                return (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
            }

            private void Cover(int px, int py, float a)
            {
                int i = py * size + px;
                if (a > alpha[i])
                {
                    alpha[i] = a;
                }
            }

            private static float Distance(Vector2 p, Vector2 a, Vector2 b)
            {
                Vector2 ab = b - a;
                float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                return Vector2.Distance(p, a + t * ab);
            }

            public Sprite ToSprite(string name, Vector4 border = default)
            {
                Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    name = "BlueprintsGlyph_" + name,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave,
                };
                Color32[] pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        // Painted y down; textures are y up.
                        byte a = (byte)Mathf.RoundToInt(alpha[y * size + x] * 255f);
                        pixels[(size - 1 - y) * size + x] = new Color32(255, 255, 255, a);
                    }
                }
                tex.SetPixels32(pixels);
                tex.Apply(false, true);
                Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect, border);
                sprite.name = tex.name;
                sprite.hideFlags = HideFlags.HideAndDontSave;
                return sprite;
            }
        }

        private static Sprite Make(string name, Action<Painter> paint, Vector4 border = default, int size = Size)
        {
            if (sprites.TryGetValue(name, out Sprite cached) && cached != null)
            {
                return cached;
            }
            Sprite sprite;
            try
            {
                Painter p = new Painter(size);
                paint(p);
                sprite = p.ToSprite(name, border);
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.Glyph." + name, e);
                sprite = PUITuning.Images.BoxBorderWhite;
            }
            sprites[name] = sprite;
            return sprite;
        }

        /// <summary>Rounded rectangle (radius 4 px at 1:1), 9-sliced.</summary>
        public static Sprite Rounded => Make("Rounded", p =>
        {
            p.Box(2f, 0f, 14f, 16f);
            p.Box(0f, 2f, 16f, 14f);
            p.Disc(2f, 2f, 2f);
            p.Disc(14f, 2f, 2f);
            p.Disc(2f, 14f, 2f);
            p.Disc(14f, 14f, 2f);
        }, new Vector4(5f, 5f, 5f, 5f), 16);

        /// <summary>Rounded outline (1.5 px), 9-sliced: hover and selection boxes.</summary>
        public static Sprite Outline => Make("Outline", p =>
        {
            p.Poly(1.6f, 2.5f, 0.8f, 13.5f, 0.8f);
            p.Poly(1.6f, 2.5f, 15.2f, 13.5f, 15.2f);
            p.Poly(1.6f, 0.8f, 2.5f, 0.8f, 13.5f);
            p.Poly(1.6f, 15.2f, 2.5f, 15.2f, 13.5f);
            p.Ring(2.5f, 2.5f, 1.7f, 1.6f);
            p.Ring(13.5f, 2.5f, 1.7f, 1.6f);
            p.Ring(2.5f, 13.5f, 1.7f, 1.6f);
            p.Ring(13.5f, 13.5f, 1.7f, 1.6f);
        }, new Vector4(5f, 5f, 5f, 5f), 16);

        /// <summary>A pill (switch track, chips), 9-sliced.</summary>
        public static Sprite Pill => Make("Pill", p =>
        {
            p.Disc(8f, 8f, 8f);
        }, new Vector4(15f, 15f, 15f, 15f), 32);

        public static Sprite Dot => Make("Dot", p => p.Disc(8f, 8f, 7.5f));

        public static Sprite Ring => Make("Ring", p => p.Ring(8f, 8f, 6f, 1.6f));

        public static Sprite Square => Make("Square", p => p.Box(0f, 0f, 16f, 16f));

        public static Sprite NewFolder => Make("NewFolder", p =>
        {
            p.Poly(1.3f, 1.5f, 3.5f, 5.5f, 3.5f, 7f, 5f, 14.5f, 5f, 14.5f, 13.5f, 1.5f, 13.5f, 1.5f, 3.5f);
            p.Line(8f, 7f, 8f, 12f, 1.4f);
            p.Line(5.5f, 9.5f, 10.5f, 9.5f, 1.4f);
        });

        public static Sprite Folder => Make("Folder", p =>
        {
            p.Poly(1.3f, 1.5f, 3.5f, 5.5f, 3.5f, 7f, 5f, 14.5f, 5f, 14.5f, 13.5f, 1.5f, 13.5f, 1.5f, 3.5f);
            p.Box(1.5f, 6.5f, 14.5f, 13.5f);
        });

        public static Sprite Import => Make("Import", p =>
        {
            p.Line(8f, 1.5f, 8f, 9.5f, 1.4f);
            p.Poly(1.4f, 5f, 6.5f, 8f, 9.5f, 11f, 6.5f);
            p.Poly(1.3f, 2f, 10.5f, 2f, 14f, 14f, 14f, 14f, 10.5f);
        });

        public static Sprite External => Make("External", p =>
        {
            p.Poly(1.5f, 9.5f, 2.5f, 13.5f, 2.5f, 13.5f, 6.5f);
            p.Line(13.5f, 2.5f, 7.5f, 8.5f, 1.5f);
            p.Poly(1.4f, 11.5f, 9.5f, 11.5f, 13.5f, 2.5f, 13.5f, 2.5f, 4.5f, 6.5f, 4.5f);
        });

        public static Sprite Sort => Make("Sort", p =>
        {
            p.Line(2f, 3.5f, 14f, 3.5f, 1.4f);
            p.Line(2f, 8f, 10f, 8f, 1.4f);
            p.Line(2f, 12.5f, 6f, 12.5f, 1.4f);
        });

        public static Sprite More => Make("More", p =>
        {
            p.Disc(3f, 8f, 1.4f);
            p.Disc(8f, 8f, 1.4f);
            p.Disc(13f, 8f, 1.4f);
        });

        public static Sprite Close => Make("Close", p =>
        {
            p.Line(3.5f, 3.5f, 12.5f, 12.5f, 2f);
            p.Line(12.5f, 3.5f, 3.5f, 12.5f, 2f);
        });

        public static Sprite ChevronRight => Make("ChevronRight", p => p.Triangle(5f, 3f, 12f, 8f, 5f, 13f));

        public static Sprite ChevronDown => Make("ChevronDown", p => p.Triangle(3f, 5f, 13f, 5f, 8f, 12f));

        public static Sprite ChevronLeft => Make("ChevronLeft", p => p.Triangle(11f, 3f, 4f, 8f, 11f, 13f));

        public static Sprite Search => Make("Search", p =>
        {
            p.Ring(6.5f, 6.5f, 4.5f, 1.6f);
            p.Line(10f, 10f, 14f, 14f, 1.8f);
        });

        public static Sprite Grip => Make("Grip", p =>
        {
            p.Line(15f, 7f, 7f, 15f, 1.2f);
            p.Line(15f, 10.5f, 10.5f, 15f, 1.2f);
            p.Line(15f, 14f, 14f, 15f, 1.2f);
        });

        public static Sprite Check => Make("Check", p => p.Poly(2f, 3f, 8.5f, 6.5f, 12f, 13f, 4f));

        public static Sprite Undo => Make("Undo", p =>
        {
            p.Poly(1.5f, 4f, 5f, 10f, 5f, 12.5f, 6f, 13.5f, 8.5f, 12.5f, 11f, 10f, 12f, 6f, 12f);
            p.Poly(1.5f, 6.5f, 2.5f, 4f, 5f, 6.5f, 7.5f);
        });

        public static Sprite Swap => Make("Swap", p =>
        {
            p.Line(2f, 5f, 13f, 5f, 1.3f);
            p.Poly(1.3f, 10.5f, 2.5f, 13f, 5f, 10.5f, 7.5f);
            p.Line(14f, 11f, 3f, 11f, 1.3f);
            p.Poly(1.3f, 5.5f, 8.5f, 3f, 11f, 5.5f, 13.5f);
        });

        public static Sprite Warning => Make("Warning", p =>
        {
            p.Triangle(8f, 1f, 15.5f, 14.5f, 0.5f, 14.5f);
        });

        public static Sprite Question => Make("Question", p =>
        {
            p.Poly(1.8f, 5f, 5.5f, 5.5f, 3.5f, 8f, 2.5f, 10.5f, 3.5f, 11f, 5.5f, 10f, 7.5f, 8f, 8.5f, 8f, 10.5f);
            p.Disc(8f, 13.5f, 1.2f);
        });

        // Fact glyphs of the Details card (revision 5).
        public static Sprite FactSize => Make("FactSize", p => p.Poly(1.6f, 2.5f, 2.5f, 13.5f, 2.5f, 13.5f, 13.5f, 2.5f, 13.5f, 2.5f, 2.5f));

        public static Sprite FactParts => Make("FactParts", p =>
        {
            p.Box(1.5f, 1.5f, 7f, 7f);
            p.Box(9f, 1.5f, 14.5f, 7f);
            p.Box(1.5f, 9f, 7f, 14.5f);
            p.Box(9f, 9f, 14.5f, 14.5f);
        });

        public static Sprite FactWho => Make("FactWho", p =>
        {
            p.Disc(8f, 4.8f, 3.2f);
            p.Disc(8f, 16f, 6.5f);
        });

        public static Sprite FactAsteroid => Make("FactAsteroid", p =>
        {
            p.Ring(8f, 8f, 6f, 1.6f);
            p.Disc(6f, 6.5f, 1.3f);
            p.Disc(10f, 10f, 1.1f);
        });

        public static Sprite FactWhen => Make("FactWhen", p =>
        {
            p.Ring(8f, 8f, 6f, 1.6f);
            p.Poly(1.6f, 8f, 4.5f, 8f, 8f, 10.5f, 9.8f);
        });
    }

    /// <summary>
    /// The game's own sprites by name, each with a fallback chain ending in one of our glyphs, so a missing name never
    /// leaves a hole. Names that did not resolve are logged once in one line (<see cref="ReportMissing"/>).
    /// </summary>
    internal static class BpIcons
    {
        private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        private static readonly HashSet<string> missing = new HashSet<string>();
        private static readonly HashSet<string> reported = new HashSet<string>();

        public static Sprite Blueprint => Game("icon_display_screen_blueprint|SupplyClosetIcons_Blueprint|SupplyClosetIcon_Blueprints", BpGlyphs.FactSize);

        public static Sprite Folder => Game("icon_folder", BpGlyphs.Folder);

        public static Sprite ZoomIn => Game("zoom_in", BpGlyphs.Search);

        public static Sprite ZoomOut => Game("zoom_out", BpGlyphs.Search);

        public static Sprite Lock => Game("lock", BpGlyphs.Warning);

        /// <summary>A sprite from Assets.Sprites (or a loaded sprite asset of that name); the first that resolves.</summary>
        public static Sprite Game(string names, Sprite fallback)
        {
            if (cache.TryGetValue(names, out Sprite cached) && cached != null)
            {
                return cached;
            }
            Sprite found = null;
            foreach (string raw in names.Split('|'))
            {
                string name = raw.Trim();
                try
                {
                    found = Assets.GetSprite(name);
                    if (found == null)
                    {
                        found = PUITuning.Images.GetSpriteByName(name);
                    }
                }
                catch (Exception)
                {
                    found = null;
                }
                if (found != null)
                {
                    break;
                }
                missing.Add(name);
            }
            found = found ?? fallback;
            cache[names] = found;
            return found;
        }

        /// <summary>A building's build-menu icon (Def.GetUISprite), or null when it has none.</summary>
        public static Sprite Building(BuildingDef def, out Color tint)
        {
            tint = Color.white;
            if (def == null)
            {
                return null;
            }
            try
            {
                Sprite sprite = def.GetUISprite();
                if (sprite != null && sprite != Assets.GetSprite("unknown"))
                {
                    return sprite;
                }
            }
            catch (Exception)
            {
                // Some mod buildings throw from their anim lookup: show no icon.
            }
            return null;
        }

        /// <summary>The icon of a layer: the overlay sprite named by stage A, or a building icon (Tiles, Background).</summary>
        public static Sprite Layer(BlueprintLayer layer)
        {
            string key = "layer:" + (int)layer;
            if (cache.TryGetValue(key, out Sprite cached) && cached != null)
            {
                return cached;
            }
            Sprite sprite = null;
            string spriteName = BlueprintLayers.IconSprite(layer);
            if (spriteName != null)
            {
                sprite = Game(spriteName, null);
            }
            if (sprite == null)
            {
                string building = BlueprintLayers.IconBuilding(layer);
                if (building != null)
                {
                    sprite = Building(BlueprintGame.Def(building), out Color _);
                }
            }
            sprite = sprite ?? BpGlyphs.Square;
            cache[key] = sprite;
            return sprite;
        }

        public static void ReportMissing()
        {
            List<string> fresh = null;
            foreach (string name in missing)
            {
                if (reported.Add(name))
                {
                    (fresh ?? (fresh = new List<string>())).Add(name);
                }
            }
            missing.Clear();
            if (fresh != null)
            {
                Log.Warn("Blueprints: sprites not found, a fallback was used: " + string.Join(", ", fresh.ToArray()));
            }
        }
    }
}
