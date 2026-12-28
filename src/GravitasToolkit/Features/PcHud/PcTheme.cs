using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using GravitasToolkit.Core;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The PC interface's look as data: a theme is one JSON file of design tokens (Themes/*.json, embedded), a tint a
    /// smaller set inside it that sets the accent only. Every part reads its colours, corner radii and edges from
    /// <see cref="Current"/>, never from constants, so a theme is added by adding a file and an entry in
    /// <see cref="PcHudTheme"/>. Danger stays red and attention amber in every tint; the shapes beside them (triangle, dot)
    /// carry the meaning too.
    /// </summary>
    internal sealed class PcTheme
    {
        private const string ResourcePrefix = "GravitasToolkit.Features.PcHud.Themes.";

        private static readonly Dictionary<string, PcTheme> loaded = new Dictionary<string, PcTheme>();
        private static PcTheme current;
        private static string currentKey;

        public string Id { get; private set; }
        public string TintName { get; private set; }

        // Colours (straight from the file; names follow the mock's CSS tokens).
        public Color Ink, Shade, PanelBase, Glass, GlassSolid, GlassAlerts, GlassRest, Line, Line2;
        public Color T0, T1, T2, T3, OnLight, Acc, AccText, Att, OnAtt, Danger, DangerDeep, OnDanger, DangerText;
        public Color Good, Bad, Pos, KcBg, KcEdge, KcText, IconFrame;

        // Shapes, in design units.
        public float Radius, RadiusS, Cut, Edge;

        /// <summary>Corners of the chips and text fields, about 30 high: rounded rectangles, not ovals.</summary>
        public float RadiusChip => Mathf.Min(RadiusS, 7f);

        /// <summary>The theme, tint and panels the options name (falls back to Glass when a file is missing or broken).</summary>
        public static PcTheme Current
        {
            get
            {
                Options o = Options.Instance;
                string key = Key;
                if (current == null || key != currentKey)
                {
                    current = Load(FileOf(o.PcHudTheme), (int)o.PcHudTint, o.PcHudPanels) ?? Load("glass", 0, o.PcHudPanels) ?? Fallback();
                    currentKey = key;
                }
                return current;
            }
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
                case PcHudTheme.Classic: return "classic";
                case PcHudTheme.HighContrast: return "contrast";
                default: return "glass";
            }
        }

        private static string KeyOf(string id, int tint, PcHudPanels panels) => id + "/" + tint + "/" + (int)panels;

        private static PcTheme Load(string id, int tint, PcHudPanels panels)
        {
            string key = KeyOf(id, tint, panels);
            if (loaded.TryGetValue(key, out PcTheme theme))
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
                        theme = FromJson(id, root, tint);
                        theme.Glass = PanelFill(theme.Glass, panels);
                        theme.GlassSolid = PanelFill(theme.GlassSolid, panels);
                        theme.GlassAlerts = PanelFill(theme.GlassAlerts, panels);
                        theme.GlassRest = PanelFill(theme.GlassRest, panels);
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

        private static PcTheme FromJson(string id, JObject root, int tint)
        {
            JObject t = (JObject)root["tokens"];
            JArray tints = root["tints"] as JArray;
            JObject chosen = tints != null && tints.Count > 0 ? (JObject)tints[Mathf.Clamp(tint, 0, tints.Count - 1)] : null;
            Color C(string name) => ParseColour((string)t[name], name);
            float F(string name) => t[name] != null ? (float)t[name] : 0f;
            return new PcTheme
            {
                Id = id,
                TintName = chosen != null ? (string)chosen["name"] : string.Empty,
                Ink = C("ink"), Shade = C("shade"), PanelBase = C("panel"),
                Glass = C("glass"), GlassSolid = C("glassSolid"), GlassAlerts = C("glassAlerts"), GlassRest = C("glassRest"),
                Line = C("line"), Line2 = C("line2"),
                T0 = C("t0"), T1 = C("t1"), T2 = C("t2"), T3 = C("t3"), OnLight = C("onLight"),
                Acc = chosen != null ? ParseColour((string)chosen["acc"], "acc") : C("t1"),
                AccText = chosen != null ? ParseColour((string)chosen["accText"], "accText") : C("t0"),
                Att = C("att"), OnAtt = C("onAtt"),
                Danger = C("danger"), DangerDeep = C("dangerDeep"), OnDanger = C("onDanger"), DangerText = C("dangerText"),
                Good = C("good"), Bad = C("bad"), Pos = C("pos"),
                KcBg = C("kcBg"), KcEdge = C("kcEdge"), KcText = C("kcText"), IconFrame = C("iconFrame"),
                Radius = F("radius"), RadiusS = F("radiusS"), Cut = F("cut"), Edge = Mathf.Max(1f, F("edge")),
            };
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

        private static PcTheme Fallback()
        {
            Color w = Color.white;
            return new PcTheme
            {
                Id = "fallback", TintName = string.Empty,
                Ink = w, Shade = Color.black, PanelBase = new Color(0.05f, 0.06f, 0.1f),
                Glass = new Color(0.05f, 0.06f, 0.1f, 0.8f), GlassSolid = new Color(0.06f, 0.07f, 0.12f, 0.9f),
                GlassAlerts = new Color(0.05f, 0.06f, 0.1f, 0.85f), GlassRest = new Color(0.04f, 0.05f, 0.08f, 0.4f),
                Line = new Color(1f, 1f, 1f, 0.11f), Line2 = new Color(1f, 1f, 1f, 0.2f),
                T0 = w, T1 = w, T2 = new Color(0.67f, 0.69f, 0.77f), T3 = new Color(0.44f, 0.46f, 0.55f), OnLight = Color.black,
                Acc = new Color(0.78f, 0.31f, 0.55f), AccText = w, Att = new Color(0.96f, 0.72f, 0.25f), OnAtt = Color.black,
                Danger = new Color(0.94f, 0.34f, 0.29f), DangerDeep = new Color(0.47f, 0.09f, 0.09f), OnDanger = Color.black, DangerText = w,
                Good = new Color(0.37f, 0.83f, 0.6f), Bad = new Color(1f, 0.48f, 0.43f), Pos = new Color(0.31f, 0.83f, 0.71f),
                KcBg = new Color(1f, 1f, 1f, 0.04f), KcEdge = new Color(1f, 1f, 1f, 0.2f), KcText = new Color(0.67f, 0.69f, 0.77f),
                IconFrame = new Color(1f, 1f, 1f, 0.045f),
                Radius = 16f, RadiusS = 10f, Cut = 0f, Edge = 1f,
            };
        }

        /// <summary>The background of a field to type in: darker than the panel by so much, only a little on a light panel, where its text is dark.</summary>
        public Color FieldBack(float darker) => A(Shade, PanelBase.grayscale > 0.5f ? 0.1f : darker);

        /// <summary>A token colour at another opacity (the mock's rgba(var(--ink), .07) and the like).</summary>
        public static Color A(Color c, float alpha)
        {
            c.a = alpha;
            return c;
        }
    }
}
