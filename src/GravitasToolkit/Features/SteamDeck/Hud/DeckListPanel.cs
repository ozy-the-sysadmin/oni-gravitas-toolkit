using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.SteamDeck.Hud
{
    /// <summary>One line of a <see cref="DeckListPanel"/>: a section title, a row, or a row of square cells.</summary>
    internal sealed class PanelRow
    {
        public enum Kinds { Section, Item, Cells }

        public Kinds Kind = Kinds.Item;
        public Sprite Icon;
        public Color IconTint = Color.white;
        public string Name = string.Empty;
        /// <summary>Second line under the name (smaller), or empty.</summary>
        public string Sub = string.Empty;
        public Color SubColour = DeckLook.Grey;
        public string Value = string.Empty;
        public Color ValueColour = Color.white;
        /// <summary>Small text after the value (a unit, a runway, "On"), or empty.</summary>
        public string Right = string.Empty;
        public Color RightColour = DeckLook.Grey;
        /// <summary>The severity bar on the left edge, or clear.</summary>
        public Color Bar = Color.clear;
        /// <summary>The row's background, or clear.</summary>
        public Color Fill = Color.clear;
        public bool Bold;
        public bool Chevron;
        public bool Open;
        /// <summary>A small amber dot on the icon (it warns).</summary>
        public bool Dot;
        public float Indent;
        public float Height = 44f;
        /// <summary>The glyph shown on the right while focused (Y on a pin), or NumActions.</summary>
        public global::Action FocusGlyph = global::Action.NumActions;

        public List<PanelCell> Cells;
        public int CellFocus;

        public System.Action OnA;
        public System.Action OnY;
        /// <summary>Not focusable (a title, a note).</summary>
        public bool Passive => Kind == Kinds.Section;
    }

    /// <summary>A square cell of a <see cref="PanelRow"/> of cells (an asteroid, a bookmark).</summary>
    internal sealed class PanelCell
    {
        public Sprite Icon;
        public string Text = string.Empty;
        public bool Current;
        /// <summary>Lit magenta for a moment (a bookmark just stored).</summary>
        public bool Flash;
        public bool Underline;
        public bool Dot;
        public System.Action OnA;
        public System.Action OnY;
    }

    /// <summary>
    /// A panel of rows under a magenta header, at the right under the bar: walked with the D-pad (cells with left and
    /// right), A acts, Y the second action, B closes; a tap on a row focuses it, a second tap acts. Rows are drawn from a
    /// pool; only the part that fits is shown, scrolled to keep the focused row in view.
    /// </summary>
    internal sealed class DeckListPanel
    {
        private const float RowGap = 0f;

        private readonly RectTransform root;
        private readonly RectTransform header;
        private readonly Image headerIcon;
        private readonly LocText headerTitle, headerSub;
        private readonly RectTransform body;
        private readonly Image fade;
        private readonly List<RowView> views = new List<RowView>();
        private readonly float width;
        private readonly float maxBody;
        private List<PanelRow> rows = new List<PanelRow>();
        private int focus = -1;
        private float scroll;

        public int Focus => focus;
        public PanelRow Focused => focus >= 0 && focus < rows.Count ? rows[focus] : null;
        public IReadOnlyList<PanelRow> Rows => rows;
        public RectTransform Root => root;

        private sealed class RowView
        {
            public RectTransform Rect;
            public Image Back, Bar, Icon, Dot, Ring, RuleLine;
            public LocText Name, Sub, Value, Right, Chevron;
            public GlyphBadge Glyph;
            public global::Action GlyphAction = global::Action.NumActions;
            public readonly List<CellView> Cells = new List<CellView>();
        }

        private sealed class CellView
        {
            public RectTransform Rect;
            public Image Back, Icon, Underline, Dot, Ring;
            public LocText Text;
        }

        public DeckListPanel(Transform parent, string name, float right, float top, float width, float maxHeight, Action<int, int> tapped)
        {
            this.width = width;
            root = DeckLook.BoxRight(parent, name, right, top, width, 100f);
            DeckLook.Plate(root, DeckLook.PanelBack, true);
            header = DeckLook.Box(root, "Header", 0f, 0f, width, 52f);
            headerBack = UiKit.Image(header, DeckLook.Magenta);
            headerIcon = UiKit.Image(DeckLook.Box(header, "Icon", 10f, 8f, 36f, 36f), Color.white);
            headerIcon.preserveAspect = true;
            headerTitle = DeckLook.Text(DeckLook.Box(header, "Title", 54f, 6f, width - 64f, 22f), string.Empty, true, 19, Color.white, true);
            headerTitle.overflowMode = TextOverflowModes.Ellipsis;
            headerSub = DeckLook.Text(DeckLook.Box(header, "Sub", 54f, 28f, width - 64f, 20f), string.Empty, false, 13, UiPalette.Hex(0xf0d8e4));
            headerSub.overflowMode = TextOverflowModes.Ellipsis;
            body = DeckLook.Box(root, "Body", 0f, 52f, width, maxHeight - 52f);
            body.gameObject.AddComponent<RectMask2D>();
            maxBody = maxHeight - 52f;
            fade = UiKit.Image(DeckLook.Box(root, "Fade", 0f, maxHeight - 16f, width, 16f), new Color(0f, 0f, 0f, 0.35f));
            fade.raycastTarget = false;
            this.tapped = tapped;
        }

        private readonly Action<int, int> tapped;

        /// <summary>The box a <see cref="DeckLook.Text"/> label fills (the label itself is stretched inside it).</summary>
        private static RectTransform BoxOf(LocText label) => (RectTransform)label.transform.parent;
        private readonly Image headerBack;
        private RectTransform previewPill;
        private Image previewInset;

        /// <summary>
        /// Previewing another asteroid: the header turns slate with a light inset and a "PREVIEW · Ⓐ GO" pill (the
        /// asteroid is shown, the camera has not moved).
        /// </summary>
        public void SetPreview(bool preview)
        {
            headerBack.color = preview ? UiPalette.Hex(0x3e4558) : DeckLook.Magenta;
            if (preview && previewPill == null)
            {
                previewInset = UiKit.Image(UiKit.Fill(header, "Inset", 2f, 2f, 2f, 2f), new Color(1f, 1f, 1f, 0.35f), UiGlyphs.Outline);
                previewInset.type = Image.Type.Sliced;
                previewInset.raycastTarget = false;
                previewPill = DeckLook.BoxRight(header, "Preview", 10f, 15f, 134f, 22f);
                DeckLook.Plate(previewPill, UiPalette.Hex(0xdfe2ea));
                DeckLook.Text(DeckLook.Box(previewPill, "Label", 8f, 2f, 64f, 18f), DeckText.PREVIEW, true, 12, UiPalette.Hex(0x1c1f28), true);
                DeckLook.Badge(previewPill, global::Action.MouseLeft, 92f, 11f, false);
                DeckLook.Text(DeckLook.Box(previewPill, "Go", 108f, 2f, 22f, 18f), DeckText.GO, true, 12, UiPalette.Hex(0x1c1f28), true);
            }
            if (previewPill != null)
            {
                previewPill.gameObject.SetActive(preview);
                previewInset.enabled = preview;
            }
            float textWidth = width - 64f - (preview ? 144f : 0f);
            BoxOf(headerTitle).sizeDelta = new Vector2(textWidth, 22f);
            BoxOf(headerSub).sizeDelta = new Vector2(textWidth, 20f);
        }

        /// <summary>The header: an icon (or none), a title and a second line; <paramref name="titleHeight"/> 36 for a short header.</summary>
        public void SetHeader(Sprite icon, string title, string sub, float height = 52f)
        {
            headerIcon.sprite = icon;
            headerIcon.enabled = icon != null;
            float x = icon != null ? 54f : 14f;
            BoxOf(headerTitle).anchoredPosition = new Vector2(x, string.IsNullOrEmpty(sub) ? -(height - 22f) / 2f : -6f);
            BoxOf(headerSub).anchoredPosition = new Vector2(x, -28f);
            UiKit.SetText(headerTitle, title);
            UiKit.SetText(headerSub, sub ?? string.Empty);
            header.sizeDelta = new Vector2(width, height);
            body.anchoredPosition = new Vector2(0f, -height);
        }

        /// <summary>Shows <paramref name="list"/>; the focus stays on the same index (clamped to a focusable row).</summary>
        public void SetRows(List<PanelRow> list, int focusIndex)
        {
            rows = list;
            focus = Clamp(focusIndex, 1);
            Layout();
        }

        private int Clamp(int index, int direction)
        {
            if (rows.Count == 0)
            {
                return -1;
            }
            index = Mathf.Clamp(index, 0, rows.Count - 1);
            for (int i = index; i >= 0 && i < rows.Count; i += direction)
            {
                if (!rows[i].Passive)
                {
                    return i;
                }
            }
            for (int i = index; i >= 0 && i < rows.Count; i -= direction)
            {
                if (!rows[i].Passive)
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>D-pad up / down; true when the focus moved (false at an end: the firm pulse).</summary>
        public bool Step(int dy)
        {
            int next = focus;
            for (int i = focus + dy; i >= 0 && i < rows.Count; i += dy)
            {
                if (!rows[i].Passive)
                {
                    next = i;
                    break;
                }
            }
            if (next == focus)
            {
                DeckHaptics.Firm();
                return false;
            }
            focus = next;
            DeckWheels.PlaySound("HUD_Mouseover");
            Layout();
            return true;
        }

        /// <summary>D-pad left / right on a row of cells; false when the focus is not on one.</summary>
        public bool StepCell(int dx)
        {
            PanelRow row = Focused;
            if (row == null || row.Kind != PanelRow.Kinds.Cells || row.Cells == null || row.Cells.Count == 0)
            {
                return false;
            }
            int next = Mathf.Clamp(row.CellFocus + dx, 0, row.Cells.Count - 1);
            if (next == row.CellFocus)
            {
                DeckHaptics.Firm();
            }
            else
            {
                row.CellFocus = next;
                DeckWheels.PlaySound("HUD_Mouseover");
                Layout();
            }
            return true;
        }

        public void FocusOn(int index)
        {
            focus = Clamp(index, 1);
            Layout();
        }

        /// <summary>A: the focused cell's or row's action.</summary>
        public void ActA()
        {
            PanelRow row = Focused;
            System.Action act = row == null ? null : row.Kind == PanelRow.Kinds.Cells && row.Cells != null && row.CellFocus < row.Cells.Count
                ? row.Cells[row.CellFocus].OnA : row.OnA;
            Run(act);
        }

        public void ActY()
        {
            PanelRow row = Focused;
            System.Action act = row == null ? null : row.Kind == PanelRow.Kinds.Cells && row.Cells != null && row.CellFocus < row.Cells.Count
                ? row.Cells[row.CellFocus].OnY ?? row.OnY : row.OnY;
            Run(act);
        }

        private static void Run(System.Action act)
        {
            if (act == null)
            {
                DeckWheels.PlaySound("Negative");
                return;
            }
            try
            {
                DeckWheels.PlaySound("HUD_Click");
                act();
            }
            catch (Exception e)
            {
                Log.WarnOnce("SteamDeck.PanelAct", e);
            }
        }

        // ---- Drawing ----

        private void Layout()
        {
            float total = 0f;
            float focusTop = 0f, focusBottom = 0f;
            for (int i = 0; i < rows.Count; i++)
            {
                float h = RowHeight(rows[i]);
                if (i == focus)
                {
                    focusTop = total;
                    focusBottom = total + h;
                }
                total += h + RowGap;
            }
            float visible = Mathf.Min(total, maxBody);
            if (focusTop < scroll)
            {
                scroll = focusTop;
            }
            else if (focusBottom > scroll + visible)
            {
                scroll = focusBottom - visible;
            }
            scroll = Mathf.Clamp(scroll, 0f, Mathf.Max(0f, total - visible));
            body.sizeDelta = new Vector2(width, visible);
            root.sizeDelta = new Vector2(width, header.sizeDelta.y + visible);
            fade.enabled = total - scroll > visible + 1f;
            fade.rectTransform.anchoredPosition = new Vector2(0f, -(header.sizeDelta.y + visible - 16f));

            float y = -scroll;
            int used = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                PanelRow row = rows[i];
                float h = RowHeight(row);
                if (y + h > 0f && y < visible)
                {
                    RowView view = View(used++);
                    Draw(view, row, i, y, h);
                }
                y += h + RowGap;
            }
            for (int i = used; i < views.Count; i++)
            {
                views[i].Rect.gameObject.SetActive(false);
            }
        }

        private static float RowHeight(PanelRow row)
        {
            return row.Kind == PanelRow.Kinds.Section ? 26f : row.Height;
        }

        private RowView View(int index)
        {
            while (views.Count <= index)
            {
                RowView v = new RowView { Rect = DeckLook.Box(body, "Row" + views.Count, 0f, 0f, width, 44f) };
                v.Back = UiKit.Image(v.Rect, Color.clear, null, true);
                int viewIndex = views.Count;
                Button button = v.Rect.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(() => OnTap(viewIndex));
                v.RuleLine = UiKit.Image(DeckLook.Box(v.Rect, "Rule", 0f, 0f, width, 1f), DeckLook.RowRule);
                v.Bar = UiKit.Image(DeckLook.Box(v.Rect, "Bar", 0f, 0f, 5f, 44f), Color.clear);
                v.Icon = UiKit.Image(DeckLook.Box(v.Rect, "Icon", 14f, 10f, 24f, 24f), Color.white);
                v.Icon.preserveAspect = true;
                v.Dot = UiKit.Image(DeckLook.Box(v.Rect, "Dot", 32f, 8f, 8f, 8f), DeckLook.Amber, UiGlyphs.Dot);
                v.Name = DeckLook.Text(DeckLook.Box(v.Rect, "Name", 48f, 4f, width - 150f, 24f), string.Empty, false, 15, Color.white);
                v.Name.overflowMode = TextOverflowModes.Ellipsis;
                v.Sub = DeckLook.Text(DeckLook.Box(v.Rect, "Sub", 48f, 24f, width - 150f, 20f), string.Empty, false, 12, DeckLook.Grey);
                v.Sub.overflowMode = TextOverflowModes.Ellipsis;
                v.Value = DeckLook.Text(DeckLook.Box(v.Rect, "Value", width - 150f, 11f, 90f, 22f), string.Empty, false, 17, Color.white, true, TextAlignmentOptions.Right);
                v.Right = DeckLook.Text(DeckLook.Box(v.Rect, "Right", width - 58f, 13f, 40f, 18f), string.Empty, false, 13, DeckLook.Grey, false, TextAlignmentOptions.Right);
                v.Chevron = DeckLook.Text(DeckLook.Box(v.Rect, "Chevron", width - 18f, 12f, 12f, 20f), "›", false, 14, DeckLook.Grey2, false, TextAlignmentOptions.Center);
                v.Ring = UiKit.Image(UiKit.Fill(v.Rect, "Focus", 2f, 2f, 2f, 2f), Color.white, UiGlyphs.Outline);
                v.Ring.type = Image.Type.Sliced;
                views.Add(v);
            }
            RowView view = views[index];
            view.Rect.gameObject.SetActive(true);
            return view;
        }

        private readonly Dictionary<int, int> viewRow = new Dictionary<int, int>();

        private void Draw(RowView v, PanelRow row, int index, float y, float h)
        {
            viewRow[views.IndexOf(v)] = index;
            v.Rect.anchoredPosition = new Vector2(0f, -y);
            v.Rect.sizeDelta = new Vector2(width, h);
            bool focused = index == focus;
            bool section = row.Kind == PanelRow.Kinds.Section;
            bool cells = row.Kind == PanelRow.Kinds.Cells;
            v.Back.color = focused && !cells ? DeckLook.Focus : row.Fill;
            v.Ring.enabled = focused && !cells;
            v.RuleLine.enabled = !section && index > 0;
            v.Bar.color = row.Bar;
            v.Bar.rectTransform.sizeDelta = new Vector2(5f, h);
            float x = 14f + row.Indent;
            v.Icon.enabled = row.Icon != null && !cells;
            v.Icon.sprite = row.Icon;
            v.Icon.color = row.IconTint;
            v.Icon.rectTransform.anchoredPosition = new Vector2(x, -(h - 24f) / 2f);
            v.Dot.enabled = row.Dot && v.Icon.enabled;
            v.Dot.rectTransform.anchoredPosition = new Vector2(x + 18f, -(h - 24f) / 2f + 2f);
            float textX = row.Icon != null ? x + 34f : x;
            bool twoLines = !string.IsNullOrEmpty(row.Sub);
            v.Name.gameObject.SetActive(!cells);
            v.Sub.gameObject.SetActive(!cells && twoLines);
            if (section)
            {
                BoxOf(v.Name).anchoredPosition = new Vector2(12f, -4f);
                v.Name.fontSize = 12;
                v.Name.color = DeckLook.Grey;
                v.Name.fontStyle = TMPro.FontStyles.Bold;
                UiKit.SetText(v.Name, row.Name.ToUpperInvariant());
            }
            else if (!cells)
            {
                BoxOf(v.Name).anchoredPosition = new Vector2(textX, twoLines ? -(h / 2f - 22f) : -(h - 24f) / 2f);
                v.Name.fontSize = 15;
                v.Name.color = Color.white;
                v.Name.fontStyle = row.Bold ? TMPro.FontStyles.Bold : TMPro.FontStyles.Normal;
                UiKit.SetText(v.Name, row.Name);
                BoxOf(v.Sub).anchoredPosition = new Vector2(textX, -(h / 2f));
                v.Sub.color = row.SubColour;
                UiKit.SetText(v.Sub, row.Sub);
            }
            float rightEdge = width - (row.Chevron ? 22f : 10f);
            bool glyph = focused && row.FocusGlyph != global::Action.NumActions;
            if (glyph)
            {
                rightEdge -= 30f;
            }
            v.Right.gameObject.SetActive(!cells && !section && !string.IsNullOrEmpty(row.Right));
            BoxOf(v.Right).anchoredPosition = new Vector2(rightEdge - 44f, -(h - 18f) / 2f);
            v.Right.color = row.RightColour;
            UiKit.SetText(v.Right, row.Right);
            float valueRight = string.IsNullOrEmpty(row.Right) ? rightEdge : rightEdge - 48f;
            v.Value.gameObject.SetActive(!cells && !section && !string.IsNullOrEmpty(row.Value));
            BoxOf(v.Value).anchoredPosition = new Vector2(valueRight - 90f, -(h - 22f) / 2f);
            v.Value.color = row.ValueColour;
            UiKit.SetText(v.Value, row.Value);
            BoxOf(v.Name).sizeDelta = new Vector2(Mathf.Max(40f, valueRight - 90f - textX - 4f), 24f);
            BoxOf(v.Sub).sizeDelta = new Vector2(Mathf.Max(40f, valueRight - 90f - textX - 4f), 20f);
            v.Chevron.gameObject.SetActive(row.Chevron && !cells);
            UiKit.SetText(v.Chevron, row.Open ? "▾" : "›");
            BoxOf(v.Chevron).anchoredPosition = new Vector2(width - 18f, -(h - 20f) / 2f);
            if (glyph && (v.Glyph == null || v.GlyphAction != row.FocusGlyph))
            {
                if (v.Glyph != null)
                {
                    UnityEngine.Object.Destroy(v.Glyph.gameObject);
                }
                v.Glyph = DeckLook.Badge(v.Rect, row.FocusGlyph, 0f, 0f, false);
                v.GlyphAction = row.FocusGlyph;
            }
            if (v.Glyph != null)
            {
                v.Glyph.gameObject.SetActive(glyph);
                RectTransform g = (RectTransform)v.Glyph.transform;
                g.anchoredPosition = new Vector2(rightEdge + 4f, -(h - g.sizeDelta.y) / 2f);
            }
            DrawCells(v, row, cells, focused, h);
        }

        private void DrawCells(RowView v, PanelRow row, bool cells, bool focused, float h)
        {
            int count = cells && row.Cells != null ? row.Cells.Count : 0;
            const float size = 44f;
            float x0 = 4f;
            // Keep the focused cell in view.
            int perRow = Mathf.FloorToInt((width - 8f) / size);
            int first = Mathf.Clamp(row.CellFocus - perRow + 1, 0, Mathf.Max(0, count - perRow));
            for (int i = 0; i < Mathf.Max(count, v.Cells.Count); i++)
            {
                if (i >= v.Cells.Count)
                {
                    CellView c = new CellView { Rect = DeckLook.Box(v.Rect, "Cell" + i, 0f, 0f, size, size) };
                    c.Back = DeckLook.Plate(c.Rect, Color.clear);
                    c.Icon = UiKit.Image(DeckLook.Box(c.Rect, "Icon", 9f, 9f, 26f, 26f), Color.white);
                    c.Icon.preserveAspect = true;
                    c.Text = DeckLook.Text(DeckLook.Box(c.Rect, "Text", 0f, 0f, size, size), string.Empty, true, 20, Color.white, true, TextAlignmentOptions.Center);
                    c.Underline = UiKit.Image(DeckLook.Box(c.Rect, "Under", 6f, size - 4f, size - 12f, 3f), UiPalette.Hex(0xc06a9a));
                    c.Dot = UiKit.Image(DeckLook.Box(c.Rect, "Dot", size - 12f, 4f, 8f, 8f), DeckLook.Amber, UiGlyphs.Dot);
                    c.Ring = UiKit.Image(UiKit.Fill(c.Rect, "Focus", 1f, 1f, 1f, 1f), Color.white, UiGlyphs.Outline);
                    c.Ring.type = Image.Type.Sliced;
                    v.Cells.Add(c);
                }
                CellView cell = v.Cells[i];
                int shown = i - first;
                bool visible = i < count && shown >= 0 && shown < perRow;
                cell.Rect.gameObject.SetActive(visible);
                if (!visible)
                {
                    continue;
                }
                PanelCell data = row.Cells[i];
                cell.Rect.anchoredPosition = new Vector2(x0 + shown * size, -(h - size) / 2f);
                cell.Back.color = data.Current || data.Flash ? DeckLook.Magenta : new Color(1f, 1f, 1f, 0.06f);
                cell.Icon.sprite = data.Icon;
                cell.Icon.enabled = data.Icon != null;
                cell.Icon.color = data.Current || data.Icon == null ? Color.white : new Color(1f, 1f, 1f, 0.75f);
                UiKit.SetText(cell.Text, data.Text);
                cell.Underline.enabled = data.Underline;
                cell.Dot.enabled = data.Dot;
                cell.Ring.enabled = focused && i == row.CellFocus;
            }
        }

        /// <summary>A tap on a pooled row view: the owner decides (focus, then act on the second tap).</summary>
        private void OnTap(int viewIndex)
        {
            if (!viewRow.TryGetValue(viewIndex, out int index) || index >= rows.Count || rows[index].Passive)
            {
                return;
            }
            int cell = -1;
            PanelRow row = rows[index];
            if (row.Kind == PanelRow.Kinds.Cells && row.Cells != null)
            {
                Vector2 local = UiKit.Local(views[viewIndex].Rect, KInputManager.GetMousePos());
                cell = Mathf.Clamp(Mathf.FloorToInt((local.x - 4f) / 44f), 0, row.Cells.Count - 1);
            }
            tapped?.Invoke(index, cell);
        }

        /// <summary>The default tap: the first tap focuses, a second on the same row (or cell) acts.</summary>
        public void TapFocusThenAct(int index, int cell)
        {
            PanelRow row = rows[index];
            bool same = index == focus && (cell < 0 || cell == row.CellFocus);
            focus = index;
            if (cell >= 0)
            {
                row.CellFocus = cell;
            }
            Layout();
            if (same || cell >= 0)
            {
                ActA();
            }
        }

        public void SetActive(bool active)
        {
            root.gameObject.SetActive(active);
        }

        public void Destroy()
        {
            if (root != null)
            {
                UnityEngine.Object.Destroy(root.gameObject);
            }
        }
    }
}
