using System.Collections.Generic;
using GravitasToolkit.Features.SteamDeck.Hud;
using OniKit.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The column's Pinned tab: the current asteroid's pinned resources (WorldInventory.pinnedResources, the game's own
    /// pins), by name. Each row: icon, name, amount and unit as the pinned panel formats them, and the average change per
    /// cycle from the game's resource tracker (<see cref="PcColumnData.RatePerCycle"/>): ▲ green, ▼ red, ±0 faint. An
    /// empty stock is red. A click selects the next item of that resource (as the game's pinned row does); hovering a row
    /// shows × to unpin it (a right click unpins too). The rows that fit, then "+n pinned · See all (N) ›", which opens the game's All Resources
    /// window.
    /// </summary>
    internal sealed class PcColumnPinned
    {
        private const float RowPitch = 33f;
        private const float RowsTop = 14f;

        private sealed class Row
        {
            public Tag Tag;
            public LocText Amount;
            public LocText Unit;
            public LocText Rate;
            public GameObject Unpin;
        }

        private readonly List<Row> rows = new List<Row>();
        private readonly List<Tag> order = new List<Tag>();
        private int signature;
        private int clickIndex;
        private Tag lastClicked;

        public static int Count(WorldContainer world) => world != null && world.worldInventory != null ? world.worldInventory.pinnedResources.Count : 0;

        private static int Signature(WorldContainer world)
        {
            int n = world.id;
            if (world.worldInventory != null)
            {
                n = n * 31 + world.worldInventory.pinnedResources.Count;
                foreach (Tag tag in world.worldInventory.pinnedResources)
                {
                    n ^= tag.GetHashCode();
                }
            }
            return n;
        }

        public void Draw(RectTransform content, List<LocText> faint)
        {
            PcTheme t = PcKit.T;
            rows.Clear();
            order.Clear();
            WorldContainer world = ClusterManager.Instance.activeWorld;
            WorldInventory inventory = world != null ? world.worldInventory : null;
            signature = world != null ? Signature(world) : 0;
            float width = content.rect.width > 0f ? content.rect.width : PcColumn.Width;
            float height = content.sizeDelta.y;
            LocText head = PcKit.Label(content, "PerCycle", PcColumnText.PerCycle, 0f, -4f, width - 40f, 16f, 13f, t.T3, true, false, TextAlignmentOptions.Right);
            head.characterSpacing = 8f;
            faint.Add(head);
            PcKit.Tip(head.gameObject, string.Format(PcColumnText.RateTip, PcColumnData.RateCycles));
            if (inventory != null)
            {
                order.AddRange(inventory.pinnedResources);
                order.Sort((a, b) => string.CompareOrdinal(a.ProperNameStripLink(), b.ProperNameStripLink()));
            }
            int fit = Mathf.Max(3, Mathf.FloorToInt((height - RowsTop - 34f) / RowPitch));
            int shown = Mathf.Min(order.Count, fit);
            for (int i = 0; i < shown; i++)
            {
                rows.Add(DrawRow(content, order[i], RowsTop + i * RowPitch, width, faint));
            }
            float footY = RowsTop + shown * RowPitch + 10f;
            if (order.Count == 0)
            {
                LocText none = PcKit.Label(content, "None", PcColumnText.NothingPinned, 18f, RowsTop, width - 36f, 22f, 15f, t.T3);
                faint.Add(none);
                footY = RowsTop + 34f;
            }
            string more = order.Count > shown ? string.Format(PcColumnText.MorePinned, order.Count - shown) : string.Empty;
            int all = AllResourcesScreen.Instance != null ? AllResourcesScreen.Instance.UniqueResourceRowCount() : 0;
            LocText see = PcKit.Label(content, "SeeAll", more + string.Format(PcColumnText.SeeAll, all), 18f, footY, width - 36f, 22f, 15f, t.Att, true);
            see.overflowMode = TextOverflowModes.Overflow;
            see.raycastTarget = true;
            PcButton seeButton = see.gameObject.AddComponent<PcButton>();
            seeButton.Plain = true;
            seeButton.Clicked = () =>
            {
                AllResourcesScreen screen = AllResourcesScreen.Instance;
                if (screen != null)
                {
                    screen.Show(!screen.IsScreenActive());
                }
            };
            Refresh(world);
        }

        private Row DrawRow(RectTransform content, Tag tag, float y, float width, List<LocText> faint)
        {
            PcTheme t = PcKit.T;
            float w = width - 16f;
            RectTransform rt = PcKit.Rect(content, "Pin", 8f, y, w, RowPitch);
            Image back = UiKit.Image(rt, Color.clear, PcShapes.Fill(t.RadiusS, 0f), true);
            Tuple<Sprite, Color> icon = Def.GetUISprite(tag);
            PcKit.Icon(rt, "Icon", icon?.first, 6f, 4.5f, 24f, 24f, icon != null ? icon.second : Color.white);
            string name = tag.ProperNameStripLink();
            LocText nameLabel = PcKit.Label(rt, "Name", string.Empty, 38f, 0f, 138f, RowPitch, 16.5f, t.T1);
            PcKit.SetFitted(nameLabel, name, 138f, 16.5f, 12.5f, RowPitch);
            Row row = new Row { Tag = tag };
            row.Amount = PcKit.Label(rt, "Amount", string.Empty, 176f, 4f, 80f, 25f, 18f, t.T1, true, false, TextAlignmentOptions.Right);
            row.Amount.overflowMode = TextOverflowModes.Overflow;
            row.Unit = PcKit.Label(rt, "Unit", string.Empty, 260f, 7f, 16f, 20f, 14f, t.T3);
            row.Unit.overflowMode = TextOverflowModes.Overflow;
            faint.Add(row.Unit);
            row.Rate = PcKit.Label(rt, "Rate", string.Empty, w - 96f, 7f, 90f, 20f, 13.5f, t.T3, true, false, TextAlignmentOptions.Right);
            row.Rate.overflowMode = TextOverflowModes.Overflow;
            // × to unpin, shown while the row is under the mouse (in place of the rate).
            PcButton unpin = PcKit.Button(rt, "Unpin", w - 28f, 5.5f, 22f, 22f, PcGlyphs.Cross, 14f, null, PcColumnText.Unpin, () => Unpin(tag));
            // A fixed red plate: taken out of the button's hover colouring.
            unpin.Back.color = PcTheme.A(t.Danger, 0.85f);
            unpin.Back = null;
            unpin.IconTint = t.T0;
            unpin.Refresh();
            row.Unpin = unpin.gameObject;
            row.Unpin.SetActive(false);
            PcButton press = rt.gameObject.AddComponent<PcButton>();
            press.Back = back;
            press.Plain = true;
            press.Clicked = () => Select(tag);
            press.RightClicked = () => Unpin(tag);
            press.Refresh();
            PcHover hover = rt.gameObject.AddComponent<PcHover>();
            LocText rate = row.Rate;
            GameObject x = row.Unpin;
            hover.Changed = over =>
            {
                x.SetActive(over);
                rate.gameObject.SetActive(!over);
            };
            return row;
        }

        /// <summary>Values only; true when the set of pins changed (the tab is drawn again).</summary>
        public bool Refresh(WorldContainer world)
        {
            if (world == null)
            {
                return false;
            }
            if (Signature(world) != signature)
            {
                return true;
            }
            PcTheme t = PcKit.T;
            WorldInventory inventory = world.worldInventory;
            foreach (Row row in rows)
            {
                float amount = inventory != null ? inventory.GetAmount(row.Tag, false) : 0f;
                DeckColumn.Amount(row.Tag, Assets.TryGetPrefab(row.Tag), amount, out string number, out string unit);
                UiKit.SetText(row.Amount, number);
                UiKit.SetText(row.Unit, unit);
                row.Amount.color = amount > 0f ? t.T1 : t.Danger;
                bool known = PcColumnData.RatePerCycle(world.id, row.Tag, out float rate);
                if (known && Mathf.Abs(rate) >= 0.005f)
                {
                    DeckColumn.Amount(row.Tag, Assets.TryGetPrefab(row.Tag), Mathf.Abs(rate), out string rn, out string ru);
                    string text = (rate > 0f ? "▲ +" : "▼ −") + rn + (string.IsNullOrEmpty(ru) ? string.Empty : " " + ru);
                    UiKit.SetText(row.Rate, text);
                    row.Rate.color = rate > 0f ? t.Good : t.Bad;
                }
                else
                {
                    // The game's trackers start empty at each load: "—" until a cycle of history exists.
                    UiKit.SetText(row.Rate, known ? PcColumnText.Flat : PcColumnText.NoRate);
                    row.Rate.color = t.T3;
                }
            }
            return false;
        }

        private void Select(Tag tag)
        {
            WorldContainer world = ClusterManager.Instance.activeWorld;
            List<Pickupable> list = world != null && world.worldInventory != null ? world.worldInventory.CreatePickupablesList(tag) : null;
            if (tag != lastClicked)
            {
                clickIndex = 0;
                lastClicked = tag;
            }
            // As PinnedResourcesPanel's row: the next item each click.
            if (list != null && list.Count > 0)
            {
                Pickupable item = list[clickIndex % list.Count];
                SelectTool.Instance.SelectAndFocus(item.transform.position, item.GetComponent<KSelectable>());
                clickIndex++;
            }
            else
            {
                clickIndex = 0;
            }
        }

        private void Unpin(Tag tag)
        {
            WorldContainer world = ClusterManager.Instance.activeWorld;
            if (world != null && world.worldInventory != null)
            {
                world.worldInventory.pinnedResources.Remove(tag);
            }
        }

        public void Forget()
        {
            rows.Clear();
            order.Clear();
            signature = 0;
        }
    }
}
