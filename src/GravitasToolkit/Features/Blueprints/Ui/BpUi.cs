using System;
using System.Collections.Generic;
using PeterHan.PLib.UI;
using GravitasToolkit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features.Blueprints.Ui
{
    /// <summary>Colours of the Blueprints windows (the game's dialog palette, as PLib's PUITuning and the other GravitasToolkit
    /// screens use it).</summary>
    internal static class BpColors
    {
        public static readonly Color Win = Hex(0x1f222b);
        public static readonly Color Panel = Hex(0x2c303f);
        public static readonly Color Header = Hex(0x3a3f52);
        public static readonly Color Well = Hex(0x191b22);
        public static readonly Color Line = Hex(0x0e0f13);
        public static readonly Color Bar = Hex(0x232631);
        public static readonly Color Foot = Hex(0x1b1d25);
        public static readonly Color Blue = Hex(0x3e4357);
        public static readonly Color BlueHover = Hex(0x585f7c);
        public static readonly Color BlueActive = Hex(0x808bb2);
        public static readonly Color Pink = Hex(0x874566);
        public static readonly Color PinkHover = Hex(0x9e5579);
        public static readonly Color PinkActive = Hex(0xca739f);
        public static readonly Color Text = Color.white;
        public static readonly Color TextSoft = Hex(0xd8dbe6);
        public static readonly Color Dim = Hex(0xa7aab8);
        public static readonly Color Faint = Hex(0x6f7385);
        public static readonly Color Ok = Hex(0x52c079);
        public static readonly Color Warn = Hex(0xf2c94c);
        public static readonly Color WarnText = Hex(0xe9dcae);
        public static readonly Color WarnBar = Hex(0x4a4126);
        public static readonly Color WarnBarText = Hex(0xffe08a);
        public static readonly Color Bad = Hex(0xf05b58);
        public static readonly Color BadText = Hex(0xff8f8c);
        public static readonly Color Positive = Hex(0x8fd9a8);
        public static readonly Color Negative = Hex(0xf39a98);
        public static readonly Color Link = Hex(0x9fc6f5);
        public static readonly Color RowHover = Hex(0x2e3242);
        public static readonly Color RowSelected = Hex(0x3a3346);
        public static readonly Color RowDrop = Hex(0x4a3346);
        public static readonly Color RowMenuOpen = Hex(0x3b4053);
        public static readonly Color MenuBack = Hex(0x262935);
        public static readonly Color Separator = Hex(0x4b5064);
        public static readonly Color Canvas = Hex(0x101116);
        public static readonly Color Board = Hex(0x14151b);
        public static readonly Color FieldBorder = Hex(0x555a6b);
        public static readonly Color CardBorder = Hex(0x23262f);
        public static readonly Color SelCardBorder = Hex(0x4b3d58);
        public static readonly Color Veil = new Color(0.03f, 0.035f, 0.05f, 0.55f);
        public static readonly Color Toggle = Hex(0x555a6b);
        public static readonly Color Knob = Hex(0xdddddd);
        public static readonly Color Rule = new Color(1f, 1f, 1f, 0.06f);
        public static readonly Color BlueDim = Hex(0x2a2d39);
        public static readonly Color MenuShadow = Hex(0x000000);
        public static readonly Color DangerText = Hex(0xff9e9b);
        public static readonly Color TextLight = Hex(0xdfe2ee);
        public static readonly Color TextMid = Hex(0xc9ccd8);
        public static readonly Color Value = Hex(0xe6e8f0);
        public static readonly Color Muted = Hex(0x8d91a3);
        public static readonly Color HandleArrow = Hex(0xc9cdd9);
        public static readonly Color ScrollThumb = Hex(0x6d7183);
        public static readonly Color Edge = Hex(0x3a3e4c);
        public static readonly Color HeadHover = Hex(0x474d63);
        public static readonly Color RowRule = Hex(0x22252e);
        public static readonly Color NoSwatch = Hex(0x444444);
        public static readonly Color OkNote = Hex(0xcfe3c8);
        public static readonly Color CheckMark = Hex(0x10301c);
        public static readonly Color EmptyDot = Hex(0x999999);
        public static readonly Color BoardOverlay = Hex(0x14151b, 0.92f);
        public static readonly Color LegendBack = Hex(0x14151b, 0.86f);
        public static readonly Color PillShade = new Color(0f, 0f, 0f, 0.35f);
        public static readonly Color BadgeShade = new Color(0f, 0f, 0f, 0.3f);
        public static readonly Color NoteShade = new Color(0f, 0f, 0f, 0.28f);
        public static readonly Color FaintHover = new Color(1f, 1f, 1f, 0.04f);
        public static readonly Color GridLine = new Color(1f, 1f, 1f, 0.045f);

        // Layer colours (swatches, port stubs, pipe-contents markers' legend).
        public static readonly Color[] Layer =
        {
            Hex(0xc9a466), Hex(0x8c8070), Hex(0xcfd5ef), Hex(0x4ea3ea), Hex(0xb38be0), Hex(0xd69a5a), Hex(0xf0be4a), Hex(0x54d27c),
        };

        public static Color Hex(int rgb, float alpha = 1f)
        {
            return new Color(((rgb >> 16) & 0xff) / 255f, ((rgb >> 8) & 0xff) / 255f, (rgb & 0xff) / 255f, alpha);
        }

        public static Color WithAlpha(Color c, float a)
        {
            c.a = a;
            return c;
        }
    }

    /// <summary>Text styles, derived once from PLib's copies of the game's fonts (UI font for headers and buttons,
    /// text font for body copy).</summary>
    internal static class BpStyle
    {
        private static readonly Dictionary<long, TextStyleSetting> cache = new Dictionary<long, TextStyleSetting>();

        public static TextStyleSetting Ui(int size, Color colour, bool bold = false)
        {
            return Get(true, size, colour, bold);
        }

        public static TextStyleSetting Body(int size, Color colour, bool bold = false)
        {
            return Get(false, size, colour, bold);
        }

        private static TextStyleSetting Get(bool ui, int size, Color colour, bool bold)
        {
            Color32 c = colour;
            long key = ((ui ? 1L : 0L) << 50) | ((bold ? 1L : 0L) << 49) | ((long)size << 32) | ((long)c.r << 24) | ((long)c.g << 16) | ((long)c.b << 8) | c.a;
            if (!cache.TryGetValue(key, out TextStyleSetting style) || style == null)
            {
                TextStyleSetting root = ui ? PUITuning.Fonts.UILightStyle : PUITuning.Fonts.TextLightStyle;
                style = root.DeriveStyle(size, colour, bold ? FontStyles.Bold : FontStyles.Normal);
                style.enableWordWrapping = false;
                cache[key] = style;
            }
            return style;
        }
    }

    /// <summary>Small helpers that build uGUI objects in code with absolute (top-left) placement.</summary>
    internal static class W
    {
        private static int uiLayer = -1;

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
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.localScale = Vector3.one;
            return rt;
        }

        /// <summary>Top-left placement inside the parent: x right, y down, in canvas units.</summary>
        public static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        /// <summary>Stretch over the parent with insets (left, top, right, bottom).</summary>
        public static void Stretch(RectTransform rt, float left = 0f, float top = 0f, float right = 0f, float bottom = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0f, 1f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        public static RectTransform Fill(Transform parent, string name, float left = 0f, float top = 0f, float right = 0f, float bottom = 0f)
        {
            RectTransform rt = Rect(parent, name);
            Stretch(rt, left, top, right, bottom);
            return rt;
        }

        public static Image Image(RectTransform rt, Color colour, Sprite sprite = null, bool raycast = false)
        {
            rt.gameObject.AddComponent<CanvasRenderer>();
            Image image = rt.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = colour;
            image.raycastTarget = raycast;
            if (sprite != null && sprite.border != Vector4.zero)
            {
                image.type = UnityEngine.UI.Image.Type.Sliced;
            }
            return image;
        }

        /// <summary>A rounded panel (the glyph painter's 9-slice).</summary>
        public static Image Panel(RectTransform rt, Color colour, bool raycast = false)
        {
            return Image(rt, colour, BpGlyphs.Rounded, raycast);
        }

        public static Image Icon(Transform parent, string name, Sprite sprite, Color tint, float x, float y, float size)
        {
            RectTransform rt = Rect(parent, name);
            Place(rt, x, y, size, size);
            Image image = Image(rt, tint, sprite);
            image.preserveAspect = true;
            return image;
        }

        public static LocText Text(Transform parent, string name, string text, TextStyleSetting style,
            TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft, bool wrap = false)
        {
            RectTransform rt = Rect(parent, name);
            rt.gameObject.AddComponent<CanvasRenderer>();
            LocText label = PUIElements.AddLocText(rt.gameObject, style);
            label.alignment = align;
            label.raycastTarget = false;
            label.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            label.overflowMode = wrap ? TextOverflowModes.Overflow : TextOverflowModes.Ellipsis;
            label.richText = false;
            label.SetText(text ?? string.Empty);
            return label;
        }

        public static void SetText(LocText label, string text)
        {
            text = text ?? string.Empty;
            if (label != null && label.text != text)
            {
                label.SetText(text);
            }
        }

        /// <summary>Height a wrapping label needs at a width (forces a TMP layout pass; call on change only).</summary>
        public static float WrappedHeight(LocText label, float width)
        {
            Vector2 size = label.GetPreferredValues(label.text, width, 0f);
            return Mathf.Ceil(size.y) + 1f;
        }

        public static float TextWidth(LocText label)
        {
            return Mathf.Ceil(label.GetPreferredValues(label.text).x) + 1f;
        }

        public static void Tooltip(GameObject go, string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }
            ToolTip existing = go.GetComponent<ToolTip>();
            if (existing != null)
            {
                existing.SetSimpleTooltip(text);
                return;
            }
            PUIElements.SetToolTip(go, text);
        }

        /// <summary>A button: rounded background, optional icon and label, hover/press colours, tooltip.</summary>
        public static BpButton Button(Transform parent, string name, string label, Sprite icon, float x, float y, float w, float h,
            System.Action onClick, string tooltip = null, bool pink = false, int fontSize = 12, bool uiFont = true)
        {
            RectTransform rt = Rect(parent, name);
            Place(rt, x, y, w, h);
            Image back = Panel(rt, pink ? BpColors.Pink : BpColors.Blue, true);
            BpButton button = rt.gameObject.AddComponent<BpButton>();
            button.Background = back;
            button.Pink = pink;
            button.OnClick = onClick;
            float left = 6f;
            if (icon != null)
            {
                float iconSize = Mathf.Min(h - 8f, 17f);
                float ix = string.IsNullOrEmpty(label) ? (w - iconSize) / 2f : 6f;
                button.IconImage = Icon(rt, "Icon", icon, Color.white, ix, (h - iconSize) / 2f, iconSize);
                left = ix + iconSize + 5f;
            }
            if (!string.IsNullOrEmpty(label))
            {
                TextStyleSetting style = uiFont ? BpStyle.Ui(fontSize, BpColors.Text) : BpStyle.Body(fontSize, BpColors.Text);
                LocText text = Text(rt, "Label", label, style, icon != null ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Center);
                // A label longer than its button (translations run longer) shrinks to 70 % before it is cut. The range comes
                // from fontSize, not from the label: under an inactive parent the style is not applied yet and the label
                // still has TMP's default size (36).
                text.fontSizeMax = fontSize;
                text.fontSizeMin = Mathf.Max(8f, Mathf.Floor(fontSize * 0.7f));
                text.enableAutoSizing = true;
                if (icon != null)
                {
                    Stretch(text.rectTransform, left, 0f, 4f, 0f);
                }
                else
                {
                    Stretch(text.rectTransform, 4f, 0f, 4f, 0f);
                }
                button.Label = text;
            }
            Tooltip(rt.gameObject, tooltip);
            button.Refresh();
            return button;
        }

        /// <summary>A thin horizontal or vertical rule.</summary>
        public static Image Rule(Transform parent, string name, float x, float y, float w, float h, Color colour)
        {
            RectTransform rt = Rect(parent, name);
            Place(rt, x, y, w, h);
            return Image(rt, colour);
        }

        public static void DestroyChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                GameObject child = parent.GetChild(i).gameObject;
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }
        }

        /// <summary>Plays the game's UI click; silent if the sound is missing.</summary>
        public static void Click()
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

        /// <summary>Screen point to a RectTransform's local point (overlay canvas: no camera).</summary>
        public static Vector2 Local(RectTransform rt, Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screen, null, out Vector2 local);
            return local;
        }

        public static bool Contains(RectTransform rt, Vector2 screen)
        {
            return rt != null && rt.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(rt, screen, null);
        }
    }

    /// <summary>Pointer events of one UI object as delegates. Needs a raycast graphic on the object or a child.</summary>
    internal sealed class BpPointer : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler,
        IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
    {
        public System.Action<PointerEventData> Enter;
        public System.Action<PointerEventData> Exit;
        public System.Action<PointerEventData> Down;
        public System.Action<PointerEventData> Click;
        public System.Action<PointerEventData> BeginDrag;
        public System.Action<PointerEventData> Dragging;
        public System.Action<PointerEventData> EndDrag;
        public System.Action<PointerEventData> Scroll;

        public void OnPointerEnter(PointerEventData e) => Run(Enter, e);

        public void OnPointerExit(PointerEventData e) => Run(Exit, e);

        public void OnPointerDown(PointerEventData e) => Run(Down, e);

        public void OnPointerUp(PointerEventData e)
        {
            // Implemented so the down/up pair stays on this object (uGUI sends click to the up target).
        }

        public void OnPointerClick(PointerEventData e) => Run(Click, e);

        public void OnBeginDrag(PointerEventData e)
        {
            if (BeginDrag == null)
            {
                // Let a parent (a scrolling list) take the drag.
                Forward(e, ExecuteEvents.beginDragHandler);
                return;
            }
            Run(BeginDrag, e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (Dragging == null)
            {
                Forward(e, ExecuteEvents.dragHandler);
                return;
            }
            Run(Dragging, e);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (EndDrag == null)
            {
                Forward(e, ExecuteEvents.endDragHandler);
                return;
            }
            Run(EndDrag, e);
        }

        public void OnScroll(PointerEventData e)
        {
            if (Scroll == null)
            {
                Forward(e, ExecuteEvents.scrollHandler);
                return;
            }
            Run(Scroll, e);
        }

        private void Forward<T>(PointerEventData e, ExecuteEvents.EventFunction<T> handler) where T : IEventSystemHandler
        {
            if (transform.parent != null)
            {
                ExecuteEvents.ExecuteHierarchy(transform.parent.gameObject, e, handler);
            }
        }

        private static void Run(System.Action<PointerEventData> action, PointerEventData e)
        {
            if (action == null)
            {
                return;
            }
            try
            {
                action(e);
            }
            catch (Exception ex)
            {
                Log.WarnOnce("Blueprints.Ui.Pointer", ex);
            }
        }
    }

    /// <summary>A flat button with hover, press, selected and disabled looks; click on the left button,
    /// optional right-click. No per-frame work.</summary>
    internal sealed class BpButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        public Image Background;
        public Image IconImage;
        public LocText Label;
        public System.Action OnClick;
        public bool Pink;
        public bool Flat;
        public Color FlatHover = BpColors.BlueHover;
        public Color OnColour = BpColors.Pink;
        private bool hover;
        private bool pressed;
        private bool on;
        private bool disabled;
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

        public bool Disabled
        {
            get => disabled;
            set
            {
                if (disabled != value)
                {
                    disabled = value;
                    Refresh();
                }
            }
        }

        /// <summary>Unselected-but-present look of a layer button in a partial selection.</summary>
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

        public void SetLabel(string text)
        {
            if (Label != null)
            {
                W.SetText(Label, text);
            }
        }

        public void Refresh()
        {
            if (Background == null)
            {
                return;
            }
            Color c;
            if (Flat)
            {
                c = on ? OnColour : hover && !disabled ? FlatHover : Color.clear;
            }
            else if (on)
            {
                c = OnColour;
            }
            else if (Pink)
            {
                c = pressed ? BpColors.PinkActive : hover ? BpColors.PinkHover : BpColors.Pink;
            }
            else
            {
                c = pressed ? BpColors.BlueActive : hover ? BpColors.BlueHover : dim ? BpColors.BlueDim : BpColors.Blue;
            }
            if (disabled)
            {
                c = Flat ? Color.clear : BpColors.Blue;
            }
            Background.color = c;
            float alpha = disabled ? 0.4f : dim && !on ? 0.55f : 1f;
            if (IconImage != null)
            {
                IconImage.color = BpColors.WithAlpha(IconImage.color, alpha);
            }
            if (Label != null)
            {
                Label.alpha = alpha;
            }
        }

        public void OnPointerEnter(PointerEventData e)
        {
            hover = true;
            Refresh();
        }

        public void OnPointerExit(PointerEventData e)
        {
            hover = false;
            pressed = false;
            Refresh();
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left)
            {
                pressed = true;
                Refresh();
            }
        }

        public void OnPointerUp(PointerEventData e)
        {
            pressed = false;
            Refresh();
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (disabled)
            {
                return;
            }
            try
            {
                if (e.button == PointerEventData.InputButton.Left && OnClick != null)
                {
                    W.Click();
                    OnClick();
                }
            }
            catch (Exception ex)
            {
                Log.WarnOnce("Blueprints.Ui.Button." + name, ex);
            }
        }
    }

    /// <summary>An on/off switch: a pill with a knob. Changes only on click.</summary>
    internal sealed class BpSwitch : MonoBehaviour, IPointerClickHandler
    {
        public Image Track;
        public RectTransform Knob;
        public System.Action<bool> Changed;
        public bool Disabled;
        private bool on;

        public bool On
        {
            get => on;
            set
            {
                on = value;
                Refresh();
            }
        }

        public static BpSwitch Create(Transform parent, float x, float y)
        {
            RectTransform rt = W.Rect(parent, "Switch");
            W.Place(rt, x, y, 28f, 15f);
            BpSwitch sw = rt.gameObject.AddComponent<BpSwitch>();
            sw.Track = W.Image(rt, BpColors.Toggle, BpGlyphs.Pill, true);
            RectTransform knob = W.Rect(rt, "Knob");
            W.Place(knob, 2f, 2f, 11f, 11f);
            W.Image(knob, BpColors.Knob, BpGlyphs.Dot);
            sw.Knob = knob;
            sw.Refresh();
            return sw;
        }

        public void Refresh()
        {
            if (Track != null)
            {
                Track.color = on ? BpColors.Pink : BpColors.Toggle;
                Track.canvasRenderer.SetAlpha(Disabled ? 0.45f : 1f);
            }
            if (Knob != null)
            {
                Knob.anchoredPosition = new Vector2(on ? 15f : 2f, -2f);
            }
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (Disabled || e.button != PointerEventData.InputButton.Left)
            {
                return;
            }
            W.Click();
            on = !on;
            Refresh();
            try
            {
                Changed?.Invoke(on);
            }
            catch (Exception ex)
            {
                Log.WarnOnce("Blueprints.Ui.Switch", ex);
            }
        }
    }
}
