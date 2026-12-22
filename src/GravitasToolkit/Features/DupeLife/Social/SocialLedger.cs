using System;
using System.Collections.Generic;
using Klei.AI;
using KSerialization;
using UnityEngine;

namespace GravitasToolkit.Features.DupeLife.Social
{
    /// <summary>
    /// The colony's relationships: one record per pair of Duplicants that ever interacted, and the social log. Lives on
    /// the colony's SaveGame object; a save loads without the mod (the game skips components it does not know).
    ///
    /// Model (design file, "Progression model"): chat lines move a pair's <see cref="PairData.Mood"/> towards a capped
    /// level; moments leave memories that fade; the <see cref="PairData.Bond"/> follows baseline + mood + memories with a
    /// lag; ties form and end on the bond with hysteresis. Routine contact therefore holds pairs near the middle and
    /// only rare moments make friends, partners or rivals.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed partial class SocialLedger : KMonoBehaviour, ISim1000ms, ISim4000ms
    {
        private static SocialLedger instance;

        /// <summary>The colony's ledger while the Social part runs; null otherwise, so every hook leaves a kept ledger as loaded.</summary>
        public static SocialLedger Instance => Running ? instance : null;

        [Serialize] private List<PairData> pairs = new List<PairData>();
        [Serialize] private List<LogEntry> log = new List<LogEntry>();

        private readonly Dictionary<long, PairData> byKey = new Dictionary<long, PairData>();

        public IReadOnlyList<PairData> Pairs => pairs;

        public IReadOnlyList<LogEntry> Log => log;

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            instance = this;
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            byKey.Clear();
            pairs.RemoveAll(p => p == null || p.A == p.B);
            foreach (PairData p in pairs)
            {
                p.Memories ??= new List<MemoryData>();
                byKey[PairData.Key(p.A, p.B)] = p;
            }
            log.RemoveAll(e => e == null);
            PairData.TieVersion++;
        }

        protected override void OnCleanUp()
        {
            if (instance == this)
            {
                instance = null;
            }
            base.OnCleanUp();
        }

        // ---- Lookup ----

        public static int IdOf(Component c) => c != null && c.TryGetComponent(out KPrefabID id) ? id.InstanceID : 0;

        public PairData Find(int x, int y) => byKey.TryGetValue(PairData.Key(x, y), out PairData p) ? p : null;

        /// <summary>The pair's record, made on first contact; null for a Duplicant without an id or a Duplicant with itself.</summary>
        internal PairData Get(MinionIdentity x, MinionIdentity y)
        {
            int a = IdOf(x), b = IdOf(y);
            if (a == 0 || b == 0 || a == b)
            {
                return null;
            }
            long key = PairData.Key(a, b);
            if (!byKey.TryGetValue(key, out PairData p))
            {
                p = new PairData { A = Math.Min(a, b), B = Math.Max(a, b), LastSameWorld = Now };
                pairs.Add(p);
                byKey[key] = p;
            }
            if (float.IsNaN(p.Compatibility))
            {
                p.Compatibility = Compatibility.Of(x, y);
            }
            return p;
        }

        public static float Now => GameClock.Instance != null ? GameClock.Instance.GetTimeInCycles() : 0f;

        /// <summary>The game's cycle index (0 on the first cycle; the screen shows it plus one).</summary>
        public static int Cycle => GameClock.Instance != null ? GameClock.Instance.GetCycle() : 0;

        // ---- Events from the game ----

        /// <summary>A chat line between <paramref name="talker"/> and <paramref name="listener"/>.</summary>
        public void OnChatLine(MinionIdentity talker, MinionIdentity listener, bool happy, float weight)
        {
            PairData p = Get(talker, listener);
            if (p == null)
            {
                return;
            }
            // A disagreement stings more between incompatible Duplicants; well-matched ones shrug it off.
            if (!happy)
            {
                weight *= 1f - p.Compatibility * Tuning.DisagreementCompatibility;
                if (LifeOptions.Fulfilment && (talker.HasTag(Life.LifePerks.EasygoingTag) || listener.HasTag(Life.LifePerks.EasygoingTag)))
                {
                    weight *= 1f - Life.LifePerks.EasygoingShare;
                }
            }
            else if (LifeOptions.Fulfilment && (talker.HasTag(Life.LifePerks.FastFriendsTag) || listener.HasTag(Life.LifePerks.FastFriendsTag)))
            {
                weight *= 1f + Life.LifePerks.FastFriendsShare;
            }
            float target = happy ? Tuning.MoodCap : -Tuning.MoodCap;
            p.Mood += (target - p.Mood) * Tuning.MoodStep * weight;
        }

        /// <summary>
        /// Something happened between two Duplicants. <paramref name="actor"/> did it (or null when shared). Returns false
        /// when the same moment already happened to this pair this cycle.
        /// </summary>
        public bool AddMoment(MinionIdentity x, MinionIdentity y, MomentKind kind, MinionIdentity actor = null)
        {
            PairData p = Get(x, y);
            if (p == null)
            {
                return false;
            }
            float now = Now;
            float value = Moments.Value(kind);
            MemoryData same = p.Memories.Find(m => m.Kind == kind && m.Actor == IdOf(actor));
            if (same != null)
            {
                if (Mathf.FloorToInt(same.Start) == Mathf.FloorToInt(now))
                {
                    return false;
                }
                // A repeat refreshes the memory instead of stacking.
                if (Mathf.Abs(same.Current(now)) < Mathf.Abs(value))
                {
                    same.Value = value;
                    same.Start = now;
                }
            }
            else
            {
                p.Memories.Add(new MemoryData { KindValue = (int)kind, Actor = IdOf(actor), Value = value, Start = now });
                if (p.Memories.Count > Tuning.MaxMemoriesPerPair)
                {
                    p.Memories.Sort((m1, m2) => Mathf.Abs(m1.Current(now)).CompareTo(Mathf.Abs(m2.Current(now))));
                    p.Memories.RemoveAt(0);
                }
            }
            if (Moments.Notable(kind))
            {
                MinionIdentity first = actor != null ? actor : x;
                MinionIdentity second = first == x ? y : x;
                AddLog(LogKind.Moment, first.GetProperName(), second.GetProperName(), kind);
            }
            Life.LifeHooks.OnMoment(x, y, kind, actor);
            return true;
        }

        /// <summary>A Duplicant died: friends and partners grieve (a bad day, and a log line); the dead one's pairs are dropped.</summary>
        public void OnDied(MinionIdentity dead)
        {
            int id = IdOf(dead);
            if (id == 0)
            {
                return;
            }
            Dictionary<int, MinionIdentity> live = LiveById();
            List<int> friends = new List<int>();
            for (int i = pairs.Count - 1; i >= 0; i--)
            {
                PairData p = pairs[i];
                if (!p.Involves(id))
                {
                    continue;
                }
                if ((p.Tie == Tie.Friend || p.Tie == Tie.BestFriend || p.Tie == Tie.Partner) && live.TryGetValue(p.Other(id), out MinionIdentity survivor) && survivor != null)
                {
                    Life.LifeRecord.Note(survivor.gameObject, Life.LifeEvent.FriendDied);
                    AddLog(LogKind.Grief, survivor.GetProperName(), dead.GetProperName());
                    friends.Add(p.Other(id));
                }
                byKey.Remove(PairData.Key(p.A, p.B));
                pairs.RemoveAt(i);
            }
            PairData.TieVersion++;
            Events.LifePlanner.Instance?.OnDied(dead, friends);
        }

        // ---- Update ----

        /// <summary>False while the Social option is off: a ledger kept from a save then stays exactly as loaded.</summary>
        public static bool Running => LifeOptions.Social;

        public void Sim1000ms(float dt)
        {
            if (!Running)
            {
                return;
            }
            try
            {
                float now = Now;
                float moodKeep = Mathf.Exp(-dt / Tuning.MoodFade);
                float follow = 1f - Mathf.Exp(-dt / Tuning.BondLag);
                Dictionary<int, MinionIdentity> live = null;
                foreach (PairData p in pairs)
                {
                    p.Mood *= moodKeep;
                    p.Memories.RemoveAll(m => Mathf.Abs(m.Current(now)) < Tuning.MemoryForget);
                    if (float.IsNaN(p.Compatibility))
                    {
                        live ??= LiveById();
                        p.Compatibility = live.TryGetValue(p.A, out MinionIdentity a) && live.TryGetValue(p.B, out MinionIdentity b)
                            ? Compatibility.Of(a, b) : 0f;
                    }
                    p.Bond += (p.Target(now) - p.Bond) * follow;
                    UpdateTie(p, ref live);
                }
            }
            catch (Exception e)
            {
                OniKit.Log.WarnOnce("SocialLedger.Sim1000ms", e);
            }
        }

        private void UpdateTie(PairData p, ref Dictionary<int, MinionIdentity> live)
        {
            Tie old = p.Tie;
            Tie now = old;
            TieLevels at = LifeOptions.TieLevels;
            switch (old)
            {
                case Tie.None:
                    if (p.Bond >= at.FriendForm) now = Tie.Friend;
                    else if (p.Bond <= Tuning.RivalForm && LifeOptions.ConflictFactor > 0f) now = Tie.Rival;
                    break;
                case Tie.Friend:
                    if (p.Bond < at.FriendHold) now = Tie.None;
                    else if (CanBecomePartners(p, at)) now = Tie.Partner;
                    else if (p.Bond >= at.BestFriendForm && Free(p, Tie.BestFriend)) now = Tie.BestFriend;
                    break;
                case Tie.BestFriend:
                    if (p.Bond < at.BestFriendHold) now = p.Bond >= at.FriendHold ? Tie.Friend : Tie.None;
                    else if (CanBecomePartners(p, at)) now = Tie.Partner;
                    break;
                case Tie.Partner:
                    if (p.Bond < at.PartnerHold)
                    {
                        now = p.Bond >= at.BestFriendHold && Free(p, Tie.BestFriend) ? Tie.BestFriend
                            : p.Bond >= at.FriendHold ? Tie.Friend : Tie.None;
                    }
                    break;
                case Tie.Rival:
                    if (p.Bond > Tuning.RivalHold) now = Tie.None;
                    break;
            }
            if (now == old)
            {
                return;
            }
            p.Tie = now;
            live ??= LiveById();
            string a = live.TryGetValue(p.A, out MinionIdentity ma) && ma != null ? ma.GetProperName() : "?";
            string b = live.TryGetValue(p.B, out MinionIdentity mb) && mb != null ? mb.GetProperName() : "?";
            if (old == Tie.Partner || now == Tie.Partner)
            {
                Places.PartnerBedroom.OnPartnersChanged(ma, mb);
            }
            switch (now)
            {
                case Tie.Friend:
                    AddLog(old == Tie.Partner ? LogKind.PartnersEnded : old == Tie.BestFriend ? LogKind.BestFriendsEnded : LogKind.BecameFriends, a, b);
                    break;
                case Tie.BestFriend: AddLog(old == Tie.Partner ? LogKind.PartnersEnded : LogKind.BecameBestFriends, a, b); break;
                case Tie.Partner: AddLog(LogKind.BecamePartners, a, b); break;
                case Tie.Rival: AddLog(LogKind.BecameRivals, a, b); break;
                case Tie.None:
                    AddLog(old == Tie.Rival ? LogKind.MadeUp : old == Tie.Partner ? LogKind.PartnersEnded : LogKind.Drifted, a, b);
                    break;
            }
        }

        /// <summary>True when <paramref name="id"/> holds <paramref name="tie"/> with anyone.</summary>
        public bool Has(int id, Tie tie)
        {
            foreach (PairData p in pairs)
            {
                if (p.Tie == tie && p.Involves(id))
                {
                    return true;
                }
            }
            return false;
        }

        private readonly Dictionary<int, int> partners = new Dictionary<int, int>();
        private int partnersVersion = -1;

        /// <summary>The InstanceID of <paramref name="id"/>'s partner, or 0. Rebuilt only when a tie changed.</summary>
        public int PartnerOf(int id)
        {
            if (partnersVersion != PairData.TieVersion)
            {
                partnersVersion = PairData.TieVersion;
                partners.Clear();
                foreach (PairData p in pairs)
                {
                    if (p.Tie == Tie.Partner)
                    {
                        partners[p.A] = p.B;
                        partners[p.B] = p.A;
                    }
                }
            }
            return partners.TryGetValue(id, out int other) ? other : 0;
        }

        private bool CanBecomePartners(PairData p, TieLevels at) => LifeOptions.NewPartners && p.Bond >= at.PartnerForm && Free(p, Tie.Partner);

        /// <summary>Neither of the pair holds <paramref name="tie"/> with anyone (one partner and one best friend each).</summary>
        private bool Free(PairData p, Tie tie) => !Has(p.A, tie) && !Has(p.B, tie);

        public void AddLog(LogKind kind, string a, string b, MomentKind moment = 0, int count = 0)
        {
            log.Add(new LogEntry { Cycle = Cycle, KindValue = (int)kind, NameA = a, NameB = b, MomentValue = (int)moment, Count = count });
            if (IsRoutine(kind))
            {
                int routine = 0, oldest = -1;
                for (int i = log.Count - 1; i >= 0; i--)
                {
                    if (IsRoutine(log[i].Kind))
                    {
                        routine++;
                        oldest = i;
                    }
                }
                if (routine > Tuning.MaxRoutineLogEntries)
                {
                    log.RemoveAt(oldest);
                }
            }
            if (log.Count > Tuning.MaxLogEntries)
            {
                log.RemoveRange(0, log.Count - Tuning.MaxLogEntries);
            }
        }

        /// <summary>Lines that come often (arcade matches, arguments): kept to their own share of the log.</summary>
        public static bool IsRoutine(LogKind kind) => kind == LogKind.Match || kind == LogKind.Argument || kind == LogKind.BoardGame;

        public static Dictionary<int, MinionIdentity> LiveById()
        {
            Dictionary<int, MinionIdentity> live = new Dictionary<int, MinionIdentity>();
            foreach (MinionIdentity m in Components.LiveMinionIdentities.Items)
            {
                int id = IdOf(m);
                if (id != 0)
                {
                    live[id] = m;
                }
            }
            return live;
        }

        /// <summary>The pairs of one Duplicant, strongest first (by absolute bond).</summary>
        public List<PairData> PairsOf(int id)
        {
            List<PairData> result = new List<PairData>();
            foreach (PairData p in pairs)
            {
                if (p.Involves(id))
                {
                    result.Add(p);
                }
            }
            result.Sort((x, y) => Mathf.Abs(y.Bond).CompareTo(Mathf.Abs(x.Bond)));
            return result;
        }
    }
}
