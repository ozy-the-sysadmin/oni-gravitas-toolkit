using System;
using System.Collections.Generic;
using GravitasToolkit.Features.DupeLife.Events;
using GravitasToolkit.Features.DupeLife.Life;
using GravitasToolkit.Features.DupeLife.Social;
using UnityEngine;

namespace GravitasToolkit.Features.DupeLife.Ui
{
    /// <summary>
    /// What Colony life shows, read from the colony: figures, the coming cycles, who to keep an eye on, ties and the
    /// chronicle. Drawn by <see cref="ColonyLifeScreen"/> and by the PC interface's window. Parts whose option is off are empty.
    /// </summary>
    internal static class LifeBoard
    {
        public const int CalendarDays = 14;
        private const float GriefCycles = 3f;
        private const float ApartCycles = 3f;

        public static bool Social => SocialLedger.Running && SocialLedger.Instance != null;

        /// <summary>The planner while events are on, else null.</summary>
        public static LifePlanner Planner => LifePlanner.Running ? LifePlanner.Instance : null;

        // ---- Figures ----

        public sealed class Figures
        {
            public int Partners, Friends, Rivals, Lonely, Thriving, Perks;
            public readonly int[] Tracks = new int[LifeTracks.Count];
            /// <summary>Duplicants with a perk to choose.</summary>
            public readonly List<MinionIdentity> Waiting = new List<MinionIdentity>();

            /// <summary>"Tracks followed: Craft 3 · ..."</summary>
            public string TracksLine()
            {
                List<string> items = new List<string>();
                for (int t = 0; t < Tracks.Length; t++)
                {
                    items.Add(string.Format(LifeText.TracksFollowedItem, LifeTracks.Name((LifeTrack)t), Tracks[t]));
                }
                return string.Format(LifeText.TracksFollowed, string.Join(" · ", items));
            }
        }

        public static Figures Count(List<MinionIdentity> dupes, Dictionary<int, MinionIdentity> live)
        {
            Figures f = new Figures();
            foreach (PairData p in Ties(live))
            {
                f.Partners += p.Tie == Tie.Partner ? 1 : 0;
                f.Friends += p.Tie == Tie.Friend || p.Tie == Tie.BestFriend ? 1 : 0;
                f.Rivals += p.Tie == Tie.Rival ? 1 : 0;
            }
            foreach (MinionIdentity m in dupes)
            {
                LifeRecord r = LifeRecord.Of(m);
                if (r == null)
                {
                    continue;
                }
                f.Lonely += LifeOptions.SocialNeed && r.IsLonely ? 1 : 0;
                if (!LifeOptions.Fulfilment)
                {
                    continue;
                }
                f.Thriving += r.Thriving ? 1 : 0;
                if (r.PendingCount > 0)
                {
                    f.Perks += r.PendingCount;
                    f.Waiting.Add(m);
                }
                foreach (LifeTrack track in new[] { r.TrackA, r.TrackB })
                {
                    if (LifeTracks.Valid(track))
                    {
                        f.Tracks[(int)track]++;
                    }
                }
            }
            return f;
        }

        /// <summary>Every tie between living Duplicants, by kind, strongest first.</summary>
        public static List<PairData> Ties(Dictionary<int, MinionIdentity> live)
        {
            List<PairData> ties = new List<PairData>();
            if (Social)
            {
                foreach (PairData p in SocialLedger.Instance.Pairs)
                {
                    if (p.Tie != Tie.None && live.ContainsKey(p.A) && live.ContainsKey(p.B))
                    {
                        ties.Add(p);
                    }
                }
            }
            ties.Sort((x, y) => x.Tie != y.Tie ? LifeLook.TieOrder(x.Tie).CompareTo(LifeLook.TieOrder(y.Tie)) : Mathf.Abs(y.Bond).CompareTo(Mathf.Abs(x.Bond)));
            return ties;
        }

        // ---- The coming cycles ----

        public enum Mark
        {
            PrintDay,
            Anniversary,
            Dinner,
            Memorial,
            Party,
            /// <summary>A step towards an event: its cake is baked.</summary>
            Baking,
        }

        public sealed class DayEvent
        {
            public Mark Mark;
            public string Text, Tip;
            /// <summary>Who it is about, or null.</summary>
            public MinionIdentity A, B;
            /// <summary>The planned event, or null for a print day or an anniversary.</summary>
            public PlannedEvent Plan;
            /// <summary>Cycles together, for an anniversary.</summary>
            public int Age;
        }

        /// <summary>The events of the next <see cref="CalendarDays"/> cycles, today first.</summary>
        public static List<DayEvent>[] Calendar(List<MinionIdentity> dupes, Dictionary<int, MinionIdentity> live)
        {
            int today = SocialLedger.Cycle, year = LifeOptions.YearCycles;
            List<DayEvent>[] days = new List<DayEvent>[CalendarDays];
            for (int i = 0; i < days.Length; i++)
            {
                days[i] = new List<DayEvent>();
            }
            LifePlanner planner = Planner;
            if (planner != null)
            {
                AddPlans(days, planner, today, live);
            }
            if (LifePlanner.PrintDayOrder != GuestOrder.Off)
            {
                foreach (MinionIdentity m in dupes)
                {
                    int d = SocialLedger.CyclesToPrintDay(m, today);
                    if (d < CalendarDays)
                    {
                        days[d].Add(new DayEvent { Mark = Mark.PrintDay, A = m, Text = string.Format(LifeText.CalendarPrintDay, m.GetProperName()), Tip = string.Format(LifeText.CalendarPrintDayTooltip, year) });
                    }
                }
            }
            if (planner != null && !planner.Anniversaries)
            {
                return days;
            }
            foreach (PairData p in Ties(live))
            {
                if (p.Tie != Tie.Partner)
                {
                    continue;
                }
                MinionIdentity a = live[p.A], b = live[p.B];
                int since = LifeLook.TieSince(p, a.GetProperName(), b.GetProperName());
                for (int i = 0; since > 0 && i < CalendarDays; i++)
                {
                    // since is the cycle as shown (from 1); day i shows cycle today + i + 1.
                    int age = today + i + 1 - since;
                    if (age > 0 && age % year == 0)
                    {
                        days[i].Add(new DayEvent { Mark = Mark.Anniversary, A = a, B = b, Age = age, Text = string.Format(LifeText.CalendarAnniversary, a.GetProperName(), b.GetProperName(), age),
                            Tip = string.Format(LifeText.CalendarAnniversaryTooltip, since) });
                    }
                }
            }
            return days;
        }

        private static void AddPlans(List<DayEvent>[] days, LifePlanner planner, int today, Dictionary<int, MinionIdentity> live)
        {
            foreach (PlannedEvent p in planner.Plans)
            {
                int d = p.Cycle - today;
                // An anniversary dinner shows as the anniversary itself; without the cake art a party waits unseen.
                if (d < 0 || d >= CalendarDays || (p.Kind == EventKind.Dinner && p.Standing) || (p.NeedsCake && !LifePlanner.CakeArt))
                {
                    continue;
                }
                string title = LifePlanner.Title(p);
                live.TryGetValue(p.Who, out MinionIdentity who);
                live.TryGetValue(p.Other, out MinionIdentity other);
                // The calendar is narrow: a party shows as "Party", its room in the tooltip.
                DayEvent e = new DayEvent { Plan = p, A = who, B = other, Text = p.Kind == EventKind.Party ? (string)LifeText.EventTitlePartyAnywhere : title };
                switch (p.Kind)
                {
                    case EventKind.Dinner:
                        e.Mark = Mark.Dinner;
                        e.Tip = LifeText.CalendarDinnerTooltip;
                        break;
                    case EventKind.Memorial:
                        e.Mark = Mark.Memorial;
                        e.Tip = LifeText.CalendarMemorialTooltip;
                        break;
                    default:
                        e.Mark = Mark.Party;
                        e.Tip = (p.Kind == EventKind.Party ? title + "\n" : "") + LifeText.CalendarPartyTooltip;
                        break;
                }
                if (p.NeedsCake)
                {
                    DupeLifeCake placed = planner.CakeOf(p.Id);
                    CakeVariant kind = placed != null ? placed.Kind : CakeVariants.Find(p.Cake);
                    e.Tip += "\n" + string.Format(LifeText.CalendarCake, kind != null ? kind.Name() : (string)LifeText.CakeAny);
                }
                string waiting = Waiting(planner, p, today);
                if (waiting != null)
                {
                    e.Tip += "\n" + string.Format(LifeText.CalendarWaiting, waiting);
                }
                if (p.Standing)
                {
                    e.Tip += "\n" + LifeText.CalendarStanding;
                }
                if (p.NeedsCake && p.BakeCycle >= today && p.Cycle > today)
                {
                    live.TryGetValue(p.Baker, out MinionIdentity baker);
                    days[p.BakeCycle - today].Add(new DayEvent { Mark = Mark.Baking, A = baker, Tip = string.Format(LifeText.CalendarBakeTooltip, title),
                        Text = baker != null ? string.Format(LifeText.CalendarBake, baker.GetProperName()) : (string)LifeText.CalendarBakeAnyone });
                }
                days[d].Add(e);
            }
        }

        /// <summary>Why an event of today has not started, or how often it was put off; null when neither.</summary>
        private static string Waiting(LifePlanner planner, PlannedEvent p, int today)
        {
            if (p.Running || p.Cycle > today)
            {
                return p.Waited > 0 ? string.Format(LifeText.WaitPutOff, p.Waited) : null;
            }
            switch (p.Kind)
            {
                case EventKind.Party:
                case EventKind.Celebration:
                    if (LifePlanner.RoomOf(p) == null)
                    {
                        return LifeText.WaitNoRoom;
                    }
                    DupeLifeCake cake = planner.CakeOf(p.Id);
                    return string.Format(LifeText.WaitCake, cake != null ? cake.TiersDone : 0);
                case EventKind.Memorial:
                    return LifeText.WaitNoGrave;
                default:
                    return null;
            }
        }

        // ---- Standing orders ----

        public sealed class Order
        {
            public string Name, Note;
            public string[] Choices;
            public int Chosen;
            public Action<int> Choose;
            /// <summary>What it did cannot be taken back.</summary>
            public bool Lasting;
        }

        /// <summary>The standing orders there are now; none while both events and Fulfilment are off.</summary>
        public static List<Order> Orders()
        {
            List<Order> orders = new List<Order>();
            LifePlanner planner = Planner;
            string off = LifeText.OrderOff, friends = LifeText.OrderFriends, everyone = LifeText.OrderEveryone;
            if (planner != null)
            {
                GuestOrder print = planner.PrintDays, memorial = planner.Memorials;
                orders.Add(new Order { Name = LifeText.OrderPrintDays, Choices = new[] { off, friends, everyone }, Chosen = (int)print, Choose = i => planner.SetPrintDays((GuestOrder)i),
                    Note = print == GuestOrder.Off ? LifeText.OrderPrintDaysOffNote : print == GuestOrder.Friends ? LifeText.OrderPrintDaysFriendsNote : LifeText.OrderPrintDaysEveryoneNote });
                orders.Add(new Order { Name = LifeText.OrderAnniversaries, Choices = new[] { off, (string)LifeText.OrderDinner }, Chosen = planner.Anniversaries ? 1 : 0, Choose = i => planner.SetAnniversaries(i == 1),
                    Note = planner.Anniversaries ? string.Format(LifeText.OrderAnniversariesNote, LifeOptions.YearCycles) : (string)LifeText.OrderAnniversariesOffNote });
                orders.Add(new Order { Name = LifeText.OrderMemorials, Choices = new[] { off, friends, everyone }, Chosen = (int)memorial, Choose = i => planner.SetMemorials((GuestOrder)i),
                    Note = memorial == GuestOrder.Off ? LifeText.OrderMemorialsOffNote : memorial == GuestOrder.Friends ? LifeText.OrderMemorialsFriendsNote : LifeText.OrderMemorialsEveryoneNote });
                if (LifePlanner.CakeArt)
                {
                    orders.Add(new Order { Name = LifeText.OrderRegularParty, Choices = new[] { off, string.Format(LifeText.OrderEvery, 5), string.Format(LifeText.OrderEvery, 10) },
                        Chosen = planner.RegularEvery / 5, Choose = i => planner.SetRegularEvery(i * 5), Note = LifeText.OrderRegularNote });
                }
            }
            if (LifeOptions.Fulfilment && LifeColony.Instance != null)
            {
                orders.Add(new Order { Name = LifeText.OrderPerks, Choices = new string[] { LifeText.OrderIChoose, LifeText.OrderChooseForMe }, Chosen = LifeColony.ChooseForMe ? 1 : 0,
                    Choose = i => LifeColony.SetChooseForMe(i == 1), Note = LifeText.OrderPerksNote, Lasting = true });
            }
            return orders;
        }

        // ---- Keep an eye on ----

        public enum Concern
        {
            Tension,
            Lonely,
            Grieving,
            Apart,
        }

        public sealed class Watched
        {
            public Concern Concern;
            public MinionIdentity A, B;
            /// <summary>Of a tension or partners apart.</summary>
            public PairData Pair;
            /// <summary>How long they have been lonely or apart.</summary>
            public int Cycles;
            /// <summary>Who they lost.</summary>
            public string Lost;

            public string Names => B != null ? string.Format(LifeText.WatchPair, A.GetProperName(), B.GetProperName()) : A.GetProperName();
        }

        /// <summary>Who to keep an eye on, in the order of <see cref="Concern"/>.</summary>
        public static List<Watched> Watch(List<MinionIdentity> dupes, Dictionary<int, MinionIdentity> live)
        {
            List<Watched> list = new List<Watched>(), away = new List<Watched>();
            float now = SocialLedger.Now;
            if (Social)
            {
                foreach (PairData p in SocialLedger.Instance.Pairs)
                {
                    if (!live.TryGetValue(p.A, out MinionIdentity a) || !live.TryGetValue(p.B, out MinionIdentity b))
                    {
                        continue;
                    }
                    if (p.Tie == Tie.Rival || (p.Tie == Tie.None && p.Bond <= -30f && p.Mood < 0f))
                    {
                        list.Add(new Watched { Concern = Concern.Tension, A = a, B = b, Pair = p });
                    }
                    else if (p.Tie == Tie.Partner && a.GetMyWorldId() != b.GetMyWorldId() && now - p.LastSameWorld > ApartCycles)
                    {
                        away.Add(new Watched { Concern = Concern.Apart, A = a, B = b, Pair = p, Cycles = Mathf.FloorToInt(now - p.LastSameWorld) });
                    }
                }
            }
            if (LifeOptions.SocialNeed)
            {
                foreach (MinionIdentity m in dupes)
                {
                    LifeRecord r = LifeRecord.Of(m);
                    if (r != null && r.IsLonely)
                    {
                        list.Add(new Watched { Concern = Concern.Lonely, A = m, Cycles = r.LowDays });
                    }
                }
            }
            if (Social)
            {
                IReadOnlyList<LogEntry> log = SocialLedger.Instance.Log;
                for (int i = log.Count - 1; i >= 0 && log[i].Cycle >= SocialLedger.Cycle - GriefCycles; i--)
                {
                    MinionIdentity who = log[i].Kind == LogKind.Grief ? dupes.Find(m => m.GetProperName() == log[i].NameA) : null;
                    if (who != null)
                    {
                        list.Add(new Watched { Concern = Concern.Grieving, A = who, Lost = log[i].NameB });
                    }
                }
            }
            list.AddRange(away);
            return list;
        }

        // ---- The chronicle ----

        /// <summary>The lines of the chronicle from a cycle on, newest first.</summary>
        public static IEnumerable<LogEntry> Log(int fromCycle)
        {
            IReadOnlyList<LogEntry> log = SocialLedger.Instance.Log;
            for (int i = log.Count - 1; i >= 0 && log[i].Cycle >= fromCycle; i--)
            {
                if (log[i].Kind != LogKind.Moment || Moments.IsHighlight((MomentKind)log[i].MomentValue))
                {
                    yield return log[i];
                }
            }
        }

        /// <summary>A line about something that went wrong between Duplicants, or a loss.</summary>
        public static bool IsBad(LogKind kind) => kind == LogKind.BecameRivals || kind == LogKind.PartnersEnded || kind == LogKind.Grief || kind == LogKind.Argument;

        /// <summary>A line about a tie that began or ended, not something that happened once.</summary>
        public static bool IsTie(LogKind kind)
        {
            switch (kind)
            {
                case LogKind.BecameFriends:
                case LogKind.BecameBestFriends:
                case LogKind.BecamePartners:
                case LogKind.BecameRivals:
                case LogKind.BestFriendsEnded:
                case LogKind.Drifted:
                case LogKind.MadeUp:
                case LogKind.PartnersEnded:
                case LogKind.Grief:
                    return true;
                default:
                    return false;
            }
        }
    }
}
