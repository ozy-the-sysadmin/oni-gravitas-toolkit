using System.Collections.Generic;
using OniKit.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Dresses the game's overlay legend in the theme while the PC interface shows it: its frame becomes a solid glass
    /// panel with the theme's shape and edge, the grey title bar and inner boxes become the theme's insets, white text
    /// takes the theme's text colour and the scrollbar its line colour. The content stays the game's own (toggles such
    /// as Pipe Contents / Pipe Flow, the units, the diagrams, the temperature range and its slider), so every overlay,
    /// a modded one included, keeps working. Coloured icons and coloured text are left as they are. Everything changed
    /// is recorded and put back when the interface goes. The legend rebuilds its rows per overlay: <see cref="Apply"/>
    /// is cheap when nothing changed and dresses only what is new.
    /// </summary>
    internal static class PcLegendSkin
    {
        private struct Original
        {
            public Color Colour;
            public Sprite Sprite;
            public Image.Type Type;
        }

        private static readonly Dictionary<Graphic, Original> originals = new Dictionary<Graphic, Original>();
        private static readonly List<Graphic> scratch = new List<Graphic>();
        private static readonly List<TMPro.TMP_Text> texts = new List<TMPro.TMP_Text>();
        private static Transform dressed;
        private static int dressedCount = -1;
        private static string dressedTheme;
        private static Image edge;

        /// <summary>Dresses <paramref name="legend"/> (the OverlayLegend's transform); call often.</summary>
        public static void Apply(Transform legend)
        {
            if (legend == null)
            {
                return;
            }
            int count = Count(legend);
            if (legend == dressed && count == dressedCount && dressedTheme == PcTheme.Key)
            {
                DressAgain();
                return;
            }
            if (legend != dressed || dressedTheme != PcTheme.Key)
            {
                Restore();
            }
            dressed = legend;
            dressedTheme = PcTheme.Key;
            PcTheme t = PcKit.T;
            legend.GetComponentsInChildren(true, scratch);
            texts.Clear();
            foreach (Graphic g in scratch)
            {
                if (g is TMPro.TMP_Text text)
                {
                    texts.Add(text);
                }
            }
            DressAgain();
            foreach (Graphic g in scratch)
            {
                if (g == null || g == edge || g is TMPro.TMP_Text || originals.ContainsKey(g))
                {
                    continue;
                }
                var original = new Original { Colour = g.color };
                if (g is Image image)
                {
                    original.Sprite = image.sprite;
                    original.Type = image.type;
                }
                if (Dress(legend, g, t))
                {
                    originals[g] = original;
                }
            }
            scratch.Clear();
            if (edge == null && legend.Find("BG") is RectTransform bg)
            {
                edge = UiKit.Image(UiKit.Fill(bg, "PcEdge"), t.Line, PcShapes.Outline(t.Radius, t.Cut, t.Edge));
                edge.raycastTarget = false;
            }
            dressedCount = Count(legend);
        }

        /// <summary>The game and our features write a row's colour anew when they reuse or click it.</summary>
        private static void DressAgain()
        {
            foreach (TMPro.TMP_Text text in texts)
            {
                if (text == null)
                {
                    continue;
                }
                Color was = text.color, now = Readable(text, PcKit.T);
                if (now != was)
                {
                    originals[text] = new Original { Colour = was };
                    text.color = now;
                }
            }
        }

        /// <summary>White takes the theme's text colour; on a light panel other pale text is darkened too.</summary>
        private static Color Readable(TMPro.TMP_Text text, PcTheme t)
        {
            Color c = text.color;
            Transform parent = text.transform.parent;
            if (IsWhite(c))
            {
                return parent != null && parent.name == "TitleBar" ? t.T0 : t.T1;
            }
            if (t.T0.grayscale > 0.5f || c.a <= 0.5f || c.grayscale < 0.55f)
            {
                return c;
            }
            bool grey = Mathf.Max(c.r, Mathf.Max(c.g, c.b)) - Mathf.Min(c.r, Mathf.Min(c.g, c.b)) < 0.08f;
            return grey ? t.T2 : PcTheme.A(Color.Lerp(c, Color.black, 0.55f), c.a);
        }

        private static bool Dress(Transform legend, Graphic g, PcTheme t)
        {
            Transform tr = g.transform;
            string name = tr.name;
            Transform parent = tr.parent;
            if (tr.parent == legend && name == "BG" && g is Image frame)
            {
                frame.sprite = PcShapes.Fill(t.Radius, t.Cut);
                frame.type = Image.Type.Sliced;
                frame.color = PcKit.PanelColour(PcPanelKind.Solid);
                return true;
            }
            if (parent != null && parent.name == "TitleBar" && name == "BG")
            {
                g.color = Color.clear;
                return true;
            }
            if (name == "VerticalScrollbar" || name == "HorizontalScrollbar")
            {
                g.color = Color.clear;
                return true;
            }
            if (name == "Handle" && parent != null && parent.name == "Sliding Area")
            {
                g.color = t.Line2;
                return true;
            }
            if (g is Image box && IsGrey(g.color))
            {
                box.color = PcTheme.A(t.Shade, 0.28f);
                return true;
            }
            return false;
        }

        private static bool IsWhite(Color c) => c.a > 0.5f && c.r > 0.93f && c.g > 0.93f && c.b > 0.93f;

        /// <summary>A dark or mid neutral grey (the game's boxes), not a coloured icon or a white picture.</summary>
        private static bool IsGrey(Color c)
        {
            float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            float min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            return c.a > 0.5f && max < 0.6f && max - min < 0.04f;
        }

        private static int Count(Transform t)
        {
            int n = 1;
            for (int i = 0; i < t.childCount; i++)
            {
                n += Count(t.GetChild(i));
            }
            return n;
        }

        /// <summary>Gives every dressed graphic its own look back.</summary>
        public static void Restore()
        {
            foreach (KeyValuePair<Graphic, Original> pair in originals)
            {
                if (pair.Key == null)
                {
                    continue;
                }
                pair.Key.color = pair.Value.Colour;
                if (pair.Key is Image image)
                {
                    image.sprite = pair.Value.Sprite;
                    image.type = pair.Value.Type;
                }
            }
            originals.Clear();
            texts.Clear();
            if (edge != null)
            {
                Object.Destroy(edge.gameObject);
            }
            edge = null;
            dressed = null;
            dressedCount = -1;
        }
    }
}
