using System.Collections.Generic;
using System.Linq;
using OniKit.Ui;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The Errands tab. For a Duplicant (or robot): what they can do now, best first, under the level that puts it there.
    /// For anything else: the errands waiting on it, each with who may come, best first.
    /// </summary>
    internal sealed class PcSelectionErrands
    {
        private const int MaxErrands = 40;
        private const int MaxPeople = 6;
        private const int NextErrands = 3;

        private struct Errand
        {
            public Chore Chore;
            public object Data;
            public int Count;
        }

        private readonly List<Errand> list = new List<Errand>();
        private readonly List<Chore.Precondition.Context> contexts = new List<Chore.Precondition.Context>();

        // ---- A Duplicant ----

        public string Current(GameObject who)
        {
            Chore chore = CurrentChore(who);
            return chore != null ? UiText.Plain(GameUtil.GetChoreName(chore, null)) : null;
        }

        private static Chore CurrentChore(GameObject who) => who != null && who.TryGetComponent(out ChoreDriver driver) ? driver.GetCurrentChore() : null;

        public Sprite CurrentIcon(GameObject who)
        {
            Chore chore = CurrentChore(who);
            return chore != null ? Icon(chore) : null;
        }

        public string Shift(GameObject who)
        {
            Schedule schedule = who != null && who.TryGetComponent(out Schedulable schedulable) ? schedulable.GetSchedule() : null;
            return schedule != null ? schedule.GetCurrentScheduleBlock().name : string.Empty;
        }

        private static Sprite Icon(Chore chore) => chore.choreType.groups.Length > 0 ? Assets.GetSprite(chore.choreType.groups[0].sprite) : null;

        /// <summary>The errands a Duplicant could take, in the order they would.</summary>
        private void Find(ChoreConsumer consumer)
        {
            list.Clear();
            contexts.Clear();
            ChoreConsumer.PreconditionSnapshot snapshot = consumer.GetLastPreconditionSnapshot();
            if (snapshot.doFailedContextsNeedSorting)
            {
                snapshot.failedContexts.Sort();
                snapshot.doFailedContextsNeedSorting = false;
            }
            contexts.AddRange(snapshot.failedContexts);
            contexts.AddRange(snapshot.succeededContexts);
            Chore.Precondition.Context last = default(Chore.Precondition.Context);
            for (int i = contexts.Count - 1; i >= 0 && list.Count < MaxErrands; i--)
            {
                Chore.Precondition.Context context = contexts[i];
                if (context.chore == null || context.chore.target.isNull || context.chore.target.gameObject == null || !context.IsPotentialSuccess())
                {
                    continue;
                }
                if (list.Count > 0 && GameUtil.AreChoresUIMergeable(context, last))
                {
                    Errand same = list[list.Count - 1];
                    same.Count++;
                    list[list.Count - 1] = same;
                    continue;
                }
                last = context;
                list.Add(new Errand { Chore = context.chore, Data = context.data, Count = 1 });
            }
            contexts.Clear();
        }

        /// <summary>The errands waiting on an object.</summary>
        private void Find(GameObject target)
        {
            list.Clear();
            int world = target.GetMyParentWorldId();
            if (GlobalChoreProvider.Instance.choreWorldMap.TryGetValue(world, out List<Chore> chores))
            {
                foreach (Chore chore in chores)
                {
                    if (!chore.isNull && chore.gameObject == target && !Idle(chore))
                    {
                        list.Add(new Errand { Chore = chore, Count = 1 });
                    }
                }
            }
            if (GlobalChoreProvider.Instance.fetchMap.TryGetValue(world, out List<FetchChore> fetches))
            {
                foreach (FetchChore chore in fetches)
                {
                    if (!chore.isNull && chore.gameObject == target && !Idle(chore))
                    {
                        list.Add(new Errand { Chore = chore, Count = 1 });
                    }
                }
            }
        }

        /// <summary>A place offers its personal needs (learn a skill, a toilet) all the time: no errand until someone comes for it.</summary>
        private static bool Idle(Chore chore) => chore.masterPriority.priority_class == PriorityScreen.PriorityClass.personalNeeds && chore.driver == null;

        private void FindFor(GameObject target)
        {
            if (target.TryGetComponent(out MinionIdentity _) && target.TryGetComponent(out ChoreConsumer consumer))
            {
                Find(consumer);
            }
            else
            {
                Find(target);
            }
        }

        public int Shape(GameObject target)
        {
            FindFor(target);
            int n = 7;
            foreach (Errand errand in list)
            {
                n = n * 31 + errand.Chore.id + errand.Count * 7;
            }
            return n;
        }

        public bool Any(GameObject target)
        {
            FindFor(target);
            return list.Count > 0;
        }

        public int ShapeNext(GameObject target)
        {
            FindFor(target);
            int n = 7;
            for (int i = 0; i < list.Count && i < NextErrands; i++)
            {
                n = n * 31 + list[i].Chore.id + list[i].Count * 7;
            }
            return n;
        }

        public void Draw(PcPage page, GameObject target)
        {
            FindFor(target);
            if (list.Count == 0)
            {
                page.Section(null);
                page.Paragraph(PcSelectionText.NoErrands, PcTheme.Current.T2);
            }
            else if (target.TryGetComponent(out MinionIdentity _) && target.TryGetComponent(out ChoreConsumer consumer))
            {
                DrawMine(page, consumer);
            }
            else
            {
                DrawWaiting(page);
            }
        }

        private void DrawMine(PcPage page, ChoreConsumer consumer)
        {
            Chore current = consumer.choreDriver.GetCurrentChore();
            if (current != null && !current.target.isNull)
            {
                page.Section(PcSelectionText.Now);
                DrawErrand(page, new Errand { Chore = current, Count = 1 }, UiText.Plain(current.target.gameObject.GetProperName()), true);
            }
            string group = null;
            foreach (Errand errand in list)
            {
                string now = Group(consumer, errand.Chore);
                if (now != group)
                {
                    group = now;
                    page.Section(now);
                }
                DrawErrand(page, errand, UiText.Plain(errand.Chore.target.gameObject.GetProperName()), errand.Chore.driver == consumer.choreDriver);
            }
        }

        /// <summary>The first few they would take, for the Overview.</summary>
        public void DrawNext(PcPage page, GameObject target)
        {
            if (!target.TryGetComponent(out ChoreConsumer consumer))
            {
                return;
            }
            Find(consumer);
            page.Section(PcSelectionText.NextErrands);
            foreach (Errand errand in list.Take(NextErrands))
            {
                DrawErrand(page, errand, UiText.Plain(errand.Chore.target.gameObject.GetProperName()), errand.Chore.driver == consumer.choreDriver);
            }
            if (list.Count == 0)
            {
                page.Paragraph(PcSelectionText.NoErrands, PcTheme.Current.T2);
            }
        }

        /// <summary>The first errand waiting on a building and who comes for it; a click opens the Errands.</summary>
        public void DrawFirst(PcPage page, GameObject target, System.Action open)
        {
            Find(target);
            if (list.Count == 0)
            {
                return;
            }
            Errand first = First();
            int more = list.Count - 1;
            string name = UiText.Plain(GameUtil.GetChoreName(first.Chore, first.Data)) + (more > 0 ? " +" + more : string.Empty);
            string who = Who(first.Chore, out bool trouble);
            Color colour = trouble ? PcTheme.Current.Att : PcTheme.Current.T2;
            page.Section(null);
            page.Thing(Icon(first.Chore) ?? Assets.GetSprite("icon_errand_operate"), PcTheme.Current.T1, name, () => who, null, () => colour, null, open, true);
        }

        /// <summary>The one someone is at, else the most urgent.</summary>
        private Errand First()
        {
            return list.OrderByDescending(errand => errand.Chore.driver != null).ThenByDescending(errand => errand.Chore.masterPriority.priority_class).ThenByDescending(errand => errand.Chore.masterPriority.priority_value).First();
        }

        private static string Who(Chore chore, out bool trouble)
        {
            trouble = false;
            if (chore.driver != null)
            {
                return UiText.Plain(chore.driver.GetProperName());
            }
            if (Able(chore).Count > 0)
            {
                return PcSelectionText.Waiting;
            }
            if (chore is FetchChore fetch && !Exists(fetch))
            {
                trouble = true;
                return string.Format(PcSelectionText.NoneToBring, Names(fetch));
            }
            Dictionary<string, List<string>> reasons = Reasons(chore, out bool later);
            trouble = !later;
            return later ? (string)PcSelectionText.Waiting
                : string.Format(PcSelectionText.Subtitle, PcSelectionText.Nobody, reasons.OrderByDescending(one => one.Value.Count).First().Key);
        }

        private const float WhoSeconds = 1f;
        private int whoShape;
        private int whoOf;
        private float whoTime;

        /// <summary>A number that changes with the first errand and who comes for it.</summary>
        public int ShapeWaiting(GameObject target)
        {
            Find(target);
            if (list.Count == 0)
            {
                return 0;
            }
            Errand first = First();
            int of = first.Chore.id * 31 + list.Count;
            // Asking everyone takes time in a large colony.
            if (of != whoOf || Time.unscaledTime - whoTime > WhoSeconds)
            {
                whoOf = of;
                whoTime = Time.unscaledTime;
                whoShape = of * 31 + Who(first.Chore, out _).GetHashCode();
            }
            return whoShape;
        }

        /// <summary>What puts an errand where it is: a need or an emergency, else the Duplicant's level for its type.</summary>
        private static string Group(ChoreConsumer consumer, Chore chore)
        {
            PriorityScreen.PriorityClass kind = chore.masterPriority.priority_class;
            return kind == PriorityScreen.PriorityClass.basic
                ? JobsTableScreen.priorityInfo[consumer.GetPersonalPriority(chore.choreType)].name
                : MinionTodoSideScreen.priorityInfo.First(info => info.priority == (int)kind).name;
        }

        private static void DrawErrand(PcPage page, Errand errand, string detail, bool current)
        {
            PcTheme t = PcTheme.Current;
            Chore chore = errand.Chore;
            string number = chore.masterPriority.priority_class == PriorityScreen.PriorityClass.basic ? chore.masterPriority.priority_value.ToString()
                : chore.masterPriority.priority_class == PriorityScreen.PriorityClass.topPriority ? PcToolsText.TopPriorityMark : string.Empty;
            float y = page.Y;
            string name = UiText.Plain(GameUtil.GetChoreName(chore, errand.Data)) + (errand.Count > 1 ? " ×" + errand.Count : string.Empty);
            page.Row(name, () => detail, t.T3, null, null, () =>
            {
                if (!chore.isNull && chore.target.gameObject != null)
                {
                    GameUtil.FocusCamera(chore.target.gameObject.transform.position);
                }
            }, 36f);
            if (number.Length > 0)
            {
                RectTransform badge = PcKit.Rect(page.Content, "Priority", PcPage.Side, y + 4f, 25f, 25f);
                UiKit.Image(badge, current ? t.Acc : PcTheme.A(t.Ink, 0.08f), PcShapes.Fill(6f, 0f));
                PcKit.Label(badge, "Number", number, 0f, 0f, 25f, 25f, 15f, current ? Color.white : t.T1, true, false, TMPro.TextAlignmentOptions.Center);
            }
        }

        private void DrawWaiting(PcPage page)
        {
            page.Section(null);
            foreach (Errand errand in list)
            {
                DrawErrand(page, errand, UiText.Plain(GameUtil.ChoreGroupsForChoreType(errand.Chore.choreType)), errand.Chore.driver != null);
                List<MinionIdentity> able = Able(errand.Chore);
                foreach (MinionIdentity who in able.Take(MaxPeople))
                {
                    ChoreConsumer consumer = who.GetComponent<ChoreConsumer>();
                    bool doing = errand.Chore.driver == consumer.choreDriver;
                    page.Row(who.GetProperName(), () => JobsTableScreen.priorityInfo[consumer.GetPersonalPriority(errand.Chore.choreType)].name, doing ? PcTheme.Current.Good : PcTheme.Current.T3,
                        PcPlaces.Face(who), null, () => SelectTool.Instance.SelectAndFocus(who.transform.position, who.GetComponent<KSelectable>()), 36f);
                }
                if (able.Count == 0)
                {
                    DrawWhyNot(page, errand.Chore);
                }
            }
        }

        /// <summary>What keeps everyone from it, the most common reason first.</summary>
        private static void DrawWhyNot(PcPage page, Chore chore)
        {
            PcTheme t = PcTheme.Current;
            if (chore is FetchChore fetch && !Exists(fetch))
            {
                page.Row(PcSelectionText.Nobody, null, null, null, null, null, 36f, 0f, t.Att);
                page.Row(string.Format(PcSelectionText.NoneToBring, Names(fetch)), null, null, null, null, null, 36f, 0f, t.T2);
                return;
            }
            Dictionary<string, List<string>> reasons = Reasons(chore, out bool later);
            page.Row(later ? PcSelectionText.Waiting : PcSelectionText.Nobody, null, null, null, null, null, 36f, 0f, later ? t.T1 : t.Att);
            foreach (KeyValuePair<string, List<string>> reason in reasons.OrderByDescending(one => one.Value.Count))
            {
                List<string> names = reason.Value;
                string count = names.Count == 1 ? names[0] : string.Format(PcSelectionText.People, names.Count);
                RectTransform row = page.Row(reason.Key, () => count, t.T3, null, null, null, 36f, 0f, t.T2);
                if (names.Count > 1)
                {
                    PcKit.Tip(row.gameObject, string.Join("\n", names));
                }
            }
        }

        /// <param name="later">Someone will come once done with what they are at, or once the same is brought elsewhere.</param>
        private static Dictionary<string, List<string>> Reasons(Chore chore, out bool later)
        {
            Dictionary<string, List<string>> reasons = new Dictionary<string, List<string>>();
            foreach (MinionIdentity who in Components.LiveMinionIdentities.Items)
            {
                if (who == null || who.GetMyParentWorldId() != chore.gameObject.GetMyParentWorldId())
                {
                    continue;
                }
                string why = WhyNot(who.GetComponent<ChoreConsumer>(), chore);
                if (why == null)
                {
                    continue;
                }
                if (!reasons.TryGetValue(why, out List<string> names))
                {
                    reasons[why] = names = new List<string>();
                }
                names.Add(who.GetProperName());
            }
            later = reasons.Count == 0 || reasons.ContainsKey(PcSelectionText.Busy) || reasons.ContainsKey(PcSelectionText.SameFirst);
            return reasons;
        }

        /// <summary>Why this Duplicant does not take it, in the game's words where it has some; null when the game has not looked.</summary>
        private static string WhyNot(ChoreConsumer consumer, Chore chore)
        {
            FetchChore fetch = chore as FetchChore;
            foreach (Chore.Precondition.Context context in consumer.GetLastPreconditionSnapshot().failedContexts)
            {
                if (context.chore != chore || context.failedPreconditionId < 0 || context.failedPreconditionId >= chore.GetPreconditions().Count)
                {
                    continue;
                }
                Chore.Precondition condition = chore.GetPreconditions()[context.failedPreconditionId].condition;
                if (condition.id == ChorePreconditions.instance.IsMoreSatisfyingEarly.id)
                {
                    return PcSelectionText.Busy;
                }
                if (fetch != null && condition.id == FetchChore.IsFetchTargetAvailable.id)
                {
                    return string.Format(PcSelectionText.CannotFetch, Names(fetch));
                }
                return string.IsNullOrEmpty(condition.description) ? null
                    : UiText.Plain(condition.description.Replace("{Selected}", chore.gameObject.GetProperName()).Replace("{Assignee}", chore.driver != null ? chore.driver.GetProperName() : string.Empty));
            }
            if (fetch == null || fetch.destination == null)
            {
                return null;
            }
            if (fetch.automatable != null && fetch.automatable.GetAutomationOnly())
            {
                return PcSelectionText.ByMachine;
            }
            // Deliveries never reach the list when the way is blocked, or when a better one brings the same (GlobalChoreProvider.UpdateFetches).
            if (consumer.navigator.GetNavigationCost(fetch.destination) == -1)
            {
                return STRINGS.DUPLICANTS.CHORES.PRECONDITIONS.CAN_MOVE_TO;
            }
            return Ahead(fetch) ? (string)PcSelectionText.SameFirst : null;
        }

        /// <summary>Some of what it asks for is on the asteroid, in reach or not.</summary>
        private static bool Exists(FetchChore fetch)
        {
            WorldInventory inventory = fetch.gameObject.GetMyWorld().worldInventory;
            return fetch.tags.Any(tag => inventory.GetTotalAmount(tag, true) > 0f);
        }

        private static string Names(FetchChore fetch)
        {
            const int most = 3;
            string names = string.Join(", ", fetch.tags.Take(most).Select(tag => UiText.Plain(tag.ProperName())));
            return fetch.tags.Count > most ? names + "…" : names;
        }

        /// <summary>Another open delivery brings the same to the same kind of place, at least as urgent.</summary>
        private static bool Ahead(FetchChore fetch)
        {
            return GlobalChoreProvider.Instance.fetchMap.TryGetValue(fetch.gameObject.GetMyParentWorldId(), out List<FetchChore> all)
                && all.Any(other => other != fetch && !other.isNull && other.driver == null && other.destination != null && other.tagsHash == fetch.tagsHash && other.choreType == fetch.choreType
                    && other.destination.fetchCategory == fetch.destination.fetchCategory && (other.masterPriority.priority_class > fetch.masterPriority.priority_class
                        || other.masterPriority.priority_class == fetch.masterPriority.priority_class && other.masterPriority.priority_value >= fetch.masterPriority.priority_value));
        }

        /// <summary>Who could take it now, by their level for it.</summary>
        private static List<MinionIdentity> Able(Chore chore)
        {
            return Components.LiveMinionIdentities.Items.Where(who => who != null && (chore.driver == who.GetComponent<ChoreDriver>() || Could(who.GetComponent<ChoreConsumer>(), chore)))
                .OrderByDescending(who => chore.driver == who.GetComponent<ChoreDriver>()).ThenByDescending(who => who.GetComponent<ChoreConsumer>().GetPersonalPriority(chore.choreType)).ToList();
        }

        private static bool Could(ChoreConsumer consumer, Chore chore)
        {
            ChoreConsumer.PreconditionSnapshot snapshot = consumer.GetLastPreconditionSnapshot();
            return snapshot.succeededContexts.Any(context => context.chore == chore) || snapshot.failedContexts.Any(context => context.chore == chore && context.IsPotentialSuccess());
        }
    }
}
