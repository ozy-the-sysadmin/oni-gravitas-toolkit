using System;
using PeterHan.PLib.UI;
using GravitasToolkit.Core;
using GravitasToolkit.Core.Ui;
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
        public static readonly Color Win = UiPalette.Hex(0x1f222b);
        public static readonly Color Panel = UiPalette.Hex(0x2c303f);
        public static readonly Color Header = UiPalette.Hex(0x3a3f52);
        public static readonly Color Well = UiPalette.Hex(0x191b22);
        public static readonly Color Line = UiPalette.Hex(0x0e0f13);
        public static readonly Color Bar = UiPalette.Hex(0x232631);
        public static readonly Color Foot = UiPalette.Hex(0x1b1d25);
        public static readonly Color Blue = UiPalette.Hex(0x3e4357);
        public static readonly Color BlueHover = UiPalette.Hex(0x585f7c);
        public static readonly Color BlueActive = UiPalette.Hex(0x808bb2);
        public static readonly Color Pink = UiPalette.Hex(0x874566);
        public static readonly Color PinkHover = UiPalette.Hex(0x9e5579);
        public static readonly Color PinkActive = UiPalette.Hex(0xca739f);
        public static readonly Color Text = Color.white;
        public static readonly Color TextSoft = UiPalette.Hex(0xd8dbe6);
        public static readonly Color Dim = UiPalette.Hex(0xa7aab8);
        public static readonly Color Faint = UiPalette.Hex(0x6f7385);
        public static readonly Color Ok = UiPalette.Hex(0x52c079);
        public static readonly Color Warn = UiPalette.Hex(0xf2c94c);
        public static readonly Color WarnText = UiPalette.Hex(0xe9dcae);
        public static readonly Color WarnBar = UiPalette.Hex(0x4a4126);
        public static readonly Color WarnBarText = UiPalette.Hex(0xffe08a);
        public static readonly Color Bad = UiPalette.Hex(0xf05b58);
        public static readonly Color BadText = UiPalette.Hex(0xff8f8c);
        public static readonly Color Positive = UiPalette.Hex(0x8fd9a8);
        public static readonly Color Negative = UiPalette.Hex(0xf39a98);
        public static readonly Color Link = UiPalette.Hex(0x9fc6f5);
        public static readonly Color RowHover = UiPalette.Hex(0x2e3242);
        public static readonly Color RowSelected = UiPalette.Hex(0x3a3346);
        public static readonly Color RowDrop = UiPalette.Hex(0x4a3346);
        public static readonly Color RowMenuOpen = UiPalette.Hex(0x3b4053);
        public static readonly Color MenuBack = UiPalette.Hex(0x262935);
        public static readonly Color Separator = UiPalette.Hex(0x4b5064);
        public static readonly Color Canvas = UiPalette.Hex(0x101116);
        public static readonly Color Board = UiPalette.Hex(0x14151b);
        public static readonly Color FieldBorder = UiPalette.Hex(0x555a6b);
        public static readonly Color CardBorder = UiPalette.Hex(0x23262f);
        public static readonly Color SelCardBorder = UiPalette.Hex(0x4b3d58);
        public static readonly Color Veil = new Color(0.03f, 0.035f, 0.05f, 0.55f);
        public static readonly Color Toggle = UiPalette.Hex(0x555a6b);
        public static readonly Color Knob = UiPalette.Hex(0xdddddd);
        public static readonly Color Rule = new Color(1f, 1f, 1f, 0.06f);
        public static readonly Color BlueDim = UiPalette.Hex(0x2a2d39);
        public static readonly Color MenuShadow = UiPalette.Hex(0x000000);
        public static readonly Color DangerText = UiPalette.Hex(0xff9e9b);
        public static readonly Color TextLight = UiPalette.Hex(0xdfe2ee);
        public static readonly Color TextMid = UiPalette.Hex(0xc9ccd8);
        public static readonly Color Value = UiPalette.Hex(0xe6e8f0);
        public static readonly Color Muted = UiPalette.Hex(0x8d91a3);
        public static readonly Color HandleArrow = UiPalette.Hex(0xc9cdd9);
        public static readonly Color ScrollThumb = UiPalette.Hex(0x6d7183);
        public static readonly Color Edge = UiPalette.Hex(0x3a3e4c);
        public static readonly Color HeadHover = UiPalette.Hex(0x474d63);
        public static readonly Color RowRule = UiPalette.Hex(0x22252e);
        public static readonly Color NoSwatch = UiPalette.Hex(0x444444);
        public static readonly Color OkNote = UiPalette.Hex(0xcfe3c8);
        public static readonly Color CheckMark = UiPalette.Hex(0x10301c);
        public static readonly Color EmptyDot = UiPalette.Hex(0x999999);
        public static readonly Color BoardOverlay = UiPalette.Hex(0x14151b, 0.92f);
        public static readonly Color LegendBack = UiPalette.Hex(0x14151b, 0.86f);
        public static readonly Color PillShade = new Color(0f, 0f, 0f, 0.35f);
        public static readonly Color BadgeShade = new Color(0f, 0f, 0f, 0.3f);
        public static readonly Color NoteShade = new Color(0f, 0f, 0f, 0.28f);
        public static readonly Color FaintHover = new Color(1f, 1f, 1f, 0.04f);
        public static readonly Color GridLine = new Color(1f, 1f, 1f, 0.045f);

        // Layer colours (swatches, port stubs, pipe-contents markers' legend).
        public static readonly Color[] Layer =
        {
            UiPalette.Hex(0xc9a466), UiPalette.Hex(0x8c8070), UiPalette.Hex(0xcfd5ef), UiPalette.Hex(0x4ea3ea), UiPalette.Hex(0xb38be0), UiPalette.Hex(0xd69a5a), UiPalette.Hex(0xf0be4a), UiPalette.Hex(0x54d27c),
        };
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

        /// <summary>A button: rounded background, optional icon and label, hover/press colours, tooltip.</summary>
        public static BpButton Create(Transform parent, string name, string label, Sprite icon, float x, float y, float w, float h,
            System.Action onClick, string tooltip = null, bool pink = false, int fontSize = 12, bool uiFont = true)
        {
            RectTransform rt = UiKit.Rect(parent, name);
            UiKit.Place(rt, x, y, w, h);
            Image back = UiKit.Panel(rt, pink ? BpColors.Pink : BpColors.Blue, true);
            BpButton button = rt.gameObject.AddComponent<BpButton>();
            button.Background = back;
            button.Pink = pink;
            button.OnClick = onClick;
            float left = 6f;
            if (icon != null)
            {
                float iconSize = Mathf.Min(h - 8f, 17f);
                float ix = string.IsNullOrEmpty(label) ? (w - iconSize) / 2f : 6f;
                button.IconImage = UiKit.Icon(rt, "Icon", icon, Color.white, ix, (h - iconSize) / 2f, iconSize);
                left = ix + iconSize + 5f;
            }
            if (!string.IsNullOrEmpty(label))
            {
                TextStyleSetting style = uiFont ? UiText.Head(fontSize, BpColors.Text) : UiText.Body(fontSize, BpColors.Text);
                LocText text = UiKit.Text(rt, "Label", label, style, icon != null ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Center);
                // A label longer than its button (translations run longer) shrinks to 70 % before it is cut. The range comes
                // from fontSize, not from the label: under an inactive parent the style is not applied yet and the label
                // still has TMP's default size (36).
                text.fontSizeMax = fontSize;
                text.fontSizeMin = Mathf.Max(8f, Mathf.Floor(fontSize * 0.7f));
                text.enableAutoSizing = true;
                if (icon != null)
                {
                    UiKit.Stretch(text.rectTransform, left, 0f, 4f, 0f);
                }
                else
                {
                    UiKit.Stretch(text.rectTransform, 4f, 0f, 4f, 0f);
                }
                button.Label = text;
            }
            UiKit.Tooltip(rt.gameObject, tooltip);
            button.Refresh();
            return button;
        }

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
                UiKit.SetText(Label, text);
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
                IconImage.color = UiPalette.WithAlpha(IconImage.color, alpha);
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
                    UiKit.Click();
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
            RectTransform rt = UiKit.Rect(parent, "Switch");
            UiKit.Place(rt, x, y, 28f, 15f);
            BpSwitch sw = rt.gameObject.AddComponent<BpSwitch>();
            sw.Track = UiKit.Image(rt, BpColors.Toggle, UiGlyphs.Pill, true);
            RectTransform knob = UiKit.Rect(rt, "Knob");
            UiKit.Place(knob, 2f, 2f, 11f, 11f);
            UiKit.Image(knob, BpColors.Knob, UiGlyphs.Dot);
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
            UiKit.Click();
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
