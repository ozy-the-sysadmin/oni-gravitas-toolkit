using System;
using System.Collections.Generic;
using OniKit.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>Which of the theme's panel fills a panel takes.</summary>
    internal enum PcPanelKind
    {
        /// <summary>The usual glass (--glass).</summary>
        Glass,
        /// <summary>Nearly opaque: popups, the recent list, tooltips at the ghost (--glass-solid).</summary>
        Solid,
        /// <summary>The alerts list (--glass-alerts).</summary>
        Alerts,
        /// <summary>A resting panel the mouse is not over (--glass-rest).</summary>
        Rest,
    }

    /// <summary>
    /// The PC interface's building blocks, all in design units (px at 2560x1440, 100 %) with top-left placement:
    /// panels with the theme's shape and edge, labels in the theme's text colours, key caps, separators and the
    /// <see cref="PcButton"/> used by every clickable square. Built on the kit's <see cref="UiKit"/>; everything takes its
    /// colours from <see cref="PcTheme.Current"/> at build time (a theme change rebuilds the interface).
    /// </summary>
    internal static class PcKit
    {
        public static PcTheme T => PcTheme.Current;

        public static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            RectTransform rt = UiKit.Rect(parent, name);
            UiKit.Place(rt, x, y, w, h);
            return rt;
        }

        /// <summary>
        /// A panel: the theme's fill and a thin edge inside it, both in the theme's shape (radius, or Gravitas's cut corners).
        /// Takes the mouse (raycast on) so clicks on it never reach the world. Returns the panel; its fill is
        /// <paramref name="fill"/>.
        /// </summary>
        public static RectTransform Panel(Transform parent, string name, float x, float y, float w, float h, PcPanelKind kind, out Image fill)
        {
            PcTheme t = T;
            RectTransform rt = Rect(parent, name, x, y, w, h);
            bool own = t.PanelOf(name, out Color colour);
            fill = UiKit.Image(rt, own ? colour : PanelColour(kind), PcShapes.Fill(t.Radius, t.Cut), true);
            if (!own)
            {
                TopLight(rt, t);
                UiKit.Image(UiKit.Fill(rt, "Edge"), t.Border, PcShapes.Outline(t.Radius, t.Cut, t.Edge));
            }
            return rt;
        }

        public static RectTransform Panel(Transform parent, string name, float x, float y, float w, float h, PcPanelKind kind = PcPanelKind.Glass)
        {
            return Panel(parent, name, x, y, w, h, kind, out _);
        }

        public static Color PanelColour(PcPanelKind kind)
        {
            PcTheme t = T;
            switch (kind)
            {
                case PcPanelKind.Solid: return t.GlassSolid;
                case PcPanelKind.Alerts: return t.GlassAlerts;
                case PcPanelKind.Rest: return t.GlassRest;
                default: return t.Glass;
            }
        }

        /// <summary>
        /// The band under the title of a page, inside its edge, down to <paramref name="h"/>, in the theme's colour for it
        /// unless <paramref name="colour"/> is given. Null where the theme has none. What stands on it is drawn on
        /// <see cref="PcSurface.Title"/>.
        /// </summary>
        public static RectTransform Band(RectTransform page, float w, float h, Color? colour = null)
        {
            PcTheme t = T;
            if (t.Band.a <= 0f)
            {
                return null;
            }
            RectTransform band = Rect(page, "Band", t.Edge, t.Edge, w - 2f * t.Edge, h - t.Edge);
            UiKit.Image(band, colour ?? t.Band);
            return band;
        }

        /// <summary>Runs <paramref name="run"/> on what the field was made on, whoever writes in the field.</summary>
        public static void Listen(this UnityEngine.Events.UnityEvent<string> written, Action<string> run)
        {
            PcSurface surface = PcTheme.Surface;
            written.AddListener(text =>
            {
                using (PcTheme.On(surface))
                {
                    run(text);
                }
            });
        }

        /// <summary>A small capital heading, on a bar over <paramref name="w"/> where the theme has one (over the text only when <paramref name="tight"/>).</summary>
        public static LocText Caption(Transform parent, string text, float x, float y, float w, bool tight = false)
        {
            const float Pad = 10f, BarHeight = 28f;
            PcTheme t = T;
            bool bar = t.Section.a > 0f;
            RectTransform back = bar ? Rect(parent, "CaptionBar", x, y - 5f, w, BarHeight) : null;
            float inset = bar ? Pad : 0f;
            LocText label = Label(parent, "Caption", string.Empty, x + inset, y, w - 2f * inset, 18f, 13.5f, t.SectionText, true);
            label.characterSpacing = 8f;
            UiKit.SetText(label, text.ToUpper(System.Globalization.CultureInfo.CurrentCulture));
            if (bar)
            {
                UiKit.Image(back, t.Section, PcShapes.Fill(t.RadiusS, 0f));
                if (tight)
                {
                    back.sizeDelta = new Vector2(Mathf.Min(w, Width(label, label.text) + 2f * Pad), BarHeight);
                }
            }
            return label;
        }

        /// <summary>Gives a button that stands alone the theme's back and edge for it; nothing in a theme that has a panel around it.</summary>
        public static void Piece(PcButton button, bool away = false)
        {
            PcTheme t = T;
            if (t.Piece.a <= 0f)
            {
                return;
            }
            Color back = away ? t.PieceAway : t.Piece;
            button.RestColour = back;
            button.HoverColour = Color.Lerp(back, Color.white, 0.14f);
            PieceFrame((RectTransform)button.transform);
            button.Refresh();
        }

        /// <summary>A small square button of a page takes the theme's text button back, where the theme has one of its own.</summary>
        public static void OnButton(PcButton button)
        {
            if (T.Section.a > 0f)
            {
                button.RestColour = T.Button;
                button.HoverColour = T.ButtonOver;
            }
            button.Refresh();
        }

        /// <summary>The dark edge of a piece that stands alone, and the light along its top.</summary>
        public static void PieceFrame(RectTransform piece)
        {
            PcTheme t = T;
            if (t.Piece.a <= 0f)
            {
                return;
            }
            TopLight(piece, t);
            UiKit.Image(UiKit.Fill(piece, "Frame"), t.PieceEdge, PcShapes.Outline(t.RadiusS, 0f, 2f));
        }

        private static void TopLight(RectTransform piece, PcTheme t)
        {
            if (t.PieceLight.a <= 0f)
            {
                return;
            }
            RectTransform light = UiKit.Fill(piece, "Light");
            light.anchorMin = new Vector2(0f, 1f);
            light.offsetMin = new Vector2(2f, -4f);
            light.offsetMax = new Vector2(-2f, -2f);
            UiKit.Image(light, t.PieceLight);
        }

        /// <summary>A label of the edges: bold, or in the game's heading font (at its own size) in a theme that writes them so.</summary>
        public static LocText Strong(Transform parent, string name, string text, float x, float y, float w, float h, float size, float heading, Color colour,
            TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            bool head = T.Headings;
            return Label(parent, name, text, x, y, w, h, head ? heading : size, colour, !head, head, align);
        }

        /// <summary>The style <see cref="Strong"/> writes in, to measure a text.</summary>
        public static TextStyleSetting StrongStyle(int size, int heading, Color colour) => T.Headings ? UiText.Head(heading, colour) : UiText.Body(size, colour, true);

        private static readonly Dictionary<string, Sprite> gameSprites = new Dictionary<string, Sprite>();

        /// <summary>A picture of the game's interface by name: from its list, or among those its screens have loaded.</summary>
        private static Sprite GameSprite(string name)
        {
            if (!gameSprites.TryGetValue(name, out Sprite sprite) || sprite == null)
            {
                sprite = Assets.GetSprite(name);
                if (sprite == null)
                {
                    foreach (Sprite loaded in Resources.FindObjectsOfTypeAll<Sprite>())
                    {
                        if (loaded.name == name)
                        {
                            sprite = loaded;
                            break;
                        }
                    }
                }
                gameSprites[name] = sprite;
            }
            return sprite;
        }

        /// <summary>One of the game's own pictures behind a button (at rest, on, not available) in place of its square.</summary>
        public static void Art(PcButton button, string[] names, float x, float y, float size)
        {
            if (names == null)
            {
                return;
            }
            Sprite rest = GameSprite(names[0]);
            if (rest == null)
            {
                return;
            }
            button.ArtRest = rest;
            button.ArtOn = GameSprite(names[1]) ?? rest;
            button.ArtDim = names.Length > 2 ? GameSprite(names[2]) : null;
            button.ArtImage = Icon(button.transform, "Art", rest, x, y, size, size, Color.white);
            button.ArtImage.transform.SetAsFirstSibling();
            button.Refresh();
        }

        /// <summary>A small rounded plate (radius-s) of one colour: button backs, chips, swatches.</summary>
        public static Image Plate(Transform parent, string name, float x, float y, float w, float h, Color colour, bool raycast = false)
        {
            RectTransform rt = Rect(parent, name, x, y, w, h);
            return UiKit.Image(rt, colour, PcShapes.Fill(T.RadiusS, 0f), raycast);
        }

        /// <summary>The plate of a chip or a text field: a rounded rectangle.</summary>
        public static Image Chip(Transform parent, string name, float x, float y, float w, float h, Color colour, bool raycast = false)
        {
            RectTransform rt = Rect(parent, name, x, y, w, h);
            return UiKit.Image(rt, colour, PcShapes.Fill(T.RadiusChip, 0f), raycast);
        }

        /// <summary>The kit's scroll bar in the theme's colours.</summary>
        public static void ThemeScrollbar(UiScroll scroll)
        {
            PcTheme t = T;
            Transform track = scroll.Viewport.Find("Track");
            if (track != null && track.TryGetComponent(out Image trackImage))
            {
                trackImage.color = PcTheme.A(t.Ink, 0.1f);
                Transform thumb = track.Find("Thumb");
                if (thumb != null && thumb.TryGetComponent(out Image thumbImage))
                {
                    thumbImage.color = PcTheme.A(t.Ink, 0.38f);
                }
            }
        }

        /// <summary>A one-pixel rule in the theme's line colour (section dividers, the bar's separators).</summary>
        public static Image Rule(Transform parent, string name, float x, float y, float w, float h)
        {
            return UiKit.Rule(parent, name, x, y, w, h, T.Line);
        }

        /// <summary>
        /// A label. <paramref name="title"/> picks the game's heading font (Graystroke, the mock's "Gray"), else the body
        /// font (Noto Sans). Size in design px; the colour is usually one of the theme's T0-T3.
        /// </summary>
        public static LocText Label(Transform parent, string name, string text, float x, float y, float w, float h, float size,
            Color colour, bool bold = false, bool title = false, TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            TextStyleSetting style = title ? UiText.Head(Mathf.RoundToInt(size), colour) : UiText.Body(Mathf.RoundToInt(size), colour, bold);
            LocText label = UiKit.Text(parent, name, text, style, align);
            // TMP draws nothing of a line taller than its box when the text may be cut (ellipsis): the box is at least
            // one line tall, grown around its centre.
            float line = Mathf.Ceil(size * 1.4f);
            if (h < line)
            {
                y -= (line - h) / 2f;
                h = line;
            }
            UiKit.Place((RectTransform)label.transform, x, y, w, h);
            label.fontSize = size;
            label.color = colour;
            if (T.Outlined)
            {
                PcOutline.Apply(label);
            }
            return label;
        }

        /// <summary>
        /// Writes a text that is never cut (the UI rules forbid ellipses): at <paramref name="size"/> if it fits one line
        /// of <paramref name="w"/>, else (when <paramref name="shrinkFirst"/>) one step smaller, else wrapped at word
        /// boundaries at <paramref name="wrapSize"/>. A single word wider than the box, or wrapped lines taller than
        /// <paramref name="maxH"/> (when given), shrink the text until it fits.
        /// </summary>
        public static void SetFitted(LocText label, string text, float w, float size, float wrapSize, float maxH = 0f,
            bool shrinkFirst = true)
        {
            text = text ?? string.Empty;
            label.overflowMode = TextOverflowModes.Overflow;
            label.maxVisibleLines = 99999;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.fontSize = FittedSize(label, text, w, size, wrapSize, maxH, shrinkFirst);
            UiKit.SetText(label, text);
        }

        /// <summary>
        /// Writes a name of a list at the label's own size, so that a list has one text size: on as many lines as its box
        /// holds, then cut with an ellipsis and whole in a tooltip (<paramref name="tip"/> false: its button has one).
        /// </summary>
        public static void SetLines(LocText label, string text, bool tip = true)
        {
            text = text ?? string.Empty;
            Vector2 box = label.rectTransform.sizeDelta;
            float line = label.GetPreferredValues("X").y;
            bool wrap = box.y >= 2f * line && Width(label, text) > box.x;
            label.maxVisibleLines = 99999;
            label.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            UiKit.SetText(label, text);
            if (tip && (wrap ? WidestWord(label, text) > box.x || label.GetPreferredValues(text, box.x, 0f).y > box.y : Width(label, text) > box.x))
            {
                label.raycastTarget = true;
                Tip(label.gameObject, text);
            }
        }

        /// <summary>
        /// The one size for a list of names, at most <paramref name="size"/>: every name fits its box (text, width, height),
        /// on as many lines as that holds, with no word broken.
        /// </summary>
        public static float SizeFor(Transform parent, IEnumerable<(string, float, float)> names, float size, float lineSpacing)
        {
            LocText probe = Label(parent, "Measure", string.Empty, 0f, 0f, 100f, 100f, size, Color.clear, true);
            probe.lineSpacing = lineSpacing;
            foreach ((string text, float w, float h) in names)
            {
                while (size > FitMin && !Fits(probe, text, w, h))
                {
                    size -= 0.5f;
                    probe.fontSize = size;
                }
            }
            UiKit.Destroy(probe.transform);
            return size;
        }

        private static bool Fits(LocText label, string text, float w, float h)
        {
            label.textWrappingMode = TextWrappingModes.NoWrap;
            if (Width(label, text) <= w)
            {
                return true;
            }
            // A line may break after a hyphen.
            if (h < 2f * label.GetPreferredValues("X").y * (1f + label.lineSpacing / 100f) || WidestWord(label, text.Replace("-", "- ")) > w)
            {
                return false;
            }
            label.textWrappingMode = TextWrappingModes.Normal;
            return label.GetPreferredValues(text, w, 0f).y <= h;
        }

        private static float FittedSize(LocText label, string text, float w, float size, float wrapSize, float maxH, bool shrinkFirst)
        {
            label.fontSize = size;
            if (Width(label, text) <= w)
            {
                return size;
            }
            if (shrinkFirst)
            {
                label.fontSize = size - FitStep;
                if (Width(label, text) <= w)
                {
                    return size - FitStep;
                }
            }
            float s = wrapSize;
            label.fontSize = s;
            while (s > FitMin && WidestWord(label, text) > w)
            {
                s -= 0.5f;
                label.fontSize = s;
            }
            if (Width(label, text) <= w)
            {
                return s;
            }
            label.textWrappingMode = TextWrappingModes.Normal;
            while (maxH > 0f && s > FitMin && label.GetPreferredValues(text, w, 0f).y > maxH)
            {
                s -= 0.5f;
                label.fontSize = s;
            }
            return s;
        }

        private const float FitStep = 2f;
        private const float FitMin = 9f;

        private static float WidestWord(LocText label, string text)
        {
            float widest = 0f;
            foreach (string word in text.Split(' '))
            {
                widest = Mathf.Max(widest, Width(label, word));
            }
            return widest;
        }

        /// <summary>Width of a text in a label's style, in design units.</summary>
        public static float Width(LocText label, string text)
        {
            return label == null ? 0f : label.GetPreferredValues(text ?? string.Empty).x;
        }

        /// <summary>
        /// A key cap in a button's top-right corner (the mock's .kq): small, never more than about a third of the button.
        /// Nothing when <paramref name="key"/> is empty.
        /// </summary>
        public static LocText KeyCorner(Transform button, string key, float buttonWidth)
        {
            if (string.IsNullOrEmpty(key) || !T.Keys)
            {
                return null;
            }
            LocText label = Label(button, "Key", key, 0f, 1f, buttonWidth - 3f, 14f, 11.5f, T.KcText, true, false, TextAlignmentOptions.TopRight);
            label.overflowMode = TextOverflowModes.Overflow;
            return label;
        }

        /// <summary>A free-standing key cap (rounded, edged): "B", "/", "O". Empty in a theme that writes no shortcuts.</summary>
        public static RectTransform KeyCap(Transform parent, string key, float x, float y, float h = 24f)
        {
            PcTheme t = T;
            float w = Mathf.Max(h, 12f + key.Length * 8f);
            RectTransform rt = Rect(parent, "KeyCap", x, y, w, h);
            if (!t.Keys)
            {
                return rt;
            }
            UiKit.Image(rt, t.KcBg, PcShapes.Fill(6f, 0f));
            UiKit.Image(UiKit.Fill(rt, "Edge"), t.KcEdge, PcShapes.Outline(6f, 0f, 1f));
            LocText label = Label(rt, "Text", key, 0f, 0f, w, h, 13f, t.KcText, true, false, TextAlignmentOptions.Center);
            label.overflowMode = TextOverflowModes.Overflow;
            return rt;
        }

        /// <summary>An icon (preserve aspect), centred in a box of w x h at (x, y). Without a tint, a white one is as the theme draws them.</summary>
        public static Image Icon(Transform parent, string name, Sprite sprite, float x, float y, float w, float h, Color? tint = null)
        {
            RectTransform rt = Rect(parent, name, x, y, w, h);
            Color colour = tint ?? Color.white;
            if (colour.r == 1f && colour.g == 1f && colour.b == 1f)
            {
                Color white = White(sprite);
                colour = PcTheme.A(white, white.a * colour.a);
            }
            Image image = UiKit.Image(rt, colour, sprite);
            image.preserveAspect = true;
            image.enabled = sprite != null;
            // Unity lines a sprite that is not square up with the pivot.
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x + w / 2f, -(y + h / 2f));
            if (T.Outlined)
            {
                rt.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            }
            return image;
        }

        /// <summary>White, or what the theme makes of a white picture on this surface.</summary>
        public static Color White(Sprite sprite)
        {
            Color dark = T.WhiteIcons;
            return dark.a > 0f && PcWhite.Is(sprite) ? dark : Color.white;
        }

        /// <summary>
        /// A modded entry with no icon: its first letter on plain glass, so it never shows an empty box (the mock's .fl1).
        /// </summary>
        public static LocText FirstLetter(Transform parent, string name, float x, float y, float w, float h)
        {
            string letter = string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1).ToUpperInvariant();
            return Label(parent, "Letter", letter, x, y, w, h, h * 0.7f, T.T1, true, true, TextAlignmentOptions.Center);
        }

        /// <summary>A plain tooltip (the game's own tooltip component).</summary>
        public static void Tip(GameObject go, string text)
        {
            UiKit.Tip(go, text);
        }

        /// <summary>
        /// The × at the right end of a search field, there while something is typed: it empties the field and leaves the
        /// keyboard in it. It takes its place from the field's own width. Returned for a caller that empties the field itself.
        /// </summary>
        public static GameObject Clear(TMP_InputField field)
        {
            const float Size = 26f;
            RectTransform box = (RectTransform)field.transform;
            Vector2 size = box.sizeDelta;
            box.sizeDelta = new Vector2(size.x - Size, size.y);
            // In the field: a press on it leaves the field selected, so whatever hangs on the search stays open.
            RectTransform rt = Rect(box, "Clear", size.x - Size + 4f, (size.y - Size) / 2f, Size, Size);
            PcButton button = rt.gameObject.AddComponent<PcButton>();
            button.Back = UiKit.Image(rt, Color.clear, PcShapes.Round(Size / 2f), true);
            button.Plain = true;
            button.IconImage = Icon(rt, "Icon", PcGlyphs.Cross, 6f, 6f, 14f, 14f);
            button.IconTint = T.T1;
            button.Clicked = () =>
            {
                field.text = string.Empty;
                UiKit.Focus(field, false);
            };
            button.Refresh();
            Tip(rt.gameObject, PcHudText.ClearSearch);
            rt.gameObject.SetActive(field.text.Length > 0);
            field.onValueChanged.AddListener(text => rt.gameObject.SetActive(text.Length > 0));
            return rt.gameObject;
        }

        /// <summary>
        /// A square button with the theme's states (rest, hover, on), an icon and an optional corner key: the overlays,
        /// categories, tools and screens all use it. <paramref name="click"/> runs on a left click.
        /// </summary>
        public static PcButton Button(Transform parent, string name, float x, float y, float w, float h, Sprite icon, float iconSize,
            string key, string tooltip, System.Action click)
        {
            RectTransform rt = Rect(parent, name, x, y, w, h);
            Image back = UiKit.Image(rt, Color.clear, PcShapes.Fill(T.RadiusS, 0f), true);
            Image ring = UiKit.Image(UiKit.Fill(rt, "Ring"), Color.clear, PcShapes.Outline(T.RadiusS, 0f, 2f));
            PcButton button = rt.gameObject.AddComponent<PcButton>();
            button.Back = back;
            button.Ring = ring;
            if (icon != null)
            {
                button.IconImage = Icon(rt, "Icon", icon, (w - iconSize) / 2f, (h - iconSize) / 2f, iconSize, iconSize);
            }
            else if (iconSize > 0f)
            {
                FirstLetter(rt, tooltip, (w - iconSize) / 2f, (h - iconSize) / 2f, iconSize, iconSize);
            }
            KeyCorner(rt, key, w);
            button.Clicked = click;
            if (!string.IsNullOrEmpty(tooltip))
            {
                Tip(rt.gameObject, tooltip);
            }
            button.Refresh();
            return button;
        }
    }

    /// <summary>
    /// A clickable area with the theme's three looks: at rest (a faint frame), under the mouse, and on (accent fill and
    /// ring: the selected category, the active tool or overlay). Clicks run in the same frame (never queued).
    /// </summary>
    internal sealed class PcButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public Image Back;
        public Image Ring;
        public Image IconImage;
        public System.Action Clicked;
        public System.Action RightClicked;

        /// <summary>The pointer came (true) or left.</summary>
        public Action<bool> Hovered;

        /// <summary>No click sound of ours: the game action it runs plays its own.</summary>
        public bool Silent;

        /// <summary>No frame at rest (only hover and on show).</summary>
        public bool Plain;

        /// <summary>Fill at rest and under the mouse in place of the theme's button frame.</summary>
        public Color? RestColour, HoverColour;

        /// <summary>A picture in place of the square, for rest, on and not available (<see cref="PcKit.Art"/>).</summary>
        public Image ArtImage;
        public Sprite ArtRest, ArtOn, ArtDim;

        /// <summary>It lies on what it was made on, whenever it is repainted or clicked.</summary>
        private readonly PcSurface surface = PcTheme.Surface;

        /// <summary>The icon's colour: white for the game's coloured icons; a theme text colour for its white glyph icons.</summary>
        public Color IconTint = Color.white;
        private bool on;
        private bool hover;
        private bool dim;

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

        /// <summary>Greyed (out of stock, not available): still clickable, drawn faint.</summary>
        public bool Dim
        {
            get => dim;
            set
            {
                if (dim != value)
                {
                    dim = value;
                    Refresh();
                }
            }
        }

        public bool Hover => hover;

        public void Refresh()
        {
            PcTheme t = PcTheme.Of(surface);
            if (ArtImage != null)
            {
                ArtImage.sprite = on || hover ? ArtOn : dim && ArtDim != null ? ArtDim : ArtRest;
                ArtImage.color = PcTheme.A(hover && !on ? new Color(0.8f, 0.8f, 0.84f) : Color.white, on || hover || t.Piece.a <= 0f ? 1f : t.Piece.a);
            }
            else if (Back != null)
            {
                Back.color = on ? t.Lit : hover ? HoverColour ?? t.Over : RestColour ?? (Plain ? Color.clear : t.IconFrame);
            }
            if (Ring != null)
            {
                Ring.color = on && ArtImage == null ? t.LitRing : Color.clear;
            }
            if (IconImage != null)
            {
                Color c = IconTint == Color.white && t.WhiteIcons.a > 0f && PcWhite.Is(IconImage.sprite) ? t.WhiteIcons : IconTint;
                c.a *= dim ? 0.35f : 1f;
                IconImage.color = c;
            }
        }

        /// <summary>Put away under the mouse: it does not come back lit.</summary>
        private void OnDisable()
        {
            if (hover)
            {
                hover = false;
                Refresh();
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            hover = true;
            Refresh();
            using (PcTheme.On(surface))
            {
                Hovered?.Invoke(true);
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hover = false;
            Refresh();
            using (PcTheme.On(surface))
            {
                Hovered?.Invoke(false);
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            using PcTheme.Scope on = PcTheme.On(surface);
            try
            {
                if (eventData.button == PointerEventData.InputButton.Left && Clicked != null)
                {
                    if (!Silent)
                    {
                        UiKit.Click();
                    }
                    Clicked();
                }
                else if (eventData.button == PointerEventData.InputButton.Right && RightClicked != null)
                {
                    RightClicked();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PcHud.Click." + name, e);
            }
        }
    }
}
