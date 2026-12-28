using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Shows a borrowed piece of the game's interface in the theme's colours. The game keeps writing its own colours (rest,
    /// hover, chosen, not available); each one written is noted and replaced by the theme's for the same meaning, so no row
    /// or button is rebuilt and none of their logic is touched. <see cref="GiveBack"/> writes the game's last colours again:
    /// the game uses the same objects when the interface is off. Pieces that are not shown are left alone, as the game
    /// copies new rows from hidden ones.
    /// </summary>
    internal sealed class PcSkin
    {
        private enum Role
        {
            /// <summary>A back of no meaning: the card shows through.</summary>
            Panel,
            Title,
            /// <summary>The fill of something to press.</summary>
            Control,
            Field,
            Frame,
            /// <summary>A one-colour picture (an arrow, a clock).</summary>
            Glyph,
            /// <summary>A white picture on the game's dark buttons.</summary>
            Symbol,
            Track,
            Thumb,
            /// <summary>On a page: a bar's back, a mark on it.</summary>
            Mark,
        }

        private sealed class Painted
        {
            public Graphic Graphic;
            public Role Role;
            public Color Game, Ours;
        }

        private sealed class Written
        {
            public TMP_Text Label;
            public Color Game, Ours;
            public int Rewrites;
            /// <summary>The colour goes in the text: the game writes the label's own every frame.</summary>
            public bool ByTag;
            public string GameText, OurText;
        }

        private struct ToggleColours
        {
            public ImageToggleState Toggle;
            public Color Active, Inactive, Disabled, DisabledActive, Hover, DisabledHover;
        }

        private struct Caret
        {
            public TMP_InputField Field;
            public Color Colour;
            public bool Custom;
        }

        /// <summary>A label the game wrote again this many times in a row is written every frame.</summary>
        private const int EveryFrame = 3;
        private const float MarkSize = 14f;

        private static readonly List<Image> imageList = new List<Image>();
        private static readonly List<TMP_Text> textList = new List<TMP_Text>();
        private static readonly List<Mask> maskList = new List<Mask>();
        private static readonly List<ImageToggleState> toggleList = new List<ImageToggleState>();
        private static readonly List<TMP_InputField> fieldList = new List<TMP_InputField>();

        private readonly List<Painted> images = new List<Painted>();
        private readonly List<Written> texts = new List<Written>();
        private readonly List<ToggleColours> toggles = new List<ToggleColours>();
        private readonly List<Caret> carets = new List<Caret>();
        private readonly List<Mask> masks = new List<Mask>();
        private readonly HashSet<Object> known = new HashSet<Object>();
        private RectTransform piece;
        private bool isPage;

        private static PcTheme T => PcTheme.Current;

        /// <summary><paramref name="page"/>: a page to read (a tab another mod adds) and not a screen of controls, where grey means not available.</summary>
        public void Take(RectTransform game, bool page)
        {
            piece = game;
            isPage = page;
        }

        /// <summary>Finds what the game added or showed since the last call.</summary>
        public void Scan()
        {
            if (piece == null)
            {
                return;
            }
            piece.GetComponentsInChildren(false, maskList);
            foreach (Mask mask in maskList)
            {
                if (mask.showMaskGraphic && !OnControl(mask.transform) && known.Add(mask))
                {
                    // Not by its colour: a mask drawn clear cuts everything in it.
                    mask.showMaskGraphic = false;
                    masks.Add(mask);
                }
            }
            piece.GetComponentsInChildren(false, toggleList);
            foreach (ImageToggleState toggle in toggleList)
            {
                if (toggle.TargetImage != null && OnControl(toggle.transform) && known.Add(toggle))
                {
                    Take(toggle);
                }
            }
            piece.GetComponentsInChildren(false, imageList);
            foreach (Image image in imageList)
            {
                if (!known.Contains(image) && RoleOf(image) is Role role)
                {
                    known.Add(image);
                    images.Add(new Painted { Graphic = image, Role = role, Game = image.color, Ours = image.color });
                    Paint(images[images.Count - 1]);
                }
            }
            piece.GetComponentsInChildren(false, textList);
            foreach (TMP_Text label in textList)
            {
                if (known.Add(label))
                {
                    Written written = new Written { Label = label, Game = label.color };
                    written.Ours = label.color = TextColour(written.Game);
                    texts.Add(written);
                }
            }
            piece.GetComponentsInChildren(false, fieldList);
            foreach (TMP_InputField field in fieldList)
            {
                if (known.Add(field))
                {
                    carets.Add(new Caret { Field = field, Colour = field.caretColor, Custom = field.customCaretColor });
                    field.customCaretColor = true;
                    field.caretColor = T.T0;
                }
            }
        }

        /// <summary>Every frame: replaces the colours the game wrote since the last one. Allocates nothing while it wrote none.</summary>
        public void Tick()
        {
            for (int i = images.Count - 1; i >= 0; i--)
            {
                Painted one = images[i];
                if (one.Graphic == null)
                {
                    images.RemoveAt(i);
                }
                else if (one.Graphic.color != one.Ours)
                {
                    one.Game = one.Graphic.color;
                    Paint(one);
                }
            }
            for (int i = texts.Count - 1; i >= 0; i--)
            {
                Written one = texts[i];
                if (one.Label == null)
                {
                    texts.RemoveAt(i);
                }
                else if (one.ByTag)
                {
                    if (one.Label.color != one.Game || one.Label.text != one.OurText)
                    {
                        Tag(one);
                    }
                }
                else if (one.Label.color != one.Ours)
                {
                    one.Game = one.Label.color;
                    if (++one.Rewrites >= EveryFrame)
                    {
                        one.ByTag = true;
                        Tag(one);
                    }
                    else
                    {
                        one.Ours = one.Label.color = TextColour(one.Game);
                    }
                }
                else
                {
                    one.Rewrites = 0;
                }
            }
        }

        private void Tag(Written one)
        {
            one.Game = one.Label.color;
            if (one.Label.text != one.OurText)
            {
                one.GameText = one.Label.text;
            }
            one.OurText = "<color=#" + ColorUtility.ToHtmlStringRGB(TextColour(one.Game)) + ">" + one.GameText + "</color>";
            one.Label.text = one.OurText;
        }

        // ---- What is what ----

        private Role? RoleOf(Image image)
        {
            string sprite = image.sprite != null ? image.sprite.name : string.Empty;
            if (sprite == "build_menu_scrollbar_frame")
            {
                return Role.Track;
            }
            if (sprite == "build_menu_scrollbar_inner")
            {
                return Role.Thumb;
            }
            if (sprite.IndexOf("outline", System.StringComparison.OrdinalIgnoreCase) >= 0 || sprite.StartsWith("iconSquareSplice", System.StringComparison.Ordinal)
                || sprite == "web_rounded_border" || sprite == "web_border" || sprite == "starmap-selection-white_no_bg")
            {
                return Role.Frame;
            }
            bool surface = sprite.Length == 0 || sprite.StartsWith("web_", System.StringComparison.Ordinal) || sprite == "areaSelection" || sprite == "starmap-selection-white_bg";
            if (!surface)
            {
                return IsSymbol(sprite) ? Role.Symbol : Role.Glyph;
            }
            if (image.TryGetComponent(out TMP_InputField _))
            {
                return Role.Field;
            }
            if (OnControl(image.transform))
            {
                return Role.Control;
            }
            if (isPage && sprite.Length == 0)
            {
                Rect size = image.rectTransform.rect;
                return Mathf.Min(size.width, size.height) <= MarkSize ? Role.Mark : Role.Panel;
            }
            return image.TryGetComponent(out Mask _) ? (Role?)null : sprite == "web_title" || sprite == "web_stack" || image.name == "BG" && sprite.Length == 0 ? Role.Title : Role.Panel;
        }

        private static bool IsSymbol(string sprite) => sprite.StartsWith("action_", System.StringComparison.Ordinal) || sprite == "cancel" || sprite == "eye_icon"
            || sprite == "icon_thermal_conductivity" || sprite == "icon_display_screen_blueprint";

        /// <summary>Part of something the player presses or types in.</summary>
        private static bool OnControl(Transform t)
        {
            return t.GetComponentInParent<KButton>() != null || t.GetComponentInParent<MultiToggle>() != null || t.GetComponentInParent<Selectable>() != null;
        }

        // ---- Colours ----

        private static void Paint(Painted one)
        {
            one.Ours = Colour(one.Role, one.Game);
            if (one.Role == Role.Glyph && T.WhiteIcons.a > 0f && one.Graphic is Image { sprite: { } sprite } && PcWhite.Is(sprite) && IsNeutral(one.Game) && one.Game.grayscale >= 0.6f)
            {
                one.Ours = PcTheme.A(T.WhiteIcons, T.WhiteIcons.a * one.Game.a);
            }
            one.Graphic.color = one.Ours;
        }

        private static Color Colour(Role role, Color game)
        {
            if (game.a < 0.02f)
            {
                return game;
            }
            switch (role)
            {
                case Role.Mark: return IsNeutral(game) ? PcTheme.A(T.Ink, game.grayscale > 0.6f ? 0.13f : 0.5f) : game;
                case Role.Track: return PcTheme.A(T.Ink, 0.1f);
                case Role.Thumb: return PcTheme.A(T.Ink, 0.38f);
                case Role.Field: return T.FieldBack(0.4f);
                case Role.Panel: return IsNeutral(game) || IsPink(game) ? Color.clear : game;
                case Role.Title: return IsNeutral(game) || IsPink(game) ? PcTheme.A(T.Ink, 0.08f) : game;
                case Role.Frame: return IsPink(game) ? T.Acc : IsNeutral(game) ? T.Line2 : game;
                case Role.Glyph: return IsNeutral(game) && game.grayscale < 0.6f ? PcTheme.A(T.T1, game.a) : IsButtonLit(game) ? T.T0 : game;
                case Role.Symbol: return PcTheme.A(T.T0, game.a);
            }
            if (IsPink(game))
            {
                // The game's faint pink is the pointer over a row or a chosen one with its frame, the full one a chosen button.
                return PcTheme.A(T.Acc, game.a < 0.25f ? 0.14f : 0.3f);
            }
            if (IsButtonLit(game))
            {
                return PcTheme.A(T.Acc, 0.3f);
            }
            return !IsNeutral(game) ? game : PcTheme.A(T.Ink, game.grayscale > 0.6f || game.grayscale < 0.3f ? 0.07f : 0.16f);
        }

        private static float Spread(Color c) => Mathf.Max(c.r, Mathf.Max(c.g, c.b)) - Mathf.Min(c.r, Mathf.Min(c.g, c.b));

        /// <summary>White to black, and the game's blue-greys.</summary>
        private static bool IsNeutral(Color c) => !IsPink(c) && (Spread(c) < 0.15f || c.b >= c.r && c.b >= c.g && Spread(c) < 0.17f);

        private static bool IsPink(Color c) => c.r - c.g > 0.07f && c.b - c.g > 0.02f && c.r >= c.b;

        /// <summary>The light blue of the game's chosen and pointed-at blue buttons.</summary>
        private static bool IsButtonLit(Color c) => c.b > c.r && Spread(c) >= 0.17f && Spread(c) < 0.24f && c.grayscale > 0.4f;

        private Color TextColour(Color game)
        {
            if (game.a < 0.02f)
            {
                return game;
            }
            float light = game.grayscale;
            if (!IsNeutral(game))
            {
                if (T.T0.grayscale < 0.5f && light > 0.35f)
                {
                    // Chosen for a dark back.
                    return PcTheme.A(Color.Lerp(game, T.T0, 0.6f), game.a);
                }
                // A page's dark green or red was chosen for a white one.
                return isPage && light < 0.5f && T.T0.grayscale > 0.5f ? PcTheme.A(Color.Lerp(game, T.T0, 0.35f), game.a) : game;
            }
            if (isPage)
            {
                return PcTheme.A(light > 0.9f ? T.T0 : light < 0.35f ? T.T1 : T.T2, game.a);
            }
            return PcTheme.A(light > 0.9f ? T.T0 : light > 0.6f || light < 0.15f ? T.T1 : T.T3, game.a);
        }

        // ---- Toggles that write their colour every frame ----

        /// <summary>Its own colours are exchanged: the game writes some of them every frame.</summary>
        private void Take(ImageToggleState toggle)
        {
            toggles.Add(new ToggleColours
            {
                Toggle = toggle,
                Active = toggle.ActiveColour,
                Inactive = toggle.InactiveColour,
                Disabled = toggle.DisabledColour,
                DisabledActive = toggle.DisabledActiveColour,
                Hover = toggle.HoverColour,
                DisabledHover = toggle.DisabledHoverColor,
            });
            Image image = toggle.TargetImage;
            if (known.Contains(image) || RoleOf(image) is not Role role)
            {
                return;
            }
            known.Add(image);
            if (role == Role.Control)
            {
                toggle.ActiveColour = PcTheme.A(T.Acc, 0.26f);
                toggle.InactiveColour = PcTheme.A(T.Ink, 0.055f);
                toggle.DisabledColour = PcTheme.A(T.Ink, 0.025f);
                toggle.DisabledActiveColour = PcTheme.A(T.Acc, 0.13f);
                toggle.HoverColour = PcTheme.A(T.Ink, 0.14f);
                toggle.DisabledHoverColor = PcTheme.A(T.Ink, 0.06f);
            }
            else
            {
                toggle.ActiveColour = Colour(role, toggle.ActiveColour);
                toggle.InactiveColour = role == Role.Frame ? T.Line : Colour(role, toggle.InactiveColour);
                toggle.DisabledColour = role == Role.Frame ? T.Line : Colour(role, toggle.DisabledColour);
                toggle.DisabledActiveColour = role == Role.Frame ? PcTheme.A(T.Acc, 0.5f) : Colour(role, toggle.DisabledActiveColour);
                toggle.HoverColour = role == Role.Frame ? T.Line2 : Colour(role, toggle.HoverColour);
                toggle.DisabledHoverColor = role == Role.Frame ? T.Line : Colour(role, toggle.DisabledHoverColor);
            }
            toggle.ResetColor();
        }

        public void GiveBack()
        {
            foreach (Painted one in images)
            {
                if (one.Graphic != null)
                {
                    one.Graphic.color = one.Graphic.color == one.Ours ? one.Game : one.Graphic.color;
                }
            }
            foreach (Written one in texts)
            {
                if (one.Label == null)
                {
                    continue;
                }
                if (one.ByTag && one.Label.text == one.OurText)
                {
                    one.Label.text = one.GameText;
                }
                if (!one.ByTag && one.Label.color == one.Ours)
                {
                    one.Label.color = one.Game;
                }
            }
            foreach (ToggleColours own in toggles)
            {
                ImageToggleState toggle = own.Toggle;
                if (toggle != null)
                {
                    toggle.ActiveColour = own.Active;
                    toggle.InactiveColour = own.Inactive;
                    toggle.DisabledColour = own.Disabled;
                    toggle.DisabledActiveColour = own.DisabledActive;
                    toggle.HoverColour = own.Hover;
                    toggle.DisabledHoverColor = own.DisabledHover;
                    if (toggle.TargetImage != null)
                    {
                        toggle.ResetColor();
                    }
                }
            }
            foreach (Caret own in carets)
            {
                if (own.Field != null)
                {
                    own.Field.caretColor = own.Colour;
                    own.Field.customCaretColor = own.Custom;
                }
            }
            foreach (Mask mask in masks)
            {
                if (mask != null)
                {
                    mask.showMaskGraphic = true;
                }
            }
            images.Clear();
            texts.Clear();
            toggles.Clear();
            carets.Clear();
            masks.Clear();
            known.Clear();
            piece = null;
        }
    }
}
