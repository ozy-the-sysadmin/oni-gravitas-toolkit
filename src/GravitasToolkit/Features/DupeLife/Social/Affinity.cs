using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace GravitasToolkit.Features.DupeLife.Social
{
    /// <summary>
    /// Affinity at breaks: Duplicants walk a little farther to relax or eat near a friend or their partner, and to keep
    /// away from a rival. Only choices the game already makes are weighted; no chore is added.
    ///
    /// Recreation: every recreation building offers a Relax chore, and Relax chores of equal recreation priority (the
    /// building's tier, lowered while its effect is recent) tie on every term of <c>Chore.Precondition.Context.CompareTo</c>
    /// until the path cost that <c>CanMoveTo</c> adds. A precondition on each Relax chore that always passes and moves that
    /// cost is therefore the narrowest lever: it never beats a better or fresher building, never touches other chore types,
    /// and the detour is capped by construction (a spot near a friend wins only while it is at most
    /// <see cref="Tuning.FriendDetourCells"/> cells farther than the best other spot). It is added in
    /// <c>ChoreProvider.AddChore</c>, which every chore passes through once.
    ///
    /// Meals: <c>EatChore.StatesInstance.GetPreferredMessStation</c> takes the first free seat of the assignment order,
    /// which ignores distance and company. A postfix keeps that seat unless one of the same assignment rank (a seat the
    /// Duplicant owns still comes first) is near a seat held by a friend or partner, or the game's seat is near a rival's;
    /// then it takes the seat with the lowest path cost after the same capped adjustment.
    ///
    /// Pull, strongest tie only: partner <see cref="Tuning.PartnerDetourCells"/>, best friend
    /// <see cref="Tuning.BestFriendDetourCells"/>, friend <see cref="Tuning.FriendDetourCells"/>; a rival pushes up to
    /// <see cref="Tuning.RivalDetourCells"/>. A friend counts from the moment they choose, while still walking there (a
    /// Relax chore is held from its start, a seat is reserved when the meal starts, before the food is fetched), so
    /// Duplicants converge on the same spot without anyone idling to wait for the other.
    ///
    /// Who relaxes where is looked up again only after a Relax chore began or ended (its begin and exit callbacks), so a
    /// friend who chose a moment ago is seen at once; each Duplicant's ties are rebuilt only when a tie changes
    /// (<see cref="PairData.TieVersion"/>). Nothing allocates per evaluation.
    /// </summary>
    internal static class Affinity
    {
        private const string PreconditionId = "DupeLife.Affinity";

        private struct Link
        {
            public int Other;
            public Tie Tie;
        }

        private struct Spot
        {
            public int Building;
            public int Cell;
            public Room Room;
        }

        private struct Held
        {
            public Tie Tie;
            public Spot Spot;
        }

        private static Chore.Precondition precondition;
        private static bool preconditionMade;
        private static ChoreType relax;

        private static readonly Dictionary<int, List<Link>> links = new Dictionary<int, List<Link>>();
        private static readonly List<Link> noLinks = new List<Link>();
        private static SocialLedger linksLedger;
        private static int linksVersion = -1;

        private static readonly Dictionary<int, Spot> relaxing = new Dictionary<int, Spot>();
        private static SocialLedger relaxingLedger;
        private static bool relaxingChanged = true;
        private static readonly Action<Chore> onRelaxChanged = _ => relaxingChanged = true;

        private static readonly List<Held> heldSeats = new List<Held>();

        /// <summary>Called when a colony is left (its objects go without OnCleanUp).</summary>
        internal static void ForgetColony()
        {
            links.Clear();
            linksLedger = null;
            linksVersion = -1;
            relaxing.Clear();
            relaxingLedger = null;
            relaxingChanged = true;
            heldSeats.Clear();
        }

        public static void Install()
        {
            DupeLifeFeature.Patch(AccessTools.Method(typeof(ChoreProvider), nameof(ChoreProvider.AddChore)), "ChoreProvider.AddChore",
                typeof(Affinity), postfix: nameof(AddChore_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(EatChore.StatesInstance), nameof(EatChore.StatesInstance.GetPreferredMessStation)),
                "EatChore.GetPreferredMessStation", typeof(Affinity), postfix: nameof(GetPreferredMessStation_Postfix));
        }

        // ---- Recreation ----

        private static void AddChore_Postfix(Chore chore)
        {
            try
            {
                relax ??= Db.Get().ChoreTypes.Relax;
                if (chore == null || chore.choreType != relax || chore.gameObject == null || chore.gameObject.TryGetComponent(out MinionIdentity _))
                {
                    return;
                }
                foreach (Chore.PreconditionInstance p in chore.GetPreconditions())
                {
                    if (p.condition.id == PreconditionId)
                    {
                        return;
                    }
                }
                if (!preconditionMade)
                {
                    precondition = new Chore.Precondition
                    {
                        id = PreconditionId,
                        description = LifeText.PreconditionAffinity,
                        // After the cheap filters and CanMoveTo; it never fails.
                        sortOrder = 100,
                        fn = RelaxCost,
                        canExecuteOnAnyThread = false,
                    };
                    preconditionMade = true;
                }
                chore.AddPrecondition(precondition);
                if (chore is StandardChoreBase standard)
                {
                    standard.onBegin += onRelaxChanged;
                }
                chore.onExit += onRelaxChanged;
            }
            catch (Exception e)
            {
                Log.WarnOnce("Affinity.AddChore", e);
            }
        }

        private static bool RelaxCost(ref Chore.Precondition.Context context, object data)
        {
            try
            {
                SocialLedger ledger = SocialLedger.Instance;
                KPrefabID self = context.consumerState.prefabid;
                if (ledger == null || self == null)
                {
                    return true;
                }
                List<Link> mine = LinksOf(ledger, self.InstanceID);
                if (mine.Count == 0 || !TrySpot(context.chore, out Spot spot))
                {
                    return true;
                }
                RefreshRelaxing(ledger);
                int pull = 0, push = 0;
                foreach (Link link in mine)
                {
                    if (relaxing.TryGetValue(link.Other, out Spot theirs))
                    {
                        Weigh(link.Tie, Share(spot, theirs), ref pull, ref push);
                    }
                }
                context.cost += (push - pull) * Tuning.PathCostPerCell;
            }
            catch (Exception e)
            {
                Log.WarnOnce("Affinity.RelaxCost", e);
            }
            return true;
        }

        /// <summary>Where a Relax chore is done: the building at its spot (multi-seat buildings work through locators).</summary>
        private static bool TrySpot(Chore chore, out Spot spot)
        {
            spot = default;
            GameObject go = chore.gameObject;
            if (go == null)
            {
                return false;
            }
            int cell = Grid.PosToCell(go);
            if (!Grid.IsValidCell(cell))
            {
                return false;
            }
            GameObject building = Grid.Objects[cell, (int)ObjectLayer.Building];
            if (building == null)
            {
                building = go;
            }
            spot = MakeSpot(building, Grid.PosToCell(building));
            return true;
        }

        private static Spot MakeSpot(GameObject building, int cell)
        {
            Room room = Game.Instance.roomProber.GetCavityForCell(cell)?.room;
            if (room != null && room.roomType == Db.Get().RoomTypes.Neutral)
            {
                room = null;
            }
            return new Spot { Building = building.GetInstanceID(), Cell = cell, Room = room };
        }

        /// <summary>The Duplicants busy with a Relax chore (walking to it or at it) and where.</summary>
        private static void RefreshRelaxing(SocialLedger ledger)
        {
            if (ledger == relaxingLedger && !relaxingChanged)
            {
                return;
            }
            relaxingLedger = ledger;
            relaxingChanged = false;
            relaxing.Clear();
            foreach (MinionIdentity m in Components.LiveMinionIdentities.Items)
            {
                if (m == null || !m.TryGetComponent(out ChoreDriver driver))
                {
                    continue;
                }
                Chore chore = driver.GetCurrentChore();
                if (chore != null && chore.choreType == relax && TrySpot(chore, out Spot spot))
                {
                    relaxing[SocialLedger.IdOf(m)] = spot;
                }
            }
        }

        // ---- Meals ----

        private static void GetPreferredMessStation_Postfix(GameObject diner, ref Assignable __result)
        {
            try
            {
                SocialLedger ledger = SocialLedger.Instance;
                if (__result == null || ledger == null || diner == null || !diner.TryGetComponent(out MinionIdentity identity)
                    || !diner.TryGetComponent(out Navigator navigator))
                {
                    return;
                }
                int me = SocialLedger.IdOf(identity);
                List<Link> mine = LinksOf(ledger, me);
                // A planned dinner seats the two together like partners, that cycle.
                int dinner = Events.LifePlanner.Running && Events.LifePlanner.Instance != null ? Events.LifePlanner.Instance.DinnerWith(me) : 0;
                if (mine.Count == 0 && dinner == 0)
                {
                    return;
                }
                List<Assignable> seats = Game.Instance.assignmentManager.GetPreferredAssignables(identity.GetSoleOwner(), navigator,
                    Db.Get().AssignableSlots.MessStation);
                heldSeats.Clear();
                foreach (Assignable seat in seats)
                {
                    if (seat.TryGetComponent(out Reservable r) && r.ReservedBy != null && r.ReservedBy != diner)
                    {
                        int other = SocialLedger.IdOf(r.ReservedBy.GetComponent<KPrefabID>());
                        bool planned = dinner != 0 && other == dinner;
                        Tie tie = Tie.Partner;
                        if (planned || TryTie(mine, other, out tie))
                        {
                            heldSeats.Add(new Held { Tie = planned ? Tie.Partner : tie, Spot = MakeSpot(seat.gameObject, Grid.PosToCell(seat)) });
                        }
                    }
                }
                if (heldSeats.Count == 0)
                {
                    return;
                }
                int rank = __result.assignee.NumOwners();
                int bestCost = SeatCost(__result, navigator, out int pull, out int push);
                bool leaveRival = push > 0;
                Assignable best = __result;
                foreach (Assignable seat in seats)
                {
                    if (seat == __result || seat.assignee == null || seat.assignee.NumOwners() != rank || !IsFree(seat, diner))
                    {
                        continue;
                    }
                    int cost = SeatCost(seat, navigator, out pull, out push);
                    if ((pull > 0 || leaveRival) && cost < bestCost)
                    {
                        best = seat;
                        bestCost = cost;
                    }
                }
                __result = best;
            }
            catch (Exception e)
            {
                Log.WarnOnce("Affinity.MessStation", e);
            }
        }

        /// <summary>The checks the game makes on a seat before it takes it.</summary>
        private static bool IsFree(Assignable seat, GameObject diner)
        {
            if (!seat.TryGetComponent(out IDiningSeat diningSeat) || !seat.TryGetComponent(out Reservable reservable) || !reservable.IsReservableBy(diner))
            {
                return false;
            }
            Operational operational = diningSeat.FindOperational();
            return operational == null || operational.IsOperational;
        }

        /// <summary>Path cost to the seat after the affinity adjustment, or int.MaxValue when it cannot be reached.</summary>
        private static int SeatCost(Assignable seat, Navigator navigator, out int pull, out int push)
        {
            pull = push = 0;
            int path = seat.GetNavigationCost(navigator);
            if (path < 0)
            {
                return int.MaxValue;
            }
            Spot spot = MakeSpot(seat.gameObject, Grid.PosToCell(seat));
            foreach (Held held in heldSeats)
            {
                Weigh(held.Tie, Share(spot, held.Spot), ref pull, ref push);
            }
            return path + (push - pull) * Tuning.PathCostPerCell;
        }

        // ---- Shared ----

        /// <summary>1 for the same building or near it, <see cref="Tuning.SameRoomShare"/> for the same built room, else 0.</summary>
        private static float Share(Spot a, Spot b)
        {
            if (a.Building == b.Building)
            {
                return 1f;
            }
            Grid.CellToXY(a.Cell, out int ax, out int ay);
            Grid.CellToXY(b.Cell, out int bx, out int by);
            if (Math.Abs(ax - bx) <= Tuning.NearCells && Math.Abs(ay - by) <= Tuning.NearRows)
            {
                return 1f;
            }
            return a.Room != null && a.Room == b.Room ? Tuning.SameRoomShare : 0f;
        }

        /// <summary>The strongest pull (friend or partner) and the strongest push (rival), in cells; they do not add up.</summary>
        private static void Weigh(Tie tie, float share, ref int pull, ref int push)
        {
            if (share <= 0f)
            {
                return;
            }
            switch (tie)
            {
                case Tie.Partner: pull = Math.Max(pull, (int)(Tuning.PartnerDetourCells * share)); break;
                case Tie.BestFriend: pull = Math.Max(pull, (int)(Tuning.BestFriendDetourCells * share)); break;
                case Tie.Friend: pull = Math.Max(pull, (int)(Tuning.FriendDetourCells * share)); break;
                case Tie.Rival: push = Math.Max(push, (int)(Tuning.RivalDetourCells * share)); break;
            }
        }

        private static bool TryTie(List<Link> mine, int other, out Tie tie)
        {
            foreach (Link link in mine)
            {
                if (link.Other == other)
                {
                    tie = link.Tie;
                    return true;
                }
            }
            tie = Tie.None;
            return false;
        }

        /// <summary>A Duplicant's friends, partner and rivals (InstanceIDs).</summary>
        private static List<Link> LinksOf(SocialLedger ledger, int id)
        {
            if (ledger != linksLedger || PairData.TieVersion != linksVersion)
            {
                linksLedger = ledger;
                linksVersion = PairData.TieVersion;
                foreach (List<Link> list in links.Values)
                {
                    list.Clear();
                }
                foreach (PairData p in ledger.Pairs)
                {
                    if (p.Tie != Tie.None)
                    {
                        Add(p.A, p.B, p.Tie);
                        Add(p.B, p.A, p.Tie);
                    }
                }
            }
            return links.TryGetValue(id, out List<Link> found) ? found : noLinks;
        }

        private static void Add(int id, int other, Tie tie)
        {
            if (!links.TryGetValue(id, out List<Link> list))
            {
                list = new List<Link>();
                links[id] = list;
            }
            list.Add(new Link { Other = other, Tie = tie });
        }
    }
}
