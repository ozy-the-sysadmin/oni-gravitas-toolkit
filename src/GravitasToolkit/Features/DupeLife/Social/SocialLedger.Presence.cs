using System;
using System.Collections.Generic;
using GravitasToolkit.Features.DupeLife.Life;
using UnityEngine;

namespace GravitasToolkit.Features.DupeLife.Social
{
    /// <summary>
    /// Every 4 s: who is with whom. Duplicants in the same room (cavity) and doing the same off-duty thing share a
    /// moment (meal, break, flight); partners asleep in one room and rivals on a break together are events of their
    /// days (no morale: Dupe Life leaves morale to the game); print days come round (celebrated by friends or everyone,
    /// as the standing order says); guests partying together share the party.
    /// </summary>
    public sealed partial class SocialLedger
    {
        private enum Activity
        {
            Other,
            Eating,
            Break,
            Asleep,
        }

        private sealed class Present
        {
            public MinionIdentity Minion;
            public int Id;
            public int World;
            public Activity Activity;
            public bool Flying;
            public bool PrintDay;
        }

        private readonly Dictionary<object, List<Present>> byRoom = new Dictionary<object, List<Present>>();
        private readonly List<Present> present = new List<Present>();
        private readonly Dictionary<int, Present> presentById = new Dictionary<int, Present>();

        /// <summary>Every record and room list made so far, reused at each check so the check allocates nothing.</summary>
        private readonly List<Present> presentPool = new List<Present>();
        private readonly Stack<List<Present>> spareRooms = new Stack<List<Present>>();

        /// <summary>Duplicants whose print day of this cycle is logged (InstanceID to cycle); not saved: a reload finds the
        /// log line instead.</summary>
        private readonly Dictionary<int, int> printDayLogged = new Dictionary<int, int>();

        /// <summary>Presence checks run so far (tests).</summary>
        public int PresenceTicks;

        public void Sim4000ms(float dt)
        {
            if (!Running)
            {
                return;
            }
            try
            {
                PresenceTicks++;
                Gather();
                foreach (List<Present> room in byRoom.Values)
                {
                    if (room.Count > 1)
                    {
                        Together(room);
                    }
                }
            }
            catch (Exception e)
            {
                OniKit.Log.WarnOnce("SocialLedger.Sim4000ms", e);
            }
        }

        private void Gather()
        {
            // Rooms that no longer exist would keep growing the dictionary: now and then their lists go back to the spares.
            bool prune = byRoom.Count > 4 * present.Count + 16;
            foreach (List<Present> list in byRoom.Values)
            {
                list.Clear();
                if (prune)
                {
                    spareRooms.Push(list);
                }
            }
            if (prune)
            {
                byRoom.Clear();
            }
            present.Clear();
            presentById.Clear();
            int cycle = Cycle;
            Events.GuestOrder printDays = Events.LifePlanner.PrintDayOrder;
            ChoreType eat = Db.Get().ChoreTypes.Eat;
            ScheduleBlockType recreation = Db.Get().ScheduleBlockTypes.Recreation;
            foreach (MinionIdentity m in Components.LiveMinionIdentities.Items)
            {
                if (m == null)
                {
                    continue;
                }
                int id = IdOf(m);
                int cell = Grid.PosToCell(m);
                if (id == 0 || !Grid.IsValidCell(cell))
                {
                    continue;
                }
                if (present.Count == presentPool.Count)
                {
                    presentPool.Add(new Present());
                }
                Present p = presentPool[present.Count];
                p.Minion = m;
                p.Id = id;
                p.World = m.GetMyWorldId();
                p.Activity = ActivityOf(m, eat, recreation);
                p.Flying = false;
                WorldContainer world = ClusterManager.Instance != null ? ClusterManager.Instance.GetWorld(p.World) : null;
                if (world != null && world.IsModuleInterior && world.TryGetComponent(out Clustercraft craft))
                {
                    p.Flying = craft.Status == Clustercraft.CraftStatus.InFlight;
                }
                p.PrintDay = printDays != Events.GuestOrder.Off && IsPrintDay(m, cycle);
                if (p.PrintDay)
                {
                    StartPrintDay(m, id, cycle);
                }
                present.Add(p);
                presentById[id] = p;
                CavityInfo cavity = Game.Instance.roomProber.GetCavityForCell(cell);
                if (cavity != null)
                {
                    if (!byRoom.TryGetValue(cavity, out List<Present> list))
                    {
                        list = spareRooms.Count > 0 ? spareRooms.Pop() : new List<Present>();
                        byRoom[cavity] = list;
                    }
                    list.Add(p);
                }
            }
        }

        private static Activity ActivityOf(MinionIdentity m, ChoreType eat, ScheduleBlockType recreation)
        {
            if (m.HasTag(GameTags.Asleep))
            {
                return Activity.Asleep;
            }
            if (m.TryGetComponent(out ChoreDriver driver))
            {
                Chore chore = driver.GetCurrentChore();
                if (chore != null && chore.choreType == eat)
                {
                    return Activity.Eating;
                }
            }
            if (m.TryGetComponent(out Schedulable schedulable) && schedulable.IsAllowed(recreation))
            {
                return Activity.Break;
            }
            return Activity.Other;
        }

        private void Together(List<Present> room)
        {
            for (int i = 0; i < room.Count; i++)
            {
                Present x = room[i];
                bool offDuty = x.Activity == Activity.Eating || x.Activity == Activity.Break;
                bool friction = false;
                for (int j = 0; j < room.Count; j++)
                {
                    if (i == j)
                    {
                        continue;
                    }
                    Present y = room[j];
                    PairData pair = Find(x.Id, y.Id);
                    Tie tie = pair != null ? pair.Tie : Tie.None;
                    if (offDuty && tie == Tie.Rival && (y.Activity == Activity.Eating || y.Activity == Activity.Break))
                    {
                        friction = true;
                    }
                    if (tie == Tie.Partner && x.Activity == Activity.Asleep && y.Activity == Activity.Asleep)
                    {
                        LifeRecord.Note(x.Minion.gameObject, LifeEvent.SleptBesidePartner, y.Minion.gameObject);
                    }
                    if (j < i)
                    {
                        continue;
                    }
                    // Shared moments, once per pair.
                    if (x.Activity == Activity.Eating && y.Activity == Activity.Eating)
                    {
                        AddMoment(x.Minion, y.Minion, MomentKind.SharedMeal);
                        if (Events.LifePlanner.Running)
                        {
                            Events.LifePlanner.Instance?.OnAteTogether(x.Minion, y.Minion);
                        }
                    }
                    else if (offDuty && (y.Activity == Activity.Eating || y.Activity == Activity.Break) && (pair == null || pair.MatchCycle != Cycle))
                    {
                        // A pair that played an arcade match today has that as their shared moment instead.
                        AddMoment(x.Minion, y.Minion, MomentKind.SharedBreak);
                    }
                    if (offDuty && (y.Activity == Activity.Eating || y.Activity == Activity.Break) && (x.PrintDay || y.PrintDay)
                        && (Events.LifePlanner.PrintDayOrder == Events.GuestOrder.Everyone || tie == Tie.Friend || tie == Tie.BestFriend || tie == Tie.Partner))
                    {
                        MinionIdentity celebrant = x.PrintDay ? x.Minion : y.Minion;
                        if (AddMoment(x.Minion, y.Minion, MomentKind.PrintDay, celebrant) && Events.LifePlanner.Running)
                        {
                            MinionIdentity guest = celebrant == x.Minion ? y.Minion : x.Minion;
                            LifeRecord.Note(guest.gameObject, LifeEvent.Celebrated, celebrant.gameObject);
                        }
                    }
                    if (x.Minion.HasTag(GameTags.Partying) && y.Minion.HasTag(GameTags.Partying))
                    {
                        AddMoment(x.Minion, y.Minion, MomentKind.Partied);
                    }
                    if (x.Flying && y.Flying && x.World == y.World)
                    {
                        AddMoment(x.Minion, y.Minion, MomentKind.FlewTogether);
                    }
                }
                if (friction)
                {
                    LifeRecord.Note(x.Minion.gameObject, LifeEvent.RanIntoRival);
                }
            }
        }

        // ---- Print days ----

        /// <summary>True on every year (<see cref="LifeOptions.YearCycles"/>) after the Duplicant arrived.</summary>
        public static bool IsPrintDay(MinionIdentity m, int cycle)
        {
            int arrived = Mathf.FloorToInt(m.arrivalTime);
            return cycle > arrived && (cycle - arrived) % LifeOptions.YearCycles == 0;
        }

        /// <summary>Cycles until the next print day (0 = today).</summary>
        public static int CyclesToPrintDay(MinionIdentity m, int cycle)
        {
            int arrived = Mathf.FloorToInt(m.arrivalTime);
            int since = Math.Max(0, cycle - arrived);
            int year = LifeOptions.YearCycles;
            int left = year - since % year;
            return since > 0 && left == year ? 0 : left;
        }

        private void StartPrintDay(MinionIdentity m, int id, int cycle)
        {
            if (printDayLogged.TryGetValue(id, out int logged) && logged == cycle)
            {
                return;
            }
            printDayLogged[id] = cycle;
            LifeRecord.Note(m.gameObject, LifeEvent.PrintDay);
            string name = m.GetProperName();
            if (!log.Exists(e => e.Kind == LogKind.PrintDay && e.Cycle == cycle && e.NameA == name))
            {
                AddLog(LogKind.PrintDay, name, null);
            }
        }
    }
}
