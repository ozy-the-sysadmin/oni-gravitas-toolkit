using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using GravitasToolkit.Core.Ui;
using GravitasToolkit.Features.Blueprints.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features.NewColony.Ui
{
    /// <summary>The window's palette (the game's dialog colours: pink title and primary, blue-grey neutral).</summary>
    internal static class NcColors
    {
        public static readonly Color Veil = new Color(0.02f, 0.025f, 0.04f, 0.62f);
        public static readonly Color Win = UiPalette.Hex(0x1f222b);
        public static readonly Color Border = UiPalette.Hex(0x0b0c10);
        public static readonly Color Title = UiPalette.Hex(0x874566);
        public static readonly Color Toolbar = UiPalette.Hex(0x232631);
        public static readonly Color MapBack = UiPalette.Hex(0x161822);
        public static readonly Color ListBack = UiPalette.Hex(0x2a2e3c);
        public static readonly Color Footer = UiPalette.Hex(0x1b1d25);
        public static readonly Color Well = UiPalette.Hex(0x15171e);
        public static readonly Color Row = UiPalette.Hex(0x272a36);
        public static readonly Color RowHover = UiPalette.Hex(0x343849);
        public static readonly Color Tile = UiPalette.Hex(0x2b2e3b);
        public static readonly Color TileHover = UiPalette.Hex(0x353a4b);
        public static readonly Color Selected = UiPalette.Hex(0x4a3346);
        public static readonly Color SelectedLine = UiPalette.Hex(0xd88ab3);
        public static readonly Color Blue = UiPalette.Hex(0x3e4357);
        public static readonly Color BlueHover = UiPalette.Hex(0x565d7a);
        public static readonly Color BlueActive = UiPalette.Hex(0x7e88ad);
        public static readonly Color Pink = UiPalette.Hex(0x874566);
        public static readonly Color PinkHover = UiPalette.Hex(0x9e5579);
        public static readonly Color PinkActive = UiPalette.Hex(0xca739f);
        public static readonly Color Red = UiPalette.Hex(0x7d3535);
        public static readonly Color RedHover = UiPalette.Hex(0x974242);
        public static readonly Color RedActive = UiPalette.Hex(0xc45a5a);
        public static readonly Color Disabled = UiPalette.Hex(0x30333f);
        public static readonly Color SegOn = UiPalette.Hex(0xd3d6e2);
        public static readonly Color SegOnText = UiPalette.Hex(0x1d1f27);
        public static readonly Color SegOff = UiPalette.Hex(0x2f3342);
        public static readonly Color Text = Color.white;
        public static readonly Color Soft = UiPalette.Hex(0xd8dbe6);
        public static readonly Color Dim = UiPalette.Hex(0xa7aab8);
        public static readonly Color Faint = UiPalette.Hex(0x6f7385);
        public static readonly Color Caption = UiPalette.Hex(0x9ea2b3);
        public static readonly Color Hex = UiPalette.Hex(0x2a2e3f);
        public static readonly Color HexHover = UiPalette.Hex(0xb9bdd0);
        public static readonly Color Bad = UiPalette.Hex(0xf05b58);
        public static readonly Color Warn = UiPalette.Hex(0xf2c94c);
        public static readonly Color Track = UiPalette.Hex(0x454a5e);
        public static readonly Color Fill = UiPalette.Hex(0xd07aa5);
        public static readonly Color Knob = UiPalette.Hex(0xf2f3f7);
        public static readonly Color Notch = UiPalette.Hex(0xb8bccb);
        public static readonly Color Separator = UiPalette.Hex(0x3a3e4f);
        public static readonly Color Band = new Color(0.07f, 0.075f, 0.1f, 0.92f);
        public static readonly Color MenuBack = UiPalette.Hex(0x262935);
        public static readonly Color InlineHover = new Color(1f, 1f, 1f, 0.1f);
        public static readonly Color Ghost = new Color(1f, 1f, 1f, 0.75f);
        public static readonly Color Shade = new Color(0f, 0f, 0f, 0.45f);
        public static readonly Color DangerText = BpColors.DangerText;
    }

    /// <summary>
    /// The grabbing hand shown while a starmap object is dragged. The game ships only a pointing hand (cursor_hand), so
    /// this one is drawn here in its style: 32 px, white fill, dark 1 px outline, a soft shadow; readable RGBA32 as
    /// Cursor.SetCursor needs. Made once, kept for the session.
    /// </summary>
    internal static class NcCursor
    {
        private const int Size = 32;
        private static Texture2D grab;

        /// <summary>Hotspot: the middle of the closed hand, where the dragged object sits.</summary>
        public static readonly Vector2 GrabHotspot = new Vector2(15f, 15f);

        public static Texture2D Grab
        {
            get
            {
                if (grab == null)
                {
                    grab = MakeGrab();
                }
                return grab;
            }
        }

        // Signed distance to the closed hand (negative inside), in pixels, y down.
        private static float Shape(float x, float y)
        {
            // Palm and back of the hand.
            float d = RoundBox(x, y, 9f, 13f, 26f, 27f, 4f);
            // Curled fingers: four round knuckles standing above the palm.
            for (int i = 0; i < 4; i++)
            {
                d = Mathf.Min(d, Capsule(x, y, 11.5f + 4f * i, 10.5f, 11.5f + 4f * i, 15f, 2.1f));
            }
            // Thumb folded against the side.
            d = Mathf.Min(d, Capsule(x, y, 10.5f, 16f, 6.5f, 21f, 2.3f));
            // Wrist.
            d = Mathf.Min(d, RoundBox(x, y, 12f, 24f, 24f, 30f, 2f));
            return d;
        }

        // Short creases between the knuckles.
        private static float Creases(float x, float y)
        {
            float d = float.MaxValue;
            for (int i = 1; i < 4; i++)
            {
                d = Mathf.Min(d, Capsule(x, y, 9.5f + 4f * i, 10f, 9.5f + 4f * i, 12.5f, 0f));
            }
            return d;
        }

        private static float RoundBox(float x, float y, float x0, float y0, float x1, float y1, float r)
        {
            float cx = (x0 + x1) / 2f;
            float cy = (y0 + y1) / 2f;
            float qx = Mathf.Abs(x - cx) - ((x1 - x0) / 2f - r);
            float qy = Mathf.Abs(y - cy) - ((y1 - y0) / 2f - r);
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
            return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        private static float Capsule(float x, float y, float ax, float ay, float bx, float by, float r)
        {
            Vector2 p = new Vector2(x - ax, y - ay);
            Vector2 ab = new Vector2(bx - ax, by - ay);
            float t = Mathf.Clamp01(Vector2.Dot(p, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return (p - ab * t).magnitude - r;
        }

        private static Texture2D MakeGrab()
        {
            Color32[] pixels = new Color32[Size * Size];
            Color fill = Color.white;
            Color line = new Color(0.08f, 0.08f, 0.1f, 1f);
            for (int py = 0; py < Size; py++)
            {
                for (int px = 0; px < Size; px++)
                {
                    float x = px + 0.5f;
                    float y = py + 0.5f;
                    float d = Shape(x, y);
                    float inner = Mathf.Clamp01(0.5f - (d + 1f));
                    float outer = Mathf.Clamp01(0.5f - d);
                    float shadow = 0.3f * Mathf.Clamp01(1f - Mathf.Max(0f, Shape(x - 1.5f, y - 1.5f)) / 1.5f);
                    float crease = inner * Mathf.Clamp01(0.6f - Creases(x, y)) * 0.75f;
                    // Fill over the outline over the shadow.
                    Color c = new Color(0f, 0f, 0f, shadow);
                    c = Over(new Color(line.r, line.g, line.b, outer), c);
                    c = Over(new Color(fill.r, fill.g, fill.b, inner), c);
                    c = Over(new Color(line.r, line.g, line.b, crease), c);
                    // Texture rows run bottom-up.
                    pixels[(Size - 1 - py) * Size + px] = c;
                }
            }
            Texture2D tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                name = "GravitasToolkit_cursor_grab",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            tex.SetPixels32(pixels);
            // Kept readable: Cursor.SetCursor reads the pixels.
            tex.Apply(false, false);
            return tex;
        }

        private static Color Over(Color top, Color under)
        {
            float a = top.a + under.a * (1f - top.a);
            if (a <= 0f)
            {
                return new Color(0f, 0f, 0f, 0f);
            }
            Color c = (top * top.a + under * under.a * (1f - top.a)) / a;
            c.a = a;
            return c;
        }
    }

    /// <summary>The New colony window's own glyphs, drawn through <see cref="UiGlyphs"/> (white masks tinted by the Image).</summary>
    internal static class NcGlyphs
    {
        private static Sprite Make(string name, Action<UiGlyphs.Painter> paint, int size = 32) => UiGlyphs.Make("Nc" + name, paint, size);

        // Pointy-top hexagon in the 16-unit box (as the game's starmap: AxialUtil.AxialToWorld).
        private static float[] HexPoints(float r)
        {
            float[] xy = new float[12];
            for (int i = 0; i < 6; i++)
            {
                float a = Mathf.Deg2Rad * (-90f + 60f * i);
                xy[2 * i] = 8f + r * Mathf.Cos(a);
                xy[2 * i + 1] = 8f + r * Mathf.Sin(a);
            }
            return xy;
        }

        /// <summary>Filled hexagon, its rim stronger than its body (one tint shows both).</summary>
        public static Sprite Hex => Make("Hex", p =>
        {
            p.Fill(HexPoints(7.7f), 1f);
        }, 64);

        public static Sprite HexRing => Make("HexRing", p =>
        {
            float[] h = HexPoints(7.3f);
            for (int i = 0; i < 6; i++)
            {
                int j = (i + 1) % 6;
                p.Line(h[2 * i], h[2 * i + 1], h[2 * j], h[2 * j + 1], 0.75f);
            }
        }, 64);

        public static Sprite HexDashed => Make("HexDashed", p =>
        {
            float[] h = HexPoints(7.3f);
            for (int i = 0; i < 6; i++)
            {
                int j = (i + 1) % 6;
                for (int d = 0; d < 3; d++)
                {
                    float t0 = d / 3f + 0.04f;
                    float t1 = t0 + 0.2f;
                    p.Line(Mathf.Lerp(h[2 * i], h[2 * j], t0), Mathf.Lerp(h[2 * i + 1], h[2 * j + 1], t0),
                        Mathf.Lerp(h[2 * i], h[2 * j], t1), Mathf.Lerp(h[2 * i + 1], h[2 * j + 1], t1), 0.75f);
                }
            }
        }, 64);

        public static Sprite Undo => Make("Undo", p =>
        {
            p.Arc(9f, 9f, 4.5f, -90f, 160f, 1.6f);
            p.Poly(1.6f, 5.5f, 1.5f, 3f, 4.5f, 6.5f, 6.6f);
        });

        public static Sprite Redo => Make("Redo", p =>
        {
            p.Arc(7f, 9f, 4.5f, 20f, 270f, 1.6f);
            p.Poly(1.6f, 10.5f, 1.5f, 13f, 4.5f, 9.5f, 6.6f);
        });

        public static Sprite Close => Make("Close", p =>
        {
            p.Line(4f, 4f, 12f, 12f, 1.8f);
            p.Line(12f, 4f, 4f, 12f, 1.8f);
        });

        public static Sprite Copy => Make("Copy", p =>
        {
            p.Poly(1.4f, 5.5f, 5.5f, 13.5f, 5.5f, 13.5f, 13.5f, 5.5f, 13.5f, 5.5f, 5.5f);
            p.Poly(1.4f, 2.5f, 10.5f, 2.5f, 2.5f, 10.5f, 2.5f);
        });

        public static Sprite Paste => Make("Paste", p =>
        {
            p.Line(8f, 2f, 8f, 10f, 1.5f);
            p.Poly(1.5f, 4.5f, 7f, 8f, 10.5f, 11.5f, 7f);
            p.Line(3f, 13.5f, 13f, 13.5f, 1.5f);
        });

        public static Sprite Return => Make("Return", p =>
        {
            p.Poly(1.5f, 13f, 3f, 13f, 9f, 4f, 9f);
            p.Poly(1.5f, 7f, 5.5f, 3.5f, 9f, 7f, 12.5f);
        });

        public static Sprite Chevron => Make("Chevron", p => p.Poly(1.8f, 6f, 3.5f, 10.5f, 8f, 6f, 12.5f));

        public static Sprite Check => Make("Check", p => p.Poly(2f, 3.2f, 8.5f, 6.6f, 11.8f, 12.8f, 4.2f));

        public static Sprite Question => Make("Question", p =>
        {
            p.Ring(8f, 8f, 7f, 1.1f);
            p.Arc(8f, 6.3f, 2.4f, 180f, 405f, 1.4f);
            p.Line(9.7f, 8f, 8f, 9.6f, 1.4f);
            p.Disc(8f, 12f, 0.9f);
        });

        public static Sprite Alert => Make("Alert", p =>
        {
            p.Disc(8f, 8f, 7f);
        });
    }

    /// <summary>The game's art by name, looked up once (asteroids, prefabs, cluster-map objects, named sprites).</summary>
    internal static class NcArt
    {
        private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        private static bool Cached(string key, out Sprite sprite) => cache.TryGetValue(key, out sprite);

        private static Sprite Keep(string key, Sprite sprite)
        {
            cache[key] = sprite;
            return sprite;
        }

        public static void Clear() => cache.Clear();

        /// <summary>Asteroid picture as the destination screen shows it.</summary>
        public static Sprite Asteroid(string icon)
        {
            string key = "ast:" + icon;
            if (Cached(key, out Sprite s))
            {
                return s;
            }
            try
            {
                s = ColonyDestinationAsteroidBeltData.GetUISprite(icon);
            }
            catch (Exception)
            {
                s = null;
            }
            return Keep(key, s ?? UiArt.Named("icon_asteroid_type"));
        }

        public static Sprite World(IColonySetupService service, string path)
        {
            WorldInfo info = service?.World(path);
            return Asteroid(info?.Icon ?? "");
        }

        /// <summary>A prefab's UI sprite (geysers, meteor showers).</summary>
        public static Sprite Prefab(string prefabId)
        {
            string key = "pre:" + prefabId;
            if (Cached(key, out Sprite s))
            {
                return s;
            }
            try
            {
                GameObject go = string.IsNullOrEmpty(prefabId) ? null : Assets.TryGetPrefab(prefabId);
                s = go != null ? Def.GetUISprite(go).first : null;
            }
            catch (Exception)
            {
                s = null;
            }
            return Keep(key, s);
        }

        /// <summary>A starmap object's picture (points of interest, the Temporal Tear): the cluster-map entity's own.</summary>
        public static Sprite MapObject(string prefabId)
        {
            string key = "map:" + prefabId;
            if (Cached(key, out Sprite s))
            {
                return s;
            }
            try
            {
                GameObject go = string.IsNullOrEmpty(prefabId) ? null : Assets.TryGetPrefab(prefabId);
                ClusterGridEntity entity = go != null ? go.GetComponent<ClusterGridEntity>() : null;
                s = entity != null ? entity.GetUISprite() : null;
                Sprite unknown = UiArt.Named("unknown");
                if ((s == null || s == unknown) && entity != null)
                {
                    // The game's art misspells some symbols (aquatic_miix).
                    s = NearSymbolSprite(entity) ?? s;
                }
                if ((s == null || s == unknown) && go != null)
                {
                    s = Def.GetUISprite(go).first;
                }
            }
            catch (Exception)
            {
                s = null;
            }
            return Keep(key, s ?? UiArt.Named("icon_asteroid_type"));
        }

        /// <summary>
        /// A map entity whose anim's symbol is spelt differently from the anim (the game's own art names the "aquatic_mix" symbol
        /// "aquatic_miix", so its UI sprite is "unknown"): the build symbol whose name matches once doubled letters are folded.
        /// </summary>
        private static Sprite NearSymbolSprite(ClusterGridEntity entity)
        {
            List<ClusterGridEntity.AnimConfig> configs = entity.AnimConfigs;
            KAnimFile file = configs != null && configs.Count > 0 ? configs[0].animFile : null;
            KAnim.Build build = file != null ? file.GetData()?.build : null;
            string anim = configs != null && configs.Count > 0 ? configs[0].initialAnim : null;
            if (build == null || string.IsNullOrEmpty(anim))
            {
                return null;
            }
            string wanted = Fold(anim);
            foreach (KAnim.Build.Symbol symbol in build.symbols)
            {
                string name = HashCache.Get().Get(symbol.hash);
                if (!string.IsNullOrEmpty(name) && name != anim && Fold(name) == wanted)
                {
                    return Def.GetSpriteFromKAnimFile(file, null, null, null, anim, false, name);
                }
            }
            return null;
        }

        private static string Fold(string name)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder(name.Length);
            foreach (char c in name.ToLowerInvariant())
            {
                if (sb.Length == 0 || sb[sb.Length - 1] != c)
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        public static Sprite Sunlight => UiArt.Named("overlay_lights") ?? NcGlyphs.Alert;

        public static Sprite Radiation => UiArt.Named("overlay_radiation") ?? NcGlyphs.Alert;

        public static Sprite NorthernLights => UiArt.Named("icon_category_lights") ?? NcGlyphs.Alert;

        public static readonly Color NorthernTint = UiPalette.Hex(0x7df0b4);

        public static Sprite NoTraits => UiArt.Named("NoTraits");

        public static Sprite Landmark(LandmarkInfo info)
        {
            if (info == null)
            {
                return null;
            }
            return UiArt.Anim(info.Icon) ?? UiArt.Named("codexIconStoryTraits") ?? NcGlyphs.Alert;
        }

        public static Sprite Trait(TraitInfo info)
        {
            return info == null ? null : UiArt.Named(info.Icon) ?? NcGlyphs.Alert;
        }

        public static Color TraitColour(TraitInfo info)
        {
            if (info != null && !string.IsNullOrEmpty(info.ColorHex))
            {
                try
                {
                    return Util.ColorFromHex(info.ColorHex);
                }
                catch (Exception)
                {
                    // A trait from another mod with a malformed colour: white.
                }
            }
            return Color.white;
        }

        /// <summary>First shower of a season (its cluster-map shower's art), or null.</summary>
        public static Sprite Season(SeasonInfo info)
        {
            if (info == null)
            {
                return null;
            }
            foreach (string prefab in info.ShowerPrefabs)
            {
                Sprite s = Prefab(prefab);
                if (s != null)
                {
                    return s;
                }
            }
            return null;
        }
    }

    /// <summary>Button looks: pink = the single primary action, blue-grey = neutral, red = reset/destructive.</summary>
    internal enum NcKind
    {
        Blue,
        Pink,
        Red,
        Flat,
        Dashed,
    }

    /// <summary>A flat button with hover, press and disabled looks. Optional right-click. No per-frame work.</summary>
    internal sealed class NcButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        public Image Background;
        public Image IconImage;
        public LocText Label;
        public System.Action OnClick;
        public NcKind Kind;
        public Color IconTint = Color.white;
        private bool hover;
        private bool pressed;
        private bool disabled;
        private bool on;

        public bool Disabled
        {
            get => disabled;
            set
            {
                if (disabled != value)
                {
                    disabled = value;
                    Refresh();
                }
            }
        }

        /// <summary>Pressed look of a mode button (roll mode "seed and asteroids").</summary>
        public bool On
        {
            get => on;
            set
            {
                if (on != value)
                {
                    on = value;
                    Refresh();
                }
            }
        }

        public void SetLabel(string text)
        {
            if (Label != null)
            {
                UiKit.SetText(Label, text);
            }
        }

        public void SetTooltip(string text)
        {
            UiKit.Tip(gameObject, text);
        }

        public void Refresh()
        {
            if (Background == null)
            {
                return;
            }
            Color c;
            switch (Kind)
            {
                case NcKind.Pink:
                    c = pressed ? NcColors.PinkActive : hover ? NcColors.PinkHover : NcColors.Pink;
                    break;
                case NcKind.Red:
                    c = pressed ? NcColors.RedActive : hover ? NcColors.RedHover : NcColors.Red;
                    break;
                case NcKind.Flat:
                    c = pressed ? NcColors.BlueHover : hover ? NcColors.RowHover : Color.clear;
                    break;
                case NcKind.Dashed:
                    c = hover ? NcColors.InlineHover : Color.clear;
                    break;
                default:
                    c = on ? NcColors.Selected : pressed ? NcColors.BlueActive : hover ? NcColors.BlueHover : NcColors.Blue;
                    break;
            }
            if (disabled)
            {
                c = Kind == NcKind.Flat || Kind == NcKind.Dashed ? Color.clear : NcColors.Disabled;
            }
            Background.color = c;
            float alpha = disabled ? 0.38f : 1f;
            if (IconImage != null)
            {
                IconImage.color = UiPalette.WithAlpha(IconTint, IconTint.a * alpha);
            }
            if (Label != null)
            {
                Label.alpha = alpha;
            }
        }

        public void OnPointerEnter(PointerEventData e)
        {
            hover = true;
            Refresh();
        }

        public void OnPointerExit(PointerEventData e)
        {
            hover = false;
            pressed = false;
            Refresh();
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left)
            {
                pressed = true;
                Refresh();
            }
        }

        public void OnPointerUp(PointerEventData e)
        {
            pressed = false;
            Refresh();
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (disabled)
            {
                return;
            }
            try
            {
                if (e.button == PointerEventData.InputButton.Left && OnClick != null)
                {
                    UiKit.Click();
                    OnClick();
                }
            }
            catch (Exception ex)
            {
                Log.WarnOnce("NewColony.Ui.Button." + name, ex);
            }
        }

        /// <summary>Test entry: the same as a left click.</summary>
        public void Press()
        {
            if (!disabled)
            {
                OnClick?.Invoke();
            }
        }
    }

    /// <summary>
    /// The one bare inline-icon style: a 14-unit icon in a 22-unit hit area, no box at rest; white on a
    /// faint tile on hover, pink while pressed, faint when disabled. Hidden until its row is hovered when <see cref="HoverOnly"/>.
    /// </summary>
    internal sealed class NcInline : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        public Image Tile;
        public Image IconImage;
        public System.Action OnClick;
        public Color Rest = NcColors.Dim;
        public Color HoverColour = Color.white;
        private bool hover;
        private bool pressed;
        private bool disabled;

        public bool Disabled
        {
            get => disabled;
            set
            {
                disabled = value;
                Refresh();
            }
        }

        public void Refresh()
        {
            if (Tile != null)
            {
                Tile.color = hover && !disabled ? NcColors.InlineHover : Color.clear;
            }
            if (IconImage != null)
            {
                IconImage.color = disabled ? UiPalette.WithAlpha(Rest, 0.3f) : pressed ? NcColors.PinkActive : hover ? HoverColour : Rest;
            }
        }

        public void OnPointerEnter(PointerEventData e)
        {
            hover = true;
            Refresh();
        }

        public void OnPointerExit(PointerEventData e)
        {
            hover = false;
            pressed = false;
            Refresh();
        }

        public void OnPointerDown(PointerEventData e)
        {
            pressed = e.button == PointerEventData.InputButton.Left;
            Refresh();
        }

        public void OnPointerUp(PointerEventData e)
        {
            pressed = false;
            Refresh();
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (disabled || e.button != PointerEventData.InputButton.Left)
            {
                return;
            }
            try
            {
                UiKit.Click();
                OnClick?.Invoke();
            }
            catch (Exception ex)
            {
                Log.WarnOnce("NewColony.Ui.Inline", ex);
            }
        }

        public void Press()
        {
            if (!disabled)
            {
                OnClick?.Invoke();
            }
        }
    }

    /// <summary>
    /// The one slider design: thin track, one fill, a round handle, ticks for few discrete steps, notches
    /// under the track for marked values (the asteroid's own). Pointer down anywhere jumps there and keeps dragging;
    /// snapping to the steps. Its size never changes; the owner shows the value in a fixed column.
    /// </summary>
    internal sealed class NcSlider : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, IBeginDragHandler, IEndDragHandler,
        IPointerEnterHandler, IPointerExitHandler
    {
        private RectTransform rail;
        private RectTransform fill;
        private RectTransform knob;
        private Image knobImage;
        private int steps = 2;
        private int value;
        private bool dragging;
        private bool hover;
        private int startValue;

        /// <summary>Live while dragging and on clicks.</summary>
        public System.Action<int> Changed;

        /// <summary>When the pointer is released (or a click); with the value at press time.</summary>
        public System.Action<int, int> Committed;

        public int Value => value;

        public int Steps => steps;

        public static NcSlider Create(Transform parent, float x, float y, float w, int steps, int value, IList<int> notches = null, bool ticks = false, IList<int> marks = null)
        {
            RectTransform rt = UiKit.Rect(parent, "Slider");
            UiKit.Place(rt, x, y, w, 20f);
            UiKit.Image(rt, Color.clear, null, true);
            NcSlider s = rt.gameObject.AddComponent<NcSlider>();
            s.steps = Math.Max(2, steps);
            RectTransform rail = UiKit.Rect(rt, "Rail");
            UiKit.Place(rail, 7f, 8f, w - 14f, 4f);
            UiKit.Image(rail, NcColors.Track, UiGlyphs.Pill);
            s.rail = rail;
            RectTransform fill = UiKit.Rect(rail, "Fill");
            UiKit.Place(fill, 0f, 0f, 0f, 4f);
            UiKit.Image(fill, NcColors.Fill, UiGlyphs.Pill);
            s.fill = fill;
            float railW = w - 14f;
            if (ticks && s.steps <= 13)
            {
                for (int i = 1; i < s.steps - 1; i++)
                {
                    UiKit.Rule(rail, "Tick", railW * i / (s.steps - 1) - 0.5f, 0f, 1f, 4f, NcColors.Shade);
                }
            }
            if (marks != null)
            {
                foreach (int m in marks)
                {
                    if (m >= 0 && m < s.steps)
                    {
                        UiKit.Rule(rail, "Mark", railW * m / (s.steps - 1) - 0.5f, -3f, 1f, 10f, NcColors.Notch);
                    }
                }
            }
            if (notches != null)
            {
                foreach (int n in notches)
                {
                    if (n >= 0 && n < s.steps)
                    {
                        RectTransform notch = UiKit.Rect(rt, "Notch");
                        UiKit.Place(notch, 7f + railW * n / (s.steps - 1) - 2.5f, 15f, 5f, 4f);
                        UiKit.Image(notch, NcColors.Notch, UiGlyphs.Caret).preserveAspect = false;
                        notch.localRotation = Quaternion.Euler(0f, 0f, 180f);
                    }
                }
            }
            RectTransform knob = UiKit.Rect(rt, "Knob");
            UiKit.Place(knob, 0f, 3f, 14f, 14f);
            s.knobImage = UiKit.Image(knob, NcColors.Knob, UiGlyphs.Dot);
            s.knob = knob;
            s.SetValue(value);
            return s;
        }

        public void SetValue(int v)
        {
            value = Mathf.Clamp(v, 0, steps - 1);
            float railW = rail.sizeDelta.x;
            float t = value / (float)(steps - 1);
            fill.sizeDelta = new Vector2(railW * t, 4f);
            knob.anchoredPosition = new Vector2(railW * t, -3f);
        }

        private void Refresh()
        {
            knobImage.color = dragging || hover ? Color.white : NcColors.Knob;
            float k = dragging ? 1.15f : 1f;
            knob.localScale = new Vector3(k, k, 1f);
        }

        private int FromPointer(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rail, e.position, e.pressEventCamera ?? e.enterEventCamera, out Vector2 local);
            float t = Mathf.Clamp01((local.x - rail.rect.xMin) / Mathf.Max(1f, rail.rect.width));
            return Mathf.RoundToInt(t * (steps - 1));
        }

        private void Move(int v)
        {
            if (v != value)
            {
                SetValue(v);
                try
                {
                    Changed?.Invoke(value);
                }
                catch (Exception ex)
                {
                    Log.WarnOnce("NewColony.Ui.Slider", ex);
                }
            }
        }

        /// <summary>Test entry: sets the value as a drag would and commits.</summary>
        public void Drag(int v)
        {
            int before = value;
            Move(Mathf.Clamp(v, 0, steps - 1));
            Committed?.Invoke(before, value);
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left)
            {
                return;
            }
            startValue = value;
            dragging = true;
            Refresh();
            Move(FromPointer(e));
        }

        public void OnBeginDrag(PointerEventData e)
        {
        }

        public void OnDrag(PointerEventData e)
        {
            if (dragging)
            {
                Move(FromPointer(e));
            }
        }

        public void OnEndDrag(PointerEventData e)
        {
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (!dragging)
            {
                return;
            }
            dragging = false;
            Refresh();
            try
            {
                Committed?.Invoke(startValue, value);
            }
            catch (Exception ex)
            {
                Log.WarnOnce("NewColony.Ui.SliderCommit", ex);
            }
        }

        public void OnPointerEnter(PointerEventData e)
        {
            hover = true;
            Refresh();
        }

        public void OnPointerExit(PointerEventData e)
        {
            hover = false;
            Refresh();
        }
    }

    /// <summary>A segmented choice: light neutral for the selected segment (pink stays the one primary action).</summary>
    internal sealed class NcSegments : MonoBehaviour
    {
        private readonly List<NcButton> buttons = new List<NcButton>();
        private readonly List<LocText> labels = new List<LocText>();
        private int selected = -1;
        public System.Action<int> Changed;

        public int Selected => selected;

        public float Width { get; private set; }

        /// <param name="maxWidth">When above 0, the padding (then the font, down to 8 px) shrinks so the whole control fits.</param>
        public static NcSegments Create(Transform parent, float x, float y, float h, string[] options, int selected, string[] tooltips = null, int fontSize = 12,
            float maxWidth = 0f)
        {
            RectTransform rt = UiKit.Rect(parent, "Segments");
            NcSegments seg = rt.gameObject.AddComponent<NcSegments>();
            float pad = 18f;
            if (maxWidth > 0f)
            {
                float gaps = options.Length - 1;
                while (true)
                {
                    float text = 0f;
                    foreach (string option in options)
                    {
                        text += UiText.Width(option, UiText.Body(fontSize, NcColors.Text));
                    }
                    pad = Mathf.Min(18f, (maxWidth - gaps - text) / options.Length);
                    if (pad >= 6f || fontSize <= 8)
                    {
                        pad = Mathf.Max(pad, 2f);
                        break;
                    }
                    fontSize--;
                }
            }
            float cx = 0f;
            for (int i = 0; i < options.Length; i++)
            {
                RectTransform b = UiKit.Rect(rt, "Seg" + i);
                LocText label = NcUi.Text(b, "Label", options[i], UiText.Body(fontSize, NcColors.Text), TextAlignmentOptions.Center);
                float w = UiText.Width(label) + pad;
                UiKit.Place(b, cx, 0f, w, h);
                UiKit.Stretch(label.rectTransform);
                Image back = UiKit.Image(b, NcColors.SegOff, UiGlyphs.Rounded, true);
                b.SetAsFirstSibling();
                label.transform.SetAsLastSibling();
                NcButton button = b.gameObject.AddComponent<NcButton>();
                button.Background = back;
                button.Kind = NcKind.Flat;
                int index = i;
                button.OnClick = () => seg.Click(index);
                if (tooltips != null && i < tooltips.Length)
                {
                    UiKit.Tip(b.gameObject, tooltips[i]);
                }
                seg.buttons.Add(button);
                seg.labels.Add(label);
                cx += w + 1f;
            }
            seg.Width = cx - 1f;
            UiKit.Place(rt, x, y, seg.Width, h);
            seg.Select(selected);
            return seg;
        }

        public void Select(int index)
        {
            selected = index;
            for (int i = 0; i < buttons.Count; i++)
            {
                bool on = i == index;
                buttons[i].Kind = NcKind.Blue;
                buttons[i].enabled = true;
                buttons[i].Refresh();
                if (on)
                {
                    buttons[i].Background.color = NcColors.SegOn;
                }
                labels[i].color = on ? NcColors.SegOnText : NcColors.Text;
                buttons[i].enabled = !on;
            }
        }

        public void SetDisabled(int index, bool disabled)
        {
            if (index >= 0 && index < buttons.Count)
            {
                buttons[index].Disabled = disabled;
                labels[index].alpha = disabled ? 0.4f : 1f;
            }
        }

        public void Click(int index)
        {
            if (index == selected || index < 0 || index >= buttons.Count || buttons[index].Disabled)
            {
                return;
            }
            Select(index);
            try
            {
                Changed?.Invoke(index);
            }
            catch (Exception ex)
            {
                Log.WarnOnce("NewColony.Ui.Segments", ex);
            }
        }
    }

    /// <summary>Builders shared by the window and its modals (top-left placement, y down).</summary>
    internal static class NcUi
    {
        public static NcButton Button(Transform parent, string name, string label, Sprite icon, float x, float y, float w, float h,
            System.Action onClick, string tooltip = null, NcKind kind = NcKind.Blue, int fontSize = 13, bool uiFont = true)
        {
            RectTransform rt = UiKit.Rect(parent, name);
            UiKit.Place(rt, x, y, w, h);
            Image back = kind == NcKind.Dashed ? UiKit.Image(rt, Color.clear, UiGlyphs.Rounded, true) : UiKit.Image(rt, NcColors.Blue, UiGlyphs.Rounded, true);
            if (kind == NcKind.Dashed)
            {
                RectTransform dash = UiKit.Fill(rt, "Dash");
                UiKit.Image(dash, NcColors.Faint, UiGlyphs.Dashed);
            }
            NcButton button = rt.gameObject.AddComponent<NcButton>();
            button.Background = back;
            button.Kind = kind;
            button.OnClick = onClick;
            float iconSize = Mathf.Min(h - 8f, 16f);
            float textW = 0f;
            LocText text = null;
            if (!string.IsNullOrEmpty(label))
            {
                // One font family in the whole window: the body font; "uiFont" asks for the bold weight of action buttons.
                bool bold = uiFont && (kind == NcKind.Pink || kind == NcKind.Red || (kind == NcKind.Blue && h >= 26f));
                TextStyleSetting style = UiText.Body(fontSize, kind == NcKind.Dashed ? NcColors.Dim : NcColors.Text, bold);
                text = NcUi.Text(rt, "Label", label, style, TextAlignmentOptions.Center);
                textW = UiText.Width(text);
                button.Label = text;
            }
            if (icon != null)
            {
                float total = iconSize + (text != null ? 6f + textW : 0f);
                float ix = (w - total) / 2f;
                button.IconImage = UiKit.Icon(rt, "Icon", icon, Color.white, ix, (h - iconSize) / 2f, iconSize);
                if (text != null)
                {
                    UiKit.Place(text.rectTransform, ix + iconSize + 6f, 0f, textW + 2f, h);
                }
            }
            else if (text != null)
            {
                UiKit.Stretch(text.rectTransform, 4f, 0f, 4f, 0f);
            }
            UiKit.Tip(rt.gameObject, tooltip);
            button.Refresh();
            return button;
        }

        /// <summary>A text button sized to its label (never shrinks below its content).</summary>
        public static NcButton TextButton(Transform parent, string label, float x, float y, float h, System.Action onClick, NcKind kind,
            string tooltip = null, int fontSize = 14, float minWidth = 72f, bool fromRight = false, float parentWidth = 0f)
        {
            float w = Mathf.Max(minWidth, UiText.Width(label, UiText.Body(fontSize, NcColors.Text, true)) + 28f);
            float px = fromRight ? parentWidth - x - w : x;
            return Button(parent, label, label, null, px, y, w, h, onClick, tooltip, kind, fontSize);
        }

        public static NcInline Inline(Transform parent, string name, Sprite icon, float x, float y, System.Action onClick, string tooltip, float size = 22f, float iconSize = 14f)
        {
            RectTransform rt = UiKit.Rect(parent, name);
            UiKit.Place(rt, x, y, size, size);
            NcInline inline = rt.gameObject.AddComponent<NcInline>();
            inline.Tile = UiKit.Image(rt, Color.clear, UiGlyphs.Rounded, true);
            inline.IconImage = UiKit.Icon(rt, "Icon", icon, NcColors.Dim, (size - iconSize) / 2f, (size - iconSize) / 2f, iconSize);
            inline.OnClick = onClick;
            UiKit.Tip(rt.gameObject, tooltip);
            inline.Refresh();
            return inline;
        }

        /// <summary>The round "?" of a help popover.</summary>
        public static NcInline HelpButton(Transform parent, float x, float y, System.Action<RectTransform> open)
        {
            // No tooltip: pointing at the "?" shows the explanation itself (the popover); a click pins it.
            NcInline inline = null;
            inline = Inline(parent, "Help", NcGlyphs.Question, x, y, () => open((RectTransform)inline.transform), null, 20f, 15f);
            inline.gameObject.AddComponent<NcPopoverHover>().Open = open;
            return inline;
        }

        public static LocText Label(Transform parent, string text, float x, float y, float w, float h, int size, Color colour, bool bold = false,
            TextAlignmentOptions align = TextAlignmentOptions.Left, bool body = true)
        {
            LocText t = Text(parent, "Text", text, body ? UiText.Body(size, colour, bold) : UiText.Head(size, colour, bold), align);
            UiKit.Place(t.rectTransform, x, y, w, h);
            return t;
        }

        public static LocText Caption(Transform parent, string text, float x, float y, float w)
        {
            return Label(parent, (text ?? "").ToUpperInvariant(), x, y, w, 16f, 11, NcColors.Caption, true);
        }

        /// <summary>
        /// Every label of the window. Vertical centring is on the font's line box (Left/Center/Right), never on the glyphs'
        /// own bounds (Midline*): with Midline a text with descenders ("Story traits") sits higher than one without, so
        /// neighbouring labels do not share a baseline.
        /// </summary>
        public static LocText Text(Transform parent, string name, string text, TextStyleSetting style,
            TextAlignmentOptions align = TextAlignmentOptions.Left, bool wrap = false)
        {
            return UiKit.Text(parent, name, text, style, LineAligned(align), wrap);
        }

        public static TextAlignmentOptions LineAligned(TextAlignmentOptions align)
        {
            switch (align)
            {
                case TextAlignmentOptions.MidlineLeft: return TextAlignmentOptions.Left;
                case TextAlignmentOptions.Midline: return TextAlignmentOptions.Center;
                case TextAlignmentOptions.MidlineRight: return TextAlignmentOptions.Right;
                case TextAlignmentOptions.MidlineJustified: return TextAlignmentOptions.Justified;
                default: return align;
            }
        }

        /// <summary>
        /// A one-line text field (PLib's, through BpDialog): its text and placeholder centred on the line box with a side
        /// inset, filling the field whatever its placed size (PLib sizes them for its own layout pass, which never runs here).
        /// </summary>
        public static TMP_InputField Field(RectTransform parent, string text, string placeholder, int maxLength, float x, float y, float w, float h,
            string tooltip = null, TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            TMP_InputField field = BpDialog.TextField(parent, text, placeholder, maxLength, x, y, w, h, tooltip);
            RectTransform area = field.textViewport;
            if (area != null)
            {
                area.anchorMin = Vector2.zero;
                area.anchorMax = Vector2.one;
                area.offsetMin = new Vector2(1f, 1f);
                area.offsetMax = new Vector2(-1f, -1f);
            }
            foreach (TMP_Text t in new[] { field.textComponent, field.placeholder as TMP_Text })
            {
                if (t == null)
                {
                    continue;
                }
                RectTransform rt = t.rectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                t.alignment = align;
                t.margin = new Vector4(6f, 0f, 6f, 0f);
            }
            return field;
        }

        public static LocText Wrapped(Transform parent, string text, float x, float y, float w, int size, Color colour, out float height, bool italic = false)
        {
            LocText t = NcUi.Text(parent, "Text", text, UiText.Body(size, colour), TextAlignmentOptions.TopLeft, true);
            if (italic)
            {
                t.fontStyle = FontStyles.Italic;
            }
            height = UiText.WrappedHeight(t, w);
            UiKit.Place(t.rectTransform, x, y, w, height);
            return t;
        }

        public static Image Panel(Transform parent, string name, float x, float y, float w, float h, Color colour, bool raycast = false)
        {
            RectTransform rt = UiKit.Rect(parent, name);
            UiKit.Place(rt, x, y, w, h);
            return UiKit.Image(rt, colour, UiGlyphs.Rounded, raycast);
        }

        public static Image Icon(Transform parent, Sprite sprite, float x, float y, float size, Color tint)
        {
            if (sprite == null)
            {
                return null;
            }
            return UiKit.Icon(parent, "Icon", sprite, tint, x, y, size);
        }

        /// <summary>A checkbox look: rounded box, pink with a tick when on.</summary>
        public static Image[] CheckBox(Transform parent, float x, float y, bool on, float size = 15f)
        {
            RectTransform rt = UiKit.Rect(parent, "Check");
            UiKit.Place(rt, x, y, size, size);
            Image box = UiKit.Image(rt, on ? NcColors.Fill : NcColors.Dim, on ? UiGlyphs.Rounded : UiGlyphs.Box);
            Image tick = UiKit.Icon(rt, "Tick", NcGlyphs.Check, NcColors.SegOnText, 1f, 1f, size - 2f);
            tick.gameObject.SetActive(on);
            return new[] { box, tick };
        }

        /// <summary>A chip: optional icon and a label in a pill; returns its width.</summary>
        public static float Chip(Transform parent, Sprite icon, Color iconTint, string text, Color textColour, float x, float y, float h = 22f, string tooltip = null, float maxW = 220f)
        {
            RectTransform rt = UiKit.Rect(parent, "Chip");
            Image back = UiKit.Image(rt, NcColors.Tile, UiGlyphs.Pill, tooltip != null);
            float iw = icon != null ? h - 6f : 0f;
            float tw = Mathf.Min(maxW, UiText.Width(text, UiText.Body(12, textColour)));
            float w = 8f + (icon != null ? iw + 4f : 0f) + tw + 8f;
            UiKit.Place(rt, x, y, w, h);
            if (icon != null)
            {
                UiKit.Icon(rt, "Icon", icon, iconTint, 6f, 3f, iw);
            }
            LocText t = NcUi.Text(rt, "Label", text, UiText.Body(12, textColour));
            UiKit.Place(t.rectTransform, 8f + (icon != null ? iw + 4f : 0f), 0f, tw + 1f, h);
            UiKit.Tip(rt.gameObject, tooltip);
            back.raycastTarget = tooltip != null;
            return w;
        }

        public static NcSwitch Switch(Transform parent, float x, float y, bool on, System.Action<bool> changed, string tooltip = null)
        {
            NcSwitch sw = NcSwitch.Create(parent, x, y);
            sw.On = on;
            sw.Changed = changed;
            UiKit.Tip(sw.gameObject, tooltip);
            return sw;
        }

        /// <summary>− n + (two boxed buttons and a value), returns the value label.</summary>
        public static LocText Stepper(Transform parent, float x, float y, int value, System.Action<int> changed, int min = 0, int max = 999)
        {
            NcButton minus = Button(parent, "Minus", null, UiGlyphs.Minus, x, y + 2f, 18f, 18f, () => changed(Math.Max(min, value - 1)), NcText.RemoveOne);
            LocText v = Label(parent, value.ToString(), x + 18f, y, 26f, 22f, 13, NcColors.Text, true, TextAlignmentOptions.Center);
            NcButton plus = Button(parent, "Plus", null, UiGlyphs.Plus, x + 44f, y + 2f, 18f, 18f, () => changed(Math.Min(max, value + 1)), NcText.AddOne);
            minus.Disabled = value <= min;
            plus.Disabled = value >= max;
            return v;
        }
    }

    /// <summary>On/off switch: a pill with a knob. Changes only on click (and via <see cref="Toggle"/> for tests).</summary>
    internal sealed class NcSwitch : MonoBehaviour, IPointerClickHandler
    {
        private Image track;
        private RectTransform knob;
        public System.Action<bool> Changed;
        private bool on;
        private bool disabled;

        public bool On
        {
            get => on;
            set
            {
                on = value;
                Refresh();
            }
        }

        public bool Disabled
        {
            get => disabled;
            set
            {
                disabled = value;
                Refresh();
            }
        }

        public static NcSwitch Create(Transform parent, float x, float y)
        {
            RectTransform rt = UiKit.Rect(parent, "Switch");
            UiKit.Place(rt, x, y, 28f, 15f);
            NcSwitch sw = rt.gameObject.AddComponent<NcSwitch>();
            sw.track = UiKit.Image(rt, NcColors.Track, UiGlyphs.Pill, true);
            RectTransform knob = UiKit.Rect(rt, "Knob");
            UiKit.Place(knob, 2f, 2f, 11f, 11f);
            UiKit.Image(knob, NcColors.Knob, UiGlyphs.Dot);
            sw.knob = knob;
            sw.Refresh();
            return sw;
        }

        private void Refresh()
        {
            if (track != null)
            {
                track.color = on ? NcColors.Pink : NcColors.Track;
                track.canvasRenderer.SetAlpha(disabled ? 0.45f : 1f);
            }
            if (knob != null)
            {
                knob.anchoredPosition = new Vector2(on ? 15f : 2f, -2f);
            }
        }

        public void Toggle()
        {
            if (disabled)
            {
                return;
            }
            on = !on;
            Refresh();
            try
            {
                Changed?.Invoke(on);
            }
            catch (Exception ex)
            {
                Log.WarnOnce("NewColony.Ui.Switch", ex);
            }
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left)
            {
                UiKit.Click();
                Toggle();
            }
        }
    }
}
