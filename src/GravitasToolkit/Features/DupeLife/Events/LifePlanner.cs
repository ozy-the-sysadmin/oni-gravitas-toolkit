using System;
using System.Collections.Generic;
using GravitasToolkit.Features.DupeLife.Life;
using GravitasToolkit.Features.DupeLife.Social;
using Klei.AI;
using KSerialization;
using TUNING;
using UnityEngine;

namespace GravitasToolkit.Features.DupeLife.Events
{
    /// <summary>Who an order includes. Saved by number.</summary>
    public enum GuestOrder
    {
        Off = 0,
        Friends = 1,
        Everyone = 2,
    }

    /// <summary>
    /// The colony's planned events and standing orders, on the SaveGame object (added while Parties is on, kept inert
    /// where a save holds one; a save loads without the mod).
    ///
    /// A party or a celebration needs a Recreation Room and a party cake: the cycle before, the cake is placed in the room
    /// and baked (Klei's <c>PartyCake</c>: Mush Bars fetched, then a Cook chore in work time). On the day, once the cake is
    /// ready, party spots come out in the room (any kind of cake will do: <see cref="CakeVariants"/>); guests on downtime walk to them, chat and dance (Klei's
    /// <c>PartyPointWorkable</c>, see <see cref="GatheringChore"/>). Each guest's first visit counts once: a Company day
    /// event and the game's own <c>RecentlyPartied</c> (less stress gain, no morale), at most once per guest every
    /// <see cref="BonusCycles"/> cycles. At the end of the cycle the cake is eaten and the chronicle notes who came. No
    /// cake, no room or nobody on downtime: the event moves to the next cycle (the cake waits). Red alert keeps everyone
    /// at work.
    ///
    /// A dinner (planned, or a partnership anniversary) counts when both eat in the same room that cycle; affinity seats
    /// them together. A memorial follows a death: on their next break the friends (or everyone) gather at the grave and
    /// mourn with the game's anims. Print days are run by the presence check, which reads <see cref="PrintDays"/>.
    ///
    /// Nothing here notifies or opens a window; everything shows in the colony screen.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class LifePlanner : KMonoBehaviour, ISim1000ms
    {
        public const int BonusCycles = 5;
        public const int MemorialWaitCycles = 5;
        public const int MaxPartySpots = 12;
        public const int MaxMemorialSpots = 7;
        public const int MemorialReach = 3;
        public const string RecentlyPartied = "RecentlyPartied";

        public static LifePlanner Instance { get; private set; }

        /// <summary>Parties need the Social part (celebrations and memorials read the ties).</summary>
        public static bool Running => LifeOptions.Parties && LifeOptions.Social;

        /// <summary>
        /// Parties and celebrations have a cake, drawn with Klei's <c>cake_kanim</c>, which is in the Frosty Planet Pack's
        /// asset bundle: the game loads it, for every colony, only while that DLC is subscribed and enabled
        /// (<c>BundledAssetsLoader</c>). Without it the cake events are not offered and planned ones wait, inert.
        /// </summary>
        public static bool CakeArt => CakeArtForTest ?? DlcManager.IsContentSubscribed(DlcManager.DLC2_ID);

        /// <summary>Forces <see cref="CakeArt"/> (tests); null reads the game.</summary>
        public static bool? CakeArtForTest { get; set; }

        /// <summary>Parties and celebrations run and are offered.</summary>
        public static bool Cakes => Running && CakeArt;

        [Serialize] private List<PlannedEvent> plans = new List<PlannedEvent>();
        [Serialize] private int nextId = 1;
        [Serialize] private int lastDay = -1;
        [Serialize] private int anniversaryDay = -1;
        [Serialize] private int printDays = (int)GuestOrder.Friends;
        [Serialize] private bool anniversaries = true;
        [Serialize] private int memorials = (int)GuestOrder.Friends;
        [Serialize] private int regularEvery;
        [Serialize] private int regularFrom = -1;
        [Serialize] private List<int> bonusIds = new List<int>();
        [Serialize] private List<int> bonusCycles = new List<int>();

        private readonly Dictionary<int, List<GameObject>> spots = new Dictionary<int, List<GameObject>>();
        private readonly List<int> cells = new List<int>();
        private int ticks;

        public IReadOnlyList<PlannedEvent> Plans => plans;

        public GuestOrder PrintDays => (GuestOrder)printDays;

        public bool Anniversaries => anniversaries;

        public GuestOrder Memorials => (GuestOrder)memorials;

        /// <summary>0 (off), 5 or 10 cycles.</summary>
        public int RegularEvery => regularEvery;

        /// <summary>The print-day order in force: the planner's, or Everyone (the behaviour without parties) when parties are off.</summary>
        public static GuestOrder PrintDayOrder => Running && Instance != null ? Instance.PrintDays : GuestOrder.Everyone;

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Instance = this;
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            plans.RemoveAll(p => p == null);
            foreach (PlannedEvent p in plans)
            {
                p.Guests ??= new List<int>();
                p.Came ??= new List<int>();
            }
            bonusIds ??= new List<int>();
            bonusCycles ??= new List<int>();
            if (bonusIds.Count != bonusCycles.Count)
            {
                bonusIds.Clear();
                bonusCycles.Clear();
            }
        }

        protected override void OnCleanUp()
        {
            foreach (int id in new List<int>(spots.Keys))
            {
                ClearSpots(id);
            }
            if (Instance == this)
            {
                Instance = null;
            }
            base.OnCleanUp();
        }

        private static int Cycle => SocialLedger.Cycle;

        // ---- Orders ----

        public void SetPrintDays(GuestOrder order) => printDays = (int)order;

        public void SetAnniversaries(bool on) => anniversaries = on;

        public void SetMemorials(GuestOrder order) => memorials = (int)order;

        /// <summary>Every 5 or 10 cycles, or 0 for none. The next regular party comes that many cycles from today.</summary>
        public void SetRegularEvery(int every)
        {
            if (every == regularEvery)
            {
                return;
            }
            regularEvery = every;
            regularFrom = Cycle;
            for (int i = plans.Count - 1; i >= 0; i--)
            {
                if (plans[i].Standing && plans[i].Kind == EventKind.Party && !plans[i].Running)
                {
                    Remove(plans[i].Id);
                }
            }
            PlanRegular(Cycle, CakeArt);
        }

        // ---- Plans ----

        public PlannedEvent Find(int id)
        {
            for (int i = 0; i < plans.Count; i++)
            {
                if (plans[i].Id == id)
                {
                    return plans[i];
                }
            }
            return null;
        }

        /// <summary>Plans an event; the caller fills the rest before the next second. Returns it.</summary>
        public PlannedEvent Add(EventKind kind, int cycle)
        {
            PlannedEvent p = new PlannedEvent { Id = nextId++, Kind = kind, Cycle = cycle };
            plans.Add(p);
            return p;
        }

        /// <summary>Calls an event off: its spots go, and a cake drops its Mush Bars where it stood.</summary>
        public void Remove(int id)
        {
            PlannedEvent p = Find(id);
            if (p == null)
            {
                return;
            }
            ClearSpots(id);
            CakeOf(id)?.Remove();
            plans.Remove(p);
        }

        /// <summary>Cycles until the next party or celebration (0 = today), or -1 when none is planned.</summary>
        public int CyclesToParty()
        {
            int best = -1, today = Cycle;
            if (!CakeArt)
            {
                return best;
            }
            foreach (PlannedEvent p in plans)
            {
                if (p.NeedsCake)
                {
                    int d = Math.Max(0, p.Cycle - today);
                    best = best < 0 ? d : Math.Min(best, d);
                }
            }
            return best;
        }

        public DupeLifeCake CakeOf(int planId)
        {
            foreach (DupeLifeCake c in DupeLifeCake.Live)
            {
                if (c != null && c.PlanId == planId)
                {
                    return c;
                }
            }
            return null;
        }

        // ---- Each second ----

        public void Sim1000ms(float dt)
        {
            if (!Running)
            {
                return;
            }
            try
            {
                int today = Cycle;
                bool cakes = CakeArt;
                if (lastDay < 0)
                {
                    lastDay = today;
                }
                if (today != lastDay)
                {
                    NewDay(today, cakes);
                    lastDay = today;
                }
                ticks++;
                bool refill = ticks % 4 == 0;
                for (int i = plans.Count - 1; i >= 0; i--)
                {
                    // Without the cake art a party or celebration waits as it is.
                    if (i < plans.Count && (cakes || !plans[i].NeedsCake))
                    {
                        Tick(plans[i], today, refill);
                    }
                }
                if (ticks % 10 == 0)
                {
                    PlanRegular(today, cakes);
                    PlanAnniversaries(today);
                    DropStrayCakes();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("LifePlanner.Sim1000ms", e);
            }
        }

        /// <summary>The cycle rolled over: events of earlier cycles end, or move to today when they could not happen.</summary>
        private void NewDay(int today, bool cakes)
        {
            for (int i = plans.Count - 1; i >= 0; i--)
            {
                PlannedEvent p = plans[i];
                if (p.Cycle >= today || (!cakes && p.NeedsCake))
                {
                    continue;
                }
                switch (p.Kind)
                {
                    case EventKind.Party:
                    case EventKind.Celebration:
                        if (p.Running && p.Came.Count > 0)
                        {
                            Finish(p);
                        }
                        else
                        {
                            PutOff(p, today);
                        }
                        break;
                    case EventKind.Dinner:
                        Finish(p);
                        break;
                    case EventKind.Memorial:
                        if (p.Running)
                        {
                            Finish(p);
                        }
                        else if (today - p.Cycle > MemorialWaitCycles)
                        {
                            plans.Remove(p);
                        }
                        break;
                }
            }
            PlanRegular(today, cakes);
            PlanAnniversaries(today);
        }

        private void Tick(PlannedEvent p, int today, bool refill)
        {
            switch (p.Kind)
            {
                case EventKind.Party:
                case EventKind.Celebration:
                    if (today < p.BakeCycle)
                    {
                        return;
                    }
                    DupeLifeCake cake = CakeOf(p.Id);
                    if (cake == null)
                    {
                        if (p.Running)
                        {
                            // The cake was destroyed under the party (deconstructed by a mod, melted): the party is over.
                            Finish(p);
                            return;
                        }
                        Room room = RoomOf(p);
                        int cell = room != null ? CakeCell(room) : Grid.InvalidCell;
                        if (Grid.IsValidCell(cell))
                        {
                            PlaceCake(p, cell);
                        }
                        return;
                    }
                    if (!p.Running && today >= p.Cycle && cake.Ready)
                    {
                        p.Running = true;
                        p.Cell = Grid.PosToCell(cake);
                        cake.Light();
                        refill = true;
                    }
                    if (p.Running && refill)
                    {
                        Refill(p, cake.gameObject);
                    }
                    break;
                case EventKind.Dinner:
                    p.Running = today == p.Cycle;
                    break;
                case EventKind.Memorial:
                    if (today < p.Cycle)
                    {
                        return;
                    }
                    if (!p.Running)
                    {
                        Grave grave = GraveOf(p.Name);
                        if (grave == null)
                        {
                            return;
                        }
                        p.Cell = Grid.PosToCell(grave);
                        p.Running = true;
                        refill = true;
                    }
                    if (refill)
                    {
                        Refill(p, null);
                    }
                    break;
            }
        }

        private void PutOff(PlannedEvent p, int today)
        {
            ClearSpots(p.Id);
            p.Running = false;
            p.Cycle = today;
            p.Waited++;
            p.Came.Clear();
            DupeLifeCake cake = CakeOf(p.Id);
            PartyCake.StatesInstance smi = cake != null ? cake.Smi : null;
            if (smi != null && smi.IsInsideState(smi.sm.party))
            {
                smi.GoTo(smi.sm.ready_to_party);
            }
            if (p.Waited == 1)
            {
                SocialLedger.Instance?.AddLog(LogKind.EventPutOff, Title(p), null, 0, today);
            }
        }

        private void Finish(PlannedEvent p)
        {
            ClearSpots(p.Id);
            SocialLedger ledger = SocialLedger.Instance;
            switch (p.Kind)
            {
                case EventKind.Party:
                case EventKind.Celebration:
                    CakeOf(p.Id)?.Eat();
                    ledger?.AddLog(p.Kind == EventKind.Party ? LogKind.Party : LogKind.Celebration, Title(p), null, 0, p.Came.Count);
                    break;
                case EventKind.Dinner:
                    if (p.Came.Contains(p.Who) && p.Came.Contains(p.Other))
                    {
                        Dictionary<int, MinionIdentity> live = SocialLedger.LiveById();
                        ledger?.AddLog(LogKind.Dinner, NameOf(live, p.Who), NameOf(live, p.Other));
                    }
                    break;
                case EventKind.Memorial:
                    ledger?.AddLog(LogKind.Memorial, p.Name, null, 0, p.Came.Count);
                    break;
            }
            plans.Remove(p);
        }

        // ---- Standing orders ----

        private void PlanRegular(int today, bool cakes)
        {
            if (regularEvery <= 0 || !cakes)
            {
                return;
            }
            foreach (PlannedEvent p in plans)
            {
                if (p.Standing && p.Kind == EventKind.Party)
                {
                    return;
                }
            }
            if (regularFrom < 0)
            {
                regularFrom = today;
            }
            int at = Math.Max(today + 1, regularFrom + regularEvery);
            PlannedEvent party = Add(EventKind.Party, at);
            party.Standing = true;
            regularFrom = at;
        }

        /// <summary>Partners whose partnership is a whole number of years old today get a dinner.</summary>
        private void PlanAnniversaries(int today)
        {
            if (anniversaryDay == today)
            {
                return;
            }
            anniversaryDay = today;
            SocialLedger ledger = SocialLedger.Instance;
            if (!anniversaries || ledger == null)
            {
                return;
            }
            Dictionary<int, MinionIdentity> live = SocialLedger.LiveById();
            foreach (PairData pair in ledger.Pairs)
            {
                if (pair.Tie != Tie.Partner || !live.TryGetValue(pair.A, out MinionIdentity a) || !live.TryGetValue(pair.B, out MinionIdentity b))
                {
                    continue;
                }
                int since = Ui.LifeLook.TieSince(pair, a.GetProperName(), b.GetProperName());
                int age = today + 1 - since;
                if (since <= 0 || age <= 0 || age % LifeOptions.YearCycles != 0 || DinnerToday(pair.A, pair.B) != null)
                {
                    continue;
                }
                PlannedEvent dinner = Add(EventKind.Dinner, today);
                dinner.Who = pair.A;
                dinner.Other = pair.B;
                dinner.Standing = true;
            }
        }

        /// <summary>A Duplicant died (their pairs still there): with the order on, a memorial waits for their grave.</summary>
        public void OnDied(MinionIdentity dead, List<int> friends)
        {
            if (!Running || Memorials == GuestOrder.Off || dead == null)
            {
                return;
            }
            bool everyone = Memorials == GuestOrder.Everyone;
            if (!everyone && friends.Count == 0)
            {
                return;
            }
            PlannedEvent p = Add(EventKind.Memorial, Cycle);
            p.Standing = true;
            p.Name = dead.GetProperName();
            p.Everyone = everyone;
            if (!everyone)
            {
                p.Guests.AddRange(friends);
            }
        }

        // ---- Guests ----

        /// <summary>May <paramref name="guest"/> take a spot of event <paramref name="planId"/> now?</summary>
        public bool IsInvited(int planId, GameObject guest)
        {
            PlannedEvent p = Find(planId);
            if (p == null || !p.Running || guest == null || !Grid.IsValidCell(p.Cell) || guest.GetMyWorldId() != Grid.WorldIdx[p.Cell])
            {
                return false;
            }
            int id = SocialLedger.IdOf(guest.transform);
            switch (p.Kind)
            {
                case EventKind.Party:
                    return CakeArt;
                case EventKind.Celebration:
                    return CakeArt && (id == p.Who || Close(p.Who, id));
                case EventKind.Memorial:
                    return !p.Came.Contains(id) && (p.Everyone || p.Guests.Contains(id));
                default:
                    return false;
            }
        }

        private static bool Close(int a, int b)
        {
            PairData pair = SocialLedger.Instance?.Find(a, b);
            return pair != null && (pair.Tie == Tie.Friend || pair.Tie == Tie.BestFriend || pair.Tie == Tie.Partner);
        }

        /// <summary>A guest finished a spot. The first visit counts.</summary>
        public void OnCame(int planId, GameObject guest)
        {
            PlannedEvent p = Find(planId);
            int id = SocialLedger.IdOf(guest != null ? guest.transform : null);
            if (p == null || id == 0 || p.Came.Contains(id))
            {
                return;
            }
            p.Came.Add(id);
            int today = Cycle;
            switch (p.Kind)
            {
                case EventKind.Party:
                case EventKind.Celebration:
                    if (BonusDue(id, today))
                    {
                        SetBonus(id, today);
                        LifeRecord.Note(guest, p.Kind == EventKind.Party ? LifeEvent.Partied : LifeEvent.Celebrated);
                        // A cake of their favourite food pleases them a little more (a liked-food day event; no morale).
                        DupeLifeCake cake = CakeOf(p.Id);
                        LifeRecord record = LifeRecord.Of(guest);
                        Tally favourite = record != null ? record.FavouriteMeal : null;
                        if (cake != null && favourite != null && Array.IndexOf(cake.Kind.Favourites, favourite.Id) >= 0)
                        {
                            LifeRecord.Note(guest, LifeEvent.AteFavouriteMeal);
                        }
                        if (guest.TryGetComponent(out Effects effects) && Db.Get().effects.TryGet(RecentlyPartied) != null)
                        {
                            effects.Add(RecentlyPartied, true);
                        }
                    }
                    break;
                case EventKind.Memorial:
                    LifeRecord.Note(guest, LifeEvent.Memorial);
                    if (!p.Everyone && p.Came.Count >= p.Guests.Count)
                    {
                        Finish(p);
                    }
                    break;
            }
        }

        /// <summary>No party bonus in the last <see cref="BonusCycles"/> cycles.</summary>
        public bool BonusDue(int id, int today)
        {
            int i = bonusIds.IndexOf(id);
            return i < 0 || today - bonusCycles[i] >= BonusCycles;
        }

        private void SetBonus(int id, int today)
        {
            int i = bonusIds.IndexOf(id);
            if (i < 0)
            {
                bonusIds.Add(id);
                bonusCycles.Add(today);
            }
            else
            {
                bonusCycles[i] = today;
            }
        }

        /// <summary>Today's dinner of the two, if one is planned.</summary>
        public PlannedEvent DinnerToday(int a, int b)
        {
            int today = Cycle;
            foreach (PlannedEvent p in plans)
            {
                if (p.Kind == EventKind.Dinner && p.Cycle == today && ((p.Who == a && p.Other == b) || (p.Who == b && p.Other == a)))
                {
                    return p;
                }
            }
            return null;
        }

        /// <summary>The InstanceID of the one <paramref name="id"/> has a dinner with today, or 0.</summary>
        public int DinnerWith(int id)
        {
            int today = Cycle;
            foreach (PlannedEvent p in plans)
            {
                if (p.Kind == EventKind.Dinner && p.Cycle == today)
                {
                    if (p.Who == id)
                    {
                        return p.Other;
                    }
                    if (p.Other == id)
                    {
                        return p.Who;
                    }
                }
            }
            return 0;
        }

        /// <summary>The two ate in the same room on their dinner day.</summary>
        public void OnAteTogether(MinionIdentity x, MinionIdentity y)
        {
            int a = SocialLedger.IdOf(x), b = SocialLedger.IdOf(y);
            PlannedEvent p = DinnerToday(a, b);
            if (p == null || (p.Came.Contains(a) && p.Came.Contains(b)))
            {
                return;
            }
            if (!p.Came.Contains(a))
            {
                p.Came.Add(a);
            }
            if (!p.Came.Contains(b))
            {
                p.Came.Add(b);
            }
            LifeRecord.Note(x.gameObject, LifeEvent.DinnerTogether, y.gameObject);
            LifeRecord.Note(y.gameObject, LifeEvent.DinnerTogether, x.gameObject);
        }

        // ---- Places ----

        /// <summary>Every Recreation Room, on any world.</summary>
        public static List<Room> RecRooms()
        {
            List<Room> rooms = new List<Room>();
            RoomType rec = Db.Get().RoomTypes.RecRoom;
            if (Game.Instance == null || Game.Instance.roomProber == null)
            {
                return rooms;
            }
            foreach (Room r in Game.Instance.roomProber.rooms)
            {
                if (r != null && r.roomType == rec && r.cavity != null)
                {
                    rooms.Add(r);
                }
            }
            return rooms;
        }

        /// <summary>The Recreation Room holding <paramref name="cell"/>, or null.</summary>
        public static Room RecRoomAt(int cell)
        {
            if (!Grid.IsValidCell(cell) || Game.Instance == null)
            {
                return null;
            }
            CavityInfo cavity = Game.Instance.roomProber.GetCavityForCell(cell);
            return cavity != null && cavity.room != null && cavity.room.roomType == Db.Get().RoomTypes.RecRoom ? cavity.room : null;
        }

        /// <summary>A cell inside the room (its cavity).</summary>
        public static int CellIn(Room room)
        {
            CavityInfo cavity = room.cavity;
            for (int y = cavity.minY; y <= cavity.maxY; y++)
            {
                for (int x = cavity.minX; x <= cavity.maxX; x++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (Grid.IsValidCell(cell) && Game.Instance.roomProber.GetCavityForCell(cell) == cavity)
                    {
                        return cell;
                    }
                }
            }
            return Grid.InvalidCell;
        }

        /// <summary>The event's room: the chosen one if it is still a Recreation Room, else the first there is.</summary>
        public static Room RoomOf(PlannedEvent p)
        {
            Room room = RecRoomAt(p.Cell);
            if (room != null)
            {
                return room;
            }
            List<Room> rooms = RecRooms();
            return rooms.Count > 0 ? rooms[0] : null;
        }

        /// <summary>A cell inside the room with a floor under it (a cell where a Duplicant stands).</summary>
        public static bool IsFloor(int cell)
        {
            if (!Grid.IsValidCell(cell) || Grid.Solid[cell] || Grid.HasDoor[cell])
            {
                return false;
            }
            int below = Grid.CellBelow(cell);
            return Grid.IsValidCell(below) && (Grid.Solid[below] || Grid.FakeFloor[below]);
        }

        private void FloorCells(Room room, List<int> into)
        {
            into.Clear();
            CavityInfo cavity = room.cavity;
            for (int y = cavity.minY; y <= cavity.maxY; y++)
            {
                for (int x = cavity.minX; x <= cavity.maxX; x++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (IsFloor(cell) && Game.Instance.roomProber.GetCavityForCell(cell) == cavity)
                    {
                        into.Add(cell);
                    }
                }
            }
        }

        /// <summary>
        /// The floor cell nearest the room's middle with no building on it or beside it (the cake is drawn three cells
        /// wide); in a crowded room, any free floor cell.
        /// </summary>
        private int CakeCell(Room room)
        {
            FloorCells(room, cells);
            Vector3 centre = room.cavity.GetCenter();
            int best = Grid.InvalidCell, cramped = Grid.InvalidCell;
            float bestDistance = float.MaxValue, crampedDistance = float.MaxValue;
            foreach (int cell in cells)
            {
                if (Grid.Objects[cell, (int)ObjectLayer.Building] != null)
                {
                    continue;
                }
                float d = Mathf.Abs(Grid.CellToPos(cell).x - centre.x) + 0.25f * Mathf.Abs(Grid.CellToPos(cell).y - centre.y);
                bool roomy = IsFloor(Grid.CellLeft(cell)) && IsFloor(Grid.CellRight(cell))
                    && Grid.Objects[Grid.CellLeft(cell), (int)ObjectLayer.Building] == null && Grid.Objects[Grid.CellRight(cell), (int)ObjectLayer.Building] == null;
                if (roomy && d < bestDistance)
                {
                    bestDistance = d;
                    best = cell;
                }
                if (d < crampedDistance)
                {
                    crampedDistance = d;
                    cramped = cell;
                }
            }
            return Grid.IsValidCell(best) ? best : cramped;
        }

        private void PlaceCake(PlannedEvent p, int cell)
        {
            GameObject prefab = Assets.GetPrefab(PartyCakeConfig.ID);
            if (prefab == null)
            {
                return;
            }
            GameObject go = GameUtil.KInstantiate(prefab, Grid.CellToPosCBC(cell, Grid.SceneLayer.Building), Grid.SceneLayer.Building);
            DupeLifeCake cake = go.GetComponent<DupeLifeCake>();
            cake.PlanId = p.Id;
            cake.Variant = CakeVariants.Pick(p.Cake, Grid.WorldIdx[cell]).Id;
            go.SetActive(true);
            p.Cell = cell;
        }

        /// <summary>A cake whose event is gone (deleted while the game was off, a save edited) drops its Mush Bars and goes.</summary>
        private void DropStrayCakes()
        {
            for (int i = DupeLifeCake.Live.Count - 1; i >= 0; i--)
            {
                DupeLifeCake c = DupeLifeCake.Live[i];
                if (c != null && Find(c.PlanId) == null)
                {
                    c.Remove();
                }
            }
        }

        public static Grave GraveOf(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }
            foreach (Grave g in Components.Graves.Items)
            {
                if (g != null && g.graveName == name)
                {
                    return g;
                }
            }
            return null;
        }

        // ---- Spots ----

        private int Invited(PlannedEvent p)
        {
            int world = Grid.WorldIdx[p.Cell], count = 0;
            foreach (MinionIdentity m in Components.LiveMinionIdentities.Items)
            {
                if (m != null && m.GetMyWorldId() == world && IsInvited(p.Id, m.gameObject))
                {
                    count++;
                }
            }
            return count;
        }

        private void Refill(PlannedEvent p, GameObject cake)
        {
            if (!spots.TryGetValue(p.Id, out List<GameObject> list))
            {
                list = new List<GameObject>();
                spots[p.Id] = list;
            }
            list.RemoveAll(go => go == null);
            int invited = Invited(p);
            int want = p.NeedsCake ? Mathf.Clamp(invited, 2, MaxPartySpots) : Mathf.Min(invited, MaxMemorialSpots);
            if (list.Count >= want)
            {
                return;
            }
            cells.Clear();
            if (p.NeedsCake)
            {
                Room room = RecRoomAt(p.Cell);
                if (room == null)
                {
                    return;
                }
                FloorCells(room, cells);
            }
            else
            {
                Grid.CellToXY(p.Cell, out int gx, out int gy);
                for (int dx = -MemorialReach; dx <= MemorialReach; dx++)
                {
                    int cell = Grid.XYToCell(gx + dx, gy);
                    if (IsFloor(cell))
                    {
                        cells.Add(cell);
                    }
                }
            }
            // Guests stand beside the cake, not in front of it (in a small room, at least next to it).
            if (cake != null)
            {
                int cakeCell = Grid.PosToCell(cake);
                cells.Remove(cakeCell);
                int near = 0;
                for (int dx = -2; dx <= 2; dx++)
                {
                    near += dx != 0 && cells.Contains(Grid.OffsetCell(cakeCell, dx, 0)) ? 1 : 0;
                }
                if (cells.Count - near >= 2)
                {
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        cells.Remove(Grid.OffsetCell(cakeCell, dx, 0));
                    }
                }
            }
            foreach (GameObject go in list)
            {
                cells.Remove(Grid.PosToCell(go));
            }
            while (list.Count < want && cells.Count > 0)
            {
                int pick = UnityEngine.Random.Range(0, cells.Count);
                int cell = cells[pick];
                cells.RemoveAt(pick);
                list.Add(MakeSpot(p, cell, list));
            }
        }

        private GameObject MakeSpot(PlannedEvent p, int cell, List<GameObject> list)
        {
            bool party = p.NeedsCake;
            GameObject locator = ChoreHelpers.CreateLocator(party ? "DupeLifePartySpot" : "DupeLifeMemorialSpot", Grid.CellToPosCBC(cell, Grid.SceneLayer.Move));
            Workable workable;
            if (party)
            {
                PartyPointWorkable point = locator.AddOrGet<PartyPointWorkable>();
                point.SetWorkTime(UnityEngine.Random.Range(10f, 30f));
                point.basePriority = RELAXATION.PRIORITY.SPECIAL_EVENT;
                point.faceTargetWhenWorking = true;
                workable = point;
            }
            else
            {
                workable = locator.AddOrGet<MemorialSpot>();
            }
            // Both use the game's Party chore type: it outranks recreation (Mourn does not, and a Duplicant already
            // mingling would never come).
            _ = new GatheringChore(locator.GetComponent<IStateMachineTarget>(), workable, Db.Get().ChoreTypes.Party, p.Id, party, _ =>
                {
                    list.Remove(locator);
                    Util.KDestroyGameObject(locator);
                });
            return locator;
        }

        private void ClearSpots(int planId)
        {
            if (!spots.TryGetValue(planId, out List<GameObject> list))
            {
                return;
            }
            spots.Remove(planId);
            foreach (GameObject go in list.ToArray())
            {
                if (go != null)
                {
                    Util.KDestroyGameObject(go);
                }
            }
            list.Clear();
        }

        /// <summary>Ends today as the next cycle would (tests).</summary>
        public void CloseDayForTest()
        {
            NewDay(Cycle + 1, CakeArt);
        }

        /// <summary>Runs today's standing orders again (tests).</summary>
        public void PlanStandingForTest()
        {
            anniversaryDay = -1;
            PlanRegular(Cycle, CakeArt);
            PlanAnniversaries(Cycle);
        }

        /// <summary>Spots out for an event now (tests).</summary>
        public int SpotCount(int planId) => spots.TryGetValue(planId, out List<GameObject> list) ? list.Count : 0;

        public static bool IsLive(int id)
        {
            foreach (MinionIdentity m in Components.LiveMinionIdentities.Items)
            {
                if (m != null && SocialLedger.IdOf(m) == id)
                {
                    return true;
                }
            }
            return false;
        }

        // ---- Words ----

        public static string NameOf(Dictionary<int, MinionIdentity> live, int id) => live.TryGetValue(id, out MinionIdentity m) && m != null ? m.GetProperName() : "?";

        /// <summary>The event's name for the calendar and the chronicle.</summary>
        public static string Title(PlannedEvent p)
        {
            Dictionary<int, MinionIdentity> live = SocialLedger.LiveById();
            switch (p.Kind)
            {
                case EventKind.Party:
                    Room room = RecRoomAt(p.Cell);
                    return room != null ? string.Format(LifeText.EventTitleParty, room.GetProperName()) : (string)LifeText.EventTitlePartyAnywhere;
                case EventKind.Celebration:
                    return string.Format(LifeText.EventTitleCelebration, NameOf(live, p.Who));
                case EventKind.Dinner:
                    return string.Format(LifeText.EventTitleDinner, NameOf(live, p.Who), NameOf(live, p.Other));
                case EventKind.Memorial:
                    return string.Format(LifeText.EventTitleMemorial, p.Name);
                default:
                    return p.Kind.ToString();
            }
        }
    }
}
