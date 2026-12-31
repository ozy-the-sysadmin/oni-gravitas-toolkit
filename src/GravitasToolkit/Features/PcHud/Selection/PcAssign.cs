using System;
using System.Collections.Generic;
using System.Linq;
using OniKit.Ui;
using STRINGS;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Who uses a bed or wears a suit (the game's AssignableSideScreen): one row each, with what they already have. On the
    /// first tab of an item, among the settings of a building.
    /// </summary>
    internal static class PcAssign
    {
        private sealed class Person
        {
            public MinionAssignablesProxy Who;
            public string Name;

            /// <summary>What they have in the same place now.</summary>
            public string Has;
            public bool Owner, Near, Can;

            /// <summary>For a cot: how hurt they are.</summary>
            public Health Health;
        }

        /// <summary>The Duplicants on other asteroids are listed.</summary>
        private static bool far;

        private static readonly Comparison<Person> byName = (a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCulture);

        /// <summary>For a cot, the worst hurt first.</summary>
        private static readonly Comparison<Person> byHealth = (a, b) =>
        {
            int order = (a.Health != null ? a.Health.percent() : 1f).CompareTo(b.Health != null ? b.Health.percent() : 1f);
            return order != 0 ? order : byName(a, b);
        };

        private static PcTheme T => PcTheme.Current;

        private static AssignmentGroup Everyone => global::Game.Instance.assignmentManager.assignment_groups["public"];

        public static void Reset() => far = false;

        /// <summary>Not a building: the list stands on the first tab.</summary>
        public static bool OnItem(GameObject target)
        {
            return target.TryGetComponent(out Assignable item) && item.CanBeAssigned && !target.TryGetComponent(out Building _) && !target.TryGetComponent(out AssignmentGroupController _);
        }

        public static int Shape(GameObject target)
        {
            if (!target.TryGetComponent(out Assignable item))
            {
                return 0;
            }
            int n = 0;
            foreach (Assignable one in Pile(item))
            {
                n = n * 31 + (one.assignee != null ? one.assignee.GetHashCode() : 1);
            }
            n = n * 31 + (RoomOf(item)?.GetHashCode() ?? 0);
            foreach (Person one in People(item, Pile(item)))
            {
                n = ((n * 31 + one.Name.GetHashCode()) * 31 + (one.Has ?? string.Empty).GetHashCode()) * 31 + (one.Near ? 1 : 0) + (one.Can ? 2 : 0);
            }
            return n;
        }

        public static void Draw(PcPage page, GameObject target, System.Action redraw)
        {
            Assignable item = target.GetComponent<Assignable>();
            bool worn = target.TryGetComponent(out Equippable _);
            string caption = worn ? PcSelectionText.WornBy : PcSelectionText.UsedBy;
            page.Section(null);
            Room room = RoomOf(item);
            if (room != null)
            {
                page.Caption(caption, page.Y);
                page.Space(27f);
                Row(page, null, room.GetProperName(), null, item.assignee == room, true, null, () => Give(item, room, redraw));
                return;
            }
            List<Assignable> pile = Pile(item);
            bool several = pile.Count > 1;
            Assignable free = pile.Find(one => one.assignee == null);
            float left = page.Caption(caption, page.Y + 9f) + 14f;
            if (several)
            {
                string given = string.Format(PcSelectionText.GivenOf, pile.Count(one => one.assignee != null), pile.Count);
                LocText count = PcKit.Label(page.Content, "Given", given, PcPage.Side + left - 4f, page.Y, 120f, 36f, 16f, T.T0, true);
                left += PcKit.Width(count, given) + 10f;
            }
            string search = PcSettings.DrawSearch(page, PcSelectionText.FindDuplicant, left, redraw);
            List<Person> people = People(item, pile);
            if (search.Length > 0)
            {
                people.RemoveAll(one => !DuplicantListSearch.Matches(one.Name, search));
                if (people.Count == 0)
                {
                    page.Paragraph(PcSelectionText.NoDuplicant, T.T2);
                }
            }
            else if (item.canBePublic)
            {
                Row(page, null, PcSelectionText.Everyone, null, item.assignee == Everyone, true, null, () => Give(item, Everyone, redraw));
            }
            else if (!several)
            {
                Row(page, null, PcSelectionText.NobodyYet, null, item.assignee == null, true, null, () => Give(item, null, redraw));
            }
            // Those who have another one after the others, greyed: a click still moves them here.
            foreach (Person one in people.Where(one => one.Near && one.Can).OrderBy(one => one.Has != null))
            {
                // As in the game, a click on the one who has it takes it back.
                Assignable theirs = one.Owner ? pile.Find(thing => ReferenceEquals(thing.assignee, one.Who)) : free ?? (several ? null : item);
                Row(page, one, one.Name, one.Has, one.Owner, theirs != null, Tip(item, one),
                    theirs != null ? () => Give(theirs, one.Owner ? null : one.Who, redraw) : (System.Action)null);
            }
            List<Person> away = people.Where(one => !one.Near).ToList();
            bool open = far || search.Length > 0;
            if (away.Count > 0)
            {
                if (search.Length == 0)
                {
                    RectTransform row = page.Thing(null, null, PcSelectionText.OtherAsteroids, () => away.Count.ToString(), null, click: () =>
                    {
                        far = !far;
                        redraw();
                    }, opens: true, line: true, bare: true);
                    row.Find("Opens").localEulerAngles = new Vector3(0f, 0f, open ? -90f : 0f);
                }
                foreach (Person one in away.Where(one => open))
                {
                    Row(page, one, one.Name, search.Length > 0 ? (string)PcSelectionText.OtherAsteroid : one.Has, false, false, null, null);
                }
            }
            foreach (Person one in people.Where(one => one.Near && !one.Can))
            {
                Row(page, one, one.Name, worn ? PcSelectionText.CannotWear : one.Health != null && one.Health.percent() >= 1f ? null : (string)PcSelectionText.CannotUse, false, false, Tip(item, one), null);
            }
        }

        private static void Row(PcPage page, Person one, string name, string has, bool on, bool can, string tip, System.Action click)
        {
            Health health = one?.Health;
            Func<string> value = has == null ? (Func<string>)null : () => "<size=14.5>" + has + "</size>";
            if (health != null)
            {
                string before = has == null ? string.Empty : "<size=14.5>" + has + "</size>   ";
                value = () => health == null ? string.Empty : before + TriageCots.Percent(health);
            }
            page.Thing(one != null ? Face(one.Who) : null, null, name, null, value, null, () => T.T2, click,
                choice: on, dim: !can || has != null, tip: tip ?? (can && has != null ? (string)PcSelectionText.MoveHere : null), bare: one == null);
        }

        private static string Tip(Assignable item, Person one)
        {
            Ownables owner = item.customAssignablesUITooltipFunc != null ? one.Who.GetSoleOwner() : null;
            return owner != null ? item.customAssignablesUITooltipFunc(owner) : null;
        }

        public static Sprite Face(MinionAssignablesProxy who)
        {
            HashedString id = who.target is MinionIdentity live ? live.personalityResourceId : who.target is StoredMinionIdentity stored ? stored.personalityResourceId : HashedString.Invalid;
            return PcPlaces.Face(id);
        }

        public static int PileSize(GameObject target)
        {
            return target.TryGetComponent(out Equippable item) && item.CanBeAssigned ? Pile(item).Count : 1;
        }

        /// <summary>
        /// The same clothes or suits lying in the same place: one card stands for them all. The selected one is last, so it
        /// is given last: the card closes when its item is put on.
        /// </summary>
        private static List<Assignable> Pile(Assignable item)
        {
            List<Assignable> pile = new List<Assignable>();
            if (item is Equippable && item.TryGetComponent(out Pickupable thing) && thing.objectLayerListItem != null)
            {
                Tag kind = item.PrefabID();
                string name = item.GetProperName();
                GameObject first = Grid.Objects[Grid.PosToCell(item), (int)ObjectLayer.Pickupables];
                ObjectLayerListItem next = first != null && first.TryGetComponent(out Pickupable top) ? top.objectLayerListItem : null;
                for (; next != null; next = next.nextItem)
                {
                    if (next.gameObject != null && next.gameObject != item.gameObject && next.gameObject.TryGetComponent(out Equippable other)
                        && other.PrefabID() == kind && other.CanBeAssigned && other.GetProperName() == name)
                    {
                        pile.Add(other);
                    }
                }
            }
            pile.Add(item);
            return pile;
        }

        /// <summary>Unassigned first, like the game: a bed or a table then goes back to everyone by itself.</summary>
        private static void Give(Assignable item, IAssignableIdentity to, System.Action redraw)
        {
            if (item == null || to != null && item.assignee == to)
            {
                return;
            }
            if (to == null)
            {
                TriageCots.TakenBack(item);
            }
            item.Unassign();
            if (to != null && !to.IsNull())
            {
                item.Assign(to);
            }
            redraw();
        }

        /// <summary>The room that decides, for a bed or a table in a room meant for something else.</summary>
        private static Room RoomOf(Assignable item)
        {
            if (item.TryGetComponent(out Equippable _) || item.HasTag(GameTags.NotRoomAssignable))
            {
                return null;
            }
            Room room = global::Game.Instance.roomProber.GetRoomOfGameObject(item.gameObject);
            RoomConstraints.Constraint main = room?.roomType.primary_constraint;
            return main != null && !main.building_criteria(item.GetComponent<KPrefabID>()) ? room : null;
        }

        private static List<Person> People(Assignable item, List<Assignable> pile)
        {
            List<Person> people = new List<Person>();
            int world = item.GetMyWorldId();
            bool cot = item.TryGetComponent(out Clinic _);
            foreach (MinionAssignablesProxy who in Components.MinionAssignablesProxy.Items)
            {
                GameObject body = who != null && who.target != null && !who.target.IsNull() ? who.GetTargetGameObject() : null;
                if (body == null)
                {
                    continue;
                }
                bool owner = pile.Exists(one => ReferenceEquals(one.assignee, who));
                people.Add(new Person
                {
                    Who = who,
                    Name = who.GetProperName(),
                    Owner = owner,
                    Near = owner || body.GetMyWorldId() == world || body.IsMyParentWorld(item.gameObject),
                    Can = owner || item.CanAssignTo(who),
                    Has = owner ? null : Has(who, item, pile.Count > 1),
                    Health = cot ? TriageCots.HealthOf(who) : null,
                });
            }
            people.Sort(cot ? byHealth : byName);
            return people;
        }

        /// <summary>What fills the same place, when no place is free.</summary>
        private static string Has(MinionAssignablesProxy who, Assignable item, bool several)
        {
            string name = null;
            foreach (Assignables things in who.GetComponents<Assignables>())
            {
                AssignableSlotInstance[] places = things.GetSlots(item.slot);
                if (places != null && places.All(place => place.IsAssigned()))
                {
                    Assignable had = places[0].assignable;
                    bool same = several && had is Equippable { isEquipped: true } && had.PrefabID() == item.PrefabID();
                    name = same ? (string)PcSelectionText.WearsOne : UiText.Plain(had.GetProperName());
                }
            }
            return name;
        }
    }
}
