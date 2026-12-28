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
            fill = UiKit.Image(rt, PanelColour(kind), PcShapes.Fill(t.Radius, t.Cut), true);
            RectTransform edge = UiKit.Fill(rt, "Edge");
            UiKit.Image(edge, t.Line, PcShapes.Outline(t.Radius, t.Cut, t.Edge));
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
            if (string.IsNullOrEmpty(key))
            {
                return null;
            }
            LocText label = Label(button, "Key", key, 0f, 1f, buttonWidth - 3f, 14f, 11.5f, T.KcText, true, false, TextAlignmentOptions.TopRight);
            label.overflowMode = TextOverflowModes.Overflow;
            return label;
        }

        /// <summary>A free-standing key cap (rounded, edged): "B", "/", "O".</summary>
        public static RectTransform KeyCap(Transform parent, string key, float x, float y, float h = 24f)
        {
            PcTheme t = T;
            float w = Mathf.Max(h, 12f + key.Length * 8f);
            RectTransform rt = Rect(parent, "KeyCap", x, y, w, h);
            UiKit.Image(rt, t.KcBg, PcShapes.Fill(6f, 0f));
            UiKit.Image(UiKit.Fill(rt, "Edge"), t.KcEdge, PcShapes.Outline(6f, 0f, 1f));
            LocText label = Label(rt, "Text", key, 0f, 0f, w, h, 13f, t.KcText, true, false, TextAlignmentOptions.Center);
            label.overflowMode = TextOverflowModes.Overflow;
            return rt;
        }

        /// <summary>An icon (preserve aspect), centred in a box of w x h at (x, y).</summary>
        public static Image Icon(Transform parent, string name, Sprite sprite, float x, float y, float w, float h, Color? tint = null)
        {
            RectTransform rt = Rect(parent, name, x, y, w, h);
            Image image = UiKit.Image(rt, tint ?? Color.white, sprite);
            image.preserveAspect = true;
            image.enabled = sprite != null;
            // Unity lines a sprite that is not square up with the pivot.
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x + w / 2f, -(y + h / 2f));
            return image;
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
            button.Back = UiKit.Image(rt, Color.clear, PcShapes.Fill(Size / 2f, 0f), true);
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
            PcTheme t = PcTheme.Current;
            if (Back != null)
            {
                Back.color = on ? PcTheme.A(t.Acc, 0.26f) : hover ? HoverColour ?? PcTheme.A(t.Ink, 0.12f)
                    : RestColour ?? (Plain ? Color.clear : t.IconFrame);
            }
            if (Ring != null)
            {
                Ring.color = on ? t.Acc : Color.clear;
            }
            if (IconImage != null)
            {
                Color c = IconTint;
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
            Hovered?.Invoke(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hover = false;
            Refresh();
            Hovered?.Invoke(false);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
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
