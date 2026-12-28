using System.Collections.Generic;
using GravitasToolkit.Features.DupeLife.Events;
using GravitasToolkit.Features.DupeLife.Life;
using GravitasToolkit.Features.DupeLife.Social;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.DupeLife.Ui
{
    /// <summary>The Overview page of the colony screen.</summary>
    internal sealed partial class ColonyLifeScreen
    {
        private const int WatchMax = 4;
        private const int LatelyLines = 10;
        private const int LatelyCycles = 6;

        internal Kpi kpiPartners, kpiFriends, kpiRivals, kpiLonely, kpiCohesion, kpiThriving, kpiPerks, kpiParty;
        internal LocText tracksLine;
        private GameObject tracksRow;
        internal readonly DayCell[] days = new DayCell[LifeBoard.CalendarDays];
        internal WatchGroup tensions, lonely, grieving, apart;
        internal LocText calmLabel;
        private GameObject ordersPane;
        internal Pool<OrderRow> orderRows;
        private GameObject latelyPane;
        private Pool<ChronLine> latelyLines;
        internal LocText latelyEmpty;

        private readonly List<MinionIdentity> dupes = new List<MinionIdentity>();
        private string waiting = "";

        private GameObject BuildOverview(Transform parent)
        {
            VerticalLayoutGroup page = UiBits.Column(parent, "Overview", 0f);

            HorizontalLayoutGroup kpis = UiBits.Row(page.transform, "Figures", 8f);
            UiBits.Pad(kpis, 12, 12, 8, 4);
            kpiPartners = new Kpi(kpis.transform, "Partnerships", LifeText.KpiPartnerships, UiBits.Partner);
            kpiFriends = new Kpi(kpis.transform, "Friendships", LifeText.KpiFriendships, UiBits.Friend);
            kpiRivals = new Kpi(kpis.transform, "Rivalries", LifeText.KpiRivalries, UiBits.Rival);
            kpiLonely = new Kpi(kpis.transform, "Lonely", LifeText.KpiLonely, UiBits.Warn);
            kpiCohesion = new Kpi(kpis.transform, "Cohesion", LifeText.KpiCohesion, UiBits.Friend);
            UiBits.Tip(kpiCohesion.Root, () => LifeText.KpiCohesionTooltip);
            kpiThriving = new Kpi(kpis.transform, "Thriving", LifeText.KpiThriving, UiBits.Lilac);
            UiBits.Tip(kpiThriving.Root, ThrivingTooltip);
            kpiPerks = new Kpi(kpis.transform, "Perks", LifeText.KpiPerks, UiBits.DarkGold);
            Outline gold = kpiPerks.Root.AddComponent<Outline>();
            gold.effectColor = UiBits.DarkGold;
            UiBits.Tip(kpiPerks.Root, () => waiting.Length > 0 ? string.Format(LifeText.KpiPerksTooltip, waiting) : (string)LifeText.KpiPerksNoneTooltip);
            UiBits.Click(kpiPerks.Root.GetComponent<Image>(), OpenNextChoice);
            kpiParty = new Kpi(kpis.transform, "Party", LifeText.KpiCyclesToParty, UiBits.DarkText);
            UiBits.Tip(kpiParty.Root, () => LifeText.KpiCyclesToPartyTooltip);

            HorizontalLayoutGroup tracks = UiBits.Row(page.transform, "Tracks", 0f);
            UiBits.Pad(tracks, 12, 12, 0, 8);
            tracksRow = tracks.gameObject;
            tracksLine = UiBits.Label(tracks.transform, "Line", 0.85f, UiBits.Hex(0xc3c7d2));
            UiBits.Tip(tracksLine.gameObject, () => string.Format(LifeText.TracksFollowedTooltip, dupes.Count));
            Rule(page.transform);

            VerticalLayoutGroup cal = UiBits.Column(page.transform, "Calendar", 4f);
            UiBits.Pad(cal, 12, 12, 8, 8);
            SectionHead(cal.transform, "Head", string.Format(LifeText.CalendarTitle, LifeBoard.CalendarDays));
            HorizontalLayoutGroup row = UiBits.Row(cal.transform, "Days", 3f, TextAnchor.UpperLeft);
            row.childForceExpandHeight = true;
            for (int i = 0; i < days.Length; i++)
            {
                days[i] = new DayCell(row.transform, i);
            }
            Rule(page.transform);

            HorizontalLayoutGroup body = UiBits.Row(page.transform, "Body", 0f, TextAnchor.UpperLeft);
            body.childForceExpandHeight = true;

            VerticalLayoutGroup watch = Pane(body.transform, "Watch");
            SectionHead(watch.transform, "Head", LifeText.WatchTitle);
            tensions = new WatchGroup(watch.transform, "Tensions", LifeText.WatchTensions, UiBits.Rival, LifeText.WatchTensionsAct, OpenSchedule);
            lonely = new WatchGroup(watch.transform, "Lonely", LifeText.WatchLonely, UiBits.Warn, LifeText.WatchLonelyAct, null);
            grieving = new WatchGroup(watch.transform, "Grieving", LifeText.WatchGrieving, UiBits.Hex(0xa9aec0), null, null);
            apart = new WatchGroup(watch.transform, "Apart", LifeText.WatchApart, UiBits.Partner, null, null);
            calmLabel = UiBits.Label(watch.transform, "Calm", 0.95f, UiBits.DarkDim);
            UiBits.SetText(calmLabel, LifeText.WatchCalm);

            VerticalLayoutGroup orders = Pane(body.transform, "Orders");
            ordersPane = orders.gameObject;
            SectionHead(orders.transform, "Head", LifeText.OrdersTitle);
            orderRows = new Pool<OrderRow>(orders.transform, (p, i) => new OrderRow(p, i), r => r.Root, 1);

            VerticalLayoutGroup lately = Pane(body.transform, "Lately");
            latelyPane = lately.gameObject;
            HorizontalLayoutGroup lhead = UiBits.Row(lately.transform, "Head", 8f);
            LocText lt = SectionHead(lhead.transform, "Title", LifeText.LatelyTitle);
            UiBits.Size(lt, flexWidth: 1f);
            LocText link = UiBits.Label(lhead.transform, "Link", 0.85f, UiBits.DarkLink);
            UiBits.SetText(link, LifeText.ColonyChronicle);
            UiBits.Click(link, () => ShowPage(Page.Chronicle));
            VerticalLayoutGroup list = UiBits.Column(lately.transform, "Lines", 1f);
            latelyLines = new Pool<ChronLine>(list.transform, (p, i) => new ChronLine(p, i), l => l.Root);
            latelyEmpty = UiBits.Label(lately.transform, "Empty", 0.95f, UiBits.DarkDim);
            UiBits.SetText(latelyEmpty, LifeText.NothingYet);
            return page.gameObject;
        }

        private static void Rule(Transform parent)
        {
            Image rule = UiBits.Box(parent, "Rule", UiBits.DarkLine);
            UiBits.Size(rule, height: 1f, flexWidth: 1f);
        }

        private static VerticalLayoutGroup Pane(Transform parent, string name)
        {
            VerticalLayoutGroup pane = UiBits.Column(parent, name, 3f);
            UiBits.Pad(pane, 12, 12, 8, 10);
            LayoutElement e = UiBits.Size(pane, flexWidth: 1f);
            e.preferredWidth = 0f;
            e.minWidth = 0f;
            return pane;
        }

        private static void OpenSchedule()
        {
            if (ManagementMenu.Instance != null)
            {
                ManagementMenu.Instance.OpenSchedule();
            }
        }

        /// <summary>Opens the perk window for the first Duplicant with a choice waiting.</summary>
        internal static void OpenNextChoice()
        {
            if (!LifeOptions.Fulfilment)
            {
                return;
            }
            foreach (MinionIdentity m in Components.LiveMinionIdentities.Items)
            {
                LifeRecord r = LifeRecord.Of(m);
                if (r != null && r.PendingCount > 0)
                {
                    PerkWindow.Open(m);
                    return;
                }
            }
        }

        private string ThrivingTooltip()
        {
            int thriving = 0, counted = 0;
            foreach (LifeRecord r in LifeRecord.Live)
            {
                if (r != null)
                {
                    counted++;
                    thriving += r.Thriving ? 1 : 0;
                }
            }
            return string.Format(LifeText.KpiThrivingTooltip, thriving, counted);
        }

        private void FillOverview()
        {
            dupes.Clear();
            foreach (MinionIdentity m in Components.LiveMinionIdentities.Items)
            {
                if (m != null)
                {
                    dupes.Add(m);
                }
            }
            bool social = LifeBoard.Social;
            bool fulfilment = LifeOptions.Fulfilment;
            Dictionary<int, MinionIdentity> live = SocialLedger.LiveById();
            LifeBoard.Figures f = LifeBoard.Count(dupes, live);
            waiting = string.Join(", ", f.Waiting.ConvertAll(m => m.GetProperName()));
            kpiPartners.Fill(social, f.Partners.ToString());
            kpiFriends.Fill(social, f.Friends.ToString());
            kpiRivals.Fill(social, f.Rivals.ToString());
            kpiLonely.Fill(LifeOptions.SocialNeed, f.Lonely.ToString());
            int ties = f.Friends + f.Rivals;
            float share = ties > 0 ? f.Friends / (float)ties : 1f;
            kpiCohesion.Fill(social, share >= 0.75f ? LifeText.CohesionGood : share >= 0.5f ? (string)LifeText.CohesionFair : LifeText.CohesionPoor,
                share >= 0.75f ? UiBits.Friend : share >= 0.5f ? UiBits.Warn : UiBits.Rival);
            kpiThriving.Fill(fulfilment, f.Thriving.ToString());
            kpiPerks.Fill(fulfilment, f.Perks.ToString());
            LifePlanner planner = LifeBoard.Planner;
            int toParty = planner != null ? planner.CyclesToParty() : -1;
            kpiParty.Fill(planner != null && LifePlanner.CakeArt, toParty < 0 ? (string)LifeText.KpiNoParty : toParty == 0 ? (string)LifeText.KpiPartyToday : toParty.ToString());
            UiBits.SetActive(tracksRow.transform, fulfilment);
            UiBits.SetText(tracksLine, f.TracksLine());

            FillCalendar(live);
            FillWatch(live);
            List<LifeBoard.Order> orders = LifeBoard.Orders();
            UiBits.SetActive(ordersPane.transform, orders.Count > 0);
            for (int i = 0; i < orders.Count; i++)
            {
                orderRows.Get(i).Fill(orders[i]);
            }
            orderRows.HideFrom(orders.Count);
            UiBits.SetActive(latelyPane.transform, social);
            if (social)
            {
                UiBits.SetActive(latelyEmpty, FillLog(latelyLines, LatelyLines, SocialLedger.Cycle - LatelyCycles) == 0);
            }
        }

        private void FillCalendar(Dictionary<int, MinionIdentity> live)
        {
            List<LifeBoard.DayEvent>[] events = LifeBoard.Calendar(dupes, live);
            for (int i = 0; i < days.Length; i++)
            {
                days[i].Clear();
                days[i].SetDay(SocialLedger.Cycle + i, i == 0, LifeBoard.Planner != null);
                foreach (LifeBoard.DayEvent e in events[i])
                {
                    days[i].Add(e.Text, MarkColour(e.Mark), e.Tip, e.Mark == LifeBoard.Mark.Baking);
                }
                days[i].Done();
            }
        }

        private static Color MarkColour(LifeBoard.Mark mark)
        {
            switch (mark)
            {
                case LifeBoard.Mark.PrintDay: return UiBits.DarkGold;
                case LifeBoard.Mark.Party: return UiBits.Hex(0x7fb4e6);
                case LifeBoard.Mark.Memorial: return UiBits.Hex(0xa9aec0);
                case LifeBoard.Mark.Baking: return Color.clear;
                default: return UiBits.Partner;
            }
        }

        private void FillWatch(Dictionary<int, MinionIdentity> live)
        {
            WatchGroup[] groups = { tensions, lonely, grieving, apart };
            foreach (WatchGroup group in groups)
            {
                group.Begin();
            }
            foreach (LifeBoard.Watched w in LifeBoard.Watch(dupes, live))
            {
                groups[(int)w.Concern].Add(w.A, w.B, w.Names, WatchWhy(w));
            }
            int shown = 0;
            foreach (WatchGroup group in groups)
            {
                shown += group.End();
            }
            UiBits.SetActive(calmLabel, shown == 0);
        }

        private static string WatchWhy(LifeBoard.Watched w)
        {
            switch (w.Concern)
            {
                case LifeBoard.Concern.Tension:
                    return w.Pair.Tie == Tie.Rival ? (string)LifeText.WatchRivals : string.Format(LifeText.WatchFalling, Mathf.RoundToInt(w.Pair.Bond));
                case LifeBoard.Concern.Lonely: return string.Format(LifeText.WatchLow, w.Cycles);
                case LifeBoard.Concern.Grieving: return string.Format(LifeText.WatchLost, w.Lost);
                default: return string.Format(LifeText.WatchApartWhy, w.Cycles);
            }
        }

        /// <summary>A figure: a number (or word) over its name.</summary>
        internal sealed class Kpi
        {
            public readonly GameObject Root;
            public readonly LocText Number;

            public Kpi(Transform parent, string name, string label, Color colour)
            {
                VerticalLayoutGroup col = UiBits.Column(parent, name, 0f);
                UiBits.Pad(col, 10, 10, 4, 5);
                col.gameObject.AddComponent<CanvasRenderer>();
                col.gameObject.AddComponent<Image>().color = UiBits.DarkRow;
                UiBits.Size(col, 84f).preferredWidth = -1f;
                Root = col.gameObject;
                Number = UiBits.Label(col.transform, "Number", 1.35f, colour, bold: true);
                LocText l = UiBits.Label(col.transform, "Label", 0.8f, UiBits.Hex(0xc3c7d2));
                UiBits.SetText(l, label);
            }

            public void Fill(bool on, string value, Color? colour = null)
            {
                UiBits.SetActive(Root.transform, on);
                UiBits.SetText(Number, value);
                if (colour.HasValue)
                {
                    Number.color = colour.Value;
                }
            }
        }

        /// <summary>One cycle of the calendar: its number and its events.</summary>
        internal sealed class DayCell
        {
            public readonly GameObject Root;
            public readonly LocText Number;
            private readonly LocText today;
            private readonly Outline outline;
            private readonly Transform events;
            private readonly LocText add;
            public readonly List<LocText> Events = new List<LocText>();
            private int used;
            private int cycleIndex;
            private bool canPlan;

            public DayCell(Transform parent, int index)
            {
                VerticalLayoutGroup col = UiBits.Column(parent, "Day" + index, 2f);
                UiBits.Pad(col, 5, 5, 3, 5);
                col.gameObject.AddComponent<CanvasRenderer>();
                col.gameObject.AddComponent<Image>().color = UiBits.DarkRow;
                outline = col.gameObject.AddComponent<Outline>();
                outline.effectColor = UiBits.DarkGold;
                LayoutElement e = UiBits.Size(col, flexWidth: 1f);
                e.minWidth = 0f;
                e.preferredWidth = 0f;
                e.minHeight = 74f;
                Root = col.gameObject;
                HorizontalLayoutGroup head = UiBits.Row(col.transform, "Head", 2f);
                Number = UiBits.Label(head.transform, "Number", 0.8f, UiBits.DarkDim, bold: true);
                UiBits.Size(Number, flexWidth: 1f);
                today = UiBits.Label(head.transform, "Today", 0.75f, UiBits.DarkDim, bold: true, align: TextAlignmentOptions.Right);
                UiBits.SetText(today, LifeText.CalendarToday);
                events = UiBits.Column(col.transform, "Events", 2f).transform;
                add = UiBits.Label(col.transform, "Add", 1.15f, UiBits.Hex(0x6b6f80), align: TextAlignmentOptions.Center);
                UiBits.SetText(add, LifeText.CalendarAdd);
                Image back = col.gameObject.GetComponent<Image>();
                UiBits.Click(back, () =>
                {
                    if (canPlan)
                    {
                        PlanWindow.Open(cycleIndex);
                    }
                });
                UiBits.Tip(col.gameObject, () => canPlan ? string.Format(LifeText.CalendarDayTooltip, cycleIndex + 1) : "");
            }

            /// <summary>The day shows <paramref name="cycle"/> (the game's index; the number shown is one more).</summary>
            public void SetDay(int cycle, bool isToday, bool plannable)
            {
                cycleIndex = cycle;
                canPlan = plannable;
                UiBits.SetText(Number, (cycle + 1).ToString());
                UiBits.SetActive(today, isToday);
                outline.enabled = isToday;
                Root.GetComponent<Button>().interactable = plannable;
            }

            public void Clear() => used = 0;

            /// <summary>An event label; <paramref name="hollow"/> draws it dim (a step towards an event, such as baking).</summary>
            public void Add(string text, Color back, string tooltip, bool hollow = false)
            {
                if (used >= Events.Count)
                {
                    HorizontalLayoutGroup box = UiBits.Row(events, "Event" + Events.Count, 0f);
                    UiBits.Pad(box, 4, 4, 1, 1);
                    box.gameObject.AddComponent<CanvasRenderer>();
                    box.gameObject.AddComponent<Image>();
                    LocText label = UiBits.Label(box.transform, "Label", 0.75f, UiBits.Hex(0x1e2128), bold: true, wrap: true);
                    UiBits.Size(label, flexWidth: 1f);
                    UiBits.Tip(box.gameObject, () => "");
                    Events.Add(label);
                }
                LocText l = Events[used++];
                UiBits.SetActive(l.transform.parent, true);
                l.transform.parent.GetComponent<Image>().color = hollow ? UiBits.Hex(0x34404f) : back;
                l.color = hollow ? UiBits.Hex(0xc3c7d2) : UiBits.Hex(0x1e2128);
                l.fontStyle = hollow ? FontStyles.Normal : FontStyles.Bold;
                UiBits.SetText(l, text);
                string tip = tooltip;
                l.transform.parent.GetComponent<ToolTip>().OnToolTip = () => tip;
            }

            public void Done()
            {
                UiBits.HideFrom(events, used);
                UiBits.SetActive(add, canPlan && used == 0);
            }
        }

        /// <summary>A standing order: its name, the choices as a segmented control, and a note on what the choice does.</summary>
        internal sealed class OrderRow
        {
            public readonly GameObject Root;
            public readonly List<LocText> Labels = new List<LocText>();
            private readonly List<Image> boxes = new List<Image>();
            private readonly LocText title;
            private readonly Transform seg;
            private readonly LocText note;
            private LifeBoard.Order order;

            public OrderRow(Transform parent, int index)
            {
                VerticalLayoutGroup col = UiBits.Column(parent, "Order" + index, 2f);
                UiBits.Pad(col, 0, 0, 4, 4);
                Root = col.gameObject;
                HorizontalLayoutGroup row = UiBits.Row(col.transform, "Row", 8f);
                title = UiBits.Label(row.transform, "Name", 0.95f, UiBits.DarkText);
                UiBits.Size(title, flexWidth: 1f);
                seg = UiBits.Row(row.transform, "Seg", 1f).transform;
                note = UiBits.Label(col.transform, "Note", 0.85f, UiBits.DarkDim, wrap: true);
            }

            public void Fill(LifeBoard.Order now)
            {
                order = now;
                UiBits.SetText(title, now.Name);
                while (boxes.Count < now.Choices.Length)
                {
                    int index = boxes.Count;
                    Labels.Add(UiBits.TextButton(seg, now.Choices[index], UiBits.DarkSeg, UiBits.Hex(0xc8ccd6), 0.85f, () =>
                    {
                        order.Choose(index);
                        Instance?.Refresh();
                    }, out Image box));
                    boxes.Add(box);
                }
                for (int i = 0; i < boxes.Count; i++)
                {
                    bool there = i < now.Choices.Length, on = i == now.Chosen;
                    UiBits.SetActive(boxes[i], there);
                    if (there)
                    {
                        UiBits.SetText(Labels[i], now.Choices[i]);
                    }
                    boxes[i].color = on ? UiBits.DarkSegOn : UiBits.DarkSeg;
                    Labels[i].color = on ? Color.white : UiBits.Hex(0xc8ccd6);
                }
                UiBits.SetText(note, now.Note);
            }
        }

        /// <summary>A "keep an eye on" group: its title and count, up to <see cref="WatchMax"/> items, and a hint.</summary>
        internal sealed class WatchGroup
        {
            public readonly GameObject Root;
            private readonly LocText count;
            private readonly Pool<WatchItem> items;
            private int used;
            private int total;

            public int Shown => total;

            public IReadOnlyList<WatchItem> Items => items.Items;

            public WatchGroup(Transform parent, string name, string title, Color colour, string hintText, System.Action hintClick)
            {
                VerticalLayoutGroup col = UiBits.Column(parent, name, 1f);
                UiBits.Pad(col, 0, 0, 2, 6);
                Root = col.gameObject;
                HorizontalLayoutGroup head = UiBits.Row(col.transform, "Head", 4f);
                LocText t = UiBits.Label(head.transform, "Title", 0.8f, colour, bold: true);
                UiBits.SetText(t, title);
                UiBits.Size(t, flexWidth: 1f);
                count = UiBits.Label(head.transform, "Count", 0.8f, UiBits.DarkDim, align: TextAlignmentOptions.Right);
                VerticalLayoutGroup list = UiBits.Column(col.transform, "Items", 0f);
                items = new Pool<WatchItem>(list.transform, (p, i) => new WatchItem(p, i), w => w.Root);
                if (hintText != null)
                {
                    LocText h = UiBits.Label(col.transform, "Hint", 0.85f, UiBits.DarkLink);
                    UiBits.SetText(h, hintText);
                    if (hintClick != null)
                    {
                        UiBits.Click(h, hintClick);
                    }
                }
            }

            public void Begin()
            {
                used = 0;
                total = 0;
            }

            public void Add(MinionIdentity a, MinionIdentity b, string names, string why)
            {
                total++;
                if (used < WatchMax)
                {
                    items.Get(used++).Fill(a, b, names, why);
                }
            }

            public int End()
            {
                items.HideFrom(used);
                UiBits.SetActive(Root.transform, total > 0);
                UiBits.SetText(count, total.ToString());
                return total;
            }
        }

        internal sealed class WatchItem
        {
            public readonly GameObject Root;
            private readonly CrewPortrait first;
            private readonly CrewPortrait second;
            public readonly LocText Names;
            public readonly LocText Why;
            private MinionIdentity a;
            private MinionIdentity b;

            public WatchItem(Transform parent, int index)
            {
                HorizontalLayoutGroup row = UiBits.Row(parent, "Item" + index, 6f);
                UiBits.Pad(row, 0, 0, 2, 2);
                Root = row.gameObject;
                first = Portrait(row.transform, null, 26f, 28f);
                second = Portrait(row.transform, null, 26f, 28f);
                Names = UiBits.Label(row.transform, "Names", 0.95f, UiBits.DarkText);
                Why = UiBits.Label(row.transform, "Why", 0.85f, UiBits.DarkDim, align: TextAlignmentOptions.Right);
                UiBits.Size(Why, flexWidth: 1f);
                Image rule = UiBits.Box(row.transform, "Rule", UiBits.Hex(0x30333f));
                rule.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                rule.rectTransform.anchorMin = Vector2.zero;
                rule.rectTransform.anchorMax = new Vector2(1f, 0f);
                rule.rectTransform.offsetMin = Vector2.zero;
                rule.rectTransform.offsetMax = new Vector2(0f, 1f);
            }

            public void Fill(MinionIdentity a, MinionIdentity b, string names, string why)
            {
                if (this.a != a && first != null)
                {
                    first.SetIdentityObject(a, false);
                    first.ForceRefresh();
                }
                if (b != null && this.b != b && second != null)
                {
                    second.SetIdentityObject(b, false);
                    second.ForceRefresh();
                }
                this.a = a;
                this.b = b;
                if (second != null)
                {
                    UiBits.SetActive(second.transform.parent, b != null);
                }
                UiBits.SetText(Names, names);
                UiBits.SetText(Why, why);
            }
        }
    }
}
