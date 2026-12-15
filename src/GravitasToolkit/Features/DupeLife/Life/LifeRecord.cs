using System.Collections.Generic;
using GravitasToolkit.Features.DupeLife.Social;
using KSerialization;
using UnityEngine;

namespace GravitasToolkit.Features.DupeLife.Life
{
    /// <summary>
    /// One Duplicant's days: what happened today (each kind of event counts once a day), the daily score of the last
    /// 20 cycles, likes learned from their own record (favourite meal, favourite pastime), the pet peeve (the bad event
    /// met on most days, counted double) and the "Lately" facts. Also the Social need (LifeRecord.Social.cs) and
    /// Fulfilment's tracks, perks and Thriving (LifeRecord.Fulfilment.cs). On the Duplicant prefab; a save loads without
    /// the mod (the game skips the unknown component).
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed partial class LifeRecord : KMonoBehaviour
    {
        public const int HistoryDays = 20;
        /// <summary>A day's score is clamped to plus or minus this.</summary>
        public const float DailyCap = 3f;
        /// <summary>A meal or pastime becomes a like, and a bad event the pet peeve, after this many times (days for the peeve).</summary>
        public const int MinTimesForLike = 3;
        /// <summary>At most this many different meals and pastimes are counted; the least met is dropped first.</summary>
        private const int MaxTallies = 24;
        /// <summary>Work completions a day before light or darkness at work counts.</summary>
        private const int MinWorkForLight = 3;
        private const int MaxTodayWith = 8;

        /// <summary>The cycle being recorded (GameClock.GetCycle), -1 until the record first spawns on a Duplicant with a part on.</summary>
        [Serialize] private int day = -1;
        [Serialize] private List<int> today = new List<int>();
        /// <summary>Duplicants (KPrefabID.InstanceID) met in today's pair events.</summary>
        [Serialize] private List<int> todayWith = new List<int>();
        /// <summary>Daily scores, oldest first.</summary>
        [Serialize] private List<float> history = new List<float>();
        /// <summary>The average of the two followed tracks (before the tracks: the M4 single meter, read once by the move to tracks).</summary>
        [Serialize] private float fulfilment;
        /// <summary>Days each event was met, indexed by <see cref="LifeEvent"/> (before the tracks: bad events only).</summary>
        [Serialize] private List<int> badDays = new List<int>();
        [Serialize] private List<Tally> meals = new List<Tally>();
        [Serialize] private List<Tally> pastimes = new List<Tally>();

        [Serialize] private string lastMeal;
        [Serialize] private float lastMealAt = -1f;
        [Serialize] private string lastBed;
        [Serialize] private float lastSleepAt = -1f;
        [Serialize] private string lastToilet;
        [Serialize] private float lastToiletAt = -1f;
        [Serialize] private string lastFun;
        [Serialize] private float lastFunAt = -1f;

        /// <summary>A light, cold, noise or movement woke them since they last got up (once a night).</summary>
        [Serialize] private bool sleepDisturbed;
        /// <summary>Used a toilet and has not washed since.</summary>
        [Serialize] private bool washPending;
        [Serialize] private int litWork;
        [Serialize] private int darkWork;

        /// <summary>Records of the Duplicants in the loaded colony (not saved; entries of a left colony are dropped).</summary>
        private static readonly List<LifeRecord> live = new List<LifeRecord>();

        public static IReadOnlyList<LifeRecord> Live => live;

        /// <summary>Called when a colony is left (its objects go without OnCleanUp).</summary>
        internal static void ForgetColony()
        {
            live.Clear();
        }

        /// <summary>False while both Fulfilment and the Social need are off: a record kept from a save then stays as loaded.</summary>
        public static bool Running => LifeOptions.Fulfilment || LifeOptions.SocialNeed;

        public int Day => day;

        public IReadOnlyList<int> TodayRaw => today;

        public IReadOnlyList<int> TodayWith => todayWith;

        public IReadOnlyList<float> History => history;

        /// <summary>Fulfilment, 0 to 100: the average of the two followed tracks (Thriving reads it).</summary>
        public float Fulfilment => fulfilment;

        public string LastMeal => lastMeal;
        public float LastMealAt => lastMealAt;
        public string LastBed => lastBed;
        public float LastSleepAt => lastSleepAt;
        public string LastToilet => lastToilet;
        public float LastToiletAt => lastToiletAt;
        public string LastFun => lastFun;
        public float LastFunAt => lastFunAt;

        public bool Met(LifeEvent e) => today.Contains((int)e);

        public float TodayScore => ScoreOf(today);

        protected override void OnSpawn()
        {
            base.OnSpawn();
            today ??= new List<int>();
            todayWith ??= new List<int>();
            history ??= new List<float>();
            badDays ??= new List<int>();
            meals ??= new List<Tally>();
            pastimes ??= new List<Tally>();
            meals.RemoveAll(t => t == null || string.IsNullOrEmpty(t.Id));
            pastimes.RemoveAll(t => t == null || string.IsNullOrEmpty(t.Id));
            // A record on a stored Duplicant (StoredMinionIdentity) only holds the data until the Duplicant comes back.
            if (!Running || !TryGetComponent(out MinionIdentity _))
            {
                return;
            }
            live.RemoveAll(r => r == null);
            live.Add(this);
            LifeHooks.Subscribe(this);
            BeginDay();
            SpawnFulfilment();
        }

        protected override void OnCleanUp()
        {
            live.Remove(this);
            LifeHooks.Forget(this);
            base.OnCleanUp();
        }

        // ---- Recording ----

        /// <summary>Records <paramref name="e"/> for the Duplicant <paramref name="go"/>, if it has a record and the part is on.</summary>
        public static void Note(GameObject go, LifeEvent e, GameObject other = null)
        {
            if (Running && go != null && go.TryGetComponent(out LifeRecord record))
            {
                record.Add(e, other);
            }
        }

        public static LifeRecord Of(Component c) => c != null && c.TryGetComponent(out LifeRecord r) ? r : null;

        public static LifeRecord Of(GameObject go) => go != null && go.TryGetComponent(out LifeRecord r) ? r : null;

        /// <summary>Records an event of today (closing yesterday first if the cycle changed). False when already met today.</summary>
        public bool Add(LifeEvent e, GameObject other = null)
        {
            RollIfNewDay();
            return AddToday(e, other);
        }

        /// <summary>
        /// Records an event that belongs to the day just ending (decor of "yesterday" is worked out while the game's
        /// NewDay event runs, before this record closes the day).
        /// </summary>
        public void AddToClosingDay(LifeEvent e)
        {
            if (day < 0)
            {
                day = SocialLedger.Cycle;
            }
            AddToday(e, null);
        }

        private bool AddToday(LifeEvent e, GameObject other)
        {
            if (!LifeEvents.Valid(e))
            {
                return false;
            }
            if (other != null)
            {
                int id = SocialLedger.IdOf(other.transform);
                if (id != 0 && id != SocialLedger.IdOf(this) && !todayWith.Contains(id) && todayWith.Count < MaxTodayWith)
                {
                    todayWith.Add(id);
                }
            }
            int k = (int)e;
            if (today.Contains(k))
            {
                return false;
            }
            today.Add(k);
            if (LifeOptions.SocialNeed)
            {
                Fill(LifeEvents.SocialFill(e));
            }
            return true;
        }

        /// <summary>
        /// A record without a day (just printed, loaded from a save without one, back from storage without one) begins
        /// today, so the next NewDay closes a day for it even when nothing happened.
        /// </summary>
        private void BeginDay()
        {
            if (day < 0 && GameClock.Instance != null)
            {
                day = SocialLedger.Cycle;
            }
        }

        public void RollIfNewDay()
        {
            int cycle = SocialLedger.Cycle;
            if (day < 0)
            {
                day = cycle;
            }
            else if (cycle > day)
            {
                CloseDay();
                day = cycle;
            }
        }

        /// <summary>
        /// The end of a day: adds the events worked out from the whole day, scores it into the history and the tracks,
        /// counts its events (bad ones towards the pet peeve), drains the Social need, and starts an empty list. The
        /// NewDay roll calls it; tests call it directly (the day number is left as it is).
        /// </summary>
        public void CloseDay()
        {
            AddDerived();
            if (LifeOptions.Fulfilment)
            {
                float score = ScoreOf(today);
                history.Add(score);
                if (history.Count > HistoryDays)
                {
                    history.RemoveRange(0, history.Count - HistoryDays);
                }
                CloseTracks();
                foreach (int k in today)
                {
                    while (badDays.Count <= k)
                    {
                        badDays.Add(0);
                    }
                    badDays[k]++;
                }
                CloseWorkDay();
            }
            if (LifeOptions.SocialNeed)
            {
                Drain();
            }
            today.Clear();
            todayWith.Clear();
            todayWork.Clear();
            litWork = 0;
            darkWork = 0;
            washPending = false;
        }

        private void AddDerived()
        {
            if (washPending)
            {
                AddToday(LifeEvent.SkippedHandWash, null);
            }
            if (litWork + darkWork >= MinWorkForLight)
            {
                AddToday(darkWork > litWork ? LifeEvent.WorkedInDark : LifeEvent.WorkedInLight, null);
            }
            if (!Met(LifeEvent.HadFun) && !Met(LifeEvent.Socialised) && !Met(LifeEvent.BreakTogether) && HasRecreationTime())
            {
                AddToday(LifeEvent.NoRecreation, null);
            }
            if (LifeOptions.SocialNeed)
            {
                if (social >= WellSocialisedOn)
                {
                    AddToday(LifeEvent.WellSocialised, null);
                }
                else if (IsLonely)
                {
                    AddToday(LifeEvent.Lonely, null);
                }
            }
        }

        private bool HasRecreationTime()
        {
            if (!TryGetComponent(out Schedulable schedulable) || ScheduleManager.Instance == null)
            {
                return false;
            }
            Schedule schedule = ScheduleManager.Instance.GetSchedule(schedulable);
            if (schedule == null)
            {
                return false;
            }
            ScheduleBlockType recreation = Db.Get().ScheduleBlockTypes.Recreation;
            foreach (ScheduleBlock block in schedule.GetBlocks())
            {
                if (block.IsAllowed(recreation))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Sum of the day's events, the pet peeve counted double, clamped to plus or minus <see cref="DailyCap"/>.</summary>
        private float ScoreOf(List<int> events)
        {
            int peeve = PetPeeveIndex();
            float sum = 0f;
            foreach (int k in events)
            {
                float v = LifeEvents.Value((LifeEvent)k);
                sum += k == peeve ? 2f * v : v;
            }
            return Mathf.Clamp(sum, -DailyCap, DailyCap);
        }

        // ---- Pet peeve and likes ----

        private int PetPeeveIndex()
        {
            int best = -1, most = MinTimesForLike - 1;
            for (int k = 0; k < badDays.Count; k++)
            {
                if (badDays[k] > most && LifeEvents.IsBad((LifeEvent)k))
                {
                    most = badDays[k];
                    best = k;
                }
            }
            return best;
        }

        /// <summary>The bad event met on most days (at least <see cref="MinTimesForLike"/>), or null.</summary>
        public LifeEvent? PetPeeve
        {
            get
            {
                int k = PetPeeveIndex();
                return k < 0 ? (LifeEvent?)null : (LifeEvent)k;
            }
        }

        public int DaysMet(LifeEvent e) => (int)e < badDays.Count ? badDays[(int)e] : 0;

        /// <summary>The most eaten meal (food prefab id and times), once eaten at least <see cref="MinTimesForLike"/> times.</summary>
        public Tally FavouriteMeal => Favourite(meals);

        /// <summary>The most used recreation (its effect id and times), once used at least <see cref="MinTimesForLike"/> times.</summary>
        public Tally FavouritePastime => Favourite(pastimes);

        private static Tally Favourite(List<Tally> tallies)
        {
            Tally best = null;
            foreach (Tally t in tallies)
            {
                if (t.Count >= MinTimesForLike && (best == null || t.Count > best.Count))
                {
                    best = t;
                }
            }
            return best;
        }

        private static bool Counted(List<Tally> tallies, string id)
        {
            foreach (Tally t in tallies)
            {
                if (t.Id == id)
                {
                    return true;
                }
            }
            return false;
        }

        private static void Count(List<Tally> tallies, string id)
        {
            foreach (Tally t in tallies)
            {
                if (t.Id == id)
                {
                    t.Count++;
                    return;
                }
            }
            if (tallies.Count >= MaxTallies)
            {
                int least = 0;
                for (int i = 1; i < tallies.Count; i++)
                {
                    if (tallies[i].Count < tallies[least].Count)
                    {
                        least = i;
                    }
                }
                tallies.RemoveAt(least);
            }
            tallies.Add(new Tally { Id = id, Count = 1 });
        }

        /// <summary>A finished meal: <paramref name="quality"/> is the food's quality plus the eater's food expectation, as the game adds it.</summary>
        public void NoteMeal(string food, int quality, bool atTable)
        {
            RollIfNewDay();
            Tally favourite = FavouriteMeal;
            if (favourite != null && favourite.Id == food)
            {
                AddToday(LifeEvent.AteFavouriteMeal, null);
            }
            if (!Counted(meals, food))
            {
                AddToday(LifeEvent.TriedNewFood, null);
            }
            Count(meals, food);
            lastMeal = food;
            lastMealAt = SocialLedger.Now;
            if (quality >= 3)
            {
                AddToday(LifeEvent.AteGoodMeal, null);
            }
            else if (quality <= 1)
            {
                AddToday(LifeEvent.AtePoorMeal, null);
            }
            if (!atTable)
            {
                AddToday(LifeEvent.AteStanding, null);
            }
        }

        /// <summary>A recreation effect was added (one per use: each building turns away a Duplicant who still has its effect).</summary>
        public void NotePastime(string effectId)
        {
            RollIfNewDay();
            Tally favourite = FavouritePastime;
            if (favourite != null && favourite.Id == effectId)
            {
                AddToday(LifeEvent.EnjoyedFavouritePastime, null);
            }
            if (!Counted(pastimes, effectId))
            {
                AddToday(LifeEvent.TriedNewPastime, null);
            }
            if (effectId == "Danced")
            {
                AddToday(LifeEvent.Danced, null);
            }
            Count(pastimes, effectId);
            lastFun = effectId;
            lastFunAt = SocialLedger.Now;
            AddToday(LifeEvent.HadFun, null);
        }

        // ---- Lately and once-a-night sleep ----

        public void NoteBed(string bedPrefab) => lastBed = bedPrefab;

        public void NoteToilet(string toiletPrefab)
        {
            lastToilet = toiletPrefab;
            lastToiletAt = SocialLedger.Now;
            washPending = true;
        }

        public void NoteWashed() => washPending = false;

        public void NoteWork(bool lit)
        {
            if (lit)
            {
                litWork++;
            }
            else
            {
                darkWork++;
            }
        }

        /// <summary>Woken during the night: the first wake of a night counts.</summary>
        public void NoteWoken(LifeEvent e)
        {
            if (!sleepDisturbed)
            {
                sleepDisturbed = true;
                Add(e);
            }
        }

        /// <summary>Got up: a night without a wake that restored their stamina is a good night.</summary>
        public void NoteSleepFinished(bool rested)
        {
            if (!sleepDisturbed && rested)
            {
                Add(LifeEvent.SleptWell);
            }
            sleepDisturbed = false;
            lastSleepAt = SocialLedger.Now;
        }

        /// <summary>
        /// Takes over everything another record saves. The game moves a Duplicant into storage (rocket, drop pod) and back
        /// by copying its parts onto a new object (<c>MinionStorage.CopyMinion</c>) and destroying the old one.
        /// </summary>
        public void CopyFrom(LifeRecord other)
        {
            day = other.day;
            today = Copy(other.today);
            todayWith = Copy(other.todayWith);
            history = Copy(other.history);
            fulfilment = other.fulfilment;
            badDays = Copy(other.badDays);
            meals = Tally.CopyAll(other.meals);
            pastimes = Tally.CopyAll(other.pastimes);
            lastMeal = other.lastMeal;
            lastMealAt = other.lastMealAt;
            lastBed = other.lastBed;
            lastSleepAt = other.lastSleepAt;
            lastToilet = other.lastToilet;
            lastToiletAt = other.lastToiletAt;
            lastFun = other.lastFun;
            lastFunAt = other.lastFunAt;
            sleepDisturbed = other.sleepDisturbed;
            washPending = other.washPending;
            litWork = other.litWork;
            darkWork = other.darkWork;
            social = other.social;
            lowDays = other.lowDays;
            CopyFulfilmentFrom(other);
            if (isSpawned && Running && TryGetComponent(out MinionIdentity _))
            {
                BeginDay();
                if (LifeOptions.Fulfilment)
                {
                    UpdateThrivingEffect();
                    SyncPerks();
                }
            }
        }

        private static List<T> Copy<T>(List<T> from) => from == null ? new List<T>() : new List<T>(from);

        /// <summary>Tests: a fresh record (the day keeps its number).</summary>
        public void ResetForTest()
        {
            today.Clear();
            todayWith.Clear();
            history.Clear();
            badDays.Clear();
            meals.Clear();
            pastimes.Clear();
            fulfilment = 0f;
            sleepDisturbed = false;
            washPending = false;
            litWork = 0;
            darkWork = 0;
            ResetFulfilmentForTest();
        }
    }

    /// <summary>How many times something was met.</summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class Tally
    {
        [Serialize] public string Id;
        [Serialize] public int Count;

        public static List<Tally> CopyAll(List<Tally> from)
        {
            List<Tally> copy = new List<Tally>();
            foreach (Tally t in from ?? copy)
            {
                if (t != null)
                {
                    copy.Add(new Tally { Id = t.Id, Count = t.Count });
                }
            }
            return copy;
        }
    }
}
