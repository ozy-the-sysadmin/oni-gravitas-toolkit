using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using GravitasToolkit.Features.Blueprints.Ui;
using GravitasToolkit.Features.NewColony.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features.Dupes.Ui
{
    /// <summary>The window's palette (the game's dialog and card colours).</summary>
    internal static class DupeColors
    {
        public static readonly Color Veil = new Color(0.031f, 0.035f, 0.051f, 0.62f);
        public static readonly Color Black = BpColors.Hex(0x000000);
        public static readonly Color Win = BpColors.Hex(0x1f222b);
        public static readonly Color Pink = BpColors.Hex(0x874566);
        public static readonly Color PinkActive = BpColors.Hex(0xca739f);
        public static readonly Color Toolbar = BpColors.Hex(0x23262f);
        public static readonly Color Footer = BpColors.Hex(0x1b1d25);
        public static readonly Color Separator = BpColors.Hex(0x3d4152);
        public static readonly Color Well = BpColors.Hex(0x191b22);
        public static readonly Color WellBorder = BpColors.Hex(0x23262f);
        public static readonly Color SectionHead = BpColors.Hex(0x3a3f52);
        public static readonly Color RowHover = BpColors.Hex(0x262935);
        public static readonly Color Slot = BpColors.Hex(0x262935);
        public static readonly Color SlotBorder = BpColors.Hex(0x1a1c23);
        public static readonly Color SlotHover = BpColors.Hex(0x303444);
        public static readonly Color Current = BpColors.Hex(0x2a2533);
        public static readonly Color CardPink = BpColors.Hex(0x8b4a6b);
        public static readonly Color CardBorder = BpColors.Hex(0x0d0f15);
        public static readonly Color CardBack = BpColors.Hex(0x1d2230);
        public static readonly Color CardSection = BpColors.Hex(0x2c3242);
        public static readonly Color CardValue = BpColors.Hex(0xa3a8b9);
        public static readonly Color CardSub = BpColors.Hex(0xb9bdcb);
        public static readonly Color PortraitBlue = BpColors.Hex(0x1f64b4);
        public static readonly Color PortraitBionic = BpColors.Hex(0x5a3778);
        public static readonly Color Text = Color.white;
        public static readonly Color Soft = BpColors.Hex(0xd6d8e2);
        public static readonly Color Dim = BpColors.Hex(0xa7aab8);
        public static readonly Color Faint = BpColors.Hex(0x6f7385);
        public static readonly Color FxText = BpColors.Hex(0xc0c3d0);
        public static readonly Color PillBack = new Color(1f, 1f, 1f, 0.08f);
        public static readonly Color PillText = BpColors.Hex(0xe2e4ec);
        public static readonly Color Blue = BpColors.Hex(0x3e4357);
        public static readonly Color DashLine = BpColors.Hex(0x4b5064);
        public static readonly Color SortHover = BpColors.Hex(0x5a3046);
        public static readonly Color FieldBorder = BpColors.Hex(0x555a6b);
        public static readonly Color Underline = new Color(1f, 1f, 1f, 0.45f);
        public static readonly Color UnderlineHover = new Color(1f, 1f, 1f, 0.85f);
        public static readonly Color Hover = new Color(1f, 1f, 1f, 0.08f);
        public static readonly Color RemoveHoverIcon = BpColors.Hex(0xff8a8a);
        public static readonly Color ScrollThumb = BpColors.Hex(0x7a7f93);
        public static readonly Color ScrollTrack = new Color(1f, 1f, 1f, 0.06f);
        public static readonly Color ChipBack = new Color(0.08f, 0.09f, 0.16f, 0.6f);
        public static readonly Color ChipOutline = new Color(1f, 1f, 1f, 0.45f);
        public static readonly Color CaretBack = BpColors.Hex(0x2b2f3c);
        public static readonly Color Caret = BpColors.Hex(0xcfd3e0);
        public static readonly Color NameHover = new Color(1f, 1f, 1f, 0.12f);
        public static readonly Color ValueHover = new Color(1f, 1f, 1f, 0.05f);
        public static readonly Color ChooserHead = BpColors.Hex(0x2c2f3c);
        public static readonly Color PointsOpen = new Color(0.79f, 0.45f, 0.62f, 0.22f);
        public static readonly Color PictureBack = BpColors.Hex(0x24497a);
        public static readonly Color Positive = Constants.POSITIVE_COLOR;
        public static readonly Color Negative = Constants.NEGATIVE_COLOR;
    }

    /// <summary>
    /// An Image that fits the sprite's drawn area, not its rect, into its box: the game's attribute sprites ("mod_*") are
    /// 256 x 216 with the art in the middle half, so at row size they read as specks. Draws the sprite's own tight mesh,
    /// scaled so its bounds fit the box (aspect kept) and centred; rebuilt only when the sprite, colour or size changes.
    /// </summary>
    internal sealed class DupeIcon : Image
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            Sprite s = overrideSprite;
            Bounds b = s != null ? s.bounds : default;
            if (s == null || b.size.x <= 0f || b.size.y <= 0f)
            {
                base.OnPopulateMesh(vh);
                return;
            }
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            float k = Mathf.Min(r.width / b.size.x, r.height / b.size.y);
            Vector2 c = r.center;
            Vector2[] v = s.vertices;
            Vector2[] uv = s.uv;
            ushort[] tri = s.triangles;
            Color32 col = color;
            for (int i = 0; i < v.Length; i++)
            {
                vh.AddVert(new Vector3(c.x + (v[i].x - b.center.x) * k, c.y + (v[i].y - b.center.y) * k), col, uv[i]);
            }
            for (int i = 0; i + 2 < tri.Length; i += 3)
            {
                vh.AddTriangle(tri[i], tri[i + 1], tri[i + 2]);
            }
        }
    }

    /// <summary>
    /// The "changed values flash": a graphic turns pink and fades back to its resting colour over 1.1 s after an
    /// action changed what it shows. Runs only while fading (the component disables itself), so idle rows cost nothing.
    /// </summary>
    internal sealed class DupeFlash : MonoBehaviour
    {
        private const float Duration = 1.1f;
        private static readonly Color Pink = new Color(202f / 255f, 115f / 255f, 159f / 255f, 0.38f);
        private Graphic graphic;
        private Color from;
        private Color rest;
        private float start;

        /// <summary>Flashes <paramref name="g"/>: from pink (or <paramref name="peak"/>) back to <paramref name="restColour"/>.</summary>
        public static void Play(Graphic g, Color restColour, Color? peak = null)
        {
            if (g == null)
            {
                return;
            }
            if (!g.TryGetComponent(out DupeFlash f))
            {
                f = g.gameObject.AddComponent<DupeFlash>();
            }
            f.graphic = g;
            f.rest = restColour;
            f.from = peak ?? Pink;
            f.start = Time.unscaledTime;
            g.color = f.from;
            f.enabled = true;
        }

        private void Update()
        {
            float t = (Time.unscaledTime - start) / Duration;
            if (graphic == null || t >= 1f)
            {
                if (graphic != null)
                {
                    graphic.color = rest;
                }
                enabled = false;
                return;
            }
            // ease-out
            float k = 1f - (1f - t) * (1f - t);
            graphic.color = Color.Lerp(from, rest, k);
        }
    }

    /// <summary>
    /// Builders with absolute top-left placement (x right, y down, in the window's units) and text placed by its
    /// baseline: every label is top-aligned and positioned so that its first baseline lands on the row's baseline,
    /// measured from TMP's own layout (so labels of one row share a baseline at any UI scale and any size).
    /// </summary>
    internal static class DupeUi
    {
        private static readonly Dictionary<TextStyleSetting, Vector2> metrics = new Dictionary<TextStyleSetting, Vector2>();
        private static LocText probe;
        private static Sprite dots;

        public static TextStyleSetting Head(int size, Color colour, bool bold = false) => BpStyle.Ui(size, colour, bold);

        public static TextStyleSetting Body(int size, Color colour, bool bold = false) => BpStyle.Body(size, colour, bold);

        /// <summary>(ascent: top of the line box to the baseline, height of the line box) of one line in this style.</summary>
        public static Vector2 Metrics(TextStyleSetting style)
        {
            if (metrics.TryGetValue(style, out Vector2 m))
            {
                return m;
            }
            m = new Vector2(style.fontSize * 0.8f, style.fontSize * 1.25f);
            try
            {
                if (probe == null)
                {
                    RectTransform rt = W.Rect(null, "DupeTextProbe");
                    UnityEngine.Object.DontDestroyOnLoad(rt.gameObject);
                    probe = W.Text(rt, "Probe", "", style, TextAlignmentOptions.TopLeft);
                    W.Place(probe.rectTransform, 0f, 0f, 2000f, 400f);
                }
                probe.font = style.sdfFont;
                probe.fontSize = style.fontSize;
                probe.fontStyle = style.style;
                probe.alignment = TextAlignmentOptions.TopLeft;
                probe.SetText("Hg");
                probe.ForceMeshUpdate(true, true);
                if (probe.textInfo != null && probe.textInfo.lineCount > 0)
                {
                    TMP_LineInfo line = probe.textInfo.lineInfo[0];
                    // The probe's pivot is its top-left corner: local y 0 is the top of the rect.
                    m = new Vector2(-line.baseline, Mathf.Max(1f, -line.descender));
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeUi.Metrics", e);
            }
            metrics[style] = m;
            return m;
        }

        private static readonly Dictionary<TextStyleSetting, Dictionary<string, Vector2>> fallbackMetrics = new Dictionary<TextStyleSetting, Dictionary<string, Vector2>>();

        /// <summary>
        /// <see cref="Metrics"/> for this text: a glyph the style's font lacks ("−" U+2212, "›", "·") comes from a fallback font
        /// whose ascender is taller, which moves a top-aligned first line down (measured 2.4 px at 1440p): such texts are
        /// probed with those glyphs, once per style and set of glyphs.
        /// </summary>
        private static Vector2 MetricsFor(TextStyleSetting style, string text)
        {
            Vector2 m = Metrics(style);
            TMP_FontAsset font = style.sdfFont;
            if (string.IsNullOrEmpty(text) || font == null)
            {
                return m;
            }
            string extra = null;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c > 127 && (extra == null || extra.IndexOf(c) < 0) && !font.HasCharacter(c))
                {
                    extra = extra == null ? c.ToString() : extra + c;
                }
            }
            if (extra == null)
            {
                return m;
            }
            if (!fallbackMetrics.TryGetValue(style, out Dictionary<string, Vector2> byGlyphs))
            {
                byGlyphs = new Dictionary<string, Vector2>();
                fallbackMetrics[style] = byGlyphs;
            }
            if (byGlyphs.TryGetValue(extra, out Vector2 f))
            {
                return f;
            }
            f = m;
            try
            {
                Metrics(style);   // makes sure the probe exists and carries this style
                probe.font = font;
                probe.fontSize = style.fontSize;
                probe.fontStyle = style.style;
                probe.SetText("Hg" + extra);
                probe.ForceMeshUpdate(true, true);
                if (probe.textInfo != null && probe.textInfo.lineCount > 0)
                {
                    TMP_LineInfo line = probe.textInfo.lineInfo[0];
                    f = new Vector2(-line.baseline, Mathf.Max(1f, -line.descender));
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeUi.MetricsFor", e);
            }
            byGlyphs[extra] = f;
            return f;
        }

        public static float Width(string text, TextStyleSetting style) => NcUi.Measure(text, style);

        /// <summary>A one-line label, never cut: top-aligned, no ellipsis; place it with <see cref="At"/>.</summary>
        public static LocText Text(Transform parent, string name, string text, TextStyleSetting style, bool rich = false)
        {
            LocText t = W.Text(parent, name, text, style, TextAlignmentOptions.TopLeft);
            t.overflowMode = TextOverflowModes.Overflow;
            t.richText = rich;
            return t;
        }

        /// <summary>Places a label so its first baseline is at <paramref name="baseline"/>; the width fits the text unless given.</summary>
        public static float At(LocText t, float x, float baseline, float width = -1f, TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
        {
            TextStyleSetting style = StyleOf(t);
            Vector2 m = style != null ? MetricsFor(style, t.text) : new Vector2(t.fontSize * 0.8f, t.fontSize * 1.25f);
            float w = width >= 0f ? width : W.TextWidth(t);
            t.alignment = align;
            W.Place(t.rectTransform, x, baseline - m.x, w, m.y + 2f);
            return w;
        }

        /// <summary>A wrapping label at a width; returns its height (the first baseline at <paramref name="baseline"/>).</summary>
        public static float Wrapped(LocText t, float x, float baseline, float width)
        {
            TextStyleSetting style = StyleOf(t);
            Vector2 m = style != null ? MetricsFor(style, t.text) : new Vector2(t.fontSize * 0.8f, t.fontSize * 1.25f);
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            t.alignment = TextAlignmentOptions.TopLeft;
            float h = Mathf.Max(m.y, W.WrappedHeight(t, width));
            W.Place(t.rectTransform, x, baseline - m.x, width, h);
            return h;
        }

        /// <summary>Applies a style to an existing label (font, size, weight, colour) and remembers it for placement.</summary>
        public static void Restyle(LocText t, TextStyleSetting style)
        {
            t.font = style.sdfFont;
            t.fontSize = style.fontSize;
            t.fontStyle = style.style;
            t.color = style.textColor;
            if (!t.TryGetComponent(out DupeLabelStyle tag))
            {
                tag = t.gameObject.AddComponent<DupeLabelStyle>();
            }
            tag.Style = style;
        }

        /// <summary>A label that remembers its style, so <see cref="At"/> can place it by its baseline.</summary>
        public static LocText Styled(Transform parent, string name, string text, TextStyleSetting style, bool rich = false)
        {
            LocText t = Text(parent, name, text, style, rich);
            t.gameObject.AddComponent<DupeLabelStyle>().Style = style;
            return t;
        }

        private static TextStyleSetting StyleOf(LocText t)
        {
            return t != null && t.TryGetComponent(out DupeLabelStyle tag) ? tag.Style : null;
        }

        /// <summary>A square box for a game sprite, drawn by <see cref="DupeIcon"/> so the art itself (not its padded rect) fills it.</summary>
        public static Image GameIcon(Transform parent, string name, float x, float y, float size)
        {
            RectTransform rt = W.Rect(parent, name);
            W.Place(rt, x, y, size, size);
            rt.gameObject.AddComponent<CanvasRenderer>();
            DupeIcon icon = rt.gameObject.AddComponent<DupeIcon>();
            icon.color = Color.white;
            icon.raycastTarget = false;
            return icon;
        }

        public static RectTransform Box(Transform parent, string name, float x, float y, float w, float h, Color colour, Sprite sprite = null, bool raycast = false)
        {
            RectTransform rt = W.Rect(parent, name);
            W.Place(rt, x, y, w, h);
            W.Image(rt, colour, sprite, raycast);
            return rt;
        }

        /// <summary>A bordered rounded panel: an outer border colour and an inner fill inset by <paramref name="border"/>.</summary>
        public static RectTransform Framed(Transform parent, string name, float x, float y, float w, float h, Color border, Color fill, float inset = 1f, bool raycast = true)
        {
            RectTransform rt = Box(parent, name, x, y, w, h, border, BpGlyphs.Rounded, raycast);
            RectTransform inner = W.Fill(rt, "Inner", inset, inset, inset, inset);
            W.Image(inner, fill, BpGlyphs.Rounded, raycast);
            return rt;
        }

        /// <summary>A thin dotted line (the rename and points underline), tiled so the dots keep their size at any width.</summary>
        public static Image Dotted(Transform parent, string name)
        {
            RectTransform rt = W.Rect(parent, name);
            Image image = W.Image(rt, DupeColors.Underline, DotSprite());
            image.type = Image.Type.Tiled;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>
        /// Prepares a <see cref="Dotted"/> line for placing: returns its thickness in its own local units, one canvas unit
        /// (1 px at 100 % UI scale on 1080p, scaling with the UI scale), and sizes the tiled dots to 2 canvas units on, 2 off.
        /// Without this the dot sprite's 2 px-per-unit tiled against the canvas' 100 reference units into long dashes, and a
        /// line inside a scaled text (the card title) came out several pixels thick.
        /// </summary>
        public static float Hairline(Image line)
        {
            Canvas canvas = line.canvas != null ? line.canvas.rootCanvas : null;
            Transform parent = line.transform.parent != null ? line.transform.parent : line.transform;
            float local = parent.lossyScale.y;
            float h = canvas != null && local > 0f ? canvas.transform.lossyScale.y / local : 1f;
            float basePpu = line.sprite != null && canvas != null ? line.sprite.pixelsPerUnit / canvas.referencePixelsPerUnit : 0.02f;
            line.pixelsPerUnitMultiplier = 1f / Mathf.Max(0.0001f, basePpu * h);
            return h;
        }

        private static Sprite DotSprite()
        {
            if (dots != null)
            {
                return dots;
            }
            // 4 x 1 texels: two lit, two clear; 2 texels per unit so a dot is one unit long and the line one unit thick.
            var tex = new Texture2D(4, 2, TextureFormat.RGBA32, false)
            {
                name = "GravitasToolkitDupeDots",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var px = new Color32[8];
            for (int y = 0; y < 2; y++)
            {
                for (int x = 0; x < 4; x++)
                {
                    px[y * 4 + x] = new Color32(255, 255, 255, (byte)(x < 2 ? 255 : 0));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            dots = Sprite.Create(tex, new Rect(0f, 0f, 4f, 2f), new Vector2(0f, 1f), 2f, 0u, SpriteMeshType.FullRect);
            dots.hideFlags = HideFlags.HideAndDontSave;
            return dots;
        }

        public static void Show(Component c, bool show)
        {
            if (c != null && c.gameObject.activeSelf != show)
            {
                c.gameObject.SetActive(show);
            }
        }

        public static void Tip(Component c, string text)
        {
            if (c != null)
            {
                NcUi.Tip(c.gameObject, text);
            }
        }

        /// <summary>The trait or interest colour of the game's card.</summary>
        public static Color TraitColour(DupeTraitInfo t) => t != null && t.Positive ? DupeColors.Positive : DupeColors.Negative;
    }

    /// <summary>The text style a label was made with (its line metrics place it by baseline).</summary>
    internal sealed class DupeLabelStyle : MonoBehaviour
    {
        public TextStyleSetting Style;
    }

    /// <summary>A reusable list of views: <see cref="Begin"/>, take with <see cref="Next"/>, <see cref="End"/> hides the rest.</summary>
    internal sealed class DupePool<T> where T : Component
    {
        private readonly List<T> items = new List<T>();
        private readonly Func<T> make;
        private int used;

        public DupePool(Func<T> make)
        {
            this.make = make;
        }

        public int Count => used;

        public T this[int i] => items[i];

        public void Begin() => used = 0;

        public T Next()
        {
            if (used == items.Count)
            {
                items.Add(make());
            }
            T item = items[used++];
            if (!item.gameObject.activeSelf)
            {
                item.gameObject.SetActive(true);
            }
            return item;
        }

        public void End()
        {
            for (int i = used; i < items.Count; i++)
            {
                if (items[i].gameObject.activeSelf)
                {
                    items[i].gameObject.SetActive(false);
                }
            }
        }
    }

    /// <summary>
    /// A clipped vertical scroll area with a visible scrollbar whenever its content is taller than the view, and no
    /// per-frame work (the wheel and the thumb move the content). The owner sets <see cref="ContentHeight"/>.
    /// </summary>
    internal sealed class DupeScroll : MonoBehaviour, IScrollHandler
    {
        private const float WheelStep = 40f;
        public const float BarWidth = 8f;
        public RectTransform Viewport;
        public RectTransform Content;
        private RectTransform track;
        private RectTransform thumb;
        private float contentHeight;
        private float offset;
        private float dragStartOffset;
        private float dragStartY;

        public bool Overflowing { get; private set; }

        public float Offset => offset;

        public static DupeScroll Create(Transform parent, string name, float x, float y, float w, float h)
        {
            RectTransform viewport = W.Rect(parent, name);
            W.Place(viewport, x, y, w, h);
            W.Image(viewport, Color.clear, null, true);
            viewport.gameObject.AddComponent<RectMask2D>();
            DupeScroll scroll = viewport.gameObject.AddComponent<DupeScroll>();
            scroll.Viewport = viewport;
            RectTransform content = W.Rect(viewport, "Content");
            W.Place(content, 0f, 0f, w, 10f);
            scroll.Content = content;
            RectTransform track = W.Rect(viewport, "Track");
            track.anchorMin = new Vector2(1f, 0f);
            track.anchorMax = new Vector2(1f, 1f);
            track.pivot = new Vector2(1f, 1f);
            track.offsetMin = new Vector2(-BarWidth, 0f);
            track.offsetMax = new Vector2(0f, 0f);
            W.Image(track, DupeColors.ScrollTrack, BpGlyphs.Pill, true);
            scroll.track = track;
            RectTransform thumb = W.Rect(track, "Thumb");
            W.Image(thumb, DupeColors.ScrollThumb, BpGlyphs.Pill, true);
            scroll.thumb = thumb;
            BpPointer drag = thumb.gameObject.AddComponent<BpPointer>();
            drag.BeginDrag = e =>
            {
                scroll.dragStartOffset = scroll.offset;
                scroll.dragStartY = e.position.y;
            };
            drag.Dragging = e => scroll.DragThumb(e);
            drag.EndDrag = e => { };
            track.gameObject.SetActive(false);
            return scroll;
        }

        public void Resize(float x, float y, float w, float h)
        {
            W.Place(Viewport, x, y, w, h);
            Content.sizeDelta = new Vector2(w, Content.sizeDelta.y);
            SetOffset(offset);
        }

        public float ViewHeight => Viewport.sizeDelta.y;

        public float ContentHeight
        {
            get => contentHeight;
            set
            {
                contentHeight = value;
                Content.sizeDelta = new Vector2(Content.sizeDelta.x, value);
                SetOffset(offset);
            }
        }

        public void SetOffset(float value)
        {
            float view = ViewHeight;
            float max = Mathf.Max(0f, contentHeight - view);
            offset = Mathf.Clamp(value, 0f, max);
            Content.anchoredPosition = new Vector2(0f, offset);
            Overflowing = max > 0.5f;
            if (track.gameObject.activeSelf != Overflowing)
            {
                track.gameObject.SetActive(Overflowing);
            }
            if (!Overflowing)
            {
                return;
            }
            float h = Mathf.Max(20f, view * view / Mathf.Max(view, contentHeight));
            float y = (view - h) * (offset / max);
            thumb.anchorMin = new Vector2(0f, 1f);
            thumb.anchorMax = new Vector2(1f, 1f);
            thumb.pivot = new Vector2(0.5f, 1f);
            thumb.anchoredPosition = new Vector2(0f, -y);
            thumb.sizeDelta = new Vector2(0f, h);
        }

        public void Reveal(float top, float bottom)
        {
            if (top < offset)
            {
                SetOffset(top);
            }
            else if (bottom > offset + ViewHeight)
            {
                SetOffset(bottom - ViewHeight);
            }
        }

        private void DragThumb(PointerEventData e)
        {
            float view = ViewHeight;
            float max = Mathf.Max(0f, contentHeight - view);
            float h = Mathf.Max(20f, view * view / Mathf.Max(view, contentHeight));
            float free = Mathf.Max(1f, view - h);
            float scale = Mathf.Max(0.01f, thumb.lossyScale.y);
            float dy = (dragStartY - e.position.y) / scale;
            SetOffset(dragStartOffset + dy / free * max);
        }

        public void OnScroll(PointerEventData e)
        {
            SetOffset(offset - e.scrollDelta.y * WheelStep);
        }
    }

    /// <summary>
    /// Hold-to-repeat for a stepper: one step on press, then after 0.38 s one every 0.07 s while held. Runs per
    /// frame only while the button is held.
    /// </summary>
    internal sealed class DupeRepeat : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private const float Delay = 0.38f;
        private const float Interval = 0.07f;
        public Func<bool> Step;
        public Func<bool> CanStep;
        private float next;

        private void Awake()
        {
            enabled = false;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || (CanStep != null && !CanStep()))
            {
                return;
            }
            W.Click();
            if (Fire())
            {
                next = Time.unscaledTime + Delay;
                enabled = true;
            }
        }

        public void OnPointerUp(PointerEventData e) => enabled = false;

        public void OnPointerExit(PointerEventData e) => enabled = false;

        private void OnDisable() => enabled = false;

        private void Update()
        {
            if (Time.unscaledTime < next)
            {
                return;
            }
            next = Time.unscaledTime + Interval;
            if (!Fire())
            {
                enabled = false;
            }
        }

        private bool Fire()
        {
            try
            {
                return Step != null && Step();
            }
            catch (Exception ex)
            {
                Log.WarnOnce("DupeUi.Repeat", ex);
                return false;
            }
        }

        /// <summary>Test entry: one step, as a short press.</summary>
        public bool Press() => (CanStep == null || CanStep()) && Fire();
    }

    /// <summary>Pointer enter / exit / click as delegates (rows that light up and open things).</summary>
    internal sealed class DupeHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public System.Action<bool> Hovered;
        public System.Action Clicked;
        public bool Over { get; private set; }

        public void OnPointerEnter(PointerEventData e)
        {
            Over = true;
            Run(true);
        }

        public void OnPointerExit(PointerEventData e)
        {
            Over = false;
            Run(false);
        }

        private void OnDisable()
        {
            if (Over)
            {
                Over = false;
                Run(false);
            }
        }

        private void Run(bool over)
        {
            try
            {
                Hovered?.Invoke(over);
            }
            catch (Exception ex)
            {
                Log.WarnOnce("DupeUi.Hover", ex);
            }
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || Clicked == null)
            {
                return;
            }
            try
            {
                W.Click();
                Clicked();
            }
            catch (Exception ex)
            {
                Log.WarnOnce("DupeUi.Click", ex);
            }
        }
    }

    /// <summary>
    /// The window's stage: a reference rect (1260 × 700, or 1120 × 700 on 16:10 screens such as the Steam Deck) fitted to
    /// the screen. Windows inside it are then drawn at the game's UI scale, so a raised scale makes the window smaller in
    /// stage units and can switch it to the short-screen layout.
    /// </summary>
    internal static class DupeStage
    {
        public const float Height = 700f;

        public static float WidthFor(RectTransform layer)
        {
            Rect r = layer.rect;
            return r.height > 0f && r.width / r.height < 1.7f ? 1120f : 1260f;
        }

        public static RectTransform Create(RectTransform layer, string name, out float width)
        {
            width = WidthFor(layer);
            RectTransform rt = W.Rect(layer, name);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, Height);
            rt.anchoredPosition = Vector2.zero;
            Fit(rt);
            return rt;
        }

        public static void Fit(RectTransform stage)
        {
            if (!(stage.parent is RectTransform layer))
            {
                return;
            }
            float width = WidthFor(layer);
            stage.sizeDelta = new Vector2(width, Height);
            Rect r = layer.rect;
            float k = Mathf.Clamp(Mathf.Min(r.width / (width + 20f), r.height / (Height + 20f)), 0.3f, 4f);
            stage.localScale = new Vector3(k, k, 1f);
        }

        /// <summary>The game's UI scale setting (1 = 100 %), as KCanvasScaler holds it.</summary>
        public static float UserScale(Transform anywhere)
        {
            try
            {
                Canvas canvas = anywhere != null ? anywhere.GetComponentInParent<Canvas>() : null;
                KCanvasScaler scaler = canvas != null ? canvas.rootCanvas.GetComponent<KCanvasScaler>() : null;
                if (scaler != null)
                {
                    return Mathf.Clamp(scaler.GetUserScale(), 0.5f, 3f);
                }
                if (KPlayerPrefs.HasKey(KCanvasScaler.UIScalePrefKey))
                {
                    return Mathf.Clamp(KPlayerPrefs.GetFloat(KCanvasScaler.UIScalePrefKey) / 100f, 0.5f, 3f);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeUi.UserScale", e);
            }
            return 1f;
        }

        /// <summary>The window size: up to 980 × 640 units, smaller at a raised scale.</summary>
        public static Vector2 WindowSize(float stageWidth, float uis)
        {
            float w = Mathf.Min(980f, Mathf.Floor((stageWidth - 16f) / uis));
            float h = Mathf.Min(640f, Mathf.Floor((Height - 16f) / uis));
            return new Vector2(w, h);
        }

        /// <summary>The full-screen layer every window of the customiser lives in: the card's own root canvas, last.</summary>
        public static RectTransform Layer(Component near, string name)
        {
            Canvas canvas = near != null ? near.GetComponentInParent<Canvas>() : null;
            Transform parent = canvas != null ? canvas.rootCanvas.transform : null;
            if (parent == null && GameScreenManager.Instance != null)
            {
                parent = GameScreenManager.Instance.ssOverlayCanvas.transform;
            }
            if (parent == null)
            {
                return null;
            }
            RectTransform root = W.Fill(parent, name);
            root.SetAsLastSibling();
            return root;
        }
    }

    /// <summary>Calls back when its rect changes size (the screen was resized or the UI scale changed).</summary>
    internal sealed class DupeResize : UIBehaviour
    {
        public System.Action Changed;

        protected override void OnRectTransformDimensionsChange()
        {
            try
            {
                Changed?.Invoke();
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeUi.Resize", e);
            }
        }
    }

    /// <summary>
    /// A text field edited in place (name, points, a level, a filter): Enter or a click away commits, Esc reverts.
    /// The owner is told once per edit.
    /// </summary>
    internal sealed class DupeField
    {
        public TMP_InputField Input;
        public System.Action<string> Committed;
        public System.Action Cancelled;
        private bool active;

        /// <summary>The frame an edit last ended (Esc ends the edit and must not also close the window that frame).</summary>
        public static int LastEndFrame = -1;

        public bool Active => active;

        public static DupeField Create(RectTransform parent, string text, TextStyleSetting style, float x, float y, float w, float h, bool numeric = false,
            int maxLength = 24, TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            var field = new DupeField
            {
                Input = NcUi.Field(parent, text ?? string.Empty, string.Empty, maxLength, x, y, w, h, null, align),
            };
            TMP_InputField input = field.Input;
            if (input.textComponent != null)
            {
                input.textComponent.font = style.sdfFont;
                input.textComponent.fontSize = style.fontSize;
                input.textComponent.fontStyle = style.style;
                input.textComponent.color = style.textColor;
                input.textComponent.margin = new Vector4(4f, 0f, 4f, 0f);
            }
            if (input.TryGetComponent(out Image border))
            {
                border.color = DupeColors.PinkActive;
            }
            if (numeric)
            {
                input.contentType = TMP_InputField.ContentType.IntegerNumber;
                input.characterValidation = TMP_InputField.CharacterValidation.Integer;
            }
            input.restoreOriginalTextOnEscape = true;
            input.onSubmit.AddListener(v => field.Finish(true));
            input.onEndEdit.AddListener(v => field.Finish(!input.wasCanceled));
            input.gameObject.SetActive(false);
            return field;
        }

        public void Begin(string text)
        {
            active = true;
            Input.gameObject.SetActive(true);
            Input.text = text ?? string.Empty;
            BpDialog.Focus(Input, true);
        }

        /// <summary>Ends the edit: <paramref name="keep"/> commits the text, else it reverts.</summary>
        public void Finish(bool keep)
        {
            if (!active)
            {
                return;
            }
            active = false;
            LastEndFrame = Time.frameCount;
            string text = Input.text;
            if (Input.isFocused)
            {
                Input.DeactivateInputField();
            }
            Input.gameObject.SetActive(false);
            try
            {
                if (keep)
                {
                    Committed?.Invoke(text);
                }
                else
                {
                    Cancelled?.Invoke();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeUi.Field", e);
            }
        }
    }
}
