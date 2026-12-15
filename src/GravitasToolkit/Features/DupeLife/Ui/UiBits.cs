using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.DupeLife.Ui
{
    /// <summary>
    /// Small builders for the mod's own UI: rects, boxes, labels in the game's fonts, rows and columns, bars, buttons and
    /// lazy tooltips (built only when hovered). Fonts come from the game's own details-panel section prefab.
    /// </summary>
    internal static class UiBits
    {
        // Details panel (light), as the mock-up.
        public static readonly Color PanelText = Hex(0x3a3a3a);
        public static readonly Color Strong = Hex(0x2f2f2f);
        public static readonly Color Dim = Hex(0x7a7a7a);
        public static readonly Color BarBack = Hex(0xdedede);
        public static readonly Color Good = Hex(0x63ad4c);
        public static readonly Color Mid = Hex(0xe0a332);
        public static readonly Color Bad = Hex(0xd0573a);
        public static readonly Color GoodText = Hex(0x3f8a2e);
        public static readonly Color BadText = Hex(0xc0502f);
        public static readonly Color Gold = Hex(0xb8901c);
        public static readonly Color GoldBack = Hex(0xf6e7b4);
        public static readonly Color GoldLine = Hex(0xc9a227);
        public static readonly Color GoldText = Hex(0x5a4610);
        public static readonly Color Plum = Hex(0x874566);
        public static readonly Color NameBlue = Hex(0x2a6fb0);
        public static readonly Color CardBack = Hex(0xf2f2f2);
        public static readonly Color Rule = Hex(0xececec);
        public static readonly Color Tick = Hex(0x3a3a3a);
        public static readonly Color Guide = Hex(0xe4e4e4);

        // Colony screen and windows (dark).
        public static readonly Color DarkBack = Hex(0x3a3e4c);
        public static readonly Color DarkHead = Hex(0x4b3a52);
        public static readonly Color DarkRow = Hex(0x353947);
        public static readonly Color DarkLine = Hex(0x262935);
        public static readonly Color DarkText = Hex(0xf0f0f0);
        public static readonly Color DarkDim = Hex(0x9ea3b0);
        public static readonly Color DarkHeadText = Hex(0xc9cdd8);
        public static readonly Color DarkTab = Hex(0x3a2f42);
        public static readonly Color DarkTabOn = Hex(0x6d3f63);
        public static readonly Color DarkSeg = Hex(0x363a48);
        public static readonly Color DarkSegOn = Hex(0x56607a);
        public static readonly Color DarkName = Hex(0x9fd0ff);
        public static readonly Color DarkLink = Hex(0xc9a7d9);
        public static readonly Color Friend = Hex(0x7fc46a);
        public static readonly Color Rival = Hex(0xe0785a);
        public static readonly Color Partner = Hex(0x6fa8dc);
        public static readonly Color DarkGold = Hex(0xe6c35c);
        public static readonly Color Warn = Hex(0xe6b45c);
        public static readonly Color Lilac = Hex(0xc99be0);

        /// <summary>Track colours, by <see cref="Life.LifeTrack"/> number.</summary>
        public static readonly Color[] TrackColours =
        {
            Hex(0x9a7cc8), Hex(0xd08a3c), Hex(0x3f9e98), Hex(0x4d86c8), Hex(0x5f9e3f), Hex(0xc8578e),
        };

        private static TMP_FontAsset bodyFont;
        private static TMP_FontAsset headFont;
        private static float bodySize = 14f;
        private static int uiLayer = -1;
        private static readonly Dictionary<long, TextStyleSetting> styles = new Dictionary<long, TextStyleSetting>();

        public static Color Hex(int rgb) => new Color(((rgb >> 16) & 0xff) / 255f, ((rgb >> 8) & 0xff) / 255f, (rgb & 0xff) / 255f);

        public static string Html(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

        /// <summary>The game's body text size in the details panel: every size here is relative to it.</summary>
        public static float BodySize
        {
            get
            {
                Fonts();
                return bodySize;
            }
        }

        private static void Fonts()
        {
            if (bodyFont != null)
            {
                return;
            }
            CollapsibleDetailContentPanel section = ScreenPrefabs.Instance.CollapsableContentPanel.GetComponent<CollapsibleDetailContentPanel>();
            bodyFont = section.labelTemplate.label.font;
            bodySize = section.labelTemplate.label.fontSize;
            headFont = section.HeaderLabel.font;
        }

        public static RectTransform Rect(Transform parent, string name)
        {
            GameObject go = new GameObject(name);
            if (uiLayer < 0)
            {
                uiLayer = LayerMask.NameToLayer("UI");
            }
            go.layer = uiLayer;
            RectTransform rt = go.AddComponent<RectTransform>();
            if (parent != null)
            {
                rt.SetParent(parent, false);
            }
            return rt;
        }

        public static Image Box(Transform parent, string name, Color colour)
        {
            RectTransform rt = Rect(parent, name);
            rt.gameObject.AddComponent<CanvasRenderer>();
            Image image = rt.gameObject.AddComponent<Image>();
            image.color = colour;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>A label. <paramref name="scale"/> is relative to the game's body size.</summary>
        public static LocText Label(Transform parent, string name, float scale, Color colour, bool bold = false, bool head = false,
            TextAlignmentOptions align = TextAlignmentOptions.Left, bool wrap = false)
        {
            Fonts();
            RectTransform rt = Rect(parent, name);
            GameObject go = rt.gameObject;
            go.SetActive(false);
            go.AddComponent<CanvasRenderer>();
            LocText label = go.AddComponent<LocText>();
            label.key = "";
            label.textStyleSetting = Style(head, Mathf.RoundToInt(bodySize * scale), colour, bold, wrap);
            go.SetActive(true);
            label.alignment = align;
            label.richText = true;
            label.raycastTarget = false;
            label.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            label.overflowMode = wrap ? TextOverflowModes.Overflow : TextOverflowModes.Ellipsis;
            label.SetText("");
            return label;
        }

        private static TextStyleSetting Style(bool head, int size, Color colour, bool bold, bool wrap)
        {
            Color32 c = colour;
            long key = ((head ? 1L : 0L) << 52) | ((wrap ? 1L : 0L) << 51) | ((bold ? 1L : 0L) << 50) | ((long)size << 32)
                | ((long)c.r << 24) | ((long)c.g << 16) | ((long)c.b << 8) | c.a;
            if (!styles.TryGetValue(key, out TextStyleSetting style) || style == null)
            {
                style = ScriptableObject.CreateInstance<TextStyleSetting>();
                style.Init(head ? headFont : bodyFont, size, colour, wrap);
                style.style = bold ? FontStyles.Bold : FontStyles.Normal;
                styles[key] = style;
            }
            return style;
        }

        public static void SetText(LocText label, string text)
        {
            text ??= "";
            if (label.text != text)
            {
                label.SetText(text);
            }
        }

        public static void SetActive(Component c, bool on)
        {
            if (c != null && c.gameObject.activeSelf != on)
            {
                c.gameObject.SetActive(on);
            }
        }

        public static HorizontalLayoutGroup Row(Transform parent, string name, float spacing = 4f, TextAnchor align = TextAnchor.MiddleLeft)
        {
            RectTransform rt = Rect(parent, name);
            HorizontalLayoutGroup h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childAlignment = align;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            return h;
        }

        public static VerticalLayoutGroup Column(Transform parent, string name, float spacing = 2f)
        {
            RectTransform rt = Rect(parent, name);
            VerticalLayoutGroup v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.childAlignment = TextAnchor.UpperLeft;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return v;
        }

        public static LayoutElement Size(Component c, float width = -1f, float height = -1f, float flexWidth = -1f, float flexHeight = -1f)
        {
            LayoutElement e = c.gameObject.GetComponent<LayoutElement>() ?? c.gameObject.AddComponent<LayoutElement>();
            if (width >= 0f)
            {
                e.minWidth = width;
                e.preferredWidth = width;
            }
            if (height >= 0f)
            {
                e.minHeight = height;
                e.preferredHeight = height;
            }
            e.flexibleWidth = flexWidth;
            e.flexibleHeight = flexHeight;
            return e;
        }

        public static void Pad(LayoutGroup g, int left, int right, int top, int bottom) => g.padding = new RectOffset(left, right, top, bottom);

        /// <summary>Fills a rect from <paramref name="from"/> to <paramref name="to"/> (0 to 1) of its parent's width.</summary>
        public static void Span(RectTransform rt, float from, float to)
        {
            from = Mathf.Clamp01(from);
            to = Mathf.Clamp(to, from, 1f);
            rt.anchorMin = new Vector2(from, 0f);
            rt.anchorMax = new Vector2(to, 1f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        /// <summary>A thin mark at <paramref name="at"/> (0 to 1) of the parent's width, <paramref name="over"/> units above and below it.</summary>
        public static void Mark(RectTransform rt, float at, float width, float over)
        {
            at = Mathf.Clamp01(at);
            rt.anchorMin = new Vector2(at, 0f);
            rt.anchorMax = new Vector2(at, 1f);
            rt.offsetMin = new Vector2(-width / 2f, -over);
            rt.offsetMax = new Vector2(width / 2f, over);
        }

        /// <summary>
        /// The game's tooltip, built only while hovered from <paramref name="text"/>. The object gets a see-through raycast
        /// target when it has no graphic of its own.
        /// </summary>
        public static ToolTip Tip(GameObject go, Func<string> text, float wrapWidth = 300f)
        {
            if (go.GetComponent<Graphic>() == null)
            {
                go.AddComponent<CanvasRenderer>();
                go.AddComponent<Image>().color = Color.clear;
            }
            else
            {
                go.GetComponent<Graphic>().raycastTarget = true;
            }
            ToolTip tip = go.GetComponent<ToolTip>() ?? go.AddComponent<ToolTip>();
            tip.UseFixedStringKey = false;
            tip.SizingSetting = ToolTip.ToolTipSizeSetting.MaxWidthWrapContent;
            tip.WrapWidth = wrapWidth;
            tip.refreshWhileHovering = true;
            tip.OnToolTip = text;
            return tip;
        }

        /// <summary>Makes <paramref name="target"/> clickable, with the game's click sound.</summary>
        public static Button Click(Graphic target, System.Action action)
        {
            target.raycastTarget = true;
            Button button = target.gameObject.GetComponent<Button>() ?? target.gameObject.AddComponent<Button>();
            button.targetGraphic = target;
            button.transition = Selectable.Transition.ColorTint;
            ColorBlock colours = button.colors;
            colours.highlightedColor = new Color(1f, 1f, 1f, 0.85f);
            colours.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            button.colors = colours;
            Navigation nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() =>
            {
                PlayClick();
                action();
            });
            return button;
        }

        /// <summary>A text button: a coloured box with a label, <paramref name="name"/> its first text.</summary>
        public static LocText TextButton(Transform parent, string name, Color back, Color text, float scale, System.Action action, out Image box)
        {
            HorizontalLayoutGroup row = Row(parent, name, 0f, TextAnchor.MiddleCenter);
            Pad(row, 8, 8, 1, 2);
            box = row.gameObject.AddComponent<Image>();
            box.color = back;
            LocText label = Label(row.transform, "Label", scale, text, align: TextAlignmentOptions.Center);
            SetText(label, name);
            Click(box, action);
            return label;
        }

        public static void PlayClick()
        {
            try
            {
                string sound = GlobalAssets.GetSound("HUD_Click");
                if (sound != null)
                {
                    KMonoBehaviour.PlaySound(sound);
                }
            }
            catch (Exception)
            {
                // Sound is decoration only.
            }
        }

        /// <summary>Hides every child from <paramref name="first"/> on.</summary>
        public static void HideFrom(Transform parent, int first)
        {
            for (int i = first; i < parent.childCount; i++)
            {
                GameObject child = parent.GetChild(i).gameObject;
                if (child.activeSelf)
                {
                    child.SetActive(false);
                }
            }
        }

        public static string Signed(float v, string format = "0")
        {
            string text = v.ToString(format);
            return v > 0f && text != "0" ? "+" + text : text;
        }

        public static string Coloured(string text, Color c) => "<color=" + Html(c) + ">" + text + "</color>";
    }

    /// <summary>A horizontal bar: a background with a fill span and optional marks, its height fixed.</summary>
    internal sealed class UiBar
    {
        public readonly Image Back;
        private readonly Image fill;
        private readonly List<Image> marks = new List<Image>();

        public UiBar(Transform parent, string name, float height, Color back)
        {
            Back = UiBits.Box(parent, name, back);
            UiBits.Size(Back, height: height, flexWidth: 1f);
            fill = UiBits.Box(Back.transform, "Fill", UiBits.Good);
        }

        /// <summary>A bar on an existing background (placed by the caller).</summary>
        public UiBar(Image back)
        {
            Back = back;
            fill = UiBits.Box(Back.transform, "Fill", UiBits.Good);
        }

        public void Set(float from, float to, Color colour)
        {
            UiBits.Span(fill.rectTransform, from, to);
            fill.color = colour;
        }

        /// <summary>Mark <paramref name="index"/> at <paramref name="at"/> (0 to 1); made on first use.</summary>
        public Image Mark(int index, float at, Color colour, float width = 2f, float over = 2f)
        {
            while (marks.Count <= index)
            {
                marks.Add(UiBits.Box(Back.transform, "Mark" + marks.Count, colour));
            }
            Image m = marks[index];
            UiBits.Mark(m.rectTransform, at, width, over);
            m.color = colour;
            UiBits.SetActive(m, true);
            return m;
        }

        public void HideMark(int index)
        {
            if (index < marks.Count)
            {
                UiBits.SetActive(marks[index], false);
            }
        }
    }

    /// <summary>Lines through points (x and y from 0 to 1 of the rect), drawn as thin quads.</summary>
    internal sealed class UiLines : MaskableGraphic
    {
        private readonly List<Vector2[]> lines = new List<Vector2[]>();
        private readonly List<Color> colours = new List<Color>();
        public float Thickness = 2f;

        public void Clear()
        {
            lines.Clear();
            colours.Clear();
            SetVerticesDirty();
        }

        public void Add(Vector2[] points, Color colour)
        {
            lines.Add(points);
            colours.Add(colour);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            for (int l = 0; l < lines.Count; l++)
            {
                Vector2[] pts = lines[l];
                Color32 c = colours[l];
                for (int i = 0; i + 1 < pts.Length; i++)
                {
                    Vector2 a = new Vector2(r.xMin + pts[i].x * r.width, r.yMin + pts[i].y * r.height);
                    Vector2 b = new Vector2(r.xMin + pts[i + 1].x * r.width, r.yMin + pts[i + 1].y * r.height);
                    Vector2 d = b - a;
                    if (d.sqrMagnitude < 0.0001f)
                    {
                        continue;
                    }
                    Vector2 n = new Vector2(-d.y, d.x).normalized * (Thickness / 2f);
                    int start = vh.currentVertCount;
                    vh.AddVert(a - n, c, Vector2.zero);
                    vh.AddVert(a + n, c, Vector2.zero);
                    vh.AddVert(b + n, c, Vector2.zero);
                    vh.AddVert(b - n, c, Vector2.zero);
                    vh.AddTriangle(start, start + 1, start + 2);
                    vh.AddTriangle(start, start + 2, start + 3);
                }
            }
        }
    }
}
