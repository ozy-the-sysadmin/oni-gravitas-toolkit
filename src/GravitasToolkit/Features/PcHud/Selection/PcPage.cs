using System;
using System.Collections.Generic;
using System.Globalization;
using OniKit.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The body of the selection card, filled from top to bottom: sections, rows, bars and controls. A text given as a
    /// function is live: <see cref="Refresh"/> writes it again when it changed, without drawing the page again.
    /// </summary>
    internal sealed class PcPage
    {
        public const float Side = 20f;
        private const float RowHeight = 33f;


        private struct Live
        {
            public LocText Label;
            public Func<string> Text;
            public string Shown;
        }

        private readonly List<Live> live = new List<Live>();
        private readonly List<System.Action> refreshers = new List<System.Action>();

        /// <summary>What it writes again lies on what it was made on.</summary>
        private readonly PcSurface surface = PcTheme.Surface;

        public PcPage(RectTransform content, float width)
        {
            Content = content;
            Width = width;
        }

        public RectTransform Content { get; }

        public float Width { get; }

        public float Inner => Width - 2f * Side;

        public float Y { get; private set; }

        private static PcTheme T => PcTheme.Current;

        public void Refresh()
        {
            using PcTheme.Scope on = PcTheme.On(surface);
            for (int i = 0; i < live.Count; i++)
            {
                Live one = live[i];
                string text = one.Text();
                if (text != one.Shown)
                {
                    one.Shown = text;
                    live[i] = one;
                    UiKit.SetText(one.Label, text);
                }
            }
            foreach (System.Action refresh in refreshers)
            {
                refresh();
            }
        }

        public void Every(System.Action refresh)
        {
            refreshers.Add(refresh);
            refresh();
        }

        public void Space(float h) => Y += h;

        private LocText Text(string name, Func<string> text, float x, float y, float w, float h, float size, Color colour, bool bold, TextAlignmentOptions align)
        {
            string now = text();
            LocText label = PcKit.Label(Content, name, now, x, y, w, h, size, colour, bold, false, align);
            live.Add(new Live { Label = label, Text = text, Shown = now });
            label.richText = true;
            return label;
        }

        // ---- Sections and rows ----

        public void Section(string caption, Func<string> right = null)
        {
            // Where windows have a bar under a caption, the card has the words alone, without a line over them.
            bool alone = T.Section.a > 0f && !string.IsNullOrEmpty(caption);
            if (Y > 0f)
            {
                Y += 12f;
                if (!alone)
                {
                    PcKit.Rule(Content, "Rule", 0f, Y, Width, 1f);
                }
            }
            Y += 13f;
            if (string.IsNullOrEmpty(caption))
            {
                return;
            }
            Caption(caption, Y);
            if (right != null)
            {
                Text("CaptionRight", right, Side + Inner * 0.4f, Y, Inner * 0.6f, 18f, 15f, T.T2, true, TextAlignmentOptions.Right);
            }
            Y += 27f;
        }

        /// <summary>The small capitals over a section; returns their width.</summary>
        public float Caption(string caption, float y)
        {
            LocText label = PcKit.Caption(Content, UiText.Plain(caption), Side, y, Inner, false);
            return PcKit.Width(label, label.text) + 2f * (label.rectTransform.anchoredPosition.x - Side);
        }

        /// <summary>A line: an icon if any, a name (wrapped when long) and a value on the right. Returns its rectangle, for a tooltip.</summary>
        public RectTransform Row(string name, Func<string> value, Color? colour = null, Sprite icon = null, Color? tint = null, System.Action click = null,
            float indent = 0f, float valueInset = 0f, Color? ink = null)
        {
            float x = Side + indent;
            float w = Inner - indent - valueInset;
            string shown = value != null ? value() : null;
            float valueW = 0f, iconW = icon != null ? 34f : 0f;
            if (!string.IsNullOrEmpty(shown))
            {
                // A long value takes the room a short name leaves.
                float left = w - iconW - UiText.Width(UiText.Plain(name), UiText.Body(16, T.T1)) - 14f;
                valueW = Mathf.Min(UiText.Width(UiText.Plain(shown), UiText.Body(16, T.T0, true)) + 14f, Mathf.Max(w * 0.45f, left));
            }
            float nameW = w - iconW - valueW - (valueW > 0f ? 10f : 0f);
            RectTransform row = PcKit.Rect(Content, "Row", x - 6f, Y, w + valueInset + 12f, RowHeight);
            LocText label = PcKit.Label(row, "Name", string.Empty, 6f + iconW, 0f, nameW, RowHeight, 16f, ink ?? T.T1);
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            UiKit.SetText(label, name);
            float textH = Mathf.Max(label.GetPreferredValues(name, nameW, 0f).y,
                valueW > 0f ? TextHeight(shown, valueW) : 0f);
            float h = Mathf.Max(RowHeight, textH + 10f);
            UiKit.Place(row, x - 6f, Y, w + valueInset + 12f, h);
            UiKit.Place(label.rectTransform, 6f + iconW, 0f, nameW, h);
            if (icon != null)
            {
                PcKit.Icon(row, "Icon", icon, 6f, (h - 26f) / 2f, 26f, 26f, tint);
            }
            if (value != null)
            {
                float vw = Mathf.Max(valueW, 40f);
                LocText right = Text("Value", value, x + w - vw, Y, vw, h, 16f, colour ?? T.T0, true, TextAlignmentOptions.Right);
                right.textWrappingMode = TextWrappingModes.Normal;
                right.overflowMode = TextOverflowModes.Overflow;
            }
            Image back = UiKit.Image(row, Color.clear, PcShapes.Fill(8f, 0f), true);
            if (click != null)
            {
                PcButton button = row.gameObject.AddComponent<PcButton>();
                button.Back = back;
                button.RestColour = Color.clear;
                button.HoverColour = PcTheme.A(T.Ink, 0.08f);
                button.Clicked = click;
            }
            Y += h;
            return row;
        }

        private float TextHeight(string text, float w)
        {
            LocText probe = PcKit.Label(Content, "Probe", string.Empty, 0f, 0f, w, 20f, 16f, T.T0, true);
            probe.textWrappingMode = TextWrappingModes.Normal;
            float h = probe.GetPreferredValues(text, w, 0f).y;
            UiKit.Destroy(probe.rectTransform);
            return h;
        }

        private const float ThingHeight = 50f, ThingLine = 38f;

        /// <summary>
        /// Something with its picture, a small text under its name (after it when <paramref name="line"/>) and a value at the
        /// right. <paramref name="choice"/>: one of a list, lit when picked. <paramref name="bare"/>: no room kept for a picture.
        /// </summary>
        public RectTransform Thing(Sprite icon, Color? tint, string name, Func<string> small, Func<string> value, Func<Color> smallColour = null, Func<Color> valueColour = null, System.Action click = null,
            bool opens = false, bool line = false, bool? choice = null, bool dim = false, string tip = null, bool bare = false, float picture = 30f)
        {
            const float pad = 8f;
            float h = line || small == null ? ThingLine : ThingHeight, w = Inner + 2f * pad;
            RectTransform row = PcKit.Rect(Content, "Thing " + name, Side - pad, Y, w, h);
            bool on = choice == true;
            Image back = UiKit.Image(row, on ? PcTheme.A(T.Ink, 0.09f) : Color.clear, PcShapes.Fill(T.RadiusS, 0f), true);
            float x = pad;
            if (choice != null)
            {
                RectTransform box = PcKit.Rect(row, "Box", x, (h - 18f) / 2f, 18f, 18f);
                UiKit.Image(box, on ? T.Acc : Color.clear, PcShapes.Fill(5f, 0f));
                if (on)
                {
                    PcKit.Icon(box, "Mark", UiGlyphs.Check, 2f, 2f, 14f, 14f).color = T.MainText;
                }
                else
                {
                    UiKit.Image(UiKit.Fill(box, "Edge"), PcTheme.A(T.T2, dim ? 0.45f : 1f), PcShapes.Outline(5f, 0f, 1.5f));
                }
                x += 28f;
            }
            float size = h == ThingLine ? 28f : picture;
            if (icon != null)
            {
                PcKit.Icon(row, "Icon", icon, x, (h - size) / 2f, size, size, PcTheme.A(tint ?? Color.white, dim ? 0.45f : 1f));
            }
            x += bare ? 0f : size > 30f ? size + 10f : 42f;
            float right = w - pad - (opens ? 20f : 0f);
            if (opens)
            {
                PcKit.Icon(row, "Opens", PcGlyphs.Right, w - pad - 12f, (h - 12f) / 2f, 12f, 12f, T.T2);
            }
            float valueW = 0f;
            if (value != null)
            {
                LocText label = Text("ThingValue", value, Side - pad + x, Y, right - x, h, 17f, T.T0, true, TextAlignmentOptions.Right);
                label.overflowMode = TextOverflowModes.Overflow;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                valueW = PcKit.Width(label, value()) + 14f;
                if (valueColour != null)
                {
                    Every(() => label.color = valueColour());
                }
            }
            float textW = right - x - valueW;
            LocText title = PcKit.Label(row, "Name", string.Empty, x, small == null || line ? 0f : 5f, textW, small == null || line ? h : 22f, 17f, dim ? T.T2 : T.T0, true);
            PcKit.SetLines(title, name);
            float after = line ? Mathf.Min(PcKit.Width(title, name), textW) + 9f : 0f;
            if (small != null && textW - after > 40f)
            {
                LocText under = PcKit.Label(row, "Small", string.Empty, x + after, line ? 1f : 26f, line ? textW - after : right - x, line ? h : 20f, 14.5f, T.T2);
                under.overflowMode = TextOverflowModes.Ellipsis;
                string shown = null;
                Every(() =>
                {
                    string text = small();
                    if (text != shown)
                    {
                        shown = text;
                        UiKit.SetText(under, text);
                        if (!line)
                        {
                            UiKit.Place(title.rectTransform, x, string.IsNullOrEmpty(text) ? (h - 24f) / 2f : 4f, textW, 24f);
                        }
                    }
                    if (smallColour != null)
                    {
                        under.color = smallColour();
                    }
                });
            }
            if (click != null)
            {
                PcButton button = row.gameObject.AddComponent<PcButton>();
                button.Back = back;
                button.RestColour = back.color;
                button.HoverColour = PcTheme.A(T.Ink, on ? 0.09f : 0.06f);
                button.Clicked = click;
            }
            PcKit.Tip(row.gameObject, tip);
            Y += h;
            return row;
        }

        /// <summary>A part of a text in its own colour, for a label that takes markup.</summary>
        public static string Tint(string text, Color colour) => "<color=#" + ColorUtility.ToHtmlStringRGB(colour) + ">" + text + "</color>";

        /// <summary>A short name and its value.</summary>
        public readonly struct Fact
        {
            public readonly string Name;
            public readonly Func<string> Value;
            public readonly string Tip;

            public Fact(string name, Func<string> value, string tip = null)
            {
                Name = name;
                Value = value;
                Tip = tip;
            }
        }

        /// <summary>Facts in two columns, or in one over the full width.</summary>
        public void Facts(IList<Fact> facts, bool wide)
        {
            const float gap = 28f, line = 29f;
            int columns = wide ? 1 : 2;
            float w = wide ? Inner : (Inner - gap) / 2f;
            Y += 4f;
            for (int i = 0; i < facts.Count; i++)
            {
                Fact fact = facts[i];
                float x = Side + (i % columns) * (w + gap);
                LocText value = Text("FactValue", fact.Value, x, Y, w, line, 15.5f, T.T0, true, TextAlignmentOptions.Right);
                value.overflowMode = TextOverflowModes.Overflow;
                value.textWrappingMode = TextWrappingModes.NoWrap;
                float nameW = w - PcKit.Width(value, fact.Value()) - 8f;
                LocText name = PcKit.Label(Content, "Fact", string.Empty, x, Y, nameW, line, 15.5f, T.T2);
                name.fontSize = Mathf.Clamp(Mathf.Floor(15.5f * nameW / Mathf.Max(1f, PcKit.Width(name, fact.Name))), 12.5f, 15.5f);
                PcKit.SetLines(name, fact.Name);
                if (fact.Tip != null)
                {
                    name.raycastTarget = true;
                    PcKit.Tip(name.gameObject, fact.Tip);
                }
                if (i % columns == columns - 1 || i == facts.Count - 1)
                {
                    Y += line;
                }
            }
        }

        /// <summary>A wrapped text over the full width, without the game's tags.</summary>
        public void Paragraph(string text, Color? colour = null, float size = 16f, bool bold = false)
        {
            text = UiText.Plain(text);
            LocText label = PcKit.Label(Content, "Text", string.Empty, Side, Y, Inner, 20f, size, colour ?? T.T1, bold);
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            label.alignment = TextAlignmentOptions.TopLeft;
            UiKit.SetText(label, text);
            float h = Mathf.Ceil(label.GetPreferredValues(text, Inner, 0f).y);
            UiKit.Place(label.rectTransform, Side, Y, Inner, h);
            Y += h + 4f;
        }

        /// <summary>One of two columns of values with a bar under them (<paramref name="share"/> 0-1, below 0 for none), or a small text there (<paramref name="under"/>).</summary>
        public RectTransform Meter(int index, string name, Func<string> value, Func<float> share, Func<Color> colour, Sprite icon, ToolTip tip, Color? tint = null,
            float iconSize = 24f, Func<string> under = null)
        {
            float w = (Inner - 24f) / 2f;
            float x = Side + (index % 2) * (w + 24f);
            RectTransform box = PcKit.Rect(Content, "Meter " + name, x, Y, w, 34f);
            UiKit.Image(box, Color.clear, null, true);
            PcKit.Icon(box, "Icon", icon, 12f - iconSize / 2f, 16f - iconSize / 2f, iconSize, iconSize, tint);
            LocText right = Text("MeterValue", value, x + w * 0.5f, Y - 1f, w * 0.5f, 22f, 16.5f, T.T0, true, TextAlignmentOptions.Right);
            right.overflowMode = TextOverflowModes.Overflow;
            right.textWrappingMode = TextWrappingModes.NoWrap;
            float nameW = w - 34f - PcKit.Width(right, value()) - 8f;
            LocText label = PcKit.Label(box, "Name", string.Empty, 34f, -1f, nameW, 22f, 16f, T.T2);
            // One line always, so that the two columns stay in step: a long name gets smaller, then is cut.
            label.fontSize = Mathf.Clamp(Mathf.Floor(16f * nameW / Mathf.Max(1f, PcKit.Width(label, name))), 13f, 16f);
            PcKit.SetLines(label, name);
            RectTransform track = PcKit.Rect(box, "Track", 34f, 25f, w - 34f, 6f);
            UiKit.Image(track, PcTheme.A(T.Ink, 0.1f), PcShapes.Fill(3f, 0f));
            RectTransform fill = PcKit.Rect(track, "Fill", 0f, 0f, 6f, 6f);
            Image bar = UiKit.Image(fill, T.T2, PcShapes.Fill(3f, 0f));
            Every(() =>
            {
                float now = share();
                track.gameObject.SetActive(now >= 0f);
                fill.sizeDelta = new Vector2(Mathf.Clamp01(now) * (w - 34f), 6f);
                Color c = colour();
                right.color = c;
                bar.color = c == T.T0 ? T.T2 : c;
            });
            if (under != null)
            {
                Text("MeterUnder", under, x + 34f, Y + 18f, w - 34f, 18f, 14f, T.T2, false, TextAlignmentOptions.Left).overflowMode = TextOverflowModes.Ellipsis;
            }
            if (tip != null)
            {
                PcMirror.Tip(box.gameObject, tip);
            }
            if (index % 2 == 1)
            {
                Y += 43f;
            }
            return box;
        }

        /// <summary>After an odd number of meters.</summary>
        public void EndMeters(int count)
        {
            if (count % 2 == 1)
            {
                Y += 43f;
            }
        }

        // ---- Controls ----

        /// <summary>A named on/off switch.</summary>
        public RectTransform Switch(string name, Func<bool> on, Action<bool> set, string tooltip = null, Sprite icon = null, Color? tint = null)
        {
            const float line = 36f;
            RectTransform row = PcKit.Rect(Content, "Switch " + name, Side, Y, Inner, line);
            float textX = icon != null ? 34f : 0f;
            if (icon != null)
            {
                PcKit.Icon(row, "Icon", icon, 0f, 5f, 26f, 26f, tint);
            }
            float textW = Inner - 60f - textX;
            LocText label = PcKit.Label(row, "Name", string.Empty, textX, 0f, textW, line, 16.5f, T.T1);
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            UiKit.SetText(label, name);
            // A name too long for one line makes the row taller.
            float h = Mathf.Max(line, Mathf.Ceil(label.GetPreferredValues(name, textW, 0f).y) + 8f);
            UiKit.Place(row, Side, Y, Inner, h);
            UiKit.Place(label.rectTransform, textX, 0f, textW, h);
            RectTransform track = PcKit.Rect(row, "Track", Inner - 46f, 5f, 46f, 26f);
            Image back = UiKit.Image(track, Color.clear, PcShapes.Fill(13f, 0f), true);
            Image knob = PcKit.Icon(track, "Knob", PcGlyphs.Dot, 3f, 3f, 20f, 20f);
            PcButton button = track.gameObject.AddComponent<PcButton>();
            button.Back = back;
            System.Action show = () =>
            {
                bool now = on();
                button.RestColour = button.HoverColour = now ? T.SwitchOn : PcTheme.A(T.Ink, 0.16f);
                button.Refresh();
                knob.color = now ? T.KnobOn : T.T2;
                knob.rectTransform.anchoredPosition = new Vector2(now ? 33f : 13f, knob.rectTransform.anchoredPosition.y);
            };
            button.Clicked = () =>
            {
                set(!on());
                show();
            };
            PcKit.Tip(row.gameObject, tooltip);
            UiKit.Image(row, Color.clear, null, true);
            Every(show);
            Y += h + 2f;
            return row;
        }

        /// <summary>A slider with the value in a box to type in, in the setting's own unit. Returns the strip, for a tooltip.</summary>
        public RectTransform Slider(string name, Func<float> get, Action<float> set, Func<float, float> toShare, Func<float, float> fromShare, Func<float, string> number, string unit,
            string tooltip, Func<float, float> typedValue = null)
        {
            const float boxW = 92f;
            float unitW = string.IsNullOrEmpty(unit) ? 0f : UiText.Width(unit, UiText.Body(15, T.T2)) + 8f;
            if (!string.IsNullOrEmpty(name))
            {
                PcKit.SetLines(PcKit.Label(Content, "SliderName", string.Empty, Side, Y, Inner - boxW - unitW - 10f, 34f, 16f, T.T1), name);
            }
            RectTransform box = PcKit.Rect(Content, "Number", Side + Inner - boxW - unitW, Y, boxW, 34f);
            UiKit.Image(box, T.FieldBack(0.4f), PcShapes.Fill(8f, 0f), true);
            UiKit.Image(UiKit.Fill(box, "Edge"), T.EdgeOf(T.Line2), PcShapes.Outline(8f, 0f, 1f));
            TMP_InputField field = Field(box, number(get()), string.Empty, 14, 6f, boxW - 12f, 34f, TextAlignmentOptions.Center);
            field.onValidateInput = (text, at, typed) => char.IsDigit(typed) || typed == '.' || typed == ',' || typed == '-' ? typed : '\0';
            if (unitW > 0f)
            {
                PcKit.Label(Content, "Unit", unit, Side + Inner - unitW + 7f, Y, unitW, 34f, 15f, T.T2);
            }
            Y += 42f;
            RectTransform area = PcKit.Rect(Content, "Slider", Side, Y, Inner, 24f);
            UiKit.Image(area, Color.clear, null, true);
            RectTransform track = PcKit.Rect(area, "Track", 0f, 9f, Inner, 6f);
            UiKit.Image(track, PcTheme.A(T.Ink, 0.12f), PcShapes.Fill(3f, 0f));
            RectTransform fill = PcKit.Rect(area, "Fill", 0f, 9f, 6f, 6f);
            UiKit.Image(fill, T.Acc, PcShapes.Fill(3f, 0f));
            Image knob = PcKit.Icon(area, "Knob", PcGlyphs.Dot, 0f, 2f, 20f, 20f, T.SliderKnob);
            Every(() =>
            {
                float value = get();
                float at = Mathf.Clamp01(toShare(value)) * (Inner - 20f);
                fill.sizeDelta = new Vector2(at + 10f, 6f);
                knob.rectTransform.anchoredPosition = new Vector2(at + 10f, knob.rectTransform.anchoredPosition.y);
                if (!field.isFocused)
                {
                    string text = number(value);
                    if (field.text != text)
                    {
                        field.SetTextWithoutNotify(text);
                    }
                }
            });
            PcDrag drag = area.gameObject.AddComponent<PcDrag>();
            drag.Moved = x =>
            {
                set(fromShare(Mathf.Clamp01((x - 10f) / (Inner - 20f))));
                Refresh();
            };
            field.onEndEdit.Listen(text =>
            {
                if (float.TryParse(Digits(text).Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out float typed))
                {
                    set(typedValue != null ? typedValue(typed) : typed);
                }
                Refresh();
            });
            PcKit.Tip(area.gameObject, tooltip);
            Y += 30f;
            return area;
        }

        /// <summary>A row of choices, one lit; <paramref name="left"/> is the room for a name before them, <paramref name="silent"/> when picking plays its own sound.</summary>
        public void Choice(IList<string> names, Func<int> on, Action<int> pick, float fontSize = 16f, IList<string> tooltips = null, float left = 0f, bool silent = false)
        {
            float gap = 5f;
            float w = (Inner - left - gap * (names.Count - 1)) / names.Count;
            List<PcButton> buttons = new List<PcButton>();
            List<LocText> labels = new List<LocText>();
            for (int i = 0; i < names.Count; i++)
            {
                int index = i;
                RectTransform rt = PcKit.Rect(Content, "Choice " + names[i], Side + left + i * (w + gap), Y, w, 36f);
                PcButton button = rt.gameObject.AddComponent<PcButton>();
                button.Back = UiKit.Image(rt, Color.clear, PcShapes.Fill(8f, 0f), true);
                button.Silent = silent;
                button.Clicked = () =>
                {
                    pick(index);
                    Refresh();
                };
                buttons.Add(button);
                labels.Add(PcKit.Label(rt, "Text", names[i], 0f, 0f, w, 36f, fontSize, T.T2, true, false, TextAlignmentOptions.Center));
                if (tooltips != null)
                {
                    PcKit.Tip(rt.gameObject, tooltips[i]);
                }
            }
            Every(() =>
            {
                int now = on();
                for (int i = 0; i < buttons.Count; i++)
                {
                    buttons[i].RestColour = i == now ? T.T1 : PcTheme.A(T.Ink, 0.055f);
                    buttons[i].HoverColour = i == now ? T.T1 : PcTheme.A(T.Ink, 0.14f);
                    buttons[i].Refresh();
                    labels[i].color = i == now ? T.OnLight : T.T2;
                }
            });
            Y += 40f;
        }

        /// <summary>A button over the full width; <paramref name="main"/> for the one the page is about, in the accent.</summary>
        public PcButton Button(string text, string tooltip, bool enabled, System.Action click, bool main = false)
        {
            RectTransform rt = PcKit.Rect(Content, "Button " + text, Side, Y, Inner, 40f);
            PcButton button = rt.gameObject.AddComponent<PcButton>();
            button.Back = UiKit.Image(rt, Color.clear, PcShapes.Fill(9f, 0f), true);
            main &= enabled;
            button.RestColour = main ? T.Main : enabled ? T.Button : PcTheme.A(T.Ink, 0.03f);
            button.HoverColour = main ? Color.Lerp(T.Main, Color.white, 0.14f) : enabled ? T.ButtonOver : PcTheme.A(T.Ink, 0.03f);
            button.Clicked = enabled ? click : null;
            button.Refresh();
            PcKit.SetFitted(PcKit.Label(rt, "Text", string.Empty, 8f, 0f, Inner - 16f, 40f, 16f, main ? T.MainText : enabled ? PcTheme.Of(PcSurface.Button).T1 : T.T3, true, false, TextAlignmentOptions.Center),
                text, Inner - 16f, 16f, 12f, 40f);
            PcKit.Tip(rt.gameObject, tooltip);
            Y += 46f;
            return button;
        }

        /// <summary>A plain field for typing, which keeps the game's keys quiet while it has focus.</summary>
        public static TMP_InputField Field(RectTransform box, string text, string placeholder, int max, float x, float w, float h, TextAlignmentOptions align)
        {
            TMP_InputField field = UiField.Plain(box, text, placeholder, max, x, 0f, w, h, null, align);
            foreach (Image image in field.GetComponentsInChildren<Image>(true))
            {
                image.color = Color.clear;
            }
            if (field.textComponent != null)
            {
                field.textComponent.fontSize = 16f;
                field.textComponent.color = T.T0;
            }
            if (field.placeholder is TMP_Text faint)
            {
                faint.fontSize = 16f;
                faint.color = T.T3;
            }
            field.caretColor = T.Acc;
            return field;
        }

        /// <summary>A number without the unit after it.</summary>
        public static string Digits(string text)
        {
            int end = text.Length;
            while (end > 0 && !char.IsDigit(text[end - 1]))
            {
                end--;
            }
            return text.Substring(0, end);
        }

    }

    /// <summary>Follows a press and a drag along a strip: x from its left edge, in its own units.</summary>
    internal sealed class PcDrag : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        private readonly PcSurface surface = PcTheme.Surface;
        public Action<float> Moved;

        public void OnPointerDown(PointerEventData eventData) => Move(eventData);

        public void OnDrag(PointerEventData eventData) => Move(eventData);

        private void Move(PointerEventData e)
        {
            using PcTheme.Scope on = PcTheme.On(surface);
            RectTransform rt = (RectTransform)transform;
            if (e.button == PointerEventData.InputButton.Left && RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out Vector2 at))
            {
                try
                {
                    Moved(at.x - rt.rect.xMin);
                }
                catch (Exception ex)
                {
                    Log.WarnOnce("PcHud.Slider", ex);
                }
            }
        }
    }
}
