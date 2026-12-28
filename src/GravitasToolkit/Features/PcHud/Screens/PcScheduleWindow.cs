using System;
using System.Collections.Generic;
using System.Linq;
using Klei.AI;
using OniKit.Ui;
using STRINGS;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Schedules. On the left the list of them; on the right the chosen one: its days, painted by pressing and dragging
    /// with the shift picked in the title bar, and its Duplicants by place, moved by dragging them onto another schedule or
    /// from a list. Everything is the game's own data; the Exercise shift is <see cref="GymSchedule"/>'s.
    /// </summary>
    internal sealed class PcScheduleWindow : PcWindow
    {
        private const int Hours = 24;
        private const float BarHeight = 60f;
        private const float DayRow = 72f;
        private const float Arrow = 30f;
        private const float ChipHeight = 40f;
        private const int BionicDays = 3;

        private sealed class Kept
        {
            public Schedule Schedule;
            public string Name;
            public bool Alarm, Bionic;
            public int Day;
            public List<string> Shifts;

            public bool Same(Kept other) => Schedule == other.Schedule && Name == other.Name && Alarm == other.Alarm && Bionic == other.Bionic
                && Shifts.SequenceEqual(other.Shifts);
        }

        /// <summary>All schedules at one moment, and which one each Duplicant has.</summary>
        private sealed class Record
        {
            public readonly List<Kept> Schedules = new List<Kept>();
            public readonly Dictionary<int, Schedule> Of = new Dictionary<int, Schedule>();
            public bool DeletedBionic;
            public int Cycle;

            public Kept Find(Schedule schedule) => Schedules.Find(one => one.Schedule == schedule);

            public bool Same(Record other) => DeletedBionic == other.DeletedBionic && Schedules.Count == other.Schedules.Count
                && Schedules.Zip(other.Schedules, (a, b) => a.Same(b)).All(same => same)
                && Of.Count == other.Of.Count && Of.All(one => other.Of.TryGetValue(one.Key, out Schedule schedule) && schedule == one.Value);
        }

        /// <summary>The Duplicants of a schedule who are in the same place.</summary>
        private sealed class Group
        {
            public string Name;
            public Sprite Icon;
            public readonly List<Schedulable> Who = new List<Schedulable>();
        }

        private static MinionIdentity asked;

        private readonly List<PcHours> bars = new List<PcHours>();
        private readonly List<KeyValuePair<Schedule, RectTransform>> targets = new List<KeyValuePair<Schedule, RectTransform>>();
        private readonly Dictionary<Schedule, List<Group>> crews = new Dictionary<Schedule, List<Group>>();
        private Schedule shown;
        private RectTransform page;
        private RectTransform now;
        private RectTransform ghost;
        private RectTransform aim;
        private Func<System.Action> beforeStroke;
        private bool renaming;

        private static ScheduleManager Manager => ScheduleManager.Instance;

        private static List<Schedule> All => ScheduleManager.Instance.schedules;

        public override KScreen GameScreen => ManagementMenu.Instance != null ? ManagementMenu.Instance.scheduleScreen : null;

        protected override string Title => PcScreensText.Schedule;

        protected override float Width => PcLayout.Tight ? 1290f : 1400f;

        protected override float MaxHeight
        {
            get
            {
                ReadCrews();
                float w = PageWidth(Mathf.Min(Width, PcLayout.Width - 28f) - 48f);
                float tallest = All.Max(schedule => 60f + Days(schedule) * DayRow + CrewHeight(crews[schedule], w));
                return Mathf.Max(560f, HeadHeight + 24f + Mathf.Max(tallest, All.Sum(CardHeight)));
            }
        }

        private static float RailWidth => PcLayout.Tight ? 260f : 290f;

        private static float PageWidth(float body) => body - RailWidth - 22f - UiScroll.BarWidth - 8f;

        /// <summary>Opens on the schedule of a Duplicant.</summary>
        public static void OpenOn(MinionIdentity who)
        {
            asked = who;
            ManagementMenu.Instance.ToggleScreen(ManagementMenu.Instance.ScreenInfoMatch[ManagementMenu.Instance.scheduleInfo]);
        }

        protected override void Opened()
        {
            ForgetChanges();
            renaming = false;
            if (asked != null)
            {
                shown = Manager.GetSchedule(asked.GetComponent<Schedulable>());
                asked = null;
            }
        }

        public override void Forget()
        {
            base.Forget();
            shown = null;
            asked = null;
            crews.Clear();
            targets.Clear();
            bars.Clear();
        }

        // ---- What is there ----

        private static int Days(Schedule schedule) => schedule.GetBlocks().Count / Hours;

        private static bool IsBionic(Schedulable who)
        {
            Tag model = who.TryGetComponent(out MinionIdentity live) ? live.model : who.TryGetComponent(out StoredMinionIdentity stored) ? stored.model : Tag.Invalid;
            return model == GameTags.Minions.Models.Bionic;
        }

        /// <summary>A bionic schedule, or a copy of one, takes only bionics.</summary>
        private static bool Takes(Schedule schedule, Schedulable who) => !schedule.isDefaultForBionics || IsBionic(who);

        private static bool CanDelete(Schedule schedule) => schedule.isDefaultForBionics ? All.Count > 1 : All.Count(one => !one.isDefaultForBionics) > 1;

        private void ReadCrews()
        {
            crews.Clear();
            Dictionary<Schedulable, Schedule> of = new Dictionary<Schedulable, Schedule>();
            foreach (Schedule schedule in All)
            {
                crews[schedule] = new List<Group>();
                foreach (Ref<Schedulable> who in schedule.GetAssigned())
                {
                    if (who.Get() != null)
                    {
                        of[who.Get()] = schedule;
                    }
                }
            }
            foreach (PcPlace place in PcPlaces.List(id => false))
            {
                foreach (MinionIdentity who in place.Crew)
                {
                    Schedulable one = who.GetComponent<Schedulable>();
                    if (of.TryGetValue(one, out Schedule schedule))
                    {
                        Add(schedule, place.Name, place.Icon, one);
                        of.Remove(one);
                    }
                }
            }
            // Those in no place now: in a pod or frozen.
            foreach (KeyValuePair<Schedulable, Schedule> one in of)
            {
                Add(one.Value, PcScreensText.Away, null, one.Key);
            }
            if (shown == null || !crews.ContainsKey(shown))
            {
                shown = All[0];
            }
        }

        private void Add(Schedule schedule, string place, Sprite icon, Schedulable who)
        {
            List<Group> groups = crews[schedule];
            Group group = groups.Count > 0 && groups[groups.Count - 1].Name == place ? groups[groups.Count - 1] : null;
            if (group == null)
            {
                group = new Group { Name = place, Icon = icon };
                groups.Add(group);
            }
            group.Who.Add(who);
        }

        protected override int State()
        {
            int n = GymSchedule.Offered() ? 1 : 0;
            foreach (Schedule schedule in All)
            {
                n = n * 31 + schedule.name.GetHashCode();
                n = n * 31 + (schedule.alarmActivated ? 1 : 0) + schedule.ProgressTimetableIdx * 2;
                foreach (ScheduleBlock block in schedule.GetBlocks())
                {
                    n = n * 31 + block.GroupId.GetHashCode();
                }
                foreach (Ref<Schedulable> who in schedule.GetAssigned())
                {
                    Schedulable one = who.Get();
                    if (one != null)
                    {
                        n = n * 31 + one.GetInstanceID() * 7 + one.GetMyWorldId();
                    }
                }
            }
            return n;
        }

        // ---- Changes ----

        protected override Func<System.Action> Before()
        {
            Record from = Take();
            return () =>
            {
                Record to = Take();
                return from.Same(to) ? (System.Action)null : () => PutBack(from, to);
            };
        }

        /// <summary>A Duplicant put in a pod or a rocket and taken out again is another object, with the same proxy.</summary>
        private static int IdOf(Schedulable who)
        {
            MinionAssignablesProxy proxy = who.TryGetComponent(out MinionIdentity live) ? live.assignableProxy.Get()
                : who.TryGetComponent(out StoredMinionIdentity stored) ? stored.assignableProxy.Get() : null;
            return proxy != null ? proxy.GetInstanceID() : who.GetInstanceID();
        }

        private static List<Schedulable> Assigned(Schedule schedule) => schedule.GetAssigned().Select(who => who.Get()).Where(who => who != null).ToList();

        private static Record Take()
        {
            Record now = new Record { DeletedBionic = Manager.hasDeletedDefaultBionicSchedule, Cycle = GameClock.Instance.GetCycle() };
            foreach (Schedule schedule in All)
            {
                now.Schedules.Add(new Kept
                {
                    Schedule = schedule,
                    Name = schedule.name,
                    Alarm = schedule.alarmActivated,
                    Bionic = schedule.isDefaultForBionics,
                    Day = schedule.ProgressTimetableIdx,
                    Shifts = schedule.GetBlocks().Select(block => block.GroupId).ToList(),
                });
                foreach (Schedulable who in Assigned(schedule))
                {
                    now.Of[IdOf(who)] = schedule;
                }
            }
            return now;
        }

        /// <summary>
        /// Takes back what one change did, and only that: who arrived, was stored or came back since, the bionic schedule the
        /// game added and the day each schedule is at stay.
        /// </summary>
        private static void PutBack(Record from, Record to)
        {
            Dictionary<Schedulable, Schedule> of = new Dictionary<Schedulable, Schedule>();
            foreach (Schedule schedule in All)
            {
                foreach (Schedulable who in Assigned(schedule))
                {
                    of[who] = schedule;
                }
            }
            All.RemoveAll(schedule => to.Find(schedule) != null && from.Find(schedule) == null);
            foreach (Kept old in from.Schedules)
            {
                Kept made = to.Find(old.Schedule);
                if (made == null)
                {
                    old.Schedule.GetAssigned().Clear();
                    All.Add(old.Schedule);
                }
                Restore(old, made, GameClock.Instance.GetCycle() - from.Cycle);
            }
            List<Schedule> order = from.Schedules.Select(old => old.Schedule).Where(All.Contains).ToList();
            order.AddRange(All.Except(order).ToList());
            All.Clear();
            All.AddRange(order);
            foreach (KeyValuePair<Schedulable, Schedule> one in of)
            {
                int id = IdOf(one.Key);
                to.Of.TryGetValue(id, out Schedule made);
                bool moved = from.Of.TryGetValue(id, out Schedule old) && old != made && one.Value == made;
                Schedule back = moved ? old : one.Value;
                back = All.Contains(back) ? back : FirstFor(one.Key);
                if (back != one.Value)
                {
                    one.Value.GetAssigned().RemoveAll(who => who.Get() == one.Key);
                    back.GetAssigned().Add(new Ref<Schedulable>(one.Key));
                }
            }
            if (from.DeletedBionic != to.DeletedBionic)
            {
                Manager.hasDeletedDefaultBionicSchedule = from.DeletedBionic;
            }
            // The game's screen first: it reads every hour of the days it knows when a schedule changes.
            Rebuild();
            foreach (Schedule schedule in All)
            {
                schedule.Changed();
            }
        }

        /// <summary>Gives a schedule what a change took; <paramref name="made"/> is what it was after it, null when deleted.</summary>
        private static void Restore(Kept old, Kept made, int cycles)
        {
            Schedule schedule = old.Schedule;
            if (made == null || made.Name != old.Name)
            {
                schedule.name = old.Name;
            }
            if (made == null || made.Alarm != old.Alarm)
            {
                schedule.alarmActivated = old.Alarm;
            }
            if (made == null || made.Bionic != old.Bionic)
            {
                schedule.isDefaultForBionics = old.Bionic;
            }
            if (made != null && made.Shifts.SequenceEqual(old.Shifts))
            {
                return;
            }
            schedule.blocks = old.Shifts.Select(id => new ScheduleBlock(Db.Get().ScheduleGroups.Get(id).Name, id)).ToList();
            int days = Days(schedule);
            // A deleted one's days went on without it.
            schedule.ProgressTimetableIdx = made == null ? (old.Day + cycles) % days
                : Mathf.Clamp(schedule.ProgressTimetableIdx + (made.Shifts.Count != old.Shifts.Count ? old.Day - made.Day : 0), 0, days - 1);
        }

        /// <summary>The hidden game screen keeps a row per day and a card per schedule: it makes them again.</summary>
        private static void Rebuild() => ScheduleScreen.Instance.OnSchedulesChanged(All);

        private static Schedule FirstFor(Schedulable who) => All.Find(schedule => schedule.isDefaultForBionics && IsBionic(who)) ?? All.Find(schedule => !schedule.isDefaultForBionics) ?? All[0];

        private static void Move(Schedulable who, Schedule to)
        {
            if (Takes(to, who))
            {
                Manager.GetSchedule(who)?.Unassign(who);
                to.Assign(who);
            }
        }

        private void AddSchedule()
        {
            Manager.AddDefaultSchedule(false, false);
            shown = All[All.Count - 1];
        }

        /// <summary>A copy of a bionic schedule is one too. The game marks that itself on a schedule, and saves it.</summary>
        private void Duplicate(Schedule schedule)
        {
            Schedule copy = Manager.DuplicateSchedule(schedule);
            copy.isDefaultForBionics = schedule.isDefaultForBionics;
            All.Remove(copy);
            All.Insert(All.IndexOf(schedule) + 1, copy);
            Rebuild();
            shown = copy;
        }

        private void Delete(Schedule schedule)
        {
            int at = All.IndexOf(schedule);
            foreach (Schedulable who in schedule.GetAssigned().Select(one => one.Get()).Where(one => one != null).ToList())
            {
                Schedule to = All.Find(one => one != schedule && one.isDefaultForBionics && IsBionic(who)) ?? All.Find(one => one != schedule && !one.isDefaultForBionics);
                if (to != null)
                {
                    Move(who, to);
                }
            }
            bool otherBionic = All.Any(one => one != schedule && one.isDefaultForBionics);
            bool deletedBefore = Manager.hasDeletedDefaultBionicSchedule;
            Manager.DeleteSchedule(schedule);
            if (otherBionic)
            {
                Manager.hasDeletedDefaultBionicSchedule = deletedBefore;
            }
            // The game gives new Duplicants the first schedule of the list.
            int normal = All.FindIndex(one => !one.isDefaultForBionics);
            if (normal > 0)
            {
                Schedule first = All[normal];
                All.RemoveAt(normal);
                All.Insert(0, first);
                Rebuild();
            }
            shown = All[Mathf.Clamp(at, 0, All.Count - 1)];
        }

        private static void ToggleAlarm(Schedule schedule)
        {
            schedule.alarmActivated = !schedule.alarmActivated;
            Rebuild();
        }

        private static void CopyDay(Schedule schedule, int day)
        {
            schedule.InsertTimetable(day + 1, schedule.GetBlocks().GetRange(day * Hours, Hours).Select(block => new ScheduleBlock(block.name, block.GroupId)).ToList());
            Rebuild();
            schedule.Changed();
        }

        private static void RemoveDay(Schedule schedule, int day)
        {
            schedule.RemoveTimetable(day);
            Rebuild();
            schedule.Changed();
        }

        // ---- The shifts ----

        private static List<ScheduleGroup> Shifts()
        {
            Database.ScheduleGroups groups = Db.Get().ScheduleGroups;
            List<ScheduleGroup> all = new List<ScheduleGroup> { groups.Hygene, groups.Worktime };
            if (GymSchedule.Offered())
            {
                all.Add(GymSchedule.ExerciseGroup);
            }
            all.Add(groups.Recreation);
            all.Add(groups.Sleep);
            // Another mod's shifts.
            all.AddRange(groups.allGroups.Where(group => group != GymSchedule.ExerciseGroup && !all.Contains(group)));
            return all;
        }

        /// <summary>The shift that paints: the one picked, which the game's screen remembers.</summary>
        private static ScheduleGroup Brush()
        {
            string id = ScheduleScreen.Instance.SelectedPaint;
            return Shifts().Find(group => group.Id == id) ?? Db.Get().ScheduleGroups.Recreation;
        }

        /// <summary>The game's hidden screen lights it too.</summary>
        private static void PickShift(ScheduleGroup group)
        {
            ScheduleScreen.Instance.SelectedPaint = group.Id;
            ScheduleScreen.Instance.RefreshAllPaintButtons();
        }

        internal static bool Light => T.PanelBase.grayscale > 0.5f;

        /// <summary>The game's colour of a shift, light enough for a dark window (its Bedtime is a dark blue).</summary>
        internal static Color ShiftColour(ScheduleGroup group)
        {
            Color.RGBToHSV(group.uiColor, out float hue, out float saturation, out float value);
            if (T.FullBoxes)
            {
                // Dark words stand on it.
                return Color.HSVToRGB(hue, saturation * 0.75f, Mathf.Max(value, 0.9f));
            }
            return Color.HSVToRGB(hue, saturation, Light ? Mathf.Clamp(value, 0.6f, 0.85f) : Mathf.Max(value, 0.9f));
        }

        protected override void DrawHead(RectTransform head, float left, float right)
        {
            TextButton(head, PcScreensText.NewSchedule, UiGlyphs.Plus, right + 8f, 20f, true, () => Change(AddSchedule), out _);
            float x = left;
            ScheduleGroup brush = Brush();
            foreach (ScheduleGroup group in Shifts())
            {
                Color colour = ShiftColour(group);
                float textW = UiText.Width(group.Name, UiText.Body(16, T.T0, true));
                RectTransform rt = PcKit.Rect(head, "Shift " + group.Id, x, 19f, textW + 50f, 38f);
                bool on = group == brush;
                bool full = T.FullBoxes;
                Color rest = on ? full ? T.Chosen : PcTheme.A(colour, 0.22f) : Color.clear;
                ScheduleGroup picked = group;
                Clickable(rt, rest, on ? rest : PcTheme.A(T.Ink, 0.08f), 10f, () => Show(() => PickShift(picked)));
                if (on)
                {
                    UiKit.Image(UiKit.Fill(rt, "Ring"), full ? T.ChosenRing : colour, PcShapes.Outline(10f, 0f, 1.5f));
                }
                UiKit.Image(PcKit.Rect(rt, "Colour", 12f, 11f, 16f, 16f), colour, PcShapes.Fill(5f, 0f));
                PcKit.Label(rt, "Name", group.Name, 37f, 0f, textW + 4f, 38f, 16f, on ? T.ChosenText : T.T1, true).overflowMode = TextOverflowModes.Overflow;
                PcKit.Tip(rt.gameObject, GymSchedule.InfoOf(group));
                x += textW + 56f;
            }
        }

        // ---- The list ----

        private static float CardHeight(Schedule schedule) => 46f + Days(schedule) * 12f + 8f;

        protected override void DrawBody(RectTransform body, float w, float h)
        {
            DrawRail(body, h);
            PcKit.Rule(body, "Rule", RailWidth - 1f, 0f, 1f, h);
            page = PcKit.Rect(body, "Page", RailWidth + 22f, 0f, w - RailWidth - 22f, h);
            DrawPage();
        }

        private void DrawRail(RectTransform body, float h)
        {
            targets.Clear();
            UiScroll scroll = Scroll(body, "Rail", 0f, 0f, RailWidth - RailGap, h);
            float w = RailWidth - RailGap - (All.Sum(CardHeight) > h ? UiScroll.BarWidth + 4f : 0f);
            float y = 0f;
            foreach (Schedule schedule in All)
            {
                Schedule one = schedule;
                float cardH = CardHeight(schedule) - 6f;
                RectTransform card = PcKit.Rect(scroll.Content, "Schedule " + schedule.name, 0f, y, w, cardH);
                PcButton button = Clickable(card, Color.clear, PcTheme.A(T.Ink, 0.06f), 12f, () => Show(() => shown = one));
                if (schedule == shown)
                {
                    Chosen(card, button, 12f);
                }
                int count = crews[schedule].Sum(group => group.Who.Count);
                PcKit.SetLines(PcKit.Label(card, "Name", string.Empty, 13f, 6f, w - 26f - 32f, 30f, 17f, T.T0, true), schedule.name);
                PcKit.Label(card, "Count", count.ToString(), w - 13f - 32f, 6f, 32f, 30f, 15.5f, T.T2, true, false, TextAlignmentOptions.Right);
                for (int day = 0; day < Days(schedule); day++)
                {
                    foreach (Vector2Int run in Runs(schedule, day))
                    {
                        float hour = (w - 26f) / Hours;
                        UiKit.Image(PcKit.Rect(card, "Run", 13f + run.x * hour, 40f + day * 12f, run.y * hour - 2f, 7f),
                            ShiftColour(ShiftAt(schedule, day * Hours + run.x)), PcShapes.Fill(3.5f, 0f));
                    }
                }
                targets.Add(new KeyValuePair<Schedule, RectTransform>(schedule, card));
                y += CardHeight(schedule);
            }
            scroll.ContentHeight = y;
            Restore("Rail");
        }

        internal static ScheduleGroup ShiftAt(Schedule schedule, int hour) => Db.Get().ScheduleGroups.Get(schedule.GetBlock(hour).GroupId);

        /// <summary>The runs of the same shift in a day: first hour and length.</summary>
        internal static IEnumerable<Vector2Int> Runs(Schedule schedule, int day)
        {
            int start = 0;
            for (int hour = 1; hour <= Hours; hour++)
            {
                if (hour == Hours || schedule.GetBlock(day * Hours + hour).GroupId != schedule.GetBlock(day * Hours + start).GroupId)
                {
                    yield return new Vector2Int(start, hour - start);
                    start = hour;
                }
            }
        }

        // ---- The chosen schedule ----

        private void DrawPage()
        {
            bars.Clear();
            now = null;
            float full = page.sizeDelta.x, h = page.sizeDelta.y;
            float w = full - UiScroll.BarWidth - 8f;
            DrawName(w);
            UiScroll scroll = Scroll(page, "Page", 0f, 52f, full, h - 52f);
            int days = Days(shown);
            float y = 8f;
            for (int day = 0; day < days; day++)
            {
                DrawDay(scroll.Content, day, days, y, w);
                y += DayRow;
            }
            y += 6f;
            List<Group> crew = crews[shown];
            if (crew.Count == 0)
            {
                PcKit.Label(scroll.Content, "Nobody", PcScreensText.DragHere, 0f, y, w, ChipHeight, 16f, T.T3);
                y += ChipHeight;
            }
            bool places = crew.Count > 1 || DlcManager.IsExpansion1Active();
            float left = places ? PlaceWidth : 0f;
            float chipW = ChipWidth(crew, w - left, out int columns);
            for (int i = 0; i < crew.Count; i++)
            {
                if (i > 0)
                {
                    PcKit.Rule(scroll.Content, "Rule", 0f, y, w, 1f);
                }
                y += 6f;
                if (places)
                {
                    if (crew[i].Icon != null)
                    {
                        PcKit.Icon(scroll.Content, "PlaceIcon", crew[i].Icon, 0f, y + 7f, 26f, 26f);
                    }
                    PcKit.SetLines(PcKit.Label(scroll.Content, "Place", string.Empty, 34f, y, left - 42f, ChipHeight, 15.5f, T.T2, true), crew[i].Name);
                }
                for (int k = 0; k < crew[i].Who.Count; k++)
                {
                    DrawChip(scroll.Content, crew[i].Who[k], left + k % columns * chipW, y + k / columns * ChipHeight, chipW - 4f);
                }
                y += (crew[i].Who.Count + columns - 1) / columns * ChipHeight + 6f;
            }
            scroll.ContentHeight = y;
            Restore("Page");
            PlaceNow();
        }

        private const float PlaceWidth = 138f;

        private static float ChipWidth(List<Group> crew, float w, out int columns)
        {
            float widest = 116f;
            foreach (Schedulable who in crew.SelectMany(group => group.Who))
            {
                widest = Mathf.Max(widest, UiText.Width(who.GetProperName(), UiText.Body(16, T.T1, true)) + 58f);
            }
            columns = Mathf.Max(1, Mathf.FloorToInt(w / Mathf.Min(widest, 190f)));
            return w / columns;
        }

        private static float CrewHeight(List<Group> crew, float w)
        {
            ChipWidth(crew, w - (crew.Count > 1 || DlcManager.IsExpansion1Active() ? PlaceWidth : 0f), out int columns);
            return Mathf.Max(ChipHeight, crew.Sum(group => (group.Who.Count + columns - 1) / columns * ChipHeight + 12f)) + 20f;
        }

        private void DrawName(float w)
        {
            float right = w;
            PcButton more = PcKit.Button(page, "More", right - 36f, 2f, 36f, 36f, UiGlyphs.More, 20f, null, null, null);
            more.IconTint = T.T1;
            more.Plain = true;
            more.Refresh();
            PopupButton(more, "more");
            right -= 40f;
            Schedule schedule = shown;
            PcButton alarm = PcKit.Button(page, "Alarm", right - 36f, 2f, 36f, 36f, schedule.alarmActivated ? PcGlyphs.Bell : PcGlyphs.BellOff, 20f, null, null,
                () => Change(() => ToggleAlarm(schedule)));
            alarm.IconTint = schedule.alarmActivated ? T.T1 : T.T3;
            alarm.Plain = true;
            alarm.Refresh();
            PcKit.Tip(alarm.gameObject, schedule.alarmActivated ? PcScreensText.AlarmOn : PcScreensText.AlarmOff);
            right -= 50f;

            string morale = Morale(schedule);
            float moraleW = UiText.Width(morale, UiText.Body(16, T.T2)) + 4f;
            LocText downtime = PcKit.Label(page, "Morale", morale, right - moraleW, 0f, moraleW, 40f, 15.5f, T.T2);
            downtime.overflowMode = TextOverflowModes.Overflow;
            downtime.raycastTarget = true;
            PcKit.Tip(downtime.gameObject, PcScreensText.MoraleOfDowntime);
            right -= moraleW + 20f;

            HashSet<string> has = new HashSet<string>(schedule.GetBlocks().Select(block => block.GroupId));
            string missing = string.Join(" · ", new[] { Db.Get().ScheduleGroups.Sleep, Db.Get().ScheduleGroups.Recreation }
                .Where(group => !has.Contains(group.Id)).Select(group => string.Format(PcScreensText.NoShift, group.Name)));
            float missingW = missing.Length == 0 ? 0f : UiText.Width(missing, UiText.Body(16, T.Att, true)) + 4f;
            string bionic = schedule.isDefaultForBionics ? PcScreensText.BionicOnly.ToString() : string.Empty;
            float bionicW = bionic.Length == 0 ? 0f : UiText.Width(bionic, UiText.Body(15, T.T2, true)) + 22f;
            float room = right - missingW - bionicW - 24f;

            float nameW = room;
            if (renaming)
            {
                RectTransform box = PcKit.Rect(page, "Rename", 0f, 1f, Mathf.Min(room, 420f), 38f);
                UiKit.Image(box, T.FieldBack(0.4f), PcShapes.Fill(8f, 0f), true);
                UiKit.Image(UiKit.Fill(box, "Edge"), T.Acc, PcShapes.Outline(8f, 0f, 1.5f));
                TMP_InputField field = PcPage.Field(box, schedule.name, string.Empty, 40, 12f, box.sizeDelta.x - 24f, 38f, TextAlignmentOptions.Left);
                field.textComponent.fontSize = 19f;
                field.onEndEdit.Listen(text => Renamed(schedule, text));
                field.Select();
                field.ActivateInputField();
                nameW = box.sizeDelta.x;
            }
            else
            {
                LocText heading = PcKit.Label(page, "Heading", string.Empty, 0f, 0f, room, 40f, 27f, T.T0, false, true);
                PcKit.SetLines(heading, schedule.name);
                nameW = Mathf.Min(room, PcKit.Width(heading, schedule.name) + 4f);
                RectTransform hit = PcKit.Rect(page, "Name", -6f, 0f, nameW + 12f, 40f);
                hit.SetSiblingIndex(heading.transform.GetSiblingIndex());
                Clickable(hit, Color.clear, PcTheme.A(T.Ink, 0.08f), 9f, () => Show(() => renaming = true));
                PcKit.Tip(hit.gameObject, PcScreensText.ClickToRename);
            }
            float x = nameW + 14f;
            if (bionicW > 0f)
            {
                RectTransform tag = PcKit.Rect(page, "BionicOnly", x, 7f, bionicW, 27f);
                UiKit.Image(tag, PcTheme.A(T.Ink, 0.09f), PcShapes.Fill(7f, 0f), true);
                PcKit.Label(tag, "Text", bionic, 0f, 0f, bionicW, 27f, 14f, T.T2, true, false, TextAlignmentOptions.Center);
                PcKit.Tip(tag.gameObject, PcScreensText.BionicOnlyTip);
                x += bionicW + 12f;
            }
            if (missingW > 0f)
            {
                PcKit.Label(page, "Missing", missing, x, 0f, missingW, 40f, 15.5f, T.Att, true).overflowMode = TextOverflowModes.Overflow;
            }
        }

        /// <summary>The click that ended the typing may be on something here: the window is drawn again only after it.</summary>
        private void Renamed(Schedule schedule, string text)
        {
            renaming = false;
            text = text.Trim();
            if (text.Length > 0 && text != schedule.name)
            {
                Func<System.Action> changed = Before();
                schedule.name = text;
                Rebuild();
                Keep(changed());
            }
            RedrawSoon();
        }

        /// <summary>
        /// What its Downtime gives, as the game counts it: the hours of the last cycle (the last three for a bionic), less
        /// one, at most 5.
        /// </summary>
        private static string Morale(Schedule schedule)
        {
            int days = Days(schedule);
            int[] hours = new int[days];
            for (int i = 0; i < schedule.GetBlocks().Count; i++)
            {
                hours[i / Hours] += schedule.GetBlock(i).GroupId == Db.Get().ScheduleGroups.Recreation.Id ? 1 : 0;
            }
            int least = int.MaxValue, most = 0;
            for (int day = 0; day < days; day++)
            {
                int sum = 0;
                for (int back = 0; back < (schedule.isDefaultForBionics ? BionicDays : 1); back++)
                {
                    sum += hours[((day - back) % days + days) % days];
                }
                int morale = Mathf.Clamp(sum - 1, 0, RecreationTimeMonitor.MAX_BONUS);
                least = Mathf.Min(least, morale);
                most = Mathf.Max(most, morale);
            }
            return least == most ? string.Format(PcScreensText.MoraleGain, most) : string.Format(PcScreensText.MoraleGainRange, least, most);
        }

        private void DrawDay(Transform parent, int day, int days, float y, float w)
        {
            Schedule schedule = shown;
            RectTransform row = PcKit.Rect(parent, "Day " + (day + 1), 0f, y, w, BarHeight);
            float right = w;
            if (days > 1)
            {
                PcButton more = PcKit.Button(row, "DayMore", w - Arrow, 12f, Arrow, 36f, UiGlyphs.More, 17f, null, null, null);
                more.IconTint = T.T2;
                more.Plain = true;
                more.Refresh();
                PcKit.Tip(more.gameObject, string.Format(PcScreensText.Day, day + 1));
                PopupButton(more, "day" + day);
                right -= Arrow;
            }
            Turn(row, "Earlier", UiGlyphs.ChevronLeft, 0f, PcScreensText.Earlier, () => Change(() => schedule.RotateBlocks(true, day)));
            Turn(row, "Later", UiGlyphs.ChevronRight, right - Arrow, PcScreensText.Later, () => Change(() => schedule.RotateBlocks(false, day)));
            RectTransform bar = PcKit.Rect(row, "Bar", Arrow + 4f, 0f, right - 2f * Arrow - 8f, BarHeight);
            PcHours hours = bar.gameObject.AddComponent<PcHours>();
            hours.Set(this, schedule, day);
            bars.Add(hours);
        }

        private static void Turn(RectTransform row, string name, Sprite icon, float x, string tip, System.Action click)
        {
            PcButton button = PcKit.Button(row, name, x, 12f, Arrow, 36f, icon, 15f, null, null, click);
            button.IconTint = T.T2;
            button.Plain = true;
            button.Refresh();
            PcKit.Tip(button.gameObject, tip);
        }

        protected override void EverySecond() => PlaceNow();

        /// <summary>The line at the present hour.</summary>
        private void PlaceNow()
        {
            if (shown.ProgressTimetableIdx >= bars.Count)
            {
                return;
            }
            RectTransform bar = (RectTransform)bars[shown.ProgressTimetableIdx].transform;
            if (now == null)
            {
                now = PcKit.Rect(bar.parent, "Now", 0f, -8f, 10f, BarHeight + 14f);
                UiKit.Image(PcKit.Rect(now, "Line", 4f, 4f, 2f, BarHeight + 10f), T.T0);
                PcKit.Icon(now, "Dot", PcGlyphs.Dot, 0f, 0f, 10f, 10f, T.T0);
            }
            now.anchoredPosition = new Vector2(bar.anchoredPosition.x + bar.sizeDelta.x * GameClock.Instance.GetCurrentCycleAsPercentage() - 5f, 8f);
        }

        // ---- Painting ----

        /// <summary>A press on an hour: until the release, everything painted is one change.</summary>
        internal void StartStroke() => beforeStroke = Before();

        /// <summary>Paints the hours from one to another of a day; the pointer may have skipped some between two frames.</summary>
        internal void Paint(PcHours bar, int from, int to)
        {
            ScheduleGroup brush = Brush();
            bool any = false;
            for (int hour = Mathf.Min(from, to); hour <= Mathf.Max(from, to); hour++)
            {
                int at = bar.Day * Hours + hour;
                if (bar.Schedule.GetBlock(at).GroupId != brush.Id)
                {
                    bar.Schedule.SetBlockGroup(at, brush);
                    any = true;
                }
            }
            if (any)
            {
                KFMOD.PlayUISound(GlobalAssets.GetSound("ScheduleMenu_Select"));
                bar.Draw();
            }
        }

        internal void EndStroke() => Redraw();

        protected override bool EndDrag()
        {
            bool dragged = beforeStroke != null || ghost != null;
            // Null when the colony is being left.
            if (beforeStroke != null && Manager != null)
            {
                Keep(beforeStroke());
            }
            beforeStroke = null;
            UiKit.Destroy(ghost);
            ghost = aim = null;
            return dragged;
        }

        /// <summary>The day under the pointer.</summary>
        internal PcHours BarAt(Vector2 screen, Camera camera) => bars.Find(bar => RectTransformUtility.RectangleContainsScreenPoint((RectTransform)bar.transform, screen, camera));

        // ---- Duplicants ----

        private void DrawChip(Transform parent, Schedulable who, float x, float y, float w)
        {
            string name = who.GetProperName();
            RectTransform chip = PcKit.Rect(parent, "Chip " + name, x, y, w, ChipHeight);
            PcButton button = Clickable(chip, Color.clear, PcTheme.A(T.Ink, 0.1f), 9f, null);
            PopupButton(button, "move" + who.GetInstanceID());
            FillChip(chip, who, name, w);
            PcCarry carry = chip.gameObject.AddComponent<PcCarry>();
            carry.Window = this;
            carry.Started = at => Lift(who, name, w, at);
            carry.Moved = Carry;
            carry.Dropped = () => Drop(who);
        }

        private static void FillChip(RectTransform chip, Schedulable who, string name, float w)
        {
            Personality personality = Db.Get().Personalities.TryGet(who.TryGetComponent(out MinionIdentity live) ? live.personalityResourceId
                : who.TryGetComponent(out StoredMinionIdentity stored) ? stored.personalityResourceId : HashedString.Invalid);
            PcKit.Icon(chip, "Face", personality?.GetMiniIcon(), 3f, 3f, 34f, 34f);
            Traits traits = who.GetComponent<Traits>();
            string trait = traits == null ? null : traits.HasTrait("NightOwl") ? "NightOwl" : traits.HasTrait("EarlyBird") ? "EarlyBird" : null;
            if (trait != null)
            {
                RectTransform mark = PcKit.Rect(chip, "Trait", 25f, 1f, 17f, 17f);
                UiKit.Image(mark, PcTheme.A(T.PanelBase, 1f), PcShapes.Fill(8.5f, 0f), true);
                PcKit.Icon(mark, "Icon", trait == "NightOwl" ? PcGlyphs.Moon : PcGlyphs.Sun, 1.5f, 1.5f, 14f, 14f, T.T0);
                PcKit.Tip(mark.gameObject, UiText.Plain(Db.Get().traits.Get(trait).Name));
            }
            PcKit.SetLines(PcKit.Label(chip, "Name", string.Empty, 45f, 0f, w - 49f, ChipHeight, 16f, T.T1, true), name);
        }

        private void Lift(Schedulable who, string name, float w, PointerEventData at)
        {
            ghost = PcKit.Rect(Root, "Carried", 0f, 0f, w, ChipHeight);
            UiKit.Image(ghost, PcTheme.A(T.PanelBase, 1f), PcShapes.Fill(9f, 0f));
            UiKit.Image(UiKit.Fill(ghost, "Ring"), T.Acc, PcShapes.Outline(9f, 0f, 1.5f));
            FillChip(ghost, who, name, w);
            foreach (UnityEngine.UI.Graphic graphic in ghost.GetComponentsInChildren<UnityEngine.UI.Graphic>())
            {
                graphic.raycastTarget = false;
            }
            // The schedules it cannot go to are greyed.
            foreach (KeyValuePair<Schedule, RectTransform> target in targets)
            {
                if (!Takes(target.Key, who))
                {
                    target.Value.gameObject.AddComponent<CanvasGroup>().alpha = 0.35f;
                }
            }
            Carry(at);
        }

        private void Carry(PointerEventData at)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Root, at.position, at.pressEventCamera, out Vector2 point);
            ghost.anchoredPosition = new Vector2(point.x - Root.rect.xMin - 20f, point.y - Root.rect.yMax + 20f);
            RectTransform over = targets.Find(target => RectTransformUtility.RectangleContainsScreenPoint(target.Value, at.position, at.pressEventCamera)
                && target.Value.GetComponent<CanvasGroup>() == null).Value;
            if (over == aim)
            {
                return;
            }
            if (aim != null)
            {
                aim.GetComponent<PcButton>().Refresh();
            }
            aim = over;
            if (over != null)
            {
                over.GetComponent<PcButton>().Back.color = PcTheme.A(T.Acc, 0.4f);
            }
        }

        private void Drop(Schedulable who)
        {
            Schedule to = aim == null ? null : targets.Find(target => target.Value == aim).Key;
            EndDrag();
            if (to != null && who != null && !to.IsAssigned(who))
            {
                Change(() => Move(who, to));
            }
            else
            {
                Redraw();
            }
        }

        // ---- Pop-ups ----

        protected override Vector2 DrawPopup(string key, RectTransform panel)
        {
            Schedule schedule = shown;
            List<KeyValuePair<string, System.Action>> lines = new List<KeyValuePair<string, System.Action>>();
            void Add(string text, System.Action action) => lines.Add(new KeyValuePair<string, System.Action>(text, action));
            string bad = null;
            if (key == "more")
            {
                Add(PcScreensText.Duplicate, () => Duplicate(schedule));
                Add(PcScreensText.AddDay, () => CopyDay(schedule, Days(schedule) - 1));
                if (CanDelete(schedule))
                {
                    bad = PcScreensText.Delete;
                    Add(bad, () => Delete(schedule));
                }
            }
            else if (key.StartsWith("day", StringComparison.Ordinal))
            {
                int day = int.Parse(key.Substring(3)), days = Days(schedule);
                Add(PcScreensText.CopyDay, () => CopyDay(schedule, day));
                if (day > 0)
                {
                    Add(PcScreensText.DayUp, () => schedule.ShiftTimetable(true, day));
                }
                if (day < days - 1)
                {
                    Add(PcScreensText.DayDown, () => schedule.ShiftTimetable(false, day));
                }
                bad = PcScreensText.RemoveDay;
                Add(bad, () => RemoveDay(schedule, day));
            }
            else
            {
                int id = int.Parse(key.Substring(4));
                Schedulable who = schedule.GetAssigned().Select(one => one.Get()).FirstOrDefault(one => one != null && one.GetInstanceID() == id);
                foreach (Schedule to in All.Where(one => one != schedule && who != null && Takes(one, who)))
                {
                    Add(to.name, () => Move(who, to));
                }
                if (lines.Count == 0)
                {
                    PcKit.Label(panel, "None", PcScreensText.NoOtherSchedule, 18f, 8f, 230f, 40f, 16f, T.T3);
                    return new Vector2(260f, 56f);
                }
            }
            const float row = 40f;
            float w = Mathf.Clamp(lines.Max(line => UiText.Width(line.Key, UiText.Body(16, T.T1, true))) + 46f, 180f, 340f);
            float h = Mathf.Min(lines.Count, 10) * row;
            UiScroll scroll = Scroll(panel, "Menu", 8f, 8f, w - 16f, h);
            for (int i = 0; i < lines.Count; i++)
            {
                KeyValuePair<string, System.Action> line = lines[i];
                RectTransform rt = PcKit.Rect(scroll.Content, "Item " + line.Key, 0f, i * row, w - 16f, row);
                Clickable(rt, Color.clear, PcTheme.A(T.Ink, 0.12f), 8f, () =>
                {
                    ClosePopup();
                    Change(line.Value);
                });
                PcKit.SetLines(PcKit.Label(rt, "Text", string.Empty, 12f, 0f, w - 40f, row, 16f, line.Key == bad ? T.Bad : T.T1, true), line.Key);
            }
            scroll.ContentHeight = lines.Count * row;
            return new Vector2(w, h + 16f);
        }
    }

    /// <summary>One day of a schedule: the runs of its shifts, painted by pressing and dragging.</summary>
    internal sealed class PcHours : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, IPointerEnterHandler, IPointerMoveHandler, IPointerExitHandler
    {
        private readonly PcSurface surface = PcTheme.Surface;
        private const int Hours = 24;
        private PcScheduleWindow window;
        private RectTransform drawn;
        private RectTransform pointed;
        private ToolTip tip;
        private PcHours last;
        private int lastHour;
        private int over = -1;
        private bool painting;

        public Schedule Schedule { get; private set; }

        public int Day { get; private set; }

        private RectTransform Area => (RectTransform)transform;

        public void Set(PcScheduleWindow owner, Schedule schedule, int day)
        {
            window = owner;
            Schedule = schedule;
            Day = day;
            UiKit.Image(Area, Color.clear, null, true);
            PcKit.Tip(gameObject, " ");
            tip = GetComponent<ToolTip>();
            Draw();
        }

        public void Draw()
        {
            UiKit.Destroy(drawn);
            Vector2 size = Area.sizeDelta;
            drawn = PcKit.Rect(transform, "Drawn", 0f, 0f, size.x, size.y);
            PcTheme t = PcTheme.Current;
            float hour = size.x / Hours;
            float present = Schedule.ProgressTimetableIdx == Day ? GameClock.Instance.GetCurrentCycleAsPercentage() * Hours : -1f;
            foreach (Vector2Int run in PcScheduleWindow.Runs(Schedule, Day))
            {
                ScheduleGroup group = PcScheduleWindow.ShiftAt(Schedule, Day * Hours + run.x);
                Color colour = PcScheduleWindow.ShiftColour(group);
                float w = run.y * hour - (run.x + run.y == Hours ? 0f : 4f);
                RectTransform rt = PcKit.Rect(drawn, "Run", run.x * hour, 0f, w, size.y);
                bool full = t.FullBoxes;
                UiKit.Image(rt, PcTheme.A(colour, full ? 1f : PcScheduleWindow.Light ? 0.3f : 0.18f), PcShapes.Fill(8f, 0f));
                if (!full)
                {
                    UiKit.Image(PcKit.Rect(rt, "Line", 3f, size.y - 3f, w - 6f, 3f), colour, PcShapes.Fill(1.5f, 0f));
                }
                for (int i = 1; i < run.y; i++)
                {
                    PcKit.Plate(rt, "Hour", i * hour, full ? 0f : 14f, 1f, full ? size.y : size.y - 28f, PcTheme.A(t.Ink, full ? 0.3f : 0.09f));
                }
                TextStyleSetting style = UiText.Body(16, t.T0, true);
                if (UiText.Width(group.Name, style) * 0.8f < w)
                {
                    // Beside the line of the present hour, on the longer side.
                    float x = 2f, room = w - 4f, before = present * hour - run.x * hour;
                    if (before > 0f && before < w)
                    {
                        x = before > w / 2f ? 2f : before + 4f;
                        room = Mathf.Max(before, w - before) - 6f;
                    }
                    LocText name = PcKit.Label(rt, "Name", string.Empty, x, 0f, room, size.y - 2f, 16f, Color.Lerp(colour, t.T0, full ? 1f : PcScheduleWindow.Light ? 0.8f : 0.55f), true, false, TextAlignmentOptions.Center);
                    PcKit.SetFitted(name, group.Name, room, 16f, 12.5f, size.y - 2f);
                }
            }
            pointed = PcKit.Rect(drawn, "Pointed", 0f, 0f, hour - 1f, size.y);
            UiKit.Image(pointed, PcTheme.A(t.Ink, 0.16f), PcShapes.Fill(7f, 0f));
            Point();
        }

        private void Point()
        {
            pointed.gameObject.SetActive(over >= 0);
            if (over >= 0)
            {
                pointed.anchoredPosition = new Vector2(over * Area.sizeDelta.x / Hours, 0f);
                ScheduleGroup group = PcScheduleWindow.ShiftAt(Schedule, Day * Hours + over);
                tip.ClearMultiStringTooltip();
                tip.AddMultiStringTooltip("<b>" + group.Name + "</b>\n" + GymSchedule.InfoOf(group), null);
            }
        }

        private int HourAt(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Area, e.position, e.pressEventCamera ?? e.enterEventCamera, out Vector2 at);
            return Mathf.Clamp(Mathf.FloorToInt((at.x - Area.rect.xMin) / Area.rect.width * Hours), 0, Hours - 1);
        }

        public void OnPointerEnter(PointerEventData e) => OnPointerMove(e);

        public void OnPointerMove(PointerEventData e)
        {
            using PcTheme.Scope on = PcTheme.On(surface);
            int hour = HourAt(e);
            if (hour != over)
            {
                over = hour;
                Point();
            }
        }

        public void OnPointerExit(PointerEventData e)
        {
            using PcTheme.Scope on = PcTheme.On(surface);
            over = -1;
            Point();
        }

        public void OnPointerDown(PointerEventData e)
        {
            using PcTheme.Scope on = PcTheme.On(surface);
            if (e.button != PointerEventData.InputButton.Left)
            {
                return;
            }
            painting = true;
            last = this;
            lastHour = HourAt(e);
            try
            {
                window.StartStroke();
                window.Paint(this, lastHour, lastHour);
            }
            catch (Exception ex)
            {
                Fail(ex);
            }
        }

        public void OnDrag(PointerEventData e)
        {
            using PcTheme.Scope on = PcTheme.On(surface);
            if (!painting)
            {
                return;
            }
            try
            {
                // Off the bars, the stroke goes on along the day it was last on.
                PcHours bar = window.BarAt(e.position, e.pressEventCamera) ?? last;
                int hour = bar.HourAt(e);
                window.Paint(bar, bar == last ? lastHour : hour, hour);
                last = bar;
                lastHour = hour;
            }
            catch (Exception ex)
            {
                Fail(ex);
            }
        }

        private void Fail(Exception e)
        {
            painting = false;
            window.DragFailed(e);
        }

        public void OnPointerUp(PointerEventData e)
        {
            using PcTheme.Scope on = PcTheme.On(surface);
            if (painting && e.button == PointerEventData.InputButton.Left)
            {
                painting = false;
                try
                {
                    window.EndStroke();
                }
                catch (Exception ex)
                {
                    Fail(ex);
                }
            }
        }
    }

    /// <summary>Something picked up with the mouse and dropped elsewhere.</summary>
    internal sealed class PcCarry : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private readonly PcSurface surface = PcTheme.Surface;
        public PcWindow Window;
        public Action<PointerEventData> Started, Moved;
        public System.Action Dropped;
        private bool carrying;

        public void OnBeginDrag(PointerEventData e)
        {
            using PcTheme.Scope on = PcTheme.On(surface);
            if (e.button == PointerEventData.InputButton.Left)
            {
                carrying = true;
                // The release is a drop, not a click.
                e.eligibleForClick = false;
                try
                {
                    Started(e);
                }
                catch (Exception ex)
                {
                    Fail(ex);
                }
            }
        }

        public void OnDrag(PointerEventData e)
        {
            using PcTheme.Scope on = PcTheme.On(surface);
            if (carrying)
            {
                try
                {
                    Moved(e);
                }
                catch (Exception ex)
                {
                    Fail(ex);
                }
            }
        }

        public void OnEndDrag(PointerEventData e)
        {
            using PcTheme.Scope on = PcTheme.On(surface);
            if (carrying)
            {
                carrying = false;
                try
                {
                    Dropped();
                }
                catch (Exception ex)
                {
                    Fail(ex);
                }
            }
        }

        private void Fail(Exception e)
        {
            carrying = false;
            Window.DragFailed(e);
        }
    }
}
