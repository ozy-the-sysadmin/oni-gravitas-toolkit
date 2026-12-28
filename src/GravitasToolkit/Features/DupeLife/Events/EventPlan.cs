using System.Collections.Generic;
using GravitasToolkit.Features.DupeLife.Social;
using Klei.AI;
using UnityEngine;

namespace GravitasToolkit.Features.DupeLife.Events
{
    /// <summary>
    /// An event being planned, or a planned one being changed: the choices there are, those made, and what "Plan it" does.
    /// Drawn by the plan window and by the PC interface's Colony life.
    /// </summary>
    internal sealed class EventPlan
    {
        public static readonly EventKind[] Kinds = { EventKind.Party, EventKind.Dinner, EventKind.Celebration };

        public readonly List<Room> Rooms = new List<Room>();
        public readonly List<MinionIdentity> Dupes = new List<MinionIdentity>();
        /// <summary>The Duplicants, best cook first.</summary>
        public readonly List<MinionIdentity> Bakers = new List<MinionIdentity>();
        public readonly List<CakeVariant> Cakes = CakeVariants.Available();

        public EventKind Kind = EventKind.Party;
        /// <summary>The game's cycle index (shown plus one).</summary>
        public int Cycle;
        public int RoomIndex, WhoIndex, OtherIndex;
        /// <summary>0: any cook, any cake; else one more than the place in the list.</summary>
        public int BakerIndex, CakeIndex;

        private EventPlan(int cycle)
        {
            Cycle = cycle;
        }

        /// <summary>The planned event being changed, or null for a new one.</summary>
        public PlannedEvent Editing { get; private set; }

        public bool NeedsCake => Kind != EventKind.Dinner;

        public Room Room => RoomIndex >= 0 && RoomIndex < Rooms.Count ? Rooms[RoomIndex] : null;

        public MinionIdentity Who => At(Dupes, WhoIndex);

        public MinionIdentity Other => At(Dupes, OtherIndex);

        public MinionIdentity Baker => At(Bakers, BakerIndex - 1);

        /// <summary>The cake that would be baked now.</summary>
        public CakeVariant Cake => CakeVariants.Pick(CakeIndex > 0 ? Cakes[CakeIndex - 1].Id : "", World);

        /// <summary>The world of the chosen room, else the one looked at.</summary>
        public int World => Room != null ? Grid.WorldIdx[LifePlanner.CellIn(Room)] : ClusterManager.Instance != null ? ClusterManager.Instance.activeWorldId : 0;

        /// <summary>What still keeps it from being planned, or null.</summary>
        public string Problem => NeedsCake && Room == null ? (string)LifeText.PlanNoRoom
            : Kind == EventKind.Dinner && (Who == null || Other == null || Who == Other) ? (string)LifeText.PlanNeedTwo : null;

        public bool CanPlan => Problem == null && (Kind != EventKind.Celebration || Who != null);

        /// <summary>What the event does for those who come.</summary>
        public string Effect(string company)
        {
            switch (Kind)
            {
                case EventKind.Party: return string.Format(LifeText.PlanEffectParty, company, LifePlanner.BonusCycles);
                case EventKind.Celebration: return string.Format(LifeText.PlanEffectCelebration, Who != null ? Who.GetProperName() : "", company);
                default: return string.Format(LifeText.PlanEffectDinner, company);
            }
        }

        /// <summary>The player's own event of a cycle, which a click there opens; null when there is none.</summary>
        public static PlannedEvent OwnOn(int cycle)
        {
            foreach (PlannedEvent p in LifePlanner.Instance.Plans)
            {
                if (!p.Standing && p.Cycle == cycle && p.Kind != EventKind.Memorial && (LifePlanner.CakeArt || !p.NeedsCake))
                {
                    return p;
                }
            }
            return null;
        }

        /// <summary>A plan for a cycle (the game's index), or the player's event already there; null while events are off.</summary>
        public static EventPlan On(int cycle)
        {
            if (!LifePlanner.Running || LifePlanner.Instance == null)
            {
                return null;
            }
            int today = SocialLedger.Cycle;
            EventPlan plan = new EventPlan(Mathf.Clamp(cycle, today, today + Ui.LifeBoard.CalendarDays - 1))
            {
                Kind = LifePlanner.CakeArt ? EventKind.Party : EventKind.Dinner,
            };
            plan.Editing = OwnOn(plan.Cycle);
            plan.Gather();
            return plan;
        }

        /// <summary>Reads the Recreation Rooms again (the game makes them anew when walls change); the chosen one stays.</summary>
        public void ReadRooms()
        {
            int cell = Room != null ? LifePlanner.CellIn(Room) : Grid.InvalidCell;
            Rooms.Clear();
            Rooms.AddRange(LifePlanner.RecRooms());
            RoomIndex = Mathf.Max(0, Rooms.IndexOf(LifePlanner.RecRoomAt(cell)));
        }

        private static MinionIdentity At(List<MinionIdentity> list, int index)
        {
            MinionIdentity who = index >= 0 && index < list.Count ? list[index] : null;
            return who != null ? who : null;
        }

        private void Gather()
        {
            ReadRooms();
            foreach (MinionIdentity m in Components.LiveMinionIdentities.Items)
            {
                if (m != null)
                {
                    Dupes.Add(m);
                }
            }
            Dupes.Sort((a, b) => string.CompareOrdinal(a.GetProperName(), b.GetProperName()));
            Bakers.AddRange(Dupes);
            Bakers.Sort((a, b) => Cooking(b).CompareTo(Cooking(a)));
            OtherIndex = Dupes.Count > 1 ? 1 : 0;
            // A dinner starts on the first partners, if there are any.
            SocialLedger ledger = SocialLedger.Instance;
            if (ledger != null)
            {
                foreach (PairData p in ledger.Pairs)
                {
                    int a = IndexOf(Dupes, p.A), b = IndexOf(Dupes, p.B);
                    if (p.Tie == Tie.Partner && a >= 0 && b >= 0)
                    {
                        WhoIndex = a;
                        OtherIndex = b;
                        break;
                    }
                }
            }
            if (Editing != null)
            {
                Kind = Editing.Kind;
                RoomIndex = Mathf.Max(0, Rooms.IndexOf(LifePlanner.RecRoomAt(Editing.Cell)));
                WhoIndex = Keep(Editing.Who, WhoIndex);
                OtherIndex = Keep(Editing.Other, OtherIndex);
                CakeIndex = Cakes.FindIndex(v => v.Id == Editing.Cake) + 1;
                BakerIndex = Editing.Baker != 0 ? IndexOf(Bakers, Editing.Baker) + 1 : 0;
            }
        }

        private int Keep(int id, int otherwise)
        {
            int at = id != 0 ? IndexOf(Dupes, id) : -1;
            return at >= 0 ? at : otherwise;
        }

        private static int IndexOf(List<MinionIdentity> list, int id) => list.FindIndex(m => SocialLedger.IdOf(m) == id);

        public static int Cooking(MinionIdentity m)
        {
            AttributeInstance a = m.GetAttributes()?.Get(Db.Get().Attributes.Cooking);
            return a != null ? Mathf.RoundToInt(a.GetTotalValue()) : 0;
        }

        /// <summary>The Duplicants on the event's world.</summary>
        public int OnWorld()
        {
            int world = World;
            return Dupes.FindAll(m => m != null && m.GetMyWorldId() == world).Count;
        }

        /// <summary>The living friends, best friend and partner of the one celebrated.</summary>
        public int Friends()
        {
            SocialLedger ledger = SocialLedger.Instance;
            if (ledger == null || Who == null)
            {
                return 0;
            }
            int id = SocialLedger.IdOf(Who), count = 0;
            Dictionary<int, MinionIdentity> live = SocialLedger.LiveById();
            foreach (PairData p in ledger.Pairs)
            {
                if (p.Involves(id) && live.ContainsKey(p.Other(id)) && (p.Tie == Tie.Friend || p.Tie == Tie.BestFriend || p.Tie == Tie.Partner))
                {
                    count++;
                }
            }
            return count;
        }

        /// <summary>Up to two kinds of recreation building in a room, to tell rooms apart.</summary>
        public static string BuildingsOf(Room room)
        {
            List<string> names = new List<string>();
            foreach (KPrefabID b in room.buildings)
            {
                if (b != null && b.HasTag(RoomConstraints.ConstraintTags.RecBuilding))
                {
                    string n = b.GetProperName();
                    if (!names.Contains(n))
                    {
                        names.Add(n);
                    }
                }
            }
            if (names.Count > 2)
            {
                names.RemoveRange(2, names.Count - 2);
                names.Add("…");
            }
            return string.Join(", ", names.ToArray());
        }

        /// <summary>Plans the event, or saves the one being changed; false when something is missing.</summary>
        public bool Confirm()
        {
            LifePlanner planner = LifePlanner.Instance;
            ReadRooms();
            if (!CanPlan || planner == null)
            {
                return false;
            }
            PlannedEvent p = Editing != null && planner.Find(Editing.Id) != null ? Editing : null;
            if (p != null && p.Kind != Kind)
            {
                planner.Remove(p.Id);
                p = null;
            }
            if (p == null)
            {
                p = planner.Add(Kind, Cycle);
            }
            else if (p.Cycle != Cycle && !p.Running)
            {
                // Moving an event takes back a cake already placed (its ingredients drop), so it is baked again in time.
                if (Cycle > p.Cycle)
                {
                    planner.CakeOf(p.Id)?.Remove();
                }
                p.Cycle = Cycle;
            }
            if (NeedsCake && LifePlanner.RecRoomAt(p.Cell) != Room)
            {
                planner.CakeOf(p.Id)?.Remove();
                p.Cell = LifePlanner.CellIn(Room);
            }
            p.Who = Kind == EventKind.Party ? 0 : SocialLedger.IdOf(Who);
            p.Other = Kind == EventKind.Dinner ? SocialLedger.IdOf(Other) : 0;
            p.Baker = NeedsCake ? SocialLedger.IdOf(Baker) : 0;
            string chosen = CakeIndex > 0 && NeedsCake ? Cakes[CakeIndex - 1].Id : "";
            DupeLifeCake placed = planner.CakeOf(p.Id);
            if (placed != null && chosen.Length > 0 && placed.Variant != chosen && !p.Running)
            {
                // Another kind of cake: the one placed drops its ingredients and the new kind is baked.
                placed.Remove();
            }
            p.Cake = chosen;
            return true;
        }

        public void CallOff()
        {
            if (Editing != null)
            {
                LifePlanner.Instance?.Remove(Editing.Id);
            }
        }
    }
}
