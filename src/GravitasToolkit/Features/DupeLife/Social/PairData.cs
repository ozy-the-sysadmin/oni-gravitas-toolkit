using System.Collections.Generic;
using KSerialization;

namespace GravitasToolkit.Features.DupeLife.Social
{
    /// <summary>The tie a pair holds. Saved by number: append only.</summary>
    public enum Tie
    {
        None = 0,
        Friend = 1,
        Partner = 2,
        Rival = 3,
        /// <summary>One per Duplicant, between friend and partner.</summary>
        BestFriend = 4,
    }

    /// <summary>
    /// What two Duplicants feel about each other. Symmetric: one record per pair, <see cref="A"/> &lt; <see cref="B"/>
    /// (their <c>KPrefabID.InstanceID</c>s). Times are in cycles (GameClock.GetTimeInCycles).
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class PairData
    {
        [Serialize] public int A;
        [Serialize] public int B;
        /// <summary>Today's feeling from chats, within ±<see cref="Tuning.MoodCap"/>; fades.</summary>
        [Serialize] public float Mood;
        /// <summary>The lasting bond, ±<see cref="Tuning.BondMax"/>; what ties read.</summary>
        [Serialize] public float Bond;
        [Serialize] public int TieValue;
        /// <summary>Last time both were on the same world (partners miss each other after a while apart).</summary>
        [Serialize] public float LastSameWorld;
        [Serialize] public List<MemoryData> Memories = new List<MemoryData>();
        /// <summary>Arcade matches: the last winner (InstanceID, 0 = none yet) and how many in a row they won.</summary>
        [Serialize] public int MatchWinner;
        [Serialize] public int MatchStreak;
        /// <summary>The cycle of the pair's last arcade match (-1: never); that day the match stands for their shared break.</summary>
        [Serialize] public int MatchCycle = -1;

        /// <summary>Fixed per pair, worked out from the two Duplicants (not saved).</summary>
        public float Compatibility = float.NaN;

        /// <summary>Goes up whenever any pair's tie changes, so caches of ties know to rebuild (not saved).</summary>
        public static int TieVersion { get; set; }

        public Tie Tie
        {
            get => (Tie)TieValue;
            set
            {
                if (TieValue != (int)value)
                {
                    TieValue = (int)value;
                    TieVersion++;
                }
            }
        }

        public bool Involves(int id) => A == id || B == id;

        public int Other(int id) => A == id ? B : A;

        public static long Key(int x, int y)
        {
            int a = x < y ? x : y;
            int b = x < y ? y : x;
            return ((long)a << 32) | (uint)b;
        }

        /// <summary>Where the bond is heading: baseline (compatibility) + mood + memories, clamped.</summary>
        public float Target(float now)
        {
            float baseline = float.IsNaN(Compatibility) ? 0f : Compatibility * Tuning.CompatibilityWeight;
            return UnityEngine.Mathf.Clamp(baseline + Mood + MemorySum(now), -Tuning.BondMax, Tuning.BondMax);
        }

        /// <summary>The bond is on its way down: its target lies clearly below it.</summary>
        public bool Falling(float now) => Target(now) < Bond - Tuning.FallingMargin;

        public float MemorySum(float now)
        {
            float sum = 0f;
            for (int i = 0; i < Memories.Count; i++)
            {
                sum += Memories[i].Current(now);
            }
            return sum;
        }
    }

    /// <summary>One remembered moment of a pair; its weight fades by <see cref="Tuning.MemoryFadePerCycle"/> a cycle.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class MemoryData
    {
        [Serialize] public int KindValue;
        /// <summary>The Duplicant who did it (InstanceID), or 0 for a shared moment.</summary>
        [Serialize] public int Actor;
        [Serialize] public float Value;
        [Serialize] public float Start;

        public MomentKind Kind => (MomentKind)KindValue;

        public float Current(float now)
        {
            float age = now - Start;
            return age <= 0f ? Value : Value * UnityEngine.Mathf.Pow(1f - Tuning.MemoryFadePerCycle, age);
        }
    }

    /// <summary>What a log line says. Saved by number: append only.</summary>
    public enum LogKind
    {
        BecameFriends = 0,
        BecamePartners = 1,
        BecameRivals = 2,
        Drifted = 3,
        MadeUp = 4,
        PartnersEnded = 5,
        Grief = 6,
        PrintDay = 7,
        Moment = 8,
        BecameBestFriends = 9,
        BestFriendsEnded = 10,
        Party = 11,
        Celebration = 12,
        Dinner = 13,
        Memorial = 14,
        EventPutOff = 15,
        /// <summary>An arcade match: <see cref="LogEntry.NameA"/> beat <see cref="LogEntry.NameB"/>; Count 1 = the loser took it badly.</summary>
        Match = 16,
        Argument = 17,
        /// <summary>A board game at the Game Table: <see cref="LogEntry.NameA"/> beat <see cref="LogEntry.NameB"/>.</summary>
        BoardGame = 18,
    }

    /// <summary>A line of the social log. Names are kept as text, so the line still reads after a death.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class LogEntry
    {
        [Serialize] public int Cycle;
        [Serialize] public int KindValue;
        [Serialize] public string NameA;
        [Serialize] public string NameB;
        /// <summary>For <see cref="LogKind.Moment"/>: the moment; the actor is <see cref="NameA"/>.</summary>
        [Serialize] public int MomentValue;
        /// <summary>For events: how many came; for <see cref="LogKind.EventPutOff"/>: the cycle it moved to.</summary>
        [Serialize] public int Count;

        public LogKind Kind => (LogKind)KindValue;

        /// <summary>The line as text; <paramref name="bold"/> marks the names.</summary>
        public string Describe(bool bold = false)
        {
            string a = bold && !string.IsNullOrEmpty(NameA) ? "<b>" + NameA + "</b>" : NameA;
            string b = bold && !string.IsNullOrEmpty(NameB) ? "<b>" + NameB + "</b>" : NameB;
            switch (Kind)
            {
                case LogKind.BecameFriends: return string.Format(LifeText.EventBecameFriends, a, b);
                case LogKind.BecamePartners: return string.Format(LifeText.EventBecamePartners, a, b);
                case LogKind.BecameBestFriends: return string.Format(LifeText.EventBecameBestFriends, a, b);
                case LogKind.BestFriendsEnded: return string.Format(LifeText.EventBestFriendsEnded, a, b);
                case LogKind.BecameRivals: return string.Format(LifeText.EventBecameRivals, a, b);
                case LogKind.Drifted: return string.Format(LifeText.EventDrifted, a, b);
                case LogKind.MadeUp: return string.Format(LifeText.EventMadeUp, a, b);
                case LogKind.PartnersEnded: return string.Format(LifeText.EventPartnersEnded, a, b);
                case LogKind.Grief: return string.Format(LifeText.EventGrief, a, b);
                case LogKind.PrintDay: return string.Format(LifeText.EventPrintDay, a);
                case LogKind.Party: return string.Format(Count == 1 ? LifeText.EventPartyOne : LifeText.EventParty, a, Count);
                case LogKind.Celebration: return string.Format(Count == 1 ? LifeText.EventPartyOne : LifeText.EventParty, a, Count);
                case LogKind.Dinner: return string.Format(LifeText.EventDinner, a, b);
                case LogKind.Memorial: return string.Format(Count == 1 ? LifeText.EventMemorialOne : LifeText.EventMemorial, a, Count);
                case LogKind.EventPutOff: return string.Format(LifeText.EventPutOff, a);
                case LogKind.Match: return string.Format(Count == 1 ? LifeText.EventMatchSore : LifeText.EventMatch, a, b);
                case LogKind.Argument: return string.Format(LifeText.EventArgument, a, b);
                case LogKind.BoardGame: return string.Format(LifeText.EventBoardGame, a, b);
                case LogKind.Moment:
                    MomentKind moment = (MomentKind)MomentValue;
                    string what = Moments.Describe(moment, a, b);
                    // Shared moments name nobody: say who.
                    return what.Contains(a) ? what : string.Format(LifeText.EventMoment, a, b, what);
                default: return Kind.ToString();
            }
        }
    }
}
