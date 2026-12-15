using System;
using System.Collections.Generic;
using GravitasToolkit.Features.DupeLife.Life;
using GravitasToolkit.Features.DupeLife.Social;
using HarmonyLib;
using Klei.AI;
using STRINGS;
using TUNING;
using UnityEngine;

namespace GravitasToolkit.Features.DupeLife.Places
{
    /// <summary>
    /// The Game Table (G54): a recreation building where two Duplicants on their break play a board game. Art: the owner's
    /// picture, as our own kanim (<c>dupelife_gametable_kanim</c>: the table behind the players, the cloth's front face,
    /// corners and pedestal as FG symbols in front of them). The players use the Communal Dining Table's seated anims
    /// (<c>anim_eat_table_L/R</c>): sit down (<c>working_pre</c> frames 0-13, before the reach for food), the four
    /// <c>convo_loop</c>s at random with still pauses while both play, <c>working_pst</c> to get up; never the chewing loop,
    /// and the salt shaker those anims carry stays hidden (<see cref="GameTableSeat"/>).
    ///
    /// Rules: no morale. A game runs only while both seats are taken and both are seated; it lasts
    /// <see cref="GameSeconds"/>. Then both get "Played a board game" (a calm day event for Company, fills the Social
    /// need, counts as recreation), the winner (light weighting by Learning) "Won a board game" (Discovery), the pair a
    /// small good memory that stands for their shared break that day, and a log line. A lone player waits
    /// <see cref="WaitSeconds"/>, then leaves with nothing (no penalty) and does not come back to this table for
    /// <see cref="GiveUpSeconds"/>. A player who leaves mid-game gets nothing; the other waits again.
    /// </summary>
    public sealed class GameTable : KMonoBehaviour, IGameObjectEffectDescriptor
    {
        public const string PlayedEffect = "DupeLife_PlayedBoardGame";
        public const string RecentEffect = "DupeLife_RecentlyPlayedBoardGame";
        public const float GameSeconds = 30f;
        public const float WaitSeconds = 30f;
        public const float GiveUpSeconds = 150f;
        public const float WinPerLearning = 0.04f;
        public const float WinMin = 0.2f;
        public const float WinMax = 0.8f;
        private const string GiveUpPreconditionId = "DupeLife_GameTableGaveUp";

        /// <summary>Seat cells (from the building's origin cell, the left of its two middle cells) and the left/right seated anims.</summary>
        private static readonly CellOffset[] SeatCells = { new CellOffset(0, 0), new CellOffset(1, 0) };
        /// <summary>Sideways nudge of each seated anim (anim units) so the players sit on the picture's chairs.</summary>
        private static readonly float[] SeatNudge = { -6f, 6f };
        /// <summary>Sideways shift of each seat's progress bar (cells): the seated anims draw the players half a cell
        /// outside their seat cell.</summary>
        private static readonly float[] BarShift = { -0.5f, 0.5f };

        private static Chore.Precondition giveUpPrecondition;
        private static bool preconditionMade;

        /// <summary>What a game came to (tests read it).</summary>
        public sealed class GameResult
        {
            public MinionIdentity Winner;
            public MinionIdentity Loser;
            public float WinChanceFirst;
        }

        /// <summary>Games finished since the game started, and the last one (tests).</summary>
        public static int Games { get; set; }
        public static GameResult Last { get; set; }
        /// <summary>When set, the winner roll uses it instead of a random one (tests).</summary>
        public static float? RollOverride { get; set; }

        private GameTableSeat[] seats;
        private Chore[] chores;
        /// <summary>Duplicants who gave up waiting here (InstanceID) and the game time they did.</summary>
        private readonly Dictionary<int, float> gaveUp = new Dictionary<int, float>();

        public IReadOnlyList<GameTableSeat> Seats => seats;

        private static float Now => GameClock.Instance != null ? GameClock.Instance.GetTime() : 0f;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            // Option off: a table from the save stays where it is, unused (no seats, no chores), until the option is back.
            if (!LifeOptions.GameTable)
            {
                return;
            }
            HashedString[] anims = { MultiMinionDiningTableConfig.seats[1].EatAnim, MultiMinionDiningTableConfig.seats[2].EatAnim };
            seats = new GameTableSeat[SeatCells.Length];
            chores = new Chore[SeatCells.Length];
            int origin = Grid.PosToCell(this);
            for (int i = 0; i < seats.Length; i++)
            {
                Vector3 pos = Grid.CellToPosCBC(Grid.OffsetCell(origin, SeatCells[i]), Grid.SceneLayer.Move);
                GameObject go = ChoreHelpers.CreateLocator("GameTableSeat", pos);
                KSelectable selectable = go.AddOrGet<KSelectable>();
                selectable.SetName(this.GetProperName());
                selectable.IsSelectable = false;
                GameTableSeat seat = go.AddOrGet<GameTableSeat>();
                seat.Table = this;
                seat.Index = i;
                seat.Nudge = SeatNudge[i];
                seat.BarShift = BarShift[i];
                KAnimFile file = Assets.GetAnim(anims[i]);
                seat.overrideAnims = file != null ? new[] { file } : null;
                seats[i] = seat;
            }
            UpdateChores();
        }

        protected override void OnCleanUp()
        {
            if (chores != null)
            {
                UpdateChores(false);
            }
            if (seats != null)
            {
                foreach (GameTableSeat seat in seats)
                {
                    if (seat != null)
                    {
                        Util.KDestroyGameObject(seat.gameObject);
                    }
                }
            }
            base.OnCleanUp();
        }

        private Chore CreateChore(int i)
        {
            Workable seat = seats[i];
            WorkChore<GameTableSeat> chore = new WorkChore<GameTableSeat>(Db.Get().ChoreTypes.Relax, seat, null, run_until_complete: true,
                on_end: OnChoreEnd, allow_in_red_alert: false, schedule_block: Db.Get().ScheduleBlockTypes.Recreation, ignore_schedule_block: false,
                only_when_operational: true, override_anims: null, is_preemptable: false, allow_in_context_menu: true, allow_prioritization: false,
                priority_class: PriorityScreen.PriorityClass.high);
            chore.AddPrecondition(ChorePreconditions.instance.CanDoWorkerPrioritizable, seat);
            chore.AddPrecondition(GiveUpPrecondition(), this);
            return chore;
        }

        private static Chore.Precondition GiveUpPrecondition()
        {
            if (!preconditionMade)
            {
                giveUpPrecondition = new Chore.Precondition
                {
                    id = GiveUpPreconditionId,
                    description = LifeText.GameTableTwoPlayers,
                    sortOrder = 1,
                    fn = NotGivenUp,
                    canExecuteOnAnyThread = false,
                };
                preconditionMade = true;
            }
            return giveUpPrecondition;
        }

        private static bool NotGivenUp(ref Chore.Precondition.Context context, object data)
        {
            KPrefabID self = context.consumerState.prefabid;
            return !(data is GameTable table) || self == null || !table.gaveUp.TryGetValue(self.InstanceID, out float at) || Now - at >= GiveUpSeconds;
        }

        private void OnChoreEnd(Chore chore)
        {
            if (this != null && chores != null && gameObject.HasTag(GameTags.Operational))
            {
                UpdateChores();
            }
        }

        public void UpdateChores(bool update = true)
        {
            for (int i = 0; i < SeatCells.Length; i++)
            {
                Chore chore = chores[i];
                if (update)
                {
                    if (chore == null || chore.isComplete)
                    {
                        chores[i] = CreateChore(i);
                    }
                }
                else if (chore != null)
                {
                    chore.Cancel("locator invalidated");
                    chores[i] = null;
                }
            }
        }

        public GameTableSeat Other(GameTableSeat seat) => seats[1 - seat.Index];

        /// <summary>Both players are in their seats: the game's clock runs.</summary>
        public bool Together => seats != null && seats[0].Seated && seats[1].Seated;

        /// <summary>A lone player waited long enough: they leave without penalty and skip this table for a while.</summary>
        public void GiveUp(GameTableSeat seat)
        {
            int id = SocialLedger.IdOf(seat.worker);
            if (id != 0)
            {
                gaveUp[id] = Now;
            }
            Chore chore = chores[seat.Index];
            if (chore != null)
            {
                chore.Fail(LifeText.GameTableTwoPlayers);
            }
        }

        /// <summary>Forgets who gave up waiting here (tests).</summary>
        public void ForgetGiveUps() => gaveUp.Clear();

        /// <summary>A player finished: the first of the two to finish settles the game for both.</summary>
        public void OnFinished(GameTableSeat seat, WorkerBase worker)
        {
            GameTableSeat other = Other(seat);
            if (seat.Settled)
            {
                return;
            }
            MinionIdentity a = Minion(worker), b = other.Seated ? Minion(other.worker) : null;
            if (a == null || b == null)
            {
                return;
            }
            seat.Settled = other.Settled = true;
            Resolve(a, b, RollOverride ?? UnityEngine.Random.value);
        }

        private static MinionIdentity Minion(Component c) => c != null && c.TryGetComponent(out MinionIdentity m) ? m : null;

        /// <summary>
        /// A finished game between <paramref name="a"/> and <paramref name="b"/>: a roll below a's win chance makes a the
        /// winner. Day events for both, the winner's, the pair's memory and a log line (the last two with Social on).
        /// </summary>
        public static GameResult Resolve(MinionIdentity a, MinionIdentity b, float roll)
        {
            GameResult r = new GameResult { WinChanceFirst = Mathf.Clamp(0.5f + WinPerLearning * (Learning(a) - Learning(b)), WinMin, WinMax) };
            r.Winner = roll < r.WinChanceFirst ? a : b;
            r.Loser = r.Winner == a ? b : a;
            LifeRecord.Note(a.gameObject, LifeEvent.PlayedBoardGame, b.gameObject);
            LifeRecord.Note(b.gameObject, LifeEvent.PlayedBoardGame, a.gameObject);
            LifeRecord.Note(r.Winner.gameObject, LifeEvent.WonBoardGame, r.Loser.gameObject);
            SocialLedger ledger = SocialLedger.Running ? SocialLedger.Instance : null;
            if (ledger != null)
            {
                PairData p = ledger.Get(a, b);
                if (p != null)
                {
                    // The game is the pair's shared moment of the day: a shared break noted earlier today gives way to it.
                    float now = SocialLedger.Now;
                    p.Memories.RemoveAll(m => m.Kind == MomentKind.SharedBreak && Mathf.FloorToInt(m.Start) == Mathf.FloorToInt(now));
                    ledger.AddMoment(a, b, MomentKind.BoardGame);
                }
                ledger.AddLog(LogKind.BoardGame, r.Winner.GetProperName(), r.Loser.GetProperName());
            }
            Games++;
            Last = r;
            return r;
        }

        private static float Learning(MinionIdentity m)
        {
            AttributeInstance a = Db.Get().Attributes.Learning.Lookup(m);
            return a != null ? a.GetTotalValue() : 0f;
        }

        public void CollectDescriptors(GameObject go, List<Descriptor> descriptors)
        {
            descriptors.Add(new Descriptor(UI.BUILDINGEFFECTS.RECREATION, UI.BUILDINGEFFECTS.TOOLTIPS.RECREATION));
            descriptors.Add(new Descriptor(LifeText.GameTableTwoPlayers, LifeText.GameTableTwoPlayersTooltip));
        }

        /// <summary>The interface's default bodies cannot be used on this runtime.</summary>
        public List<Descriptor> GetDescriptors(GameObject go)
        {
            List<Descriptor> list = new List<Descriptor>();
            CollectDescriptors(go, list);
            return list;
        }

        // ---- Registration ----

        /// <summary>The building's texts (the game reads them from its string table by the prefab id).</summary>
        public static void AddStrings()
        {
            string key = "STRINGS.BUILDINGS.PREFABS." + GameTableConfig.ID.ToUpperInvariant();
            Strings.Add(key + ".NAME", UI.FormatAsLink(LifeText.GameTableName, GameTableConfig.ID));
            Strings.Add(key + ".DESC", LifeText.GameTableDesc);
            Strings.Add(key + ".EFFECT", LifeText.GameTableEffect);
        }

        /// <summary>Build menu, only with the option on at start-up.</summary>
        public static void Install()
        {
            DupeLifeFeature.Patch(AccessTools.Method(typeof(GeneratedBuildings), nameof(GeneratedBuildings.LoadGeneratedBuildings)),
                "GeneratedBuildings.LoadGeneratedBuildings", typeof(GameTable), prefix: nameof(LoadGeneratedBuildings_Prefix));
        }

        /// <summary>The menu entry was added at start-up.</summary>
        private static bool planned;

        /// <summary>In the build menu while the part runs and its entry was added at start-up.</summary>
        internal static bool InBuildMenu => planned && LifeOptions.GameTable;

        /// <summary>Shows or hides the table in the build menu after an option change.</summary>
        internal static void ShowInBuildMenu()
        {
            BuildingDef def = Assets.GetBuildingDef(GameTableConfig.ID);
            if (def != null)
            {
                def.ShowInBuildMenu = InBuildMenu;
            }
        }

        private static void LoadGeneratedBuildings_Prefix()
        {
            try
            {
                if (!LifeOptions.GameTable)
                {
                    return;
                }
                planned = true;
                ModUtil.AddBuildingToPlanScreen("Furniture", GameTableConfig.ID, "recreation", "Phonobox");
                if (!TUNING.BUILDINGS.PLANSUBCATEGORYSORTING.ContainsKey(GameTableConfig.ID))
                {
                    TUNING.BUILDINGS.PLANSUBCATEGORYSORTING.Add(GameTableConfig.ID, "recreation");
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("GameTable.PlanScreen", e);
            }
        }

        /// <summary>Its effects and its research (option on only).</summary>
        public static void Register(Db db)
        {
            // No modifiers: no morale. "Played" shows on the Duplicant (and lowers the table's priority for them, as the
            // arcade's own effect does); "recently" keeps them off the table for a while.
            db.effects.Add(new Effect(PlayedEffect, LifeText.EffectPlayedBoardGameName, LifeText.EffectPlayedBoardGameTooltip, Tuning.Cycle, true, false, false));
            db.effects.Add(new Effect(RecentEffect, LifeText.EffectPlayedBoardGameName, LifeText.EffectPlayedBoardGameTooltip, Tuning.Cycle / 4f, false, false, false));
            Tech tech = db.Techs.TryGet("Luxury");
            if (tech != null && !tech.unlockedItemIDs.Contains(GameTableConfig.ID))
            {
                tech.unlockedItemIDs.Add(GameTableConfig.ID);
            }
        }
    }

    /// <summary>
    /// One seat of the Game Table: the worker sits down with the left or right seated anim of the Communal Dining Table,
    /// cut before the reach for food; while both play, the conversation loops at random with still pauses; alone, they sit
    /// still and give up after <see cref="GameTable.WaitSeconds"/>. Progress runs only while both are seated, so the two
    /// finish together. The seated anims are driven by <see cref="Update"/>, which runs only during a session.
    /// </summary>
    public sealed class GameTableSeat : Workable, IWorkerPrioritizable
    {
        private const float Fps = 30f;
        private const int SitFrames = 14;
        private static readonly HashedString Pre = "working_pre";
        private static readonly HashedString[] Talks = { "convo_loop_01", "convo_loop_02", "convo_loop_03", "convo_loop_04" };
        private static readonly KAnimHashedString SaltShaker = new KAnimHashedString("saltshaker");

        private enum Phase { Sitting, Still, Talking }

        public GameTable Table;
        public int Index;
        public float Nudge;
        public float BarShift;
        public int basePriority = RELAXATION.PRIORITY.TIER4;

        /// <summary>Seated (the sit-down done) for this session.</summary>
        public bool Seated { get; private set; }
        /// <summary>This session's game was settled.</summary>
        public bool Settled;
        /// <summary>Convo loops played this session (tests).</summary>
        public int Talked { get; private set; }

        private Phase phase;
        private float stillUntil;
        private float aloneSince;
        private KBatchedAnimController workerAnim;
        private bool saltWasVisible;

        private static float Now => GameClock.Instance != null ? GameClock.Instance.GetTime() : 0f;

        public override void OnPrefabInit()
        {
            base.OnPrefabInit();
            SetReportType(ReportManager.ReportType.PersonalTime);
            synchronizeAnims = false;
            // Made in OnStartWork, over the player rather than over the seat cell; the base class still removes it.
            showProgressBar = false;
            resetProgressOnStop = true;
            lightEfficiencyBonus = false;
            workLayer = Grid.SceneLayer.BuildingFront;
            workAnims = new[] { Pre };
            workAnimPlayMode = KAnim.PlayMode.Once;
            workingPstComplete = new HashedString[] { "working_pst" };
            workingPstFailed = new HashedString[] { "working_pst" };
            SetOffsets(new[] { new CellOffset(0, 0) });
            SetWorkTime(GameTable.GameSeconds);
            enabled = false;
        }

        public override void OnSpawn()
        {
            base.OnSpawn();
            // Work can start in the frame the seat is made, before the base class's spawn removes every bar.
            if (worker != null)
            {
                ShowBar();
            }
        }

        private void ShowBar()
        {
            if (progressBar == null)
            {
                progressBar = ProgressBar.CreateProgressBar(gameObject, GetPercentComplete, new Vector3(BarShift, 0f, 0f));
            }
            progressBar.SetVisibility(true);
        }

        public override Vector3 GetWorkOffset() => new Vector3(Nudge * KGlobalAnimParser.ANIM_SCALE, 0f, 0f);

        /// <summary>The game's clock runs only while both players sit at the table.</summary>
        public override float GetEfficiencyMultiplier(WorkerBase worker) => Table != null && Table.Together ? 1f : 0f;

        public override void OnStartWork(WorkerBase worker)
        {
            base.OnStartWork(worker);
            Seated = false;
            Settled = false;
            Talked = 0;
            phase = Phase.Sitting;
            aloneSince = Now;
            ShowBar();
            workerAnim = worker != null ? worker.GetComponent<KBatchedAnimController>() : null;
            if (workerAnim != null)
            {
                saltWasVisible = workerAnim.GetSymbolVisiblity(SaltShaker);
                workerAnim.SetSymbolVisiblity(SaltShaker, false);
            }
            enabled = true;
        }

        public override void OnStopWork(WorkerBase worker)
        {
            base.OnStopWork(worker);
            enabled = false;
            Seated = false;
            if (workerAnim != null)
            {
                workerAnim.SetSymbolVisiblity(SaltShaker, saltWasVisible);
            }
            workerAnim = null;
        }

        public override void OnCompleteWork(WorkerBase worker)
        {
            base.OnCompleteWork(worker);
            try
            {
                if (Table != null)
                {
                    Table.OnFinished(this, worker);
                }
                if (worker != null && worker.TryGetComponent(out Effects effects))
                {
                    effects.Add(GameTable.RecentEffect, true);
                    effects.Add(GameTable.PlayedEffect, true);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("GameTable.Complete", e);
            }
        }

        public bool GetWorkerPriority(WorkerBase worker, out int priority)
        {
            priority = basePriority;
            Effects effects = worker.GetComponent<Effects>();
            if (effects != null && effects.HasEffect(GameTable.RecentEffect))
            {
                priority = 0;
                return false;
            }
            if (effects != null && effects.HasEffect(GameTable.PlayedEffect))
            {
                priority = RELAXATION.PRIORITY.RECENTLY_USED;
            }
            return true;
        }

        private void Update()
        {
            try
            {
                if (worker == null || workerAnim == null || Table == null)
                {
                    enabled = false;
                    return;
                }
                if (worker.GetState() != WorkerBase.State.Working)
                {
                    return;
                }
                float now = Now;
                KAnim.Anim current = workerAnim.GetCurrentAnim();
                switch (phase)
                {
                    case Phase.Sitting:
                        if (current == null || current.hash != Pre || workerAnim.IsStopped() || workerAnim.GetElapsedTime() * Fps >= SitFrames - 1)
                        {
                            Hold();
                            Seated = true;
                            phase = Phase.Still;
                            stillUntil = now + UnityEngine.Random.Range(1f, 3f);
                            aloneSince = now;
                        }
                        break;
                    case Phase.Still:
                        if (!Table.Together)
                        {
                            if (now - aloneSince >= GameTable.WaitSeconds)
                            {
                                enabled = false;
                                Table.GiveUp(this);
                            }
                        }
                        else
                        {
                            aloneSince = now;
                            if (now >= stillUntil)
                            {
                                workerAnim.Play(Talks[UnityEngine.Random.Range(0, Talks.Length)], KAnim.PlayMode.Once);
                                Talked++;
                                phase = Phase.Talking;
                            }
                        }
                        break;
                    case Phase.Talking:
                        if (workerAnim.IsStopped() || current == null || Array.IndexOf(Talks, current.hash) < 0)
                        {
                            Hold();
                            phase = Phase.Still;
                            stillUntil = now + UnityEngine.Random.Range(2f, 5f);
                            aloneSince = now;
                        }
                        break;
                }
            }
            catch (Exception e)
            {
                enabled = false;
                Log.WarnOnce("GameTable.SeatAnim", e);
            }
        }

        /// <summary>Holds the seated pose: the last frame of the sit-down, before the reach for food.</summary>
        private void Hold() => workerAnim.Play(Pre, KAnim.PlayMode.Paused, 1f, (SitFrames - 1) / Fps);
    }

    /// <summary>
    /// The Game Table building. Registered whatever the option, so tables a colony already has still load; off, it is
    /// hidden (not in the build menu or the research tree) and a saved table stands unused. 4 x 2, Lumber, no power.
    /// </summary>
    public sealed class GameTableConfig : IBuildingConfig
    {
        /// <summary>Saved as the prefab tag of built tables: never rename.</summary>
        public const string ID = "DupeLife_GameTable";
        public const string Anim = "dupelife_gametable_kanim";

        /// <summary>Kept out of the game while the standalone Dupe Life mod, which registers the same id, is enabled.</summary>
        public override string[] GetForbiddenDlcIds() => DupeLifeFeature.StandaloneEnabled ? new[] { DlcManager.VANILLA_ID } : null;

        public override BuildingDef CreateBuildingDef()
        {
            GameTable.AddStrings();
            BuildingDef def = BuildingTemplates.CreateBuildingDef(ID, 4, 2, Anim, TUNING.BUILDINGS.HITPOINTS.TIER1, TUNING.BUILDINGS.CONSTRUCTION_TIME_SECONDS.TIER2,
                TUNING.BUILDINGS.CONSTRUCTION_MASS_KG.TIER3, MATERIALS.WOODS, 1600f, BuildLocationRule.OnFloor, TUNING.BUILDINGS.DECOR.BONUS.TIER1, NOISE_POLLUTION.NONE);
            def.Floodable = true;
            def.Overheatable = false;
            def.AudioCategory = "Metal";
            // The table and chairs behind the players, the cloth's front and the pedestal (FG symbols) in front of them.
            def.SceneLayer = Grid.SceneLayer.Building;
            def.ForegroundLayer = Grid.SceneLayer.BuildingFront;
            def.ShowInBuildMenu = GameTable.InBuildMenu;
            def.AddSearchTerms(SEARCH_TERMS.MORALE);
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            go.GetComponent<KPrefabID>().AddTag(RoomConstraints.ConstraintTags.RecBuilding);
            RoomTracker tracker = go.AddOrGet<RoomTracker>();
            tracker.requiredRoomType = Db.Get().RoomTypes.RecRoom.Id;
            tracker.requirement = RoomTracker.Requirement.Recommended;
            go.AddOrGetDef<RocketUsageRestriction.Def>();
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<GameTable>();
        }
    }
}
