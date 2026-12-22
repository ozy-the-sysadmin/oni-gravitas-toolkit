namespace GravitasToolkit.Features.DupeLife.Social
{
    /// <summary>The bond at which each good tie forms, and the lower one until which it holds.</summary>
    internal sealed class TieLevels
    {
        public float FriendForm;
        public float FriendHold;
        public float BestFriendForm;
        public float BestFriendHold;
        public float PartnerForm;
        public float PartnerHold;
    }

    /// <summary>
    /// Every number of the relationship model in one place. Model and its simulation: the design file
    /// ("Progression model").
    /// </summary>
    internal static class Tuning
    {
        public const float Cycle = 600f;

        // ---- Bond: what the tie reads. Follows (baseline + mood + memories) with a lag. ----
        public const float BondMax = 100f;
        /// <summary>Time constant of the bond following its target (seconds).</summary>
        public const float BondLag = 1f * Cycle;
        /// <summary>
        /// Baseline = compatibility (-1..1) times this. Below every <see cref="TieLevels.FriendForm"/>: compatibility
        /// alone never makes a tie, but it sets which of the pairs in daily contact (mood and memories
        /// hold them near +30) become friends.
        /// </summary>
        public const float CompatibilityWeight = 40f;

        // ---- Mood: today's feeling, moved by chat lines. ----
        /// <summary>Chat lines pull the mood towards plus or minus this, never past it: chats alone make no tie.</summary>
        public const float MoodCap = 35f;
        /// <summary>Share of the distance to the cap one chat line covers (the count sets the speed, the good/bad ratio the level).</summary>
        public const float MoodStep = 0.04f;
        /// <summary>A greeting counts as this share of a chat line.</summary>
        public const float GreetingWeight = 0.5f;
        /// <summary>Time constant of the mood fading back to 0 without chats (seconds).</summary>
        public const float MoodFade = 3f * Cycle;
        /// <summary>
        /// An unhappy line (disagreement, dissatisfaction) weighs 1 - compatibility times this: up to 1.75 lines between
        /// the least compatible pair, 0.25 between the most compatible one. Happy lines always weigh 1.
        /// </summary>
        public const float DisagreementCompatibility = 0.75f;

        // ---- Memories ----
        /// <summary>Share of a memory's value lost per cycle.</summary>
        public const float MemoryFadePerCycle = 0.05f;
        /// <summary>A memory below this (absolute) is forgotten.</summary>
        public const float MemoryForget = 1f;
        public const int MaxMemoriesPerPair = 10;

        // ---- Ties (hysteresis: forms at the first value, holds until the second) ----
        public static readonly TieLevels NormalTies = new TieLevels
        {
            FriendForm = 45f, FriendHold = 30f, BestFriendForm = 60f, BestFriendHold = 45f, PartnerForm = 70f, PartnerHold = 50f,
        };
        /// <summary>Holds as <see cref="NormalTies"/> does, so switching to it ends no tie.</summary>
        public static readonly TieLevels SlowTies = new TieLevels
        {
            FriendForm = 52f, FriendHold = 30f, BestFriendForm = 70f, BestFriendHold = 45f, PartnerForm = 82f, PartnerHold = 50f,
        };
        public static readonly TieLevels FastTies = new TieLevels
        {
            FriendForm = 41f, FriendHold = 27f, BestFriendForm = 52f, BestFriendHold = 39f, PartnerForm = 60f, PartnerHold = 43f,
        };
        public const float RivalForm = -45f;
        public const float RivalHold = -30f;

        // ---- Affinity at breaks (Affinity.cs) ----
        /// <summary>Path cost of one cell of walking for a Duplicant (the game's floor step costs 10).</summary>
        public const int PathCostPerCell = 10;
        /// <summary>At most this many cells farther to relax or eat near a friend.</summary>
        public const int FriendDetourCells = 30;
        public const int BestFriendDetourCells = 40;
        public const int PartnerDetourCells = 50;
        /// <summary>At most this many cells farther to keep away from a rival.</summary>
        public const int RivalDetourCells = 30;
        /// <summary>Two spots are near each other within this many cells across and <see cref="NearRows"/> up or down.</summary>
        public const int NearCells = 4;
        public const int NearRows = 2;
        /// <summary>Share of the detour for being in the same Recreation Room, Mess Hall or other built room, but not near.</summary>
        public const float SameRoomShare = 0.5f;

        // ---- Competition (Competition.cs) ----
        /// <summary>A bond whose target lies this far below it is falling.</summary>
        public const float FallingMargin = 5f;
        /// <summary>A pair without a tie at or below this bond counts as low (like a falling one).</summary>
        public const float LowBond = -15f;
        /// <summary>Two arcade sessions (15 s each) are a match when they overlap this long: half a session.</summary>
        public const float MatchOverlap = 7.5f;
        /// <summary>Win chance moves this much per point of Athletics between the players (reflexes), within the bounds.</summary>
        public const float MatchPerAthletics = 0.04f;
        public const float MatchWinMin = 0.2f;
        public const float MatchWinMax = 0.8f;
        /// <summary>Chance the loser takes a match badly (a bad memory instead of a good one), by how the pair stands.</summary>
        public const float SoreClose = 0.1f;
        public const float SoreNeutral = 0.25f;
        public const float SoreLow = 0.5f;
        public const float SoreRival = 0.7f;
        /// <summary>Added for each loss in a row to the same winner after the first, at most <see cref="SoreStreakMax"/>.</summary>
        public const float SoreStreakStep = 0.1f;
        public const float SoreStreakMax = 0.3f;
        /// <summary>Chance two Duplicants talking at the same water cooler argue (once a pair a cycle, an argument a Duplicant a cycle).</summary>
        public const float ArgueClose = 0.01f;
        public const float ArgueNeutral = 0.03f;
        public const float ArgueLow = 0.15f;
        public const float ArgueRival = 0.3f;
        /// <summary>Game seconds a decided argument still waits for its first line after both left the cooler.</summary>
        public const float QuarrelGrace = 10f;

        // ---- Log ----
        public const int MaxLogEntries = 200;
        /// <summary>Routine lines (matches, arguments) kept at most, so they never push ties and events out of the log.</summary>
        public const int MaxRoutineLogEntries = 60;
    }
}
