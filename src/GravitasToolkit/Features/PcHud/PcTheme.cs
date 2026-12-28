using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using GravitasToolkit.Core;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>What a colour lies on. A theme may give each its own tokens; one that does not has the same on all.</summary>
    internal enum PcSurface
    {
        /// <summary>The panels at the edges of the screen (the file's main tokens).</summary>
        Edge,
        /// <summary>At the edges, right over the colony, where the theme draws no panel.</summary>
        Open,
        /// <summary>Windows, the selection and building cards, lists that open.</summary>
        Page,
        /// <summary>The title band of a page.</summary>
        Title,
        /// <summary>A text button on a page.</summary>
        Button,
    }

    /// <summary>
    /// The PC interface's look as data: a theme is one JSON file of design tokens (Themes/*.json, embedded), a tint a
    /// smaller set inside it that sets the accent only. Every part reads its colours, corner radii and edges from
    /// <see cref="Current"/>, never from constants, so a theme is added by adding a file and an entry in
    /// <see cref="PcHudTheme"/>. Danger stays red and attention amber in every tint; the shapes beside them (triangle, dot)
    /// carry the meaning too.
    /// A theme can change its tokens by what lies under them (<see cref="PcSurface"/>, the blocks "open", "page", "title" and
    /// "button" of its file): what draws or repaints says where it is with <see cref="On"/>. Tokens a file leaves out have the
    /// value that draws nothing extra, so a new one changes no other theme.
    /// </summary>
    internal sealed class PcTheme
    {
        private const string ResourcePrefix = "GravitasToolkit.Features.PcHud.Themes.";

        private static readonly Dictionary<string, PcTheme[]> loaded = new Dictionary<string, PcTheme[]>();
        private static readonly string[] blocks = { null, "open", "page", "title", "button" };
        private static PcTheme[] current;
        private static PcHudTheme currentTheme;
        private static PcHudTint currentTint;
        private static PcHudPanels currentPanels;

        public string Id { get; private set; }
        public string TintName { get; private set; }

        // Colours (straight from the file; names follow the mock's CSS tokens).
        public Color Ink, Shade, PanelBase, Glass, GlassSolid, GlassAlerts, GlassRest, Line, Line2;
        public Color T0, T1, T2, T3, OnLight, Acc, AccText, Att, OnAtt, Danger, DangerDeep, OnDanger, DangerText;
        public Color Good, Bad, Pos, KcBg, KcEdge, KcText, IconFrame;

        // Shapes, in design units.
        public float Radius, RadiusS, Cut, Edge;

        /// <summary>The band under a page's title; clear for none.</summary>
        public Color Band;
        /// <summary>The bar under a section's caption; clear for none.</summary>
        public Color Section, SectionText;
        /// <summary>The bar of a card's tabs and its lit tab; clear for a line under the lit one.</summary>
        public Color Tabs, TabOn;
        /// <summary>A panel's edge.</summary>
        public Color Border;
        /// <summary>A square button that is on, or under the mouse.</summary>
        public Color Lit, LitRing, Over;
        /// <summary>A text button, and the main one of a page.</summary>
        public Color Button, ButtonOver, Main, MainText;
        /// <summary>What is chosen in a list or a title.</summary>
        public Color Chosen, ChosenRing, ChosenText;
        /// <summary>A switch that is on, and its knob.</summary>
        public Color SwitchOn, KnobOn;
        /// <summary>A field to type in; clear for darker than what it is on.</summary>
        public Color Field, FieldEdge;
        /// <summary>A hollow that holds choices. Not set: the shade, as dark as the place asks.</summary>
        public Color Hollow;
        /// <summary>The chosen one of a row of choices, and its text.</summary>
        public Color Pick, PickText;
        /// <summary>On the deep red.</summary>
        public Color OnDangerDeep;
        /// <summary>The disc behind a picture of something in space, which is pale on a page.</summary>
        public Color Space;
        /// <summary>The knob of a slider.</summary>
        public Color SliderKnob;
        /// <summary>Under the picture of what a card is about.</summary>
        public Color Portrait;
        /// <summary>What one-colour white pictures become; clear to leave them.</summary>
        public Color WhiteIcons;

        /// <summary>The back and edge of a piece that stands alone at the edge of the screen (with no panel around it), and of the pieces that lead out of the colony.</summary>
        public Color Piece, PieceEdge, PieceLight, PieceAway;
        /// <summary>Behind each alert, and each line under them.</summary>
        public Color Strip, StripLow, StripText;
        /// <summary>Behind the side column's list where the column has no panel; clear for none.</summary>
        public Color Backing;
        /// <summary>The edge of a field being typed in.</summary>
        public Color Focus;
        /// <summary>Behind the speed buttons, and the small ones beside them.</summary>
        public Color Inset;
        public Color SpeedOn, PauseOn, SpeedText, PauseText;

        /// <summary>Largest radius of a corner that is not round; 0 for no limit.</summary>
        public float Corner;
        /// <summary>Shortcut letters are written on the buttons.</summary>
        public bool Keys = true;
        /// <summary>The edges are written in the game's heading font, the screens' names in capitals.</summary>
        public bool Headings;
        /// <summary>Texts and pictures have a dark line around them.</summary>
        public bool Outlined;
        /// <summary>The names of the main tools stand under them.</summary>
        public bool ToolNames;
        /// <summary>The game's overlay legend keeps its own colours.</summary>
        public bool GameLegend;
        /// <summary>Skill and research boxes, and the hours of a schedule, are filled in their full colours.</summary>
        public bool FullBoxes;
        /// <summary>The size of the pictures on the bar's squares and on the tools, over the usual one.</summary>
        public float BarIcon = 1f, ToolIcon = 1f;
        /// <summary>The game's pictures behind a build category and a tool (rest, on, not available); null for the theme's own square.</summary>
        public string[] TileArt, ToolArt;

        private JObject panels;
        private PcHudPanels opacity;

        /// <summary>A part of the edges has its own fill in this theme; clear for no panel at all.</summary>
        public bool PanelOf(string part, out Color fill)
        {
            fill = Color.clear;
            string colour = panels != null ? (string)panels[part] : null;
            if (colour == null)
            {
                return false;
            }
            fill = colour.Length > 0 ? PanelFill(ParseColour(colour, part), opacity) : Color.clear;
            return true;
        }

        /// <summary>Corners of the chips and text fields, about 30 high: rounded rectangles, not ovals.</summary>
        public float RadiusChip => Mathf.Min(RadiusS, 7f);

        /// <summary>What is being drawn or repainted now lies on this.</summary>
        public static PcSurface Surface { get; private set; }

        /// <summary>Until it is disposed of, <see cref="Current"/> is the theme's tokens for this surface.</summary>
        public static Scope On(PcSurface surface) => new Scope(surface);

        internal readonly struct Scope : IDisposable
        {
            private readonly PcSurface before;

            public Scope(PcSurface surface)
            {
                before = Surface;
                Surface = surface;
            }

            public void Dispose() => Surface = before;
        }

        /// <summary>The theme, tint and panels the options name (falls back to Glass when a file is missing or broken).</summary>
        public static PcTheme Current => Of(Surface);

        /// <summary>The theme's tokens for a surface.</summary>
        public static PcTheme Of(PcSurface surface)
        {
            Options o = Options.Instance;
            if (current == null || o.PcHudTheme != currentTheme || o.PcHudTint != currentTint || o.PcHudPanels != currentPanels)
            {
                current = Load(FileOf(o.PcHudTheme), (int)o.PcHudTint, o.PcHudPanels) ?? Load("glass", 0, o.PcHudPanels) ?? Fallback();
                currentTheme = o.PcHudTheme;
                currentTint = o.PcHudTint;
                currentPanels = o.PcHudPanels;
            }
            return current[(int)surface];
        }

        /// <summary>A key that changes when the look changes (the interface is rebuilt then).</summary>
        public static string Key
        {
            get
            {
                Options o = Options.Instance;
                return KeyOf(FileOf(o.PcHudTheme), (int)o.PcHudTint, o.PcHudPanels);
            }
        }

        private static string FileOf(PcHudTheme theme)
        {
            switch (theme)
            {
                case PcHudTheme.Gravitas: return "gravitas";
                case PcHudTheme.Classic: return "basegame";
                case PcHudTheme.HighContrast: return "contrast";
                default: return "glass";
            }
        }

        private static string KeyOf(string id, int tint, PcHudPanels panels) => id + "/" + tint + "/" + (int)panels;

        private static PcTheme[] Load(string id, int tint, PcHudPanels panels)
        {
            string key = KeyOf(id, tint, panels);
            if (loaded.TryGetValue(key, out PcTheme[] theme))
            {
                return theme;
            }
            try
            {
                using (Stream stream = typeof(PcTheme).Assembly.GetManifestResourceStream(ResourcePrefix + id + ".json"))
                {
                    if (stream == null)
                    {
                        Log.Warn("PcHud: theme file missing: " + id);
                        return null;
                    }
                    using (StreamReader reader = new StreamReader(stream))
                    {
                        JObject root = JObject.Parse(reader.ReadToEnd());
                        theme = new PcTheme[blocks.Length];
                        for (int i = 0; i < blocks.Length; i++)
                        {
                            theme[i] = i == 0 || root[blocks[i]] != null ? FromJson(id, root, blocks[i], tint, panels) : theme[0];
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PcHud.Theme." + id, e);
                theme = null;
            }
            loaded[key] = theme;
            return theme;
        }

        /// <summary>A panel's colour as opaque as the option asks; see-through, text must stay readable over a bright base.</summary>
        private static Color PanelFill(Color c, PcHudPanels panels)
        {
            switch (panels)
            {
                case PcHudPanels.SeeThrough: return A(c, Mathf.Max(0.6f, c.a - 0.25f));
                case PcHudPanels.Solid: return A(c, 1f);
                default: return c;
            }
        }

        /// <summary>The main tokens with those of <paramref name="block"/> over them.</summary>
        private static PcTheme FromJson(string id, JObject root, string block, int tint, PcHudPanels panels)
        {
            JObject t = (JObject)root["tokens"].DeepClone();
            if (block != null)
            {
                t.Merge(root[block]);
            }
            JArray tints = root["tints"] as JArray;
            JObject chosen = tints != null && tints.Count > 0 ? (JObject)tints[Mathf.Clamp(tint, 0, tints.Count - 1)] : null;
            Color Text(string value, string name) => value != null && value.StartsWith("acc", StringComparison.Ordinal)
                ? ParseColour((string)chosen["acc"] + value.Substring(3), name) : ParseColour(value, name);
            Color C(string name) => Text((string)t[name], name);
            Color Or(string name, Color none) => t[name] != null ? C(name) : none;
            float F(string name) => t[name] != null ? (float)t[name] : 0f;
            bool B(string name, bool none) => t[name] != null ? (bool)t[name] : none;
            string[] Art(string name) => t[name] != null ? ((string)t[name]).Split('|') : null;
            PcTheme theme = new PcTheme
            {
                Id = id,
                TintName = chosen != null ? (string)chosen["name"] : string.Empty,
                Ink = C("ink"), Shade = C("shade"), PanelBase = C("panel"),
                Glass = C("glass"), GlassSolid = C("glassSolid"), GlassAlerts = C("glassAlerts"), GlassRest = C("glassRest"),
                Line = C("line"), Line2 = C("line2"),
                T0 = C("t0"), T1 = C("t1"), T2 = C("t2"), T3 = C("t3"), OnLight = C("onLight"),
                Acc = t["acc"] != null ? C("acc") : chosen != null ? ParseColour((string)chosen["acc"], "acc") : C("t1"),
                AccText = t["accText"] != null ? C("accText") : chosen != null ? ParseColour((string)chosen["accText"], "accText") : C("t0"),
                Att = C("att"), OnAtt = C("onAtt"),
                Danger = C("danger"), DangerDeep = C("dangerDeep"), OnDanger = C("onDanger"), DangerText = C("dangerText"),
                Good = C("good"), Bad = C("bad"), Pos = C("pos"),
                KcBg = C("kcBg"), KcEdge = C("kcEdge"), KcText = C("kcText"), IconFrame = C("iconFrame"),
                Radius = F("radius"), RadiusS = F("radiusS"), Cut = F("cut"), Edge = Mathf.Max(1f, F("edge")),
                Corner = F("corner"),
                Keys = B("keys", true), Headings = B("headings", false), Outlined = B("outlined", false), ToolNames = B("toolNames", false),
                GameLegend = B("gameLegend", false), FullBoxes = B("fullBoxes", false),
                BarIcon = t["barIcon"] != null ? F("barIcon") : 1f, ToolIcon = t["toolIcon"] != null ? F("toolIcon") : 1f,
                TileArt = Art("tileArt"), ToolArt = Art("toolArt"),
                panels = t["panels"] as JObject, opacity = panels,
            };
            Color ink = theme.Ink, acc = theme.Acc, none = Color.clear;
            theme.Band = Or("band", none);
            theme.Section = Or("section", none);
            theme.SectionText = Or("sectionText", theme.T3);
            theme.Tabs = Or("tabs", none);
            theme.TabOn = Or("tabOn", none);
            theme.Border = Or("border", theme.Line);
            theme.Lit = Or("lit", A(acc, 0.26f));
            theme.LitRing = Or("litRing", acc);
            theme.Over = Or("over", A(ink, 0.12f));
            theme.Button = Or("button", A(ink, 0.08f));
            theme.ButtonOver = Or("buttonOver", A(ink, 0.17f));
            theme.Main = Or("main", acc);
            theme.MainText = Or("mainText", Color.white);
            theme.Chosen = Or("chosen", A(acc, 0.24f));
            theme.ChosenRing = Or("chosenRing", acc);
            theme.ChosenText = Or("chosenText", theme.T0);
            theme.SwitchOn = Or("switchOn", acc);
            theme.KnobOn = Or("knobOn", Color.white);
            theme.Field = Or("field", none);
            theme.FieldEdge = Or("fieldEdge", none);
            theme.Space = Or("space", none);
            theme.Hollow = Or("hollow", none);
            theme.Pick = Or("pick", none);
            theme.PickText = Or("pickText", theme.ChosenText);
            theme.OnDangerDeep = Or("onDangerDeep", theme.DangerText);
            theme.SliderKnob = Or("sliderKnob", Color.white);
            theme.Portrait = Or("portrait", theme.IconFrame);
            theme.WhiteIcons = Or("whiteIcons", none);
            theme.Piece = Or("piece", none);
            theme.PieceEdge = Or("pieceEdge", none);
            theme.PieceLight = Or("pieceLight", none);
            theme.PieceAway = Or("pieceAway", theme.Piece);
            theme.Strip = Or("strip", none);
            theme.StripLow = Or("stripLow", none);
            theme.StripText = Or("stripText", theme.T3);
            theme.Backing = Or("backing", none);
            theme.Focus = Or("focus", acc);
            theme.Inset = Or("inset", none);
            theme.SpeedOn = Or("speedOn", acc);
            theme.SpeedText = Or("speedText", theme.T0);
            theme.PauseOn = Or("pauseOn", theme.Att);
            theme.PauseText = Or("pauseText", theme.OnAtt);
            if (!B("opaque", false))
            {
                theme.Glass = PanelFill(theme.Glass, panels);
                theme.GlassSolid = PanelFill(theme.GlassSolid, panels);
                theme.GlassAlerts = PanelFill(theme.GlassAlerts, panels);
                theme.GlassRest = PanelFill(theme.GlassRest, panels);
                // What a theme draws in the place of panels follows the option too.
                Color Own(Color c) => c.a > 0f ? PanelFill(c, panels) : c;
                theme.Piece = Own(theme.Piece);
                theme.PieceAway = Own(theme.PieceAway);
                theme.Field = Own(theme.Field);
                theme.Strip = Own(theme.Strip);
                theme.StripLow = Own(theme.StripLow);
                theme.Band = Own(theme.Band);
                theme.Tabs = Own(theme.Tabs);
                theme.Backing = Own(theme.Backing);
            }
            return theme;
        }

        /// <summary>"#rrggbb", "#rrggbbaa" or "r,g,b[,a]" (0-255, alpha 0-1).</summary>
        internal static Color ParseColour(string text, string name)
        {
            if (string.IsNullOrEmpty(text))
            {
                Log.Warn("PcHud: theme colour missing: " + name);
                return Color.magenta;
            }
            text = text.Trim();
            if (text[0] == '#')
            {
                if (ColorUtility.TryParseHtmlString(text, out Color c))
                {
                    return c;
                }
            }
            else
            {
                string[] parts = text.Split(',');
                if (parts.Length >= 3)
                {
                    float r = float.Parse(parts[0], CultureInfo.InvariantCulture) / 255f;
                    float g = float.Parse(parts[1], CultureInfo.InvariantCulture) / 255f;
                    float b = float.Parse(parts[2], CultureInfo.InvariantCulture) / 255f;
                    float a = parts.Length > 3 ? float.Parse(parts[3], CultureInfo.InvariantCulture) : 1f;
                    return new Color(r, g, b, a);
                }
            }
            Log.Warn("PcHud: theme colour unreadable: " + name + " = " + text);
            return Color.magenta;
        }

        /// <summary>Plain white on dark, when no file can be read.</summary>
        private static PcTheme[] Fallback()
        {
            JObject root = JObject.Parse(@"{ 'tokens': { 'ink': '255,255,255', 'shade': '0,0,0', 'panel': '13,15,26',
                'glass': '13,15,26,0.8', 'glassSolid': '15,18,31,0.9', 'glassAlerts': '13,15,26,0.85', 'glassRest': '10,13,20,0.4',
                'line': '255,255,255,0.11', 'line2': '255,255,255,0.2', 't0': '#ffffff', 't1': '#ffffff', 't2': '#abb0c4', 't3': '#70758c', 'onLight': '#000000',
                'acc': '199,79,140', 'accText': '#ffffff', 'att': '245,184,64', 'onAtt': '#000000',
                'danger': '240,87,74', 'dangerDeep': '120,23,23', 'onDanger': '#000000', 'dangerText': '#ffffff',
                'good': '#5ed499', 'bad': '#ff7a6e', 'pos': '#4fd4b5', 'kcBg': '255,255,255,0.04', 'kcEdge': '255,255,255,0.2', 'kcText': '#abb0c4',
                'iconFrame': '255,255,255,0.045', 'radius': 16, 'radiusS': 10, 'cut': 0, 'edge': 1 } }");
            PcTheme theme = FromJson("fallback", root, null, 0, PcHudPanels.Theme);
            return new[] { theme, theme, theme, theme, theme };
        }

        /// <summary>The colour of a hollow, <paramref name="deep"/> where the theme has no own colour for it.</summary>
        public Color HollowOf(float deep) => Hollow.a > 0f ? Hollow : A(Shade, deep);

        /// <summary>The corners of a field that is a pill elsewhere.</summary>
        public float PillOf(float radius) => FieldEdge.a > 0f ? RadiusS : radius;

        /// <summary>The edge of a field: the theme's own for fields, or the line used there.</summary>
        public Color EdgeOf(Color line) => FieldEdge.a > 0f ? FieldEdge : line;

        /// <summary>The background of a field to type in: darker than the panel by so much, only a little on a light panel, where its text is dark.</summary>
        public Color FieldBack(float darker) => Field.a > 0f ? Field : A(Shade, PanelBase.grayscale > 0.5f ? 0.1f : darker);

        /// <summary>A token colour at another opacity (the mock's rgba(var(--ink), .07) and the like).</summary>
        public static Color A(Color c, float alpha)
        {
            c.a = alpha;
            return c;
        }
    }
}
