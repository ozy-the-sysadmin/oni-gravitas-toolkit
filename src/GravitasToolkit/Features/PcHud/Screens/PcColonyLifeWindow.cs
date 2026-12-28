using System;
using System.Collections.Generic;
using System.Linq;
using GravitasToolkit.Features.DupeLife;
using GravitasToolkit.Features.DupeLife.Events;
using GravitasToolkit.Features.DupeLife.Life;
using GravitasToolkit.Features.DupeLife.Social;
using GravitasToolkit.Features.DupeLife.Ui;
using OniKit.Ui;
using STRINGS;
using TMPro;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Colony life (<see cref="DupeLifeFeature"/>). Overview: who needs the player at the left, the coming cycles and the
    /// latest news at the right; a click on a cycle plans an event in the place of the news, and another click on the
    /// calendar moves it. Chronicle: every line. Relationships: everyone's ties, or one Duplicant's. What is shown and
    /// changed is Dupe Life's (<see cref="LifeBoard"/>, <see cref="EventPlan"/>).
    /// </summary>
    internal sealed class PcColonyLifeWindow : PcWindow
    {
        private const int LatelyLines = 14;
        private const int LatelyCycles = 14;

        private enum Page
        {
            Overview,
            Chronicle,
            Relationships,
        }

        private Page page;
        /// <summary>The lines of the chronicle: 0 everything, 1 ties, 2 events.</summary>
        private int filter;
        private EventPlan plan;
        private MinionIdentity shown;
        private string query = string.Empty;
        private TMP_InputField field;
        private RectTransform rail;
        private bool small;
        private List<MinionIdentity> dupes = new List<MinionIdentity>();
        private Dictionary<int, MinionIdentity> live = new Dictionary<int, MinionIdentity>();

        public override KScreen GameScreen => ColonyLifeScreen.Instance;

        protected override string Title => LifeText.ColonyLife;

        protected override float Width => 1560f;

        protected override float MaxHeight => 900f;

        private float LineHeight => small ? 35f : 40f;

        private float RowHeight => small ? 48f : 54f;

        protected override void Opened()
        {
            page = Page.Overview;
            plan = null;
            shown = null;
            query = string.Empty;
            Busy = false;
        }

        public override void Forget()
        {
            base.Forget();
            Opened();
            field = null;
            rail = null;
            dupes.Clear();
            live.Clear();
        }

        protected override bool Back()
        {
            if (plan != null)
            {
                plan = null;
                return true;
            }
            if (shown != null)
            {
                shown = null;
                return true;
            }
            return false;
        }

        internal override bool Find()
        {
            if (page != Page.Relationships)
            {
                Go(Page.Relationships);
            }
            UiKit.Focus(field, true);
            return true;
        }

        private void Go(Page to, MinionIdentity who = null) => Show(() =>
        {
            page = to;
            shown = who;
            plan = null;
        });

        protected override int State()
        {
            int n = SocialLedger.Cycle * 31 + PairData.TieVersion;
            void Add(int more) => n = n * 31 + more;
            foreach (MinionIdentity who in Components.LiveMinionIdentities.Items)
            {
                LifeRecord record = who != null ? LifeRecord.Of(who) : null;
                Add(who != null ? who.GetInstanceID() : 0);
                if (record != null)
                {
                    Add(record.PendingCount * 4 + (record.IsLonely ? 2 : 0) + (record.Thriving ? 1 : 0) + record.LowDays * 1000);
                }
            }
            if (LifeBoard.Social)
            {
                IReadOnlyList<LogEntry> log = SocialLedger.Instance.Log;
                Add(log.Count > 0 ? System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(log[log.Count - 1]) : 0);
                if (page == Page.Relationships)
                {
                    foreach (PairData pair in SocialLedger.Instance.Pairs)
                    {
                        Add(pair.Tie != Tie.None ? Mathf.RoundToInt(pair.Bond) : 0);
                    }
                }
            }
            foreach (PlannedEvent p in LifeBoard.Planner != null ? LifeBoard.Planner.Plans : Array.Empty<PlannedEvent>())
            {
                Add(p.Id * 100 + p.Cycle + (p.Running ? 7 : 0) + p.Waited * 13);
            }
            LifeBoard.Orders().ForEach(order => Add(order.Chosen));
            return n;
        }

        /// <summary>The standing orders can be taken back; "Choose for me" cannot, the perks are taken.</summary>
        protected override Func<System.Action> Before()
        {
            List<LifeBoard.Order> before = LifeBoard.Orders();
            return () =>
            {
                List<LifeBoard.Order> after = LifeBoard.Orders();
                int at = before.FindIndex(order => !order.Lasting && after.Find(one => one.Name == order.Name)?.Chosen != order.Chosen);
                return at < 0 ? (System.Action)null : () => before[at].Choose(before[at].Chosen);
            };
        }

        // ---- The title bar ----

        protected override void DrawHead(RectTransform head, float left, float right)
        {
            small = PcLayout.Tight;
            live = SocialLedger.LiveById();
            dupes = Components.LiveMinionIdentities.Items.Where(who => who != null).OrderBy(who => who.GetProperName(), StringComparer.CurrentCulture).ToList();
            float x = left + SegmentsAt(head, left, 19f, new string[] { LifeText.ColonyOverview, LifeText.ColonyChronicle, LifeText.ColonyRelationships }, (int)page, i => Go((Page)i)) + 16f;
            switch (page)
            {
                case Page.Overview:
                    DrawFigures(head, x, right);
                    break;
                case Page.Chronicle:
                    SegmentsAt(head, x, 19f, new string[] { PcScreensText.Everything, PcScreensText.Ties, PcScreensText.Events }, filter, i => Show(() => filter = i));
                    break;
                default:
                    DrawSearch(head, right - 220f, 18f, 220f);
                    break;
            }
        }

        private void DrawFigures(RectTransform head, float x, float right)
        {
            LifeBoard.Figures f = LifeBoard.Count(dupes, live);
            if (LifeBoard.Social)
            {
                x = Figure(head, x, right, f.Partners, small ? PcScreensText.FigurePartners : PcScreensText.FigurePartnerships, null, () => Go(Page.Relationships));
                x = Figure(head, x, right, f.Friends, small ? PcScreensText.FigureFriends : PcScreensText.FigureFriendships, null, () => Go(Page.Relationships));
                x = Figure(head, x, right, f.Rivals, small ? PcScreensText.FigureRivals : PcScreensText.FigureRivalries, null, () => Go(Page.Relationships));
            }
            if (LifeOptions.Fulfilment)
            {
                Figure(head, x, right, f.Thriving, string.Format(PcScreensText.FigureThriving, dupes.Count),
                    string.Format(LifeText.KpiThrivingTooltip, f.Thriving, dupes.Count) + "\n" + f.TracksLine(), null);
            }
        }

        /// <summary>A number and what it counts; left out when the title bar has no room for it.</summary>
        private static float Figure(RectTransform head, float x, float right, int number, string name, string tip, System.Action click)
        {
            const float pad = 11f;
            float numberW = UiText.Width(number.ToString(), UiText.Body(17, T.T0, true)) + 3f, nameW = UiText.Width(name, UiText.Body(16, T.T2)) + 3f;
            float w = 2f * pad + numberW + 6f + nameW;
            if (x + w > right)
            {
                return x;
            }
            RectTransform rt = PcKit.Rect(head, "Figure " + name, x, 20f, w, 36f);
            if (click != null)
            {
                Clickable(rt, Color.clear, PcTheme.A(T.Ink, 0.12f), 9f, click);
            }
            else
            {
                UiKit.Image(rt, Color.clear, null, true);
            }
            PcKit.Label(rt, "Number", number.ToString(), pad, 0f, numberW, 36f, 17f, T.T0, true).overflowMode = TextOverflowModes.Overflow;
            PcKit.Label(rt, "Name", name, pad + numberW + 6f, 0f, nameW, 36f, 15.5f, T.T2).overflowMode = TextOverflowModes.Overflow;
            PcKit.Tip(rt.gameObject, tip);
            return x + w + 4f;
        }

        private void DrawSearch(RectTransform head, float x, float y, float w)
        {
            // A field on a title band is a piece of the page.
            using PcTheme.Scope onPage = PcTheme.On(PcSurface.Page);
            RectTransform box = PcKit.Rect(head, "Search", x, y, w, 40f);
            UiKit.Image(box, T.FieldBack(0.32f), PcShapes.Fill(T.RadiusS, 0f), true);
            UnityEngine.UI.Image edge = UiKit.Image(UiKit.Fill(box, "Edge"), T.EdgeOf(T.Line2), PcShapes.Outline(T.RadiusS, 0f, 1.5f));
            TMP_InputField made = field = PcPage.Field(box, query, PcScreensText.FindDuplicant, 40, 12f, w - 20f, 40f, TextAlignmentOptions.Left);
            made.onSelect.Listen(_ =>
            {
                // Drawn again, the field would lose the keyboard.
                Busy = true;
                edge.color = T.Focus;
            });
            made.onEndEdit.Listen(_ =>
            {
                Busy = false;
                edge.color = T.EdgeOf(T.Line2);
            });
            made.onValueChanged.Listen(text =>
            {
                query = text;
                DrawPeople();
            });
            made.onSubmit.Listen(_ =>
            {
                MinionIdentity first = query.Trim().Length > 0 ? Found().FirstOrDefault() : null;
                if (first != null)
                {
                    Go(Page.Relationships, first);
                }
            });
            PcKit.Clear(made);
        }

        // ---- Pages ----

        protected override void DrawBody(RectTransform body, float w, float h)
        {
            if (plan != null && (plan.Cycle < SocialLedger.Cycle || LifeBoard.Planner == null))
            {
                plan = null;
            }
            if (page == Page.Chronicle)
            {
                DrawLog(body, "Chronicle", 0f, 0f, w, h, LifeBoard.Social
                    ? LifeBoard.Log(int.MinValue).Where(line => filter == 0 || LifeBoard.IsTie(line.Kind) == (filter == 1)).ToList() : new List<LogEntry>());
                return;
            }
            float left = page == Page.Overview ? small ? 340f : 430f : small ? 270f : 320f, gap = small ? 20f : 30f;
            PcKit.Rule(body, "Border", left, 0f, 1f, h);
            RectTransform side = PcKit.Rect(body, "Side", 0f, 0f, left - RailGap, h);
            RectTransform right = PcKit.Rect(body, "Page", left + gap, 0f, w - left - gap, h);
            if (page == Page.Overview)
            {
                DrawNeeds(side, left - RailGap, h);
                DrawDays(right, w - left - gap, h);
            }
            else
            {
                rail = side;
                DrawPeople();
                DrawTies(right, w - left - gap, h);
            }
        }

        // ---- Overview: who needs the player ----

        private void DrawNeeds(RectTransform side, float w, float h)
        {
            UiScroll list = Scroll(side, "Needs", 0f, 0f, w, h);
            float inner = w - UiScroll.BarWidth - 4f, y = 0f;
            List<MinionIdentity> waiting = LifeBoard.Count(dupes, live).Waiting;
            if (waiting.Count > 0)
            {
                Caption(list.Content, LifeText.KpiPerks, 0f, y + 6f, inner);
                y += 36f;
                foreach (MinionIdentity who in waiting)
                {
                    LifeRecord record = LifeRecord.Of(who);
                    RectTransform row = Row(list.Content, who, null, who.GetProperName(), LifeTracks.Name(record.PendingTrack) + " " + record.PendingMilestone, T.T2, y, inner, 110f, null, null);
                    TextButton(row, LifeText.ChooseButton, null, inner - 8f, (RowHeight - 36f) / 2f, true, null, out PcButton choose);
                    Main(choose, true);
                    PopupButton(choose, "perk" + who.GetInstanceID());
                    y += RowHeight;
                }
                y += 16f;
            }
            Caption(list.Content, LifeText.WatchTitle, 0f, y + 6f, inner);
            y += 36f;
            List<LifeBoard.Watched> watched = LifeBoard.Watch(dupes, live);
            if (watched.Count == 0)
            {
                PcKit.Label(list.Content, "Calm", LifeText.WatchCalm, 8f, y, inner - 8f, 30f, 16f, T.T2);
                y += 30f;
            }
            for (int i = 0; i < watched.Count; i++)
            {
                LifeBoard.Watched one = watched[i];
                string names = one.B != null ? string.Format(PcScreensText.Pair, one.A.GetProperName(), one.B.GetProperName()) : one.A.GetProperName();
                bool pressing = one.Concern == LifeBoard.Concern.Lonely || one.Concern == LifeBoard.Concern.Tension && one.Pair.Tie == Tie.Rival;
                string tip = one.Pair != null ? LifeLook.PairTooltip(one.Pair, one.A, one.B, live) : one.Concern == LifeBoard.Concern.Lonely ? (string)LifeText.WatchLonelyAct : null;
                Row(list.Content, one.A, one.B, names, Why(one), pressing ? T.Att : T.T2, y, inner, 0f, LifeBoard.Social ? () => Go(Page.Relationships, one.A) : (System.Action)null, tip);
                y += RowHeight;
                if (one.Concern == LifeBoard.Concern.Tension && (i == watched.Count - 1 || watched[i + 1].Concern != LifeBoard.Concern.Tension))
                {
                    float linkW = Mathf.Min(inner, UiText.Width(LifeText.WatchTensionsAct, UiText.Body(15, T.T1, true)) + 40f);
                    RectTransform link = PcKit.Rect(list.Content, "Schedule", 0f, y, linkW, 34f);
                    Clickable(link, Color.clear, PcTheme.A(T.Ink, 0.1f), 8f, () => ManagementMenu.Instance.OpenSchedule());
                    PcKit.SetLines(PcKit.Label(link, "Text", string.Empty, 8f, 0f, linkW - 32f, 34f, 15f, T.T1, true), LifeText.WatchTensionsAct);
                    PcKit.Icon(link, "Arrow", PcGlyphs.Right, linkW - 22f, 11f, 12f, 12f, T.T2);
                    y += 38f;
                }
            }
            list.ContentHeight = y;
            Restore("Needs");
        }

        private static string Why(LifeBoard.Watched one)
        {
            switch (one.Concern)
            {
                case LifeBoard.Concern.Tension:
                    if (one.Pair.Tie != Tie.Rival)
                    {
                        return PcScreensText.GettingWorse;
                    }
                    int since = LifeLook.TieSince(one.Pair, one.A.GetProperName(), one.B.GetProperName());
                    return since == 0 ? (string)PcScreensText.RivalsNow : since == SocialLedger.Cycle + 1 ? (string)PcScreensText.RivalsToday : string.Format(PcScreensText.RivalsSince, since);
                case LifeBoard.Concern.Lonely: return string.Format(PcScreensText.LonelyFor, one.Cycles);
                case LifeBoard.Concern.Grieving: return string.Format(PcScreensText.GrievingFor, one.Lost);
                default: return string.Format(PcScreensText.ApartFor, one.Cycles);
            }
        }

        /// <summary>One or two faces, their names and a line under them.</summary>
        private RectTransform Row(Transform parent, MinionIdentity a, MinionIdentity b, string names, string line, Color colour, float y, float w, float keep, System.Action click, string tip)
        {
            RectTransform row = PcKit.Rect(parent, "Row " + names, 0f, y, w, RowHeight);
            if (click != null)
            {
                Clickable(row, Color.clear, PcTheme.A(T.Ink, 0.06f), 10f, click);
            }
            else if (tip != null)
            {
                UiKit.Image(row, Color.clear, null, true);
            }
            PcKit.Tip(row.gameObject, tip);
            float x = Faces(row, a, b, 8f, 36f, RowHeight) + 11f, textW = w - x - keep - 6f, top = (RowHeight - 41f) / 2f;
            bool one = string.IsNullOrEmpty(line);
            PcKit.SetLines(PcKit.Label(row, "Names", string.Empty, x, one ? 0f : top, textW, one ? RowHeight : 22f, small ? 15.5f : 16.5f, T.T0, true), names, tip == null);
            if (!one)
            {
                PcKit.SetLines(PcKit.Label(row, "Line", string.Empty, x, top + 21f, textW, 20f, small ? 14f : 14.5f, colour), line, tip == null);
            }
            return row;
        }

        /// <summary>Draws the faces there are, the second a little over the first; returns where they end.</summary>
        private static float Faces(Transform parent, MinionIdentity a, MinionIdentity b, float x, float size, float h)
        {
            foreach (MinionIdentity who in new[] { a, b })
            {
                if (who != null)
                {
                    x = who == b && a != null ? x - size * 0.25f : x;
                    PcKit.Icon(parent, "Face", PcPlaces.Face(who), x, (h - size) / 2f, size, size);
                    x += size;
                }
            }
            return x;
        }

        private static void Main(PcButton button, bool can)
        {
            button.RestColour = can ? T.Main : PcTheme.A(T.Ink, 0.06f);
            button.HoverColour = can ? Color.Lerp(T.Main, Color.white, 0.14f) : PcTheme.A(T.Ink, 0.06f);
            button.Refresh();
            button.transform.Find("Text").GetComponent<LocText>().color = can ? T.MainText : T.T3;
        }

        // ---- Overview: the coming cycles ----

        private void DrawDays(RectTransform right, float w, float h)
        {
            const float gap = 8f;
            float ordersW = 0f;
            if (LifeBoard.Orders().Count > 0)
            {
                ordersW = 8f + TextButton(right, PcScreensText.StandingOrders, null, w, -4f, true, null, out PcButton orders);
                PopupButton(orders, "orders");
            }
            Caption(right, string.Format(LifeText.CalendarTitle, LifeBoard.CalendarDays), 0f, 6f, w - ordersW);
            float cell = (w - 6f * gap) / 7f, cellH = small ? 84f : 104f, y = 38f;
            List<LifeBoard.DayEvent>[] days = LifeBoard.Calendar(dupes, live);
            for (int i = 0; i < days.Length; i++)
            {
                DrawDay(right, i, days[i], i % 7 * (cell + gap), y + i / 7 * (cellH + gap), cell, cellH);
            }
            y += 2f * cellH + gap + 22f;
            if (plan != null)
            {
                DrawPlan(right, y, w, h - y);
            }
            else if (LifeBoard.Social)
            {
                Caption(right, LifeText.LatelyTitle, 0f, y, w);
                DrawLog(right, "Lately", 0f, y + 26f, w, h - y - 26f, LifeBoard.Log(SocialLedger.Cycle - LatelyCycles).Take(LatelyLines).ToList());
            }
        }

        private void DrawDay(Transform parent, int index, List<LifeBoard.DayEvent> events, float x, float y, float w, float h)
        {
            const float top = 30f;
            int cycle = SocialLedger.Cycle + index;
            bool can = LifeBoard.Planner != null, picked = plan != null && plan.Cycle == cycle;
            RectTransform rt = PcKit.Rect(parent, "Cycle " + (cycle + 1), x, y, w, h);
            PcButton button = Clickable(rt, PcTheme.A(T.Ink, 0.05f), PcTheme.A(T.Ink, can ? 0.11f : 0.05f), 10f, can ? () => PickDay(cycle) : (System.Action)null);
            if (picked)
            {
                Chosen(rt, button, 10f);
            }
            else if (index == 0)
            {
                UiKit.Image(UiKit.Fill(rt, "Today"), T.T2, PcShapes.Outline(10f, 0f, 1.5f));
            }
            PcKit.Label(rt, "Number", (cycle + 1).ToString(), 10f, 6f, w - 20f, 20f, 15f, T.T2, true);
            if (index == 0)
            {
                PcKit.Label(rt, "Now", LifeText.CalendarToday, 10f, 6f, w - 20f, 20f, 13.5f, T.T1, true, false, TextAlignmentOptions.Right);
            }
            else if (can)
            {
                LocText plus = PcKit.Label(rt, "Plus", LifeText.CalendarAdd, 10f, 4f, w - 20f, 24f, 20f, T.T1, true, false, TextAlignmentOptions.Right);
                plus.gameObject.SetActive(false);
                button.Hovered = over => plus.gameObject.SetActive(over);
            }
            int rows = Mathf.Min(events.Count, 2);
            float rowH = rows > 0 ? (h - top - 5f) / rows : 0f;
            for (int i = 0; i < rows; i++)
            {
                RectTransform line = PcKit.Rect(rt, "Event", 7f, top + i * rowH, w - 12f, rowH);
                if (i == 1 && events.Count > 2)
                {
                    PcKit.Label(line, "More", string.Format(PcScreensText.More, events.Count - 1), 4f, 0f, w - 20f, rowH, 14.5f, T.T1, true);
                }
                else
                {
                    DrawEvent(line, events[i], w - 12f, rowH);
                }
            }
            List<string> tips = events.Select(e => "<b>" + e.Text + "</b>\n" + e.Tip).ToList();
            if (can && (plan == null || !picked) && events.All(e => !Own(e)))
            {
                tips.Add(string.Format(LifeText.CalendarDayTooltip, cycle + 1));
            }
            PcKit.Tip(rt.gameObject, tips.Count > 0 ? string.Join("\n\n", tips) : null);
        }

        private static bool Own(LifeBoard.DayEvent e) => e.Mark != LifeBoard.Mark.Baking && e.Plan != null && !e.Plan.Standing && e.Plan.Kind != EventKind.Memorial;

        private void DrawEvent(Transform line, LifeBoard.DayEvent e, float w, float h)
        {
            float size = Mathf.Min(27f, h - 1f), x = 0f;
            bool baking = e.Mark == LifeBoard.Mark.Baking;
            if (e.Mark == LifeBoard.Mark.Party && e.A == null)
            {
                Sprite cake = CakeIcon(CakeVariants.Pick(e.Plan.Cake, ClusterManager.Instance.activeWorldId));
                if (cake != null)
                {
                    PcKit.Icon(line, "Cake", cake, 0f, (h - size) / 2f, size, size);
                    x = size;
                }
            }
            else
            {
                x = Faces(line, e.A, e.B, 0f, size, h);
            }
            string text = e.Mark == LifeBoard.Mark.Anniversary ? string.Format(PcScreensText.Together, e.Age)
                : e.Mark == LifeBoard.Mark.Dinner ? (string)LifeText.PlanDinner : baking && e.A != null ? (string)PcScreensText.BakesCake : e.Text;
            x += x > 0f ? 6f : 4f;
            LocText label = PcKit.Label(line, "Text", string.Empty, x, 0f, w - x, h, small ? 13.5f : 14.5f, baking ? T.T2 : T.T0, !baking);
            label.lineSpacing = -14f;
            PcKit.SetFitted(label, text, w - x, label.fontSize, label.fontSize, h, false);
        }

        private static Sprite CakeIcon(CakeVariant cake)
        {
            KAnimFile art = LifePlanner.CakeArt ? cake.AnimFile : null;
            return art != null ? Def.GetUISpriteFromMultiObjectAnim(art) : null;
        }

        // ---- Planning ----

        /// <summary>Plans an event on a cycle; with a new one being planned, moves it there. The player's own event there opens.</summary>
        private void PickDay(int cycle) => Show(() =>
        {
            if (plan != null && plan.Editing == null && EventPlan.OwnOn(cycle) == null)
            {
                plan.Cycle = cycle;
            }
            else
            {
                plan = EventPlan.On(cycle);
            }
        });

        private void DrawPlan(RectTransform right, float y, float w, float h)
        {
            plan.ReadRooms();
            Caption(right, string.Format(plan.Editing != null ? PcScreensText.PlannedOn : PcScreensText.PlanOn, plan.Cycle + 1), 0f, y, w);
            UiScroll form = Scroll(right, "Plan", 0f, y + 26f, w, h - 26f);
            Transform on = form.Content;
            float inner = w - UiScroll.BarWidth - 4f, row = small ? 44f : 50f, at = 0f;
            const float x = 124f;
            void Name(string text) => PcKit.SetLines(PcKit.Label(on, "Name " + text, string.Empty, 0f, at, x - 10f, row, 16f, T.T2, true), text);

            Name(LifeText.PlanWhat);
            List<EventKind> kinds = EventPlan.Kinds.Where(kind => kind == EventKind.Dinner || LifePlanner.CakeArt).ToList();
            SegmentsAt(on, x, at + (row - 38f) / 2f, kinds.Select(NameOf).ToList(), kinds.IndexOf(plan.Kind), i => Show(() => plan.Kind = kinds[i]));
            at += row;

            Name(LifeText.PlanWho);
            if (plan.Kind == EventKind.Party)
            {
                PcKit.Label(on, "Everyone", string.Format(LifeText.PlanWhoEveryone, plan.OnWorld()), x, at, inner - x, row, 15.5f, T.T2);
            }
            else
            {
                float next = Drop(on, x, at, row, Face(plan.Who), plan.Who != null ? plan.Who.GetProperName() : "", "who") + 8f;
                if (plan.Kind == EventKind.Dinner)
                {
                    Drop(on, next, at, row, Face(plan.Other), plan.Other != null ? plan.Other.GetProperName() : "", "other");
                }
                else
                {
                    PcKit.Label(on, "Friends", string.Format(PcScreensText.AndFriends, plan.Friends()), next + 4f, at, inner - next, row, 15.5f, T.T2);
                }
            }
            at += row;

            if (plan.NeedsCake)
            {
                Name(LifeText.PlanWhere);
                if (plan.Room != null)
                {
                    Drop(on, x, at, row, null, RoomName(plan.Room), "room");
                }
                else
                {
                    PcKit.Label(on, "NoRoom", LifeText.PlanNoRoom, x, at, inner - x, row, 15.5f, T.Att, true);
                }
                at += row;
                Name(LifeText.PlanCake);
                CakeVariant cake = plan.Cake;
                float next = Drop(on, x, at, row, CakeIcon(cake), plan.CakeIndex == 0 ? (string)LifeText.CakeAny : cake.Name(), "cake") + 8f;
                next = Drop(on, next, at, row, Face(plan.Baker), plan.Baker != null ? string.Format(PcScreensText.Bakes, plan.Baker.GetProperName()) : (string)PcScreensText.AnyCook, "baker") + 12f;
                PcKit.SetLines(PcKit.Label(on, "Needs", string.Empty, next, at, inner - next, row, 14.5f, Short(cake) ? T.Att : T.T2), Ingredients(cake));
                at += row;
            }

            LocText effect = PcKit.Label(on, "Effect", string.Empty, 0f, at + 8f, Mathf.Min(inner, 780f), 24f, 15.5f, T.T2);
            PcKit.SetFitted(effect, plan.Effect(LifeText.PlanCompany), Mathf.Min(inner, 780f), 15.5f, 15.5f, 0f, false);
            at += 44f;
            if (!plan.NeedsCake && plan.Problem != null)
            {
                PcKit.Label(on, "Problem", plan.Problem, 0f, at, inner, 24f, 15.5f, T.Att, true);
                at += 30f;
            }
            float button = TextButton(on, plan.Editing != null ? LifeText.PlanSave : LifeText.PlanOk, null, 0f, at, false, Confirm, out PcButton ok) + 10f;
            Main(ok, plan.CanPlan);
            button += TextButton(on, LifeText.PlanCancel, null, button, at, false, () => Show(() => plan = null), out _) + 10f;
            if (plan.Editing != null)
            {
                TextButton(on, LifeText.PlanCallOff, null, Mathf.Max(button + 40f, 460f), at, false, () => Show(() =>
                {
                    plan.CallOff();
                    plan = null;
                }), out _);
            }
            form.ContentHeight = at + 40f;
            Restore("Plan");
        }

        private void Confirm()
        {
            bool done = plan.Confirm();
            Show(() => plan = done ? null : plan);
        }

        private static string NameOf(EventKind kind) => kind == EventKind.Party ? LifeText.PlanParty : kind == EventKind.Dinner ? LifeText.PlanDinner : LifeText.PlanCelebration;

        private static Sprite Face(MinionIdentity who) => who != null ? PcPlaces.Face(who) : null;

        private static string RoomName(Room room)
        {
            WorldContainer world = ClusterManager.Instance.GetWorld(Grid.WorldIdx[LifePlanner.CellIn(room)]);
            return world != null ? string.Format(PcScreensText.Pair, room.GetProperName(), world.GetProperName()) : room.GetProperName();
        }

        private bool Short(CakeVariant cake) => cake.Stored(plan.World) < cake.Units;

        private string Ingredients(CakeVariant cake) => string.Format(PcScreensText.CakeNeeds, cake.Units, cake.IngredientName, Mathf.FloorToInt(cake.Stored(plan.World)));

        /// <summary>A choice that opens its list under it; returns where it ends.</summary>
        private float Drop(Transform parent, float x, float y, float row, Sprite icon, string text, string key)
        {
            float h = small ? 36f : 40f, at = icon != null ? 48f : 12f;
            float w = Mathf.Clamp(at + UiText.Width(text, UiText.Body(16, T.T0, true)) + 44f, 200f, 420f);
            RectTransform rt = PcKit.Rect(parent, "Choose " + key, x, y + (row - h) / 2f, w, h);
            PopupButton(Clickable(rt, PcTheme.A(T.Ink, 0.08f), PcTheme.A(T.Ink, 0.16f), 9f, null), key);
            if (icon != null)
            {
                PcKit.Icon(rt, "Icon", icon, 10f, (h - 30f) / 2f, 30f, 30f);
            }
            PcKit.SetLines(PcKit.Label(rt, "Text", string.Empty, at, 0f, w - at - 34f, h, 16f, T.T0, true), text);
            PcKit.Icon(rt, "Chevron", PcGlyphs.Chevron, w - 26f, (h - 14f) / 2f, 14f, 14f, T.T2);
            return x + w;
        }

        // ---- Pop-ups ----

        private sealed class Choice
        {
            public Sprite Icon;
            public string Name, Detail;
            public bool Warn, On;
            public System.Action Take;
        }

        protected override Vector2 DrawPopup(string key, RectTransform panel)
        {
            if (key == "orders")
            {
                return DrawOrders(panel);
            }
            if (key.StartsWith("perk", StringComparison.Ordinal))
            {
                int id = int.Parse(key.Substring(4));
                return DrawPerks(panel, dupes.Find(who => who.GetInstanceID() == id));
            }
            switch (key)
            {
                case "who":
                    return DrawChoices(panel, plan.Dupes.Select((who, i) => Person(who, null, i == plan.WhoIndex, () => plan.WhoIndex = i)).ToList(), 3, 215f);
                case "other":
                    return DrawChoices(panel, plan.Dupes.Select((who, i) => Person(who, null, i == plan.OtherIndex, () => plan.OtherIndex = i)).ToList(), 3, 215f);
                case "room":
                    return DrawChoices(panel, plan.Rooms.Select((room, i) => new Choice { Name = RoomName(room), Detail = EventPlan.BuildingsOf(room), On = i == plan.RoomIndex, Take = () => plan.RoomIndex = i }).ToList(), 1, 620f);
                case "cake":
                    List<Choice> cakes = plan.Cakes.Select((cake, i) => new Choice { Icon = CakeIcon(cake), Name = cake.Name(), Detail = Ingredients(cake), Warn = Short(cake), On = i + 1 == plan.CakeIndex, Take = () => plan.CakeIndex = i + 1 }).ToList();
                    cakes.Insert(0, new Choice { Name = LifeText.CakeAny, On = plan.CakeIndex == 0, Take = () => plan.CakeIndex = 0 });
                    return DrawChoices(panel, cakes, 1, 480f);
                default:
                    string cooking = Db.Get().Attributes.Cooking.Name;
                    List<Choice> cooks = plan.Bakers.Select((who, i) => Person(who, who != null ? cooking + " " + EventPlan.Cooking(who) : null, i + 1 == plan.BakerIndex, () => plan.BakerIndex = i + 1)).ToList();
                    cooks.Insert(0, new Choice { Name = PcScreensText.AnyCook, On = plan.BakerIndex == 0, Take = () => plan.BakerIndex = 0 });
                    return DrawChoices(panel, cooks, 1, 340f);
            }
        }

        private static Choice Person(MinionIdentity who, string detail, bool on, System.Action take)
            => new Choice { Icon = Face(who), Name = who != null ? who.GetProperName() : "", Detail = detail, On = on, Take = take };

        private Vector2 DrawChoices(RectTransform panel, List<Choice> choices, int columns, float cell)
        {
            const float row = 42f;
            bool icons = choices.Any(one => one.Icon != null);
            int rows = Mathf.CeilToInt(choices.Count / (float)columns);
            float viewH = Mathf.Min(rows, 9) * row, w = columns * cell + (rows > 9 ? UiScroll.BarWidth + 4f : 0f);
            UiScroll list = Scroll(panel, "Choices", 8f, 8f, w, viewH);
            for (int i = 0; i < choices.Count; i++)
            {
                Choice one = choices[i];
                RectTransform rt = PcKit.Rect(list.Content, "Choice " + one.Name, i % columns * cell, i / columns * row, cell, row);
                PcButton button = Clickable(rt, Color.clear, PcTheme.A(T.Ink, 0.12f), 8f, () => Show(one.Take));
                if (one.On)
                {
                    Chosen(rt, button, 8f);
                }
                if (one.Icon != null)
                {
                    PcKit.Icon(rt, "Icon", one.Icon, 8f, 5f, 32f, 32f);
                }
                float x = icons ? 50f : 14f, detailW = 0f;
                if (!string.IsNullOrEmpty(one.Detail))
                {
                    detailW = Mathf.Min(cell * 0.6f, UiText.Width(one.Detail, UiText.Body(15, T.T2)) + 6f);
                    PcKit.SetLines(PcKit.Label(rt, "Detail", string.Empty, cell - 12f - detailW, 0f, detailW, row, 14.5f, one.Warn ? T.Att : T.T2, false, false, TextAlignmentOptions.Right), one.Detail);
                }
                PcKit.SetLines(PcKit.Label(rt, "Name", string.Empty, x, 0f, cell - x - detailW - 20f, row, 16f, one.On ? T.ChosenText : T.T1, true), one.Name);
            }
            list.ContentHeight = rows * row;
            Restore("Choices");
            return new Vector2(w + 16f, viewH + 16f);
        }

        private Vector2 DrawOrders(RectTransform panel)
        {
            const float w = 640f, row = 66f;
            float y = 10f;
            foreach (LifeBoard.Order order in LifeBoard.Orders())
            {
                RectTransform rt = PcKit.Rect(panel, "Order " + order.Name, 18f, y, w - 36f, row);
                float segments = SegmentsAt(rt, 0f, 2f, order.Choices, order.Chosen, i => Set(order, i));
                RectTransform back = (RectTransform)rt.Find("Segments");
                back.anchoredPosition = new Vector2(w - 36f - segments, back.anchoredPosition.y);
                PcKit.SetLines(PcKit.Label(rt, "Name", string.Empty, 0f, 2f, w - 36f - segments - 14f, 38f, 16f, T.T0, true), order.Name);
                PcKit.SetLines(PcKit.Label(rt, "Note", string.Empty, 0f, 39f, w - 36f, 20f, 14.5f, T.T2), order.Note);
                y += row;
            }
            return new Vector2(w, y + 6f);
        }

        private void Set(LifeBoard.Order order, int choice)
        {
            if (order.Lasting)
            {
                order.Choose(choice);
                Redraw();
            }
            else
            {
                Change(() => order.Choose(choice));
            }
        }

        private Vector2 DrawPerks(RectTransform panel, MinionIdentity who)
        {
            const float w = 540f, row = 62f;
            LifeRecord record = who != null ? LifeRecord.Of(who) : null;
            List<LifeCard> cards = record != null ? record.PendingCards : new List<LifeCard>();
            float y = 10f;
            for (int i = 0; i < cards.Count; i++)
            {
                int index = i;
                LifePerks.Perk perk = LifePerks.Find(cards[i].TraitId);
                RectTransform rt = PcKit.Rect(panel, "Perk " + cards[i].TraitId, 8f, y, w - 16f, row);
                float buttonW = TextButton(rt, LifeText.ChooseButton, null, w - 28f, (row - 36f) / 2f, true, () => Show(() => record.Choose(index)), out PcButton choose);
                float textW = w - 28f - buttonW - 26f;
                PcKit.SetLines(PcKit.Label(rt, "Name", string.Empty, 12f, 9f, textW, 22f, 16.5f, T.T0, true), perk != null ? perk.Name() : cards[i].TraitId);
                PcKit.SetLines(PcKit.Label(rt, "Effect", string.Empty, 12f, 31f, textW, 20f, 14.5f, T.T2), perk != null ? perk.Effect() : "");
                UiKit.Image(rt, Color.clear, null, true);
                PcKit.Tip(rt.gameObject, LifeLook.CardReason(cards[i], who.GetProperName()));
                y += row;
            }
            if (cards.Count > 0)
            {
                string lost = string.Format(PcScreensText.PerkLost, LifeTracks.Name(record.PendingTrack), record.PendingMilestone - (int)LifeRecord.PerkMargin);
                PcKit.SetLines(PcKit.Label(panel, "Lost", string.Empty, 20f, y + 2f, w - 40f, 22f, 14.5f, T.T2), lost);
                y += 30f;
            }
            return new Vector2(w, y + 6f);
        }

        // ---- The chronicle ----

        private void DrawLog(Transform parent, string name, float x, float y, float w, float h, List<LogEntry> lines)
        {
            UiScroll list = Scroll(parent, name, x, y, w, h);
            float inner = w - UiScroll.BarWidth - 4f, at = 0f;
            if (lines.Count == 0)
            {
                PcKit.Label(list.Content, "Empty", LifeText.NothingYet, 8f, 0f, inner, 30f, 16f, T.T2);
            }
            Dictionary<string, MinionIdentity> byName = new Dictionary<string, MinionIdentity>();
            dupes.ForEach(who => byName[who.GetProperName()] = who);
            MinionIdentity Named(string called) => called != null && byName.TryGetValue(called, out MinionIdentity who) ? who : null;
            int cycle = int.MinValue;
            foreach (LogEntry line in lines)
            {
                if (line.Cycle != cycle)
                {
                    cycle = line.Cycle;
                    int ago = SocialLedger.Cycle - cycle;
                    string heading = string.Format(UI.ENDOFDAYREPORT.DAY_TITLE, cycle + 1) + (ago == 0 ? " · " + LifeText.WhenToday : ago == 1 ? " · " + LifeText.WhenYesterday : "");
                    at += at > 0f ? 8f : 0f;
                    PcKit.Label(list.Content, "Cycle", heading, 8f, at, inner - 8f, 22f, 14f, T.T2, true);
                    at += 24f;
                }
                RectTransform rt = PcKit.Rect(list.Content, "Line", 0f, at, inner, LineHeight);
                Faces(rt, Named(line.NameA), Named(line.NameB), 8f, 33f, LineHeight);
                LocText text = PcKit.Label(rt, "Text", string.Empty, 82f, 0f, inner - 104f, LineHeight, small ? 15.5f : 16.5f, T.T1);
                string said = line.Describe(true);
                text.richText = true;
                PcKit.SetLines(text, said);
                if (LifeBoard.IsBad(line.Kind))
                {
                    PcKit.Icon(rt, "Bad", PcGlyphs.Dot, 82f + Mathf.Min(inner - 104f, PcKit.Width(text, said)) + 11f, (LineHeight - 9f) / 2f, 9f, 9f, T.Danger);
                }
                at += LineHeight;
            }
            list.ContentHeight = at;
            Restore(name);
        }

        // ---- Relationships ----

        private IEnumerable<MinionIdentity> Found()
        {
            string text = query.Trim();
            return dupes.Where(who => who != null && (text.Length == 0 || UI.StripLinkFormatting(who.GetProperName()).IndexOf(text, StringComparison.CurrentCultureIgnoreCase) >= 0));
        }

        /// <summary>The list at the left, drawn again by itself while something is typed.</summary>
        private void DrawPeople()
        {
            if (rail == null || page != Page.Relationships)
            {
                return;
            }
            UiKit.Destroy(rail.Find("People") as RectTransform);
            float w = rail.sizeDelta.x, h = rail.sizeDelta.y, row = 50f;
            RectTransform holder = PcKit.Rect(rail, "People", 0f, 0f, w, h);
            UiScroll list = Scroll(holder, "Rail", 0f, 0f, w, h);
            float inner = w - UiScroll.BarWidth - 4f, y = 0f;
            List<PairData> ties = LifeBoard.Ties(live);
            void Add(MinionIdentity who, Sprite icon, string name, int count)
            {
                RectTransform rt = PcKit.Rect(list.Content, "Who " + name, 0f, y, inner, row);
                PcButton button = Clickable(rt, Color.clear, PcTheme.A(T.Ink, 0.06f), 10f, () => Go(Page.Relationships, who));
                bool on = who == shown;
                if (on)
                {
                    Chosen(rt, button, 10f);
                }
                PcKit.Icon(rt, "Face", icon, 10f, 7f, 36f, 36f, who == null ? T.T1 : Color.white);
                PcKit.SetLines(PcKit.Label(rt, "Name", string.Empty, 57f, 0f, inner - 57f - 46f, row, 17f, on ? T.ChosenText : T.T1, true), name);
                if (count > 0)
                {
                    PcKit.Label(rt, "Count", count.ToString(), inner - 50f, 0f, 40f, row, 15f, on ? T.ChosenText : T.T2, true, false, TextAlignmentOptions.Right);
                }
                y += row;
            }
            Add(null, PcGlyphs.People, PcScreensText.Everyone, ties.Count);
            foreach (MinionIdentity who in Found())
            {
                int id = SocialLedger.IdOf(who);
                Add(who, PcPlaces.Face(who), who.GetProperName(), ties.Count(pair => pair.Involves(id)));
            }
            list.ContentHeight = y;
            Restore("Rail");
        }

        private void DrawTies(RectTransform right, float w, float h)
        {
            PageHead(right, shown != null ? PcPlaces.Face(shown) : null, shown != null ? shown.GetProperName() : (string)PcScreensText.Everyone, w);
            UiScroll list = Scroll(right, "Ties", 0f, 50f, w, h - 50f);
            const float gap = 22f;
            float inner = w - UiScroll.BarWidth - 4f, y = 0f;
            int columns = Mathf.Max(1, Mathf.FloorToInt((inner + gap) / (290f + gap))), self = shown != null ? SocialLedger.IdOf(shown) : 0;
            float cell = (inner - gap * (columns - 1)) / columns;
            List<PairData> ties = LifeBoard.Ties(live).Where(pair => shown == null || pair.Involves(self)).ToList();
            if (ties.Count == 0)
            {
                PcKit.Label(list.Content, "None", LifeText.NoOneKnown, 0f, 0f, inner, 30f, 16f, T.T2);
            }
            foreach (IGrouping<Tie, PairData> group in ties.GroupBy(pair => pair.Tie))
            {
                Caption(list.Content, Plural(group.Key, shown == null || group.Count() > 1), 0f, y + 4f, inner);
                y += 30f;
                int i = 0;
                foreach (PairData pair in group)
                {
                    MinionIdentity a = shown != null ? shown : live[pair.A], b = shown != null ? live[pair.Other(self)] : live[pair.B];
                    int since = LifeLook.TieSince(pair, a.GetProperName(), b.GetProperName());
                    string line = since > 0 ? string.Format(PcScreensText.SinceCycle, since) : null, tip = LifeLook.PairTooltip(pair, a, b, live);
                    float top = y + i / columns * RowHeight;
                    RectTransform row = shown == null
                        ? Row(list.Content, a, b, string.Format(PcScreensText.Pair, a.GetProperName(), b.GetProperName()), line, T.T2, top, cell, 56f, null, tip)
                        : Row(list.Content, b, null, b.GetProperName(), line, T.T2, top, cell, 56f, () => Go(Page.Relationships, b), tip);
                    row.anchoredPosition = new Vector2(i % columns * (cell + gap), row.anchoredPosition.y);
                    PcKit.Label(row, "Bond", Mathf.RoundToInt(pair.Bond).ToString(), cell - 60f, 0f, 52f, RowHeight, 17f, T.T0, true, false, TextAlignmentOptions.Right);
                    i++;
                }
                y += Mathf.Ceil(i / (float)columns) * RowHeight + 14f;
            }
            list.ContentHeight = y;
            Restore("Ties");
        }

        private static string Plural(Tie tie, bool many)
        {
            switch (tie)
            {
                case Tie.Partner: return many ? PcScreensText.Partners : LifeText.TiePartner;
                case Tie.BestFriend: return many ? PcScreensText.BestFriends : LifeText.TieBestFriend;
                case Tie.Friend: return many ? PcScreensText.Friends : LifeText.TieFriend;
                default: return many ? PcScreensText.Rivals : LifeText.TieRival;
            }
        }
    }
}
