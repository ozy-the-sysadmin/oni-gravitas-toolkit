using System;
using System.Collections.Generic;
using System.Linq;
using Klei.AI;
using OniKit.Ui;
using STRINGS;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// A building on blueprint paper: what goes in at its left, what comes out at its right, live. The paper has its own
    /// colours in every theme. <see cref="Tiles"/> are the facts under it.
    /// </summary>
    internal sealed class PcPlan
    {
        public static readonly Color Paper = new Color(0.106f, 0.196f, 0.302f), Line = new Color(0.55f, 0.80f, 1f), Text = new Color(0.95f, 0.98f, 1f), Quiet = new Color(0.66f, 0.78f, 0.89f);
        private static readonly Color good = new Color(0.45f, 0.88f, 0.60f), care = new Color(1f, 0.76f, 0.35f), bad = new Color(1f, 0.54f, 0.47f);

        private const float Grid = 25f, Picture = 92f, IconSize = 28f, TextX = 35f, Arrow = 9f, Pad = 10f;

        /// <summary>One thing that goes in or comes out.</summary>
        public sealed class Flow
        {
            public Sprite Icon;
            public Color Tint = Color.white;
            public string Name;
            public Func<string> Value;
            /// <summary>A third line.</summary>
            public Func<string> Small;
            /// <summary>Its colour, in the theme's colours; null: quiet.</summary>
            public Func<Color> SmallColour;
            public Func<string> Tip;
            public ToolTip GameTip;
            public System.Action Click;

            public float Height => Value == null ? 44f : Small != null ? 58f : 42f;
        }

        /// <summary>A fact with its icon: a value over its name, or the name alone.</summary>
        public sealed class Tile
        {
            public Sprite Icon;
            public Color Tint = Color.white;
            public Func<string> Value;
            public Func<string> Name;
            public Func<Color> Colour;
            public Func<string> Tip;
            public ToolTip GameTip;
        }

        public readonly List<Flow> In = new List<Flow>(), Out = new List<Flow>();

        private static PcTheme T => PcTheme.Current;

        // ---- The paper ----

        public static RectTransform Sheet(PcPage page, float h)
        {
            RectTransform sheet = PcKit.Rect(page.Content, "Plan", PcPage.Side, page.Y, page.Inner, h);
            UiKit.Image(sheet, Paper, PcShapes.Fill(T.RadiusS, 0f), true);
            for (float x = Grid; x < page.Inner - 1f; x += Grid)
            {
                PcKit.Plate(sheet, "V", x, 0f, 1f, h, PcTheme.A(Line, 0.10f));
            }
            for (float y = Grid; y < h - 1f; y += Grid)
            {
                PcKit.Plate(sheet, "H", 0f, y, page.Inner, 1f, PcTheme.A(Line, 0.10f));
            }
            return sheet;
        }

        /// <summary>Draws the building with its flows; nothing without any.</summary>
        public void Draw(PcPage page, GameObject target)
        {
            if (In.Count + Out.Count == 0)
            {
                return;
            }
            page.Space(14f);
            float left = In.Sum(flow => flow.Height), right = Out.Sum(flow => flow.Height);
            float room = Mathf.Max(Mathf.Max(left, right), Picture) + 20f;
            RectTransform sheet = Sheet(page, room);
            // With one side empty the building stands there.
            bool both = In.Count > 0 && Out.Count > 0;
            float column = both ? (page.Inner - Picture) / 2f : page.Inner * 0.56f;
            float middle = both ? page.Inner / 2f : In.Count > 0 ? (column + page.Inner) / 2f : (page.Inner - column) / 2f;
            Tuple<Sprite, Color> art = Def.GetUISprite(target);
            PcKit.Icon(sheet, "Building", art?.first, middle - Picture / 2f, (room - Picture) / 2f, Picture, Picture, art?.second);
            Column(page, sheet, In, 0f, (room - left) / 2f, column, false);
            Column(page, sheet, Out, page.Inner - column, (room - right) / 2f, column, true);
            page.Space(room);
        }

        private const float ShortRow = 42f;

        /// <summary>The flows alone, for a page with a long list under them: trouble is in the colour of the value, its words in the tooltip.</summary>
        public void DrawShort(PcPage page)
        {
            if (In.Count == 0)
            {
                return;
            }
            page.Space(12f);
            float room = Mathf.Max(In.Count, Out.Count) * ShortRow + 8f, column = page.Inner / 2f;
            RectTransform sheet = Sheet(page, room);
            Column(page, sheet, In, 0f, (room - In.Count * ShortRow) / 2f, column, false, true);
            Column(page, sheet, Out, column, (room - Out.Count * ShortRow) / 2f, column, true, true);
            page.Space(room + 10f);
        }

        private static void Column(PcPage page, RectTransform sheet, List<Flow> flows, float x, float y, float w, bool goesOut, bool brief = false)
        {
            foreach (Flow flow in flows)
            {
                Flow one = flow;
                float h = brief ? ShortRow : one.Height;
                bool third = one.Small != null && !brief;
                RectTransform row = PcKit.Rect(sheet, "Flow " + one.Name, x + 3f, y, w - 6f, h);
                Image back = UiKit.Image(row, Color.clear, PcShapes.Fill(8f, 0f), true);
                float start = goesOut ? Arrow + 8f : Pad - 3f, end = w - 6f - (goesOut ? 5f : Arrow + 8f), textW = end - start - TextX;
                if (goesOut || !brief)
                {
                    PcKit.Icon(row, "Arrow", PcGlyphs.Right, goesOut ? 0f : w - 6f - Arrow, (h - 12f) / 2f, Arrow, 12f, Line);
                }
                DrawIcon(row, one.Icon, start + IconSize / 2f, h / 2f, OneColour(one.Icon) ? Text : one.Tint).color = OneColour(one.Icon) ? Text : one.Tint;
                if (one.Value == null)
                {
                    PcKit.SetFitted(PcKit.Label(row, "Name", string.Empty, start + TextX, 1f, textW, h - 2f, 14.5f, Text, true), one.Name, textW, 14.5f, 11.5f, h - 2f, false);
                }
                else
                {
                    float top = third ? 3f : 2f;
                    LocText value = Written(page, row, one.Value, start + TextX, top, textW, 21f, 16.5f, Text, true);
                    if (brief && one.Small != null && one.SmallColour != null)
                    {
                        page.Every(() =>
                        {
                            // Working out the words sets their colour.
                            one.Small();
                            Color colour = OnPaper(one.SmallColour());
                            value.color = colour == Quiet || colour == good ? Text : colour;
                        });
                    }
                    Written(page, row, () => one.Name, start + TextX, top + 19f, textW, 18f, 14f, Quiet, false);
                    if (third)
                    {
                        LocText small = Written(page, row, one.Small, start + TextX, top + 36f, textW, 17f, 13f, Quiet, false);
                        if (one.SmallColour != null)
                        {
                            page.Every(() => small.color = OnPaper(one.SmallColour()));
                        }
                    }
                }
                if (one.Tip != null)
                {
                    row.gameObject.AddOrGet<ToolTip>().OnToolTip = one.Tip;
                }
                else
                {
                    PcMirror.Tip(row.gameObject, one.GameTip);
                }
                if (one.Click != null)
                {
                    PcButton button = row.gameObject.AddComponent<PcButton>();
                    button.Back = back;
                    button.RestColour = PcTheme.A(Line, 0.12f);
                    button.HoverColour = PcTheme.A(Line, 0.24f);
                    button.Clicked = one.Click;
                    button.Refresh();
                }
                y += h;
            }
        }

        /// <summary>A sign in one colour takes the colour of the text beside it.</summary>
        private static bool OneColour(Sprite icon) => icon != null && (icon == PcDetails.Clock || icon.name.StartsWith("UiGlyph_", StringComparison.Ordinal) || icon.name.StartsWith("OverviewUI_", StringComparison.Ordinal));

        /// <summary>The game's pictures of an attribute have a wide empty edge.</summary>
        private static Image DrawIcon(Transform parent, Sprite icon, float x, float y, Color tint)
        {
            float size = icon != null && icon.name.StartsWith("mod_", StringComparison.Ordinal) ? IconSize * 1.7f : IconSize;
            return PcKit.Icon(parent, "Icon", icon, x - size / 2f, y - size / 2f, size, size, tint);
        }

        /// <summary>A live text, smaller when it is too long.</summary>
        private static LocText Written(PcPage page, Transform parent, Func<string> text, float x, float y, float w, float h, float size, Color colour, bool bold)
        {
            LocText label = PcKit.Label(parent, "Live", string.Empty, x, y, w, h, size, colour, bold);
            label.richText = true;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            string shown = null, dim = ColorUtility.ToHtmlStringRGB(T.T2), onPaper = ColorUtility.ToHtmlStringRGB(Quiet);
            page.Every(() =>
            {
                string now = text() ?? string.Empty;
                if (now == shown)
                {
                    return;
                }
                shown = now;
                now = now.Replace(dim, onPaper);
                label.fontSize = size;
                label.fontSize = Mathf.Clamp(size * w / Mathf.Max(1f, PcKit.Width(label, now)), size * 0.7f, size);
                UiKit.SetText(label, now);
            });
            return label;
        }

        private static Color OnPaper(Color colour) => colour == T.Good ? good : colour == T.Att ? care : colour == T.Bad || colour == T.Danger ? bad : Quiet;

        // ---- The facts ----

        public static void Tiles(PcPage page, List<Tile> tiles)
        {
            const float gap = 8f, h = 50f;
            float half = (page.Inner - gap) / 2f;
            for (int i = 0; i < tiles.Count; i++)
            {
                Tile one = tiles[i];
                bool last = i == tiles.Count - 1;
                float w = last && i % 2 == 0 ? page.Inner : half;
                RectTransform tile = PcKit.Rect(page.Content, "Tile", PcPage.Side + i % 2 * (half + gap), page.Y, w, h);
                UiKit.Image(tile, PcTheme.A(T.Ink, 0.06f), PcShapes.Fill(T.RadiusS, 0f), true);
                DrawIcon(tile, one.Icon, 24f, h / 2f, OneColour(one.Icon) ? T.T0 : one.Tint);
                float x = one.Icon != null ? 47f : 12f, tw = w - x - 8f;
                if (one.Value != null)
                {
                    LocText value = Written(page, tile, one.Value, x, 4f, tw, 23f, 17f, T.T0, true);
                    if (one.Colour != null)
                    {
                        page.Every(() => value.color = one.Colour());
                    }
                    Written(page, tile, one.Name, x, 26f, tw, 19f, 14f, T.T2, false);
                }
                else
                {
                    PcKit.SetLines(PcKit.Label(tile, "Name", string.Empty, x, 2f, tw, h - 4f, 15.5f, T.T0, true), one.Name());
                }
                if (one.GameTip != null)
                {
                    PcMirror.Tip(tile.gameObject, one.GameTip);
                }
                else if (one.Tip != null)
                {
                    tile.gameObject.AddOrGet<ToolTip>().OnToolTip = one.Tip;
                }
                page.Space(last ? h : i % 2 == 1 ? h + gap : 0f);
            }
        }

        // ---- The game's lines ----

        private static void Split(LocText line, out string name, out string value, out string rest)
        {
            string text = PcDetails.Bare(line);
            name = PcGamePanel.NameOf(text);
            value = name.Length < text.Length ? text.Substring(name.Length + 2).Trim() : null;
            int bracket = value != null ? value.IndexOf(" (", StringComparison.Ordinal) : -1;
            rest = bracket > 0 ? value.Substring(bracket + 1).Trim('(', ')') : null;
            value = bracket > 0 ? value.Substring(0, bracket) : value;
        }

        public static Tile TileOf(LocText line)
        {
            Split(line, out string name, out string value, out string rest);
            string under = rest != null ? string.Format(PcSelectionText.Subtitle, name, rest) : name;
            return new Tile { Icon = IconOf(name, out Color tint), Tint = tint, Value = value != null ? () => value : (Func<string>)null, Name = () => under, GameTip = line.GetComponentInParent<ToolTip>() };
        }

        public static Flow FlowOf(LocText line)
        {
            Split(line, out string name, out string value, out string rest);
            return new Flow { Icon = IconOf(name, out Color tint), Tint = tint, Name = name, Value = value != null ? () => value : (Func<string>)null, Small = value != null && rest != null ? () => rest : (Func<string>)null, GameTip = line.GetComponentInParent<ToolTip>() };
        }

        private static Dictionary<string, Sprite> icons;

        /// <summary>The picture of a requirement or effect, found by the game's own text for it, so in every language; null for one it does not know.</summary>
        private static Sprite IconOf(string name, out Color tint)
        {
            if (icons == null)
            {
                icons = new Dictionary<string, Sprite>();
                Know("overlay_liquidvent", UI.BUILDINGEFFECTS.REQUIRESLIQUIDINPUT, UI.BUILDINGEFFECTS.REQUIRESLIQUIDOUTPUT, UI.BUILDINGEFFECTS.REQUIRESLIQUIDOUTPUTS, UI.BUILDINGEFFECTS.ALLOWS_IRRIGATION);
                Know("overlay_gasvent", UI.BUILDINGEFFECTS.REQUIRESGASINPUT, UI.BUILDINGEFFECTS.REQUIRESGASOUTPUT, UI.BUILDINGEFFECTS.REQUIRESGASOUTPUTS, UI.BUILDINGEFFECTS.OVER_PRESSURE_MASS);
                Know("overlay_power", UI.BUILDINGEFFECTS.REQUIRESPOWER, UI.BUILDINGEFFECTS.REQUIRESPOWERGENERATOR, UI.BUILDINGEFFECTS.ENERGYCONSUMED, UI.BUILDINGEFFECTS.ENERGYGENERATED, UI.BUILDINGEFFECTS.BATTERYCAPACITY,
                    UI.BUILDINGEFFECTS.BATTERYLEAK, UI.BUILDINGEFFECTS.MAX_WATTAGE, UI.BUILDINGEFFECTS.ELECTROBANKS, UI.BUILDINGEFFECTS.TRANSFORMER_INPUT_WIRE, UI.BUILDINGEFFECTS.TRANSFORMER_OUTPUT_WIRE);
                Know("overlay_temperature", UI.BUILDINGEFFECTS.HEATGENERATED, UI.BUILDINGEFFECTS.HEATCONSUMED, UI.BUILDINGEFFECTS.HEATER_TARGETTEMPERATURE, UI.BUILDINGEFFECTS.OVERHEAT_TEMP, UI.BUILDINGEFFECTS.MINIMUM_TEMP,
                    UI.BUILDINGEFFECTS.GASCOOLING, UI.BUILDINGEFFECTS.ITEM_TEMPERATURE_ADJUST, UI.BUILDINGEFFECTS.REFINEMENT_ENERGY);
                Know("overlay_farming", UI.BUILDINGEFFECTS.ENABLESDOMESTICGROWTH, UI.BUILDINGEFFECTS.ALLOWS_FERTILIZER, UI.BUILDINGEFFECTS.REQUIRESSEED, UI.BUILDINGEFFECTS.PLANTERBOX_PENTALTY);
                Know("OverviewUI_jobs_icon", UI.BUILD_REQUIRES_SKILL, UI.BUILDINGEFFECTS.REQUIRESSKILLEDOPERATION, UI.BUILDINGEFFECTS.REQUIRESSKILLEDOPERATION_DLC3);
                Know("mod_creativity", UI.BUILDINGEFFECTS.REQUIRESCREATIVITY);
                Know("overlay_rooms", UI.BUILDINGEFFECTS.PREFERS_ROOM, UI.BUILDINGEFFECTS.REQUIRESROOM);
                Know("mod_athletics", UI.BUILDINGEFFECTS.DUPLICANTMOVEMENTBOOST);
                Know("overlay_decor", UI.BUILDINGEFFECTS.DECORPROVIDED);
                Know("mod_stress", UI.BUILDINGEFFECTS.STRESSREDUCEDPERMINUTE);
                Know("mod_morale", UI.BUILDINGEFFECTS.RECREATION, UI.BUILDINGEFFECTS.COMMUNAL_DINING, UI.BUILDINGEFFECTS.MESS_TABLE_SALT);
                Know("mod_medicine", UI.BUILDINGEFFECTS.DOCTORING);
                Know("mod_health", UI.BUILDINGEFFECTS.HIT_POINTS_PER_CYCLE);
                Know("overlay_disease", UI.BUILDINGEFFECTS.REMOVES_DISEASE, UI.BUILDINGEFFECTS.DISEASECONSUMEDPERUSE);
                Know("overlay_radiation", UI.BUILDINGEFFECTS.PARTICLE_PORT_INPUT, UI.BUILDINGEFFECTS.PARTICLE_PORT_OUTPUT, UI.BUILDINGEFFECTS.ACTIVE_PARTICLE_CONSUMPTION);
                Know("overlay_lights", UI.GAMEOBJECTEFFECTS.EMITS_LIGHT, UI.GAMEOBJECTEFFECTS.EMITS_LIGHT_LUX);
                Know("overlay_logic", UI.BUILDINGEFFECTS.MAX_BITS);
                Know("icon_action_store", UI.BUILDINGEFFECTS.STORAGECAPACITY);
                Know("overlay_oxygen", UI.BUILDINGEFFECTS.REFILLOXYGENTANK);
                Know("OverviewUI_research_nav_icon", UI.BUILDINGEFFECTS.PRODUCESDATABANKS);
                icons[UiText.Plain(UI.BUILDINGEFFECTS.REQUIRESMANUALOPERATION)] = icons[UiText.Plain(UI.BUILDINGEFFECTS.ASSIGNEDDUPLICANT)] = PcGlyphs.People;
                foreach (Klei.AI.Attribute attribute in Db.Get().Attributes.resources)
                {
                    Learn(attribute.Name, attribute.uiFullColourSprite ?? attribute.uiSprite);
                }
                foreach (Amount amount in Db.Get().Amounts.resources)
                {
                    Learn(amount.Name, amount.uiSprite);
                }
                foreach (Element element in ElementLoader.elements)
                {
                    string plain = UiText.Plain(element.name);
                    if (!materials.ContainsKey(plain))
                    {
                        materials[plain] = element.tag;
                    }
                }
            }
            tint = Color.white;
            if (materials.TryGetValue(name, out Tag tag))
            {
                Tuple<Sprite, Color> picture = Def.GetUISprite(tag);
                tint = picture?.second ?? Color.white;
                return picture?.first;
            }
            return icons.TryGetValue(name, out Sprite icon) ? icon : null;
        }

        private static readonly Dictionary<string, Tag> materials = new Dictionary<string, Tag>();

        private static void Know(string sprite, params string[] texts)
        {
            foreach (string text in texts)
            {
                Learn(PcGamePanel.NameOf(UiText.Plain(text)), sprite);
            }
        }

        private static void Learn(string name, string sprite)
        {
            name = UiText.Plain(name);
            Sprite picture = string.IsNullOrEmpty(sprite) ? null : Assets.GetSprite(sprite);
            if (picture != null && !icons.ContainsKey(name))
            {
                icons[name] = picture;
            }
        }
    }
}
