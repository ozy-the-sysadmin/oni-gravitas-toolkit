using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using OniKit.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>One line of a column list: a resource, a kind of critter or a kind of plant.</summary>
    internal sealed class PcListEntry
    {
        public Tag Tag;
        public string Name;

        /// <summary>The heading it stands under in the full list.</summary>
        public string Group;

        /// <summary>Tame critter or farmed plant.</summary>
        public bool Kept;
    }

    /// <summary>What a row shows of an entry now.</summary>
    internal struct PcListValues
    {
        public string Number;
        public string Unit;
        public string Note;
        public bool NoteBad;
        public string Side;
        public Color SideColour;
        public bool Empty;
    }

    /// <summary>
    /// A tab of the column that lists things the player pins: Resources, Critters and Plants all are this list with their
    /// own source (PcColumnSources.cs). Folded, it shows the pinned entries of the current asteroid by name. "See all"
    /// opens everything in the column, under headings, with a filter and a sort by name or amount; rows keep their place
    /// when pinned, so several can be pinned in a row. A click on a row selects the next thing of its kind; the pin at its
    /// end (shown under the mouse, lit on pinned rows of the full list) or a right click pins and unpins.
    /// Only the rows in view exist: they are bound again when the list scrolls and once a second.
    /// </summary>
    internal abstract class PcColumnList
    {
        private const float RowH = 33f;
        private const float ToolsH = 40f;
        private const float FootH = 32f;
        private const float CaptionH = 18f;
        private const float X = 8f;

        private sealed class Row
        {
            public RectTransform Rect;
            public PcButton Press;
            public Image Icon;
            public LocText Name;
            public LocText Note;
            public LocText Number;
            public LocText Unit;
            public LocText Side;
            public LocText Heading;
            public PcButton Pin;
            public PcListEntry Entry;
            public bool Over;
        }

        /// <summary>A heading (Entry null) or an entry.</summary>
        private struct Item
        {
            public string Heading;
            public PcListEntry Entry;
        }

        private readonly List<PcListEntry> entries = new List<PcListEntry>();
        private readonly List<Item> items = new List<Item>();
        private readonly List<Row> rows = new List<Row>();
        private UiScroll scroll;
        private LocText empty;
        private TMP_InputField filterField;
        private string filter = string.Empty;
        private bool open;
        private bool byAmount;
        private int drawnVersion;
        private int drawnWorld = -1;
        private float rowWidth;
        private PcListEntry lastClicked;
        private int clickIndex;

        /// <summary>Draws the column again (the list was opened or folded).</summary>
        public System.Action Redraw;

        // ---- The source ----

        /// <summary>Everything the asteroid has or knows of, for the full list.</summary>
        protected abstract void All(int world, List<PcListEntry> into);

        protected abstract void Pinned(int world, List<PcListEntry> into);

        protected abstract bool IsPinned(int world, PcListEntry entry);

        protected abstract void SetPinned(int world, PcListEntry entry, bool pinned);

        /// <summary>Changes when an entry appears or goes, or a pin changes.</summary>
        protected abstract int Version(int world);

        protected abstract int CountAll(int world);

        protected abstract float Amount(int world, PcListEntry entry);

        protected abstract PcListValues Values(int world, PcListEntry entry);

        /// <summary>The <paramref name="index"/>-th thing of this kind (wrapping), or null.</summary>
        protected abstract KSelectable Target(int world, PcListEntry entry, int index);

        /// <summary>A caption over the side column, and its tooltip; null for none.</summary>
        protected virtual string SideCaption => null;

        protected virtual string SideCaptionTip => null;

        protected virtual float SideWidth => 54f;

        /// <summary>A second link at the foot of the full list; null for none.</summary>
        protected virtual string LinkText => null;

        protected virtual void OpenLink()
        {
        }

        // ---- Drawing ----

        public void Draw(RectTransform content, List<LocText> faint)
        {
            PcTheme t = PcKit.T;
            int world = ClusterManager.Instance.activeWorldId;
            bool typing = open && filterField != null && filterField.isFocused;
            float offset = scroll != null && world == drawnWorld ? scroll.Offset : 0f;
            DropFilter();
            rows.Clear();
            drawnWorld = world;
            float width = content.sizeDelta.x;
            float height = content.sizeDelta.y;
            float y = 0f;
            if (open)
            {
                DrawTools(content, width);
                y += ToolsH;
            }
            Load(world);
            if (SideCaption != null && (open || items.Count > 0))
            {
                LocText caption = PcKit.Label(content, "Caption", SideCaption, X, y - 4f, width - 2f * X - 28f - (open ? UiScroll.BarWidth + 2f : 0f), 16f, 13f, t.T3, true, false,
                    TextAlignmentOptions.Right);
                caption.characterSpacing = 8f;
                faint.Add(caption);
                PcKit.Tip(caption.gameObject, SideCaptionTip);
                y += CaptionH;
            }
            float view = Mathf.Max(RowH, Mathf.Min(items.Count * RowH, height - y - FootH));
            // The bar has its own room only when there is one.
            rowWidth = width - 2f * X - (items.Count * RowH > view + 0.5f ? UiScroll.BarWidth + 2f : 0f);
            scroll = UiScroll.Create(content, "List", X, y, width - 2f * X, view);
            empty = PcKit.Label(scroll.Viewport, "Empty", string.Empty, 10f, 5f, rowWidth - 20f, 22f, 15f, t.T3);
            faint.Add(empty);
            int count = Mathf.Min(Mathf.CeilToInt(view / RowH) + 1, items.Count);
            for (int i = 0; i < count; i++)
            {
                rows.Add(CreateRow(faint));
            }
            scroll.ContentHeight = items.Count * RowH;
            scroll.SetOffset(offset);
            scroll.Scrolled = Bind;
            Bind();
            y += view + 6f;
            Link(content, "SeeAll", open ? (string)PcColumnText.ShowLess : string.Format(PcColumnText.SeeAll, CountAll(world)), 18f, y, false, Toggle);
            if (open && LinkText != null)
            {
                Link(content, "Link", LinkText, width - 18f, y, true, OpenLink);
            }
            if (typing)
            {
                UiKit.Focus(filterField, false);
                filterField.MoveTextEnd(false);
            }
        }

        private void Toggle()
        {
            open = !open;
            filter = string.Empty;
            scroll?.SetOffset(0f);
            Redraw?.Invoke();
        }

        private static void Link(RectTransform content, string name, string text, float x, float y, bool right, System.Action click)
        {
            LocText label = PcKit.Label(content, name, text, x, y, 200f, 22f, 15f, PcKit.T.Att, true);
            float w = PcKit.Width(label, text) + 2f;
            label.overflowMode = TextOverflowModes.Overflow;
            UiKit.Place(label.rectTransform, right ? x - w : x, y, w, 24f);
            label.raycastTarget = true;
            PcButton button = label.gameObject.AddComponent<PcButton>();
            button.Plain = true;
            button.Clicked = click;
        }

        // ---- Filter and sort ----

        private void DrawTools(RectTransform content, float width)
        {
            PcTheme t = PcKit.T;
            float right = width - 14f;
            right = SortChip(content, PcColumnText.SortAmount, right, true) - 4f;
            right = SortChip(content, PcColumnText.SortName, right, false) - 10f;
            const float H = 30f, Left = 14f;
            float w = right - Left;
            PcKit.Chip(content, "Filter", Left, 0f, w, H, PcTheme.A(t.Shade, 0.3f));
            UiKit.Image(PcKit.Rect(content, "FilterEdge", Left, 0f, w, H), t.Line, PcShapes.Outline(t.RadiusChip, 0f, 1f));
            PcKit.Icon(content, "Lens", PcGlyphs.Lens, Left + 11f, 8f, 14f, 14f, t.T3);
            TMP_InputField field = UiField.Plain(content, filter, PcCardText.Filter, 24, Left + 28f, 0f, w - 36f, H);
            foreach (Image image in field.GetComponentsInChildren<Image>(true))
            {
                image.color = Color.clear;
            }
            if (field.textComponent != null)
            {
                field.textComponent.fontSize = 14f;
                field.textComponent.color = t.T1;
            }
            if (field.placeholder is TMP_Text placeholder)
            {
                placeholder.fontSize = 14f;
                placeholder.color = t.T3;
            }
            field.caretColor = t.Acc;
            field.onValueChanged.AddListener(OnFilter);
            // A field replaced by a redraw still ends its edit when it is destroyed: only the current one counts.
            field.onSelect.AddListener(_ => Editing(field, true));
            field.onDeselect.AddListener(_ => Editing(field, false));
            field.onEndEdit.AddListener(_ => Editing(field, false));
            filterField = field;
        }

        /// <summary>A sort choice ending at <paramref name="right"/>; returns its left edge.</summary>
        private float SortChip(RectTransform content, string text, float right, bool amount)
        {
            PcTheme t = PcKit.T;
            bool on = byAmount == amount;
            float w = UiText.Width(text, UiText.Body(14, t.T1, on)) + 24f;
            RectTransform rt = PcKit.Rect(content, "Sort", right - w, 0f, w, 30f);
            PcButton chip = rt.gameObject.AddComponent<PcButton>();
            chip.Back = UiKit.Image(rt, Color.clear, PcShapes.Fill(t.RadiusChip, 0f), true);
            chip.Plain = true;
            chip.On = on;
            chip.Clicked = () =>
            {
                if (byAmount != amount)
                {
                    byAmount = amount;
                    scroll?.SetOffset(0f);
                    Redraw?.Invoke();
                }
            };
            chip.Refresh();
            PcKit.Label(rt, "Text", text, 0f, 4f, w, 22f, 14f, on ? t.T0 : t.T2, on, false, TextAlignmentOptions.Center);
            return right - w;
        }

        private void Editing(TMP_InputField field, bool on)
        {
            if (field == filterField && PcHudLayer.Screen != null)
            {
                PcHudLayer.Screen.SetIsEditing(on);
            }
        }

        private void DropFilter()
        {
            if (filterField != null && filterField.isFocused)
            {
                Editing(filterField, false);
            }
            filterField = null;
        }

        private void OnFilter(string text)
        {
            try
            {
                filter = (text ?? string.Empty).Trim();
                Load(drawnWorld);
                scroll.ContentHeight = items.Count * RowH;
                scroll.SetOffset(0f);
            }
            catch (Exception e)
            {
                Log.WarnOnce("PcHud.Column.Filter", e);
            }
        }

        // ---- Items ----

        private void Load(int world)
        {
            drawnVersion = Version(world);
            entries.Clear();
            items.Clear();
            if (!open)
            {
                Pinned(world, entries);
                entries.Sort(ByName);
                foreach (PcListEntry e in entries)
                {
                    items.Add(new Item { Entry = e });
                }
                return;
            }
            All(world, entries);
            if (filter.Length > 0)
            {
                entries.RemoveAll(e => !Has(e.Name) && !Has(e.Group));
            }
            Dictionary<PcListEntry, float> amounts = null;
            if (byAmount)
            {
                amounts = new Dictionary<PcListEntry, float>(entries.Count);
                foreach (PcListEntry e in entries)
                {
                    amounts[e] = Amount(world, e);
                }
            }
            entries.Sort((a, b) =>
            {
                int c = a.Kept != b.Kept ? (a.Kept ? -1 : 1) : string.Compare(a.Group, b.Group, StringComparison.CurrentCulture);
                if (c == 0 && amounts != null)
                {
                    c = amounts[b].CompareTo(amounts[a]);
                }
                return c != 0 ? c : ByName(a, b);
            });
            string group = null;
            foreach (PcListEntry e in entries)
            {
                if (e.Group != group)
                {
                    group = e.Group;
                    items.Add(new Item { Heading = group.ToUpperInvariant() });
                }
                items.Add(new Item { Entry = e });
            }
        }

        private bool Has(string text) => text.IndexOf(filter, StringComparison.CurrentCultureIgnoreCase) >= 0;

        private static int ByName(PcListEntry a, PcListEntry b)
        {
            int c = string.Compare(a.Name, b.Name, StringComparison.CurrentCulture);
            return c != 0 ? c : b.Kept.CompareTo(a.Kept);
        }

        // ---- Rows ----

        private Row CreateRow(List<LocText> faint)
        {
            PcTheme t = PcKit.T;
            Row row = new Row { Rect = PcKit.Rect(scroll.Content, "Row", 0f, 0f, rowWidth, RowH) };
            Image back = UiKit.Image(row.Rect, Color.clear, PcShapes.Fill(t.RadiusS, 0f), true);
            row.Icon = PcKit.Icon(row.Rect, "Icon", null, 6f, 4.5f, 24f, 24f);
            row.Name = PcKit.Label(row.Rect, "Name", string.Empty, 38f, 0f, 100f, RowH, 16.5f, t.T1);
            row.Note = PcKit.Label(row.Rect, "Note", string.Empty, 38f, 0f, 100f, RowH, 13.5f, t.T2, false, false, TextAlignmentOptions.Right);
            row.Number = PcKit.Label(row.Rect, "Number", string.Empty, 0f, 4f, 72f, 25f, 18f, t.T1, true, false, TextAlignmentOptions.Right);
            row.Number.overflowMode = TextOverflowModes.Overflow;
            row.Unit = PcKit.Label(row.Rect, "Unit", string.Empty, 0f, 7f, 16f, 20f, 14f, t.T3);
            row.Unit.overflowMode = TextOverflowModes.Overflow;
            faint.Add(row.Unit);
            row.Side = PcKit.Label(row.Rect, "Side", string.Empty, 0f, 7f, SideWidth, 20f, 13.5f, t.T3, true, false, TextAlignmentOptions.Right);
            row.Side.overflowMode = TextOverflowModes.Overflow;
            row.Heading = PcKit.Label(row.Rect, "Heading", string.Empty, 8f, 9f, rowWidth - 16f, 20f, 13f, t.T2, true);
            row.Heading.characterSpacing = 8f;
            row.Pin = PcKit.Button(row.Rect, "Pin", rowWidth - 26f, 4.5f, 24f, 24f, PcGlyphs.Pin, 15f, null, null, () => TogglePin(row));
            row.Pin.Plain = true;
            row.Pin.Refresh();
            row.Press = row.Rect.gameObject.AddComponent<PcButton>();
            row.Press.Back = back;
            row.Press.Plain = true;
            row.Press.Clicked = () => Select(row.Entry);
            row.Press.RightClicked = () => TogglePin(row);
            row.Press.Refresh();
            row.Rect.gameObject.AddComponent<PcHover>().Changed = over =>
            {
                row.Over = over;
                ShowPin(row);
            };
            return row;
        }

        /// <summary>Gives the rows in view their items and values.</summary>
        private void Bind()
        {
            if (scroll == null)
            {
                return;
            }
            UiKit.SetText(empty, items.Count > 0 ? string.Empty : (string)(open ? PcColumnText.NoMatch : PcColumnText.NothingPinned));
            int first = Mathf.FloorToInt(scroll.Offset / RowH);
            for (int i = 0; i < rows.Count; i++)
            {
                // Row k always takes the items k, k + n, k + 2n...: a scroll by one item binds one row anew.
                int n = rows.Count;
                int index = first + ((i - first) % n + n) % n;
                Row row = rows[i];
                bool used = index < items.Count;
                if (row.Rect.gameObject.activeSelf != used)
                {
                    row.Rect.gameObject.SetActive(used);
                }
                if (used)
                {
                    row.Rect.anchoredPosition = new Vector2(0f, -index * RowH);
                    BindRow(row, items[index]);
                }
            }
        }

        private void BindRow(Row row, Item item)
        {
            PcTheme t = PcKit.T;
            PcListEntry e = item.Entry;
            bool isEntry = e != null;
            bool changed = row.Entry != e || !isEntry;
            row.Entry = e;
            if (changed)
            {
                UiKit.SetText(row.Heading, item.Heading ?? string.Empty);
                row.Icon.enabled = isEntry;
                row.Press.Back.raycastTarget = isEntry;
            }
            if (!isEntry)
            {
                foreach (LocText label in new[] { row.Name, row.Note, row.Number, row.Unit, row.Side })
                {
                    UiKit.SetText(label, string.Empty);
                }
                ShowPin(row);
                return;
            }
            PcListValues v = Values(drawnWorld, e);
            // The full list's headings already say tame, farmed or wild.
            float side = open && SideCaption == null ? 0f : SideWidth;
            float sideX = rowWidth - 28f - side;
            bool hasUnit = !string.IsNullOrEmpty(v.Unit);
            float unitX = sideX - 18f;
            float numberRight = v.Unit != null ? unitX - 4f : sideX - 6f;
            if (changed)
            {
                Tuple<Sprite, Color> icon = Def.GetUISprite(e.Tag);
                row.Icon.sprite = icon?.first;
                row.Icon.color = icon != null && icon.first != null ? icon.second : Color.clear;
            }
            // Calories carry their unit in the number and reach into the unit's room.
            float numberEnd = v.Unit != null && !hasUnit ? sideX - 6f : numberRight;
            UiKit.SetText(row.Number, v.Number);
            row.Number.color = v.Empty ? (open ? t.T3 : t.Danger) : t.T1;
            float numberW = Mathf.Max(24f, PcKit.Width(row.Number, v.Number));
            UiKit.Place(row.Number.rectTransform, numberEnd - numberW, 4f, numberW, 25f);
            UiKit.SetText(row.Unit, v.Unit ?? string.Empty);
            UiKit.Place(row.Unit.rectTransform, unitX, 7f, 16f, 20f);
            UiKit.SetText(row.Side, side > 0f && v.Side != null ? v.Side : string.Empty);
            row.Side.color = v.SideColour;
            UiKit.Place(row.Side.rectTransform, sideX, 7f, SideWidth, 20f);
            float room = numberEnd - numberW - 8f - 38f;
            bool hasNote = !string.IsNullOrEmpty(v.Note);
            float nameRoom = hasNote ? Mathf.Max(90f, room * 0.5f) : room;
            PcKit.SetFitted(row.Name, e.Name, nameRoom, 16.5f, 12.5f, RowH);
            float nameW = hasNote ? Mathf.Min(nameRoom, PcKit.Width(row.Name, e.Name) + 1f) : room;
            UiKit.Place(row.Name.rectTransform, 38f, 0f, nameW, RowH);
            if (hasNote)
            {
                float noteW = room - nameW - 8f;
                PcKit.SetFitted(row.Note, v.Note, noteW, 13.5f, 11.5f, RowH);
                row.Note.color = v.NoteBad ? t.DangerText : t.T2;
                UiKit.Place(row.Note.rectTransform, 38f + nameW + 8f, 0f, noteW, RowH);
            }
            else
            {
                UiKit.SetText(row.Note, string.Empty);
            }
            ShowPin(row);
        }

        private void ShowPin(Row row)
        {
            bool pinned = row.Entry != null && (!open || IsPinned(drawnWorld, row.Entry));
            bool show = row.Entry != null && (row.Over || (open && pinned));
            if (row.Pin.gameObject.activeSelf != show)
            {
                row.Pin.gameObject.SetActive(show);
            }
            row.Pin.IconTint = pinned ? PcKit.T.Att : PcKit.T.T2;
            row.Pin.Refresh();
        }

        private void TogglePin(Row row)
        {
            if (row.Entry == null)
            {
                return;
            }
            SetPinned(drawnWorld, row.Entry, !IsPinned(drawnWorld, row.Entry));
            if (open)
            {
                drawnVersion = Version(drawnWorld);
                ShowPin(row);
            }
            else
            {
                Redraw?.Invoke();
            }
        }

        private void Select(PcListEntry entry)
        {
            if (entry == null)
            {
                return;
            }
            if (lastClicked == null || lastClicked.Tag != entry.Tag || lastClicked.Kept != entry.Kept)
            {
                clickIndex = 0;
            }
            lastClicked = entry;
            KSelectable target = Target(drawnWorld, entry, clickIndex);
            if (target != null)
            {
                SelectTool.Instance.SelectAndFocus(target.transform.position, target);
                clickIndex++;
            }
            else
            {
                clickIndex = 0;
            }
        }

        /// <summary>New values in the rows in view; true when the column must be drawn again (what is listed changed).</summary>
        public bool Refresh(int world)
        {
            if (world != drawnWorld || Version(world) != drawnVersion)
            {
                return true;
            }
            Bind();
            return false;
        }

        public void Forget()
        {
            DropFilter();
            scroll = null;
            empty = null;
            rows.Clear();
            items.Clear();
            entries.Clear();
            lastClicked = null;
            drawnWorld = -1;
        }
    }
}
