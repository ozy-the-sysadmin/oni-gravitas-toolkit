using System;
using System.Collections.Generic;
using GravitasToolkit.Features.DupeLife.Life;
using HarmonyLib;
using UnityEngine;

namespace GravitasToolkit.Features.DupeLife.Social
{
    /// <summary>How a pair stands for a match or a talk: what decides whether it goes well.</summary>
    internal enum Standing
    {
        /// <summary>Friends, best friends, partners.</summary>
        Close,
        Neutral,
        /// <summary>No tie, and the bond low (<see cref="Tuning.LowBond"/> or below) or falling.</summary>
        Low,
        Rival,
    }

    /// <summary>
    /// Competition on buildings the game already has (owner decision 2026-11-30), part of Social. No morale: the game's
    /// own arcade and cooler effects stay as they are; this only moves ties and feeds days.
    ///
    /// Arcade Cabinet: two Duplicants whose sessions (15 s) overlap at least half a session play a match, decided when
    /// the first of them finishes. The winner is drawn with a light weighting by Athletics (reflexes; the arcade trains
    /// nothing, so no attribute is a better fit): 50 % plus 4 % a point of difference, within 20-80 %. The loser takes
    /// it badly by chance, more often the worse the pair stands and the longer the winner's streak (<see cref="Tuning"/>):
    /// a good match leaves a good memory, a bad one a bad memory. The match stands for the pair's shared break that day.
    /// Winner: "Won an arcade match" (Company); loser: "Lost an arcade match" (mild). A log line either way.
    ///
    /// Water Cooler: when a Duplicant starts talking at a cooler, each pair it makes with someone already talking there
    /// may argue (rolled once a pair a cycle; a Duplicant argues at most once a cycle): rarely between friends, more often
    /// between low, falling or rival pairs. The argument happens on the first line between them while either is still
    /// at the cooler or just left it (<see cref="Tuning.QuarrelGrace"/>): a bad memory, "Argued at the water cooler" for
    /// both, a log line; meanwhile their lines to each other count as disagreements and a quarreller at the cooler talks
    /// with the game's unhappy gestures. No line between them, no argument. No notification.
    /// </summary>
    internal static class Competition
    {
        private sealed class Session
        {
            public ArcadeMachineWorkable Seat;
            public MinionIdentity Player;
            public float Start;
            public bool Matched;
        }

        private sealed class Quarrel
        {
            public int A;
            public int B;
            public int Cycle;
            public bool Happened;
            /// <summary>Game time it ends: open while either is still talking at the cooler, then a short grace.</summary>
            public float Until = float.MaxValue;

            public int Other(int id) => A == id ? B : A;
        }

        /// <summary>What a match came to (tests read it).</summary>
        public sealed class MatchResult
        {
            public MinionIdentity Winner;
            public MinionIdentity Loser;
            public float WinChanceFirst;
            public Standing Standing;
            public int Streak;
            public float SoreChance;
            public bool Sore;
        }

        private static readonly List<Session> sessions = new List<Session>();
        private static readonly List<Quarrel> quarrels = new List<Quarrel>();
        private static readonly Dictionary<SocialGatheringPointWorkable, WaterCooler> coolerOf = new Dictionary<SocialGatheringPointWorkable, WaterCooler>();
        /// <summary>Duplicants talking at a cooler now (InstanceIDs).</summary>
        private static readonly HashSet<int> atCooler = new HashSet<int>();
        /// <summary>Pairs whose argument roll was made, to the cycle (once a pair a cycle).</summary>
        private static readonly Dictionary<long, int> rolled = new Dictionary<long, int>();
        /// <summary>Duplicants who argued, to the cycle (once a Duplicant a cycle).</summary>
        private static readonly Dictionary<int, int> argued = new Dictionary<int, int>();
        private static AccessTools.FieldRef<WaterCooler, SocialGatheringPointWorkable[]> coolerWorkables;
        private static Game game;

        /// <summary>Called when a colony is left (its objects go without OnCleanUp).</summary>
        internal static void ForgetColony()
        {
            sessions.Clear();
            quarrels.Clear();
            coolerOf.Clear();
            atCooler.Clear();
            rolled.Clear();
            argued.Clear();
        }

        /// <summary>Matches and arguments counted since the game started (tests).</summary>
        public static int Matches, Arguments;

        /// <summary>When set, every roll of the game's hooks (winner, sore loser, argument) uses it instead of a random one (tests).</summary>
        public static float? RollOverride { get; set; }

        private static float Roll() => RollOverride ?? UnityEngine.Random.value;

        public static void Install()
        {
            coolerWorkables = AccessTools.FieldRefAccess<WaterCooler, SocialGatheringPointWorkable[]>("workables");
            Type arcade = typeof(ArcadeMachineWorkable), talk = typeof(SocialGatheringPointWorkable), self = typeof(Competition);
            DupeLifeFeature.Patch(AccessTools.Method(arcade, "OnStartWork"), "ArcadeMachineWorkable.OnStartWork", self, postfix: nameof(Arcade_OnStartWork_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(arcade, "OnCompleteWork"), "ArcadeMachineWorkable.OnCompleteWork", self, postfix: nameof(Arcade_OnCompleteWork_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(arcade, "OnStopWork"), "ArcadeMachineWorkable.OnStopWork", self, postfix: nameof(Arcade_OnStopWork_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(WaterCooler), "OnSpawn"), "WaterCooler.OnSpawn", self, postfix: nameof(WaterCooler_OnSpawn_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(WaterCooler), "OnCleanUp"), "WaterCooler.OnCleanUp", self, prefix: nameof(WaterCooler_OnCleanUp_Prefix));
            DupeLifeFeature.Patch(AccessTools.Method(talk, "OnStartWork"), "SocialGatheringPointWorkable.OnStartWork", self, postfix: nameof(Talk_OnStartWork_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(talk, "OnStopWork"), "SocialGatheringPointWorkable.OnStopWork", self, postfix: nameof(Talk_OnStopWork_Postfix));
            DupeLifeFeature.Patch(AccessTools.Method(talk, "OnStartedTalking"), "SocialGatheringPointWorkable.OnStartedTalking", self, prefix: nameof(Talk_OnStartedTalking_Prefix));
        }

        private static bool Active => SocialLedger.Running && SocialLedger.Instance != null;

        private static float Time => GameClock.Instance != null ? GameClock.Instance.GetTime() : 0f;

        /// <summary>A new colony: the lists of the last one point at destroyed objects.</summary>
        private static void EnsureColony()
        {
            if (game != Game.Instance)
            {
                game = Game.Instance;
                sessions.Clear();
                quarrels.Clear();
                coolerOf.Clear();
                atCooler.Clear();
                rolled.Clear();
                argued.Clear();
            }
        }

        private static MinionIdentity Minion(Component c) => c != null && c.TryGetComponent(out MinionIdentity m) ? m : null;

        // ---- How a pair stands ----

        public static Standing StandingOf(PairData p, float now)
        {
            if (p == null)
            {
                return Standing.Neutral;
            }
            switch (p.Tie)
            {
                case Tie.Friend:
                case Tie.BestFriend:
                case Tie.Partner:
                    return Standing.Close;
                case Tie.Rival:
                    return Standing.Rival;
            }
            return p.Bond <= Tuning.LowBond || p.Falling(now) ? Standing.Low : Standing.Neutral;
        }

        public static float SoreChance(Standing s, int streak)
        {
            float b = s == Standing.Close ? Tuning.SoreClose : s == Standing.Neutral ? Tuning.SoreNeutral : s == Standing.Low ? Tuning.SoreLow : Tuning.SoreRival;
            return Mathf.Min(1f, LifeOptions.ConflictFactor * (b + Mathf.Min(Tuning.SoreStreakMax, Tuning.SoreStreakStep * Mathf.Max(0, streak - 1))));
        }

        public static float ArgueChance(Standing s) =>
            LifeOptions.ConflictFactor * (s == Standing.Close ? Tuning.ArgueClose : s == Standing.Neutral ? Tuning.ArgueNeutral : s == Standing.Low ? Tuning.ArgueLow : Tuning.ArgueRival);

        // ---- Arcade ----

        private static void Arcade_OnStartWork_Postfix(ArcadeMachineWorkable __instance, WorkerBase worker)
        {
            try
            {
                if (!Active)
                {
                    return;
                }
                EnsureColony();
                MinionIdentity m = Minion(worker);
                sessions.RemoveAll(s => s.Seat == __instance || s.Seat == null);
                if (m != null)
                {
                    sessions.Add(new Session { Seat = __instance, Player = m, Start = Time });
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Competition.ArcadeStart", e);
            }
        }

        /// <summary>A player finished a session: a match if the other seat's player has been playing alongside long enough.</summary>
        private static void Arcade_OnCompleteWork_Postfix(ArcadeMachineWorkable __instance, WorkerBase worker)
        {
            try
            {
                if (!Active)
                {
                    return;
                }
                EnsureColony();
                Session mine = sessions.Find(s => s.Seat == __instance);
                if (mine == null || mine.Matched || mine.Player == null || Minion(worker) != mine.Player)
                {
                    return;
                }
                Session other = sessions.Find(s => s != mine && s.Seat != null && s.Seat.owner == __instance.owner && !s.Matched && s.Player != null);
                if (other == null || Time - Mathf.Max(mine.Start, other.Start) < Tuning.MatchOverlap)
                {
                    return;
                }
                mine.Matched = other.Matched = true;
                ResolveMatch(mine.Player, other.Player, Roll(), Roll());
            }
            catch (Exception e)
            {
                Log.WarnOnce("Competition.ArcadeComplete", e);
            }
        }

        private static void Arcade_OnStopWork_Postfix(ArcadeMachineWorkable __instance)
        {
            try
            {
                sessions.RemoveAll(s => s.Seat == __instance || s.Seat == null);
            }
            catch (Exception e)
            {
                Log.WarnOnce("Competition.ArcadeStop", e);
            }
        }

        /// <summary>
        /// A match between <paramref name="a"/> and <paramref name="b"/>: <paramref name="winRoll"/> below a's win chance
        /// makes a the winner; <paramref name="soreRoll"/> below the sore chance makes the loser take it badly.
        /// </summary>
        public static MatchResult ResolveMatch(MinionIdentity a, MinionIdentity b, float winRoll, float soreRoll)
        {
            SocialLedger ledger = SocialLedger.Instance;
            PairData p = ledger != null ? ledger.Get(a, b) : null;
            if (p == null)
            {
                return null;
            }
            float now = SocialLedger.Now;
            int cycle = SocialLedger.Cycle;
            MatchResult r = new MatchResult { WinChanceFirst = Mathf.Clamp(0.5f + Tuning.MatchPerAthletics * (Athletics(a) - Athletics(b)), Tuning.MatchWinMin, Tuning.MatchWinMax) };
            r.Winner = winRoll < r.WinChanceFirst ? a : b;
            r.Loser = r.Winner == a ? b : a;
            int winnerId = SocialLedger.IdOf(r.Winner);
            r.Standing = StandingOf(p, now);
            r.Streak = p.MatchWinner == winnerId ? p.MatchStreak + 1 : 1;
            p.MatchWinner = winnerId;
            p.MatchStreak = r.Streak;
            r.SoreChance = SoreChance(r.Standing, r.Streak);
            r.Sore = soreRoll < r.SoreChance;
            // The match is the pair's shared moment of the day: a shared break noted earlier today gives way to it.
            p.MatchCycle = cycle;
            p.Memories.RemoveAll(m => m.Kind == MomentKind.SharedBreak && Mathf.FloorToInt(m.Start) == Mathf.FloorToInt(now));
            ledger.AddMoment(a, b, r.Sore ? MomentKind.SoreLoser : MomentKind.GoodMatch, r.Sore ? r.Loser : null);
            LifeRecord.Note(r.Winner.gameObject, LifeEvent.WonMatch, r.Loser.gameObject);
            LifeRecord.Note(r.Loser.gameObject, LifeEvent.LostMatch, r.Winner.gameObject);
            ledger.AddLog(LogKind.Match, r.Winner.GetProperName(), r.Loser.GetProperName(), count: r.Sore ? 1 : 0);
            Matches++;
            return r;
        }

        private static float Athletics(MinionIdentity m)
        {
            Klei.AI.AttributeInstance a = Db.Get().Attributes.Athletics.Lookup(m);
            return a != null ? a.GetTotalValue() : 0f;
        }

        // ---- Water Cooler ----

        private static void WaterCooler_OnSpawn_Postfix(WaterCooler __instance)
        {
            try
            {
                EnsureColony();
                foreach (SocialGatheringPointWorkable w in coolerWorkables(__instance) ?? Array.Empty<SocialGatheringPointWorkable>())
                {
                    if (w != null)
                    {
                        coolerOf[w] = __instance;
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Competition.CoolerSpawn", e);
            }
        }

        private static void WaterCooler_OnCleanUp_Prefix(WaterCooler __instance)
        {
            try
            {
                foreach (SocialGatheringPointWorkable w in coolerWorkables(__instance) ?? Array.Empty<SocialGatheringPointWorkable>())
                {
                    if (w != null)
                    {
                        coolerOf.Remove(w);
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Competition.CoolerCleanUp", e);
            }
        }

        /// <summary>Starts talking at a cooler: each pair with someone already talking there may argue.</summary>
        private static void Talk_OnStartWork_Postfix(SocialGatheringPointWorkable __instance, WorkerBase worker)
        {
            try
            {
                if (!Active)
                {
                    return;
                }
                EnsureColony();
                MinionIdentity me = Minion(worker);
                if (me == null || !coolerOf.TryGetValue(__instance, out WaterCooler cooler) || cooler == null)
                {
                    return;
                }
                atCooler.Add(SocialLedger.IdOf(me));
                float now = Time;
                int cycle = SocialLedger.Cycle;
                quarrels.RemoveAll(q => q.Until < now || q.Cycle != cycle);
                foreach (SocialGatheringPointWorkable w in coolerWorkables(cooler))
                {
                    MinionIdentity other = w != null && w != __instance ? Minion(w.worker) : null;
                    if (other != null && other != me)
                    {
                        ConsiderArgument(me, other, Roll());
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Competition.TalkStart", e);
            }
        }

        private static void Talk_OnStopWork_Postfix(WorkerBase worker)
        {
            try
            {
                int id = SocialLedger.IdOf(worker);
                if (!atCooler.Remove(id))
                {
                    return;
                }
                foreach (Quarrel q in quarrels)
                {
                    if ((q.A == id || q.B == id) && !atCooler.Contains(q.Other(id)))
                    {
                        q.Until = Time + Tuning.QuarrelGrace;
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Competition.TalkStop", e);
            }
        }

        /// <summary>
        /// A cooler worker hears a line: a quarrelling talker gestures unhappily (the game's own disagreement anims);
        /// otherwise the game's code runs as it is.
        /// </summary>
        private static bool Talk_OnStartedTalking_Prefix(SocialGatheringPointWorkable __instance, object data)
        {
            try
            {
                if (!Active || quarrels.Count == 0 || !(data is ConversationManager.StartedTalkingEvent line) || __instance.worker == null)
                {
                    return true;
                }
                MinionIdentity me = Minion(__instance.worker);
                if (me == null || line.talker != me.gameObject || !InQuarrel(SocialLedger.IdOf(me)) || !me.TryGetComponent(out KBatchedAnimController anim))
                {
                    return true;
                }
                anim.Play("unhappy" + UnityEngine.Random.Range(1, 9));
                anim.Queue("idle", KAnim.PlayMode.Loop);
                __instance.timesConversed++;
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("Competition.TalkLine", e);
                return true;
            }
        }

        /// <summary>
        /// Rolls whether two Duplicants at the same cooler argue: once a pair a cycle, and not when either argued today.
        /// True when they will (the argument happens on their first line to each other).
        /// </summary>
        public static bool ConsiderArgument(MinionIdentity a, MinionIdentity b, float roll)
        {
            SocialLedger ledger = SocialLedger.Instance;
            int ia = SocialLedger.IdOf(a), ib = SocialLedger.IdOf(b), cycle = SocialLedger.Cycle;
            if (ledger == null || ia == 0 || ib == 0 || ia == ib)
            {
                return false;
            }
            long key = PairData.Key(ia, ib);
            if (rolled.TryGetValue(key, out int done) && done == cycle)
            {
                return false;
            }
            rolled[key] = cycle;
            if ((argued.TryGetValue(ia, out int da) && da == cycle) || (argued.TryGetValue(ib, out int db) && db == cycle))
            {
                return false;
            }
            if (roll >= ArgueChance(StandingOf(ledger.Get(a, b), SocialLedger.Now)))
            {
                return false;
            }
            quarrels.Add(new Quarrel { A = ia, B = ib, Cycle = cycle });
            return true;
        }

        private static void Argue(Quarrel q, MinionIdentity a, MinionIdentity b)
        {
            q.Happened = true;
            argued[q.A] = argued[q.B] = q.Cycle;
            SocialLedger ledger = SocialLedger.Instance;
            ledger.AddMoment(a, b, MomentKind.Argued);
            LifeRecord.Note(a.gameObject, LifeEvent.Argued, b.gameObject);
            LifeRecord.Note(b.gameObject, LifeEvent.Argued, a.gameObject);
            ledger.AddLog(LogKind.Argument, a.GetProperName(), b.GetProperName());
            Arguments++;
        }

        private static Quarrel Find(int x, int y)
        {
            int cycle = SocialLedger.Cycle;
            float now = Time;
            foreach (Quarrel q in quarrels)
            {
                if (q.Cycle == cycle && q.Until >= now && ((q.A == x && q.B == y) || (q.A == y && q.B == x)))
                {
                    return q;
                }
            }
            return null;
        }

        private static bool InQuarrel(int id)
        {
            int cycle = SocialLedger.Cycle;
            float now = Time;
            foreach (Quarrel q in quarrels)
            {
                if (q.Cycle == cycle && q.Until >= now && (q.A == id || q.B == id))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>True while the two are quarrelling at a cooler: their lines to each other are disagreements.</summary>
        public static bool Quarrelling(Component x, Component y) =>
            quarrels.Count > 0 && x != null && y != null && Find(SocialLedger.IdOf(x), SocialLedger.IdOf(y)) != null;

        /// <summary>
        /// A line between two Duplicants (from the listener's StartedTalking): the first one between a quarrelling pair
        /// is their argument. True while they quarrel (the line is a disagreement).
        /// </summary>
        public static bool OnLine(MinionIdentity talker, MinionIdentity listener)
        {
            if (quarrels.Count == 0 || !Active || talker == null || listener == null)
            {
                return false;
            }
            Quarrel q = Find(SocialLedger.IdOf(talker), SocialLedger.IdOf(listener));
            if (q == null)
            {
                return false;
            }
            if (!q.Happened)
            {
                Argue(q, talker, listener);
            }
            return true;
        }

        /// <summary>Plays the argument out now, as if their first line had been spoken (tests).</summary>
        public static bool ArgueNow(MinionIdentity a, MinionIdentity b)
        {
            Quarrel q = Find(SocialLedger.IdOf(a), SocialLedger.IdOf(b));
            if (q == null || q.Happened)
            {
                return false;
            }
            Argue(q, a, b);
            return true;
        }

        /// <summary>Forgets today's rolls, arguments and quarrels (tests).</summary>
        public static void ResetDay()
        {
            rolled.Clear();
            argued.Clear();
            quarrels.Clear();
            atCooler.Clear();
        }
    }
}
