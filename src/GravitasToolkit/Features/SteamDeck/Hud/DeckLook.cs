using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.SteamDeck.Hud
{
    /// <summary>
    /// The compact interface's look, shared by the bar, the corner buttons, the column and the panels: colours, plates,
    /// texts and the glyph badge (the layout's glyph, underlined when the button also has a hold).
    /// </summary>
    internal static class DeckLook
    {
        public static readonly Color Magenta = UiPalette.Hex(0x854564);
        public static readonly Color Bar = new Color32(22, 24, 32, 242);
        public static readonly Color BarPlate = new Color(1f, 1f, 1f, 0.10f);
        public static readonly Color ColumnPlate = new Color32(28, 31, 40, 199);
        public static readonly Color PanelBack = new Color32(30, 34, 45, 247);
        public static readonly Color Divider = new Color(1f, 1f, 1f, 0.12f);
        public static readonly Color RowRule = new Color(1f, 1f, 1f, 0.06f);
        public static readonly Color Focus = UiPalette.Hex(0x2a2e3a);
        public static readonly Color White = Color.white;
        public static readonly Color Soft = UiPalette.Hex(0xdfe2ea);
        public static readonly Color Grey = UiPalette.Hex(0xaeb3c4);
        public static readonly Color Grey2 = UiPalette.Hex(0xc3c8d6);
        public static readonly Color Grey3 = UiPalette.Hex(0xc8ccd8);
        public static readonly Color Grey4 = UiPalette.Hex(0x8d93a6);
        public static readonly Color Amber = UiPalette.Hex(0xffc84a);
        public static readonly Color Red = UiPalette.Hex(0xff6a55);
        public static readonly Color RedAlertFill = new Color32(190, 52, 44, 235);
        public static readonly Color Warm = new Color(1f, 200f / 255f, 74f / 255f, 0.16f);
        public static readonly Color BadgeFill = UiPalette.Hex(0x15171d);
        public static readonly Color Hold = UiPalette.Hex(0xf0b310);
        public static readonly Color LabelPill = new Color32(20, 22, 30, 235);
        public static readonly Color SpeedOff = new Color(0f, 0f, 0f, 0.28f);

        /// <summary>A rectangle at (x, y) from its parent's top-left corner (y down), w × h.</summary>
        public static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            RectTransform rt = UiKit.Rect(parent, name);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        /// <summary>A rectangle at (x, y) from its parent's top-right corner (x leftwards, y down), w × h.</summary>
        public static RectTransform BoxRight(Transform parent, string name, float right, float y, float w, float h)
        {
            RectTransform rt = UiKit.Rect(parent, name);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-right, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        /// <summary>A rectangle at (x, bottom) from its parent's bottom-left (or bottom-right when <paramref name="right"/>) corner.</summary>
        public static RectTransform BoxBottom(Transform parent, string name, float x, float bottom, float w, float h, bool right = false)
        {
            RectTransform rt = UiKit.Rect(parent, name);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(right ? 1f : 0f, 0f);
            rt.anchoredPosition = new Vector2(right ? -x : x, bottom);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        /// <summary>A rounded plate filling <paramref name="rt"/>.</summary>
        public static Image Plate(RectTransform rt, Color colour, bool raycast = false)
        {
            Image image = UiKit.Image(rt, colour, UiGlyphs.Rounded, raycast);
            image.type = Image.Type.Sliced;
            return image;
        }

        /// <summary>A label filling <paramref name="rt"/>.</summary>
        public static LocText Text(RectTransform rt, string text, bool head, int size, Color colour, bool bold = false,
            TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            LocText label = UiKit.Text(rt, "Text", text, head ? UiText.Head(size, colour, bold) : UiText.Body(size, colour, bold), align);
            UiKit.Stretch((RectTransform)label.transform);
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
            return label;
        }

        /// <summary>The name of the Deck button an action comes from (the mod's layout or Klei's), drawn when Steam gives no glyph.</summary>
        public static string ButtonName(global::Action action)
        {
            switch (action)
            {
                case global::Action.MouseLeft: return "A";
                case global::Action.MouseRight: return "B";
                case global::Action.Dig: return "X";
                case global::Action.BuildingCancel: return "Y";
                case global::Action.ZoomOut: return "L1";
                case global::Action.ZoomIn: return "R1";
                case global::Action.CopyBuilding: return DeckLayout.Applied ? "R2" : "L4";
                case global::Action.RotateBuilding: return "R4";
                case global::Action.ManageResources: return "L5";
                case global::Action.ManageDiagnostics: return DeckLayout.Applied ? "L2" : "R5";
                case global::Action.CycleSpeed: return "R3";
                case global::Action.TogglePause: return "View";
                case global::Action.Escape: return "Menu";
                case global::Action.ManageSkills:
                case global::Action.ManageResearch:
                case global::Action.ManageStarmap:
                case global::Action.ManagePriorities:
                    return "✚";
                default: return action.ToString();
            }
        }

        /// <summary>
        /// A glyph badge for <paramref name="action"/> centred at (cx, cy) from the parent's top-left corner: the layout's
        /// glyph (or a dark plate with the button's name), underlined when the button also has a hold.
        /// </summary>
        public static GlyphBadge Badge(Transform parent, global::Action action, float cx, float cy, bool hold, bool inBar = false)
        {
            string name = ButtonName(action);
            float w = inBar ? 22f : name.Length > 1 && name != "✚" ? 28f : 24f;
            float h = inBar ? 22f : 24f;
            RectTransform rt = Box(parent, "Badge" + name, cx - w / 2f, cy - h / 2f, w, h);
            GlyphBadge badge = rt.gameObject.AddComponent<GlyphBadge>();
            badge.Build(action, name, hold, inBar);
            return badge;
        }
    }

    /// <summary>
    /// A button's glyph: the layout's sprite when Steam Input has one, else a plate with the button's name; a line under it
    /// when the button also has a hold; it swells for a moment when pressed.
    /// </summary>
    internal sealed class GlyphBadge : MonoBehaviour
    {
        private const float PressSeconds = 0.22f;

        private global::Action action;
        private Image glyph;
        private Image plate;
        private LocText letters;
        private float pressedAt = -1f;

        public global::Action Action => action;

        internal void Build(global::Action button, string name, bool hold, bool inBar)
        {
            action = button;
            RectTransform rt = (RectTransform)transform;
            Vector2 size = rt.sizeDelta;
            plate = DeckLook.Plate(UiKit.Fill(rt, "Plate"), inBar ? new Color(0f, 0f, 0f, 0f) : DeckLook.BadgeFill);
            if (inBar)
            {
                Image border = UiKit.Image(UiKit.Fill(rt, "Border"), DeckLook.Grey4, UiGlyphs.Outline);
                border.type = Image.Type.Sliced;
            }
            bool dpad = name == "✚";
            letters = DeckLook.Text(UiKit.Fill(rt, "Name"), dpad ? string.Empty : name, false, name.Length > 2 ? 8 : 12,
                inBar ? new Color(1f, 1f, 1f, 0.85f) : Color.white, true, TextAlignmentOptions.Center);
            if (dpad)
            {
                // The D-pad's cross, drawn: the fonts have no such sign.
                float arm = Mathf.Round(size.x * 0.28f);
                UiKit.Image(DeckLook.Box(letters.transform, "Across", (size.x - 3f * arm) / 2f, (size.y - arm) / 2f, 3f * arm, arm), DeckLook.Soft);
                UiKit.Image(DeckLook.Box(letters.transform, "Down", (size.x - arm) / 2f, (size.y - 3f * arm) / 2f, arm, 3f * arm), DeckLook.Soft);
            }
            glyph = UiKit.Image(UiKit.Fill(rt, "Glyph"), Color.white);
            glyph.preserveAspect = true;
            if (hold)
            {
                float inset = inBar ? 5f : 6f;
                UiKit.Image(DeckLook.Box(rt, "Hold", inset, size.y - (inBar ? 0f : 3f), size.x - 2f * inset, 2f), DeckLook.Grey);
            }
            Refresh();
        }

        /// <summary>Takes the layout's glyph again (a controller came or went, the layout changed).</summary>
        public void Refresh()
        {
            Sprite sprite = DeckGlyphs.Sprite(action);
            glyph.sprite = sprite;
            glyph.enabled = sprite != null;
            plate.enabled = sprite == null;
            letters.gameObject.SetActive(sprite == null);
        }

        /// <summary>The button was pressed: the badge swells for a moment.</summary>
        public void Pressed()
        {
            pressedAt = Time.unscaledTime;
            enabled = true;
        }

        private void Update()
        {
            float t = pressedAt < 0f ? 1f : (Time.unscaledTime - pressedAt) / PressSeconds;
            if (t >= 1f)
            {
                transform.localScale = Vector3.one;
                pressedAt = -1f;
                enabled = false;
                return;
            }
            transform.localScale = Vector3.one * (1f + 0.3f * Mathf.Sin(t * Mathf.PI));
        }
    }
}
