using System;
using TUNING;
using UnityEngine;

namespace GravitasToolkit.Features.DupeLife.Events
{
    /// <summary>
    /// A guest's chore at an event spot, in downtime only: walk to the spot, work it (chat and dance at a party with
    /// Klei's <c>PartyPointWorkable</c>, stand in mourning at a memorial), then tell the planner they came. Built like
    /// Klei's unused <c>PartyChore</c>, without its <c>RecentlyPartied</c> line (the planner gives that once per party,
    /// within the bonus rule). Not saved: the planner puts the spots out again after a load.
    /// </summary>
    internal sealed class GatheringChore : Chore<GatheringChore.StatesInstance>, IWorkerPrioritizable
    {
        public sealed class States : GameStateMachine<States, StatesInstance, GatheringChore>
        {
            // The state machine base fills its parameter and state fields by reflection.
#pragma warning disable CS0649
            public TargetParameter guest;
            public TargetParameter spot;
            public ApproachSubState<IApproachable> approach;
            public State work;
            public State success;
#pragma warning restore CS0649

            public override void InitializeStates(out BaseState default_state)
            {
                default_state = approach;
                Target(guest);
                approach.InitializeStates(guest, masterTarget, work);
                work.ToggleWork<Workable>(spot, success, null, null);
                success.Enter(smi => smi.master.Came()).ReturnSuccess();
            }
        }

        public sealed class StatesInstance : GameStateMachine<States, StatesInstance, GatheringChore, object>.GameInstance
        {
            public StatesInstance(GatheringChore master) : base(master)
            {
            }
        }

        private static Precondition invited;
        private static bool invitedMade;

        private readonly int planId;
        private readonly bool partying;
        private readonly int basePriority;

        public GatheringChore(IStateMachineTarget locator, Workable spot, ChoreType type, int planId, bool partying, Action<Chore> onEnd)
            : base(type, locator, locator.GetComponent<ChoreProvider>(), true, null, null, onEnd, PriorityScreen.PriorityClass.high, 5,
                false, true, 0, false, ReportManager.ReportType.PersonalTime)
        {
            this.planId = planId;
            this.partying = partying;
            basePriority = RELAXATION.PRIORITY.SPECIAL_EVENT;
            smi = new StatesInstance(this);
            smi.sm.spot.Set(spot, smi);
            if (!invitedMade)
            {
                invited = new Precondition
                {
                    id = "DupeLife.Invited",
                    description = LifeText.PreconditionInvited,
                    sortOrder = 90,
                    fn = IsInvited,
                    canExecuteOnAnyThread = false,
                };
                invitedMade = true;
            }
            AddPrecondition(ChorePreconditions.instance.IsScheduledTime, Db.Get().ScheduleBlockTypes.Recreation);
            AddPrecondition(ChorePreconditions.instance.IsNotRedAlert);
            AddPrecondition(ChorePreconditions.instance.CanMoveTo, spot);
            AddPrecondition(invited, this);
        }

        private static bool IsInvited(ref Precondition.Context context, object data)
        {
            try
            {
                GatheringChore chore = (GatheringChore)data;
                LifePlanner planner = LifePlanner.Instance;
                return planner != null && planner.IsInvited(chore.planId, context.consumerState.gameObject);
            }
            catch (Exception e)
            {
                Log.WarnOnce("Gathering.Invited", e);
                return false;
            }
        }

        public override void Begin(Precondition.Context context)
        {
            smi.sm.guest.Set(context.consumerState.gameObject, smi);
            base.Begin(context);
            if (partying)
            {
                context.consumerState.gameObject.AddTag(GameTags.Partying);
            }
        }

        public override void End(string reason)
        {
            GameObject guest = smi.sm.guest.Get(smi);
            if (partying && guest != null)
            {
                guest.RemoveTag(GameTags.Partying);
            }
            base.End(reason);
        }

        private void Came()
        {
            try
            {
                GameObject guest = smi.sm.guest.Get(smi);
                LifePlanner.Instance?.OnCame(planId, guest);
            }
            catch (Exception e)
            {
                Log.WarnOnce("Gathering.Came", e);
            }
        }

        public bool GetWorkerPriority(WorkerBase worker, out int priority)
        {
            priority = basePriority;
            return true;
        }
    }

    /// <summary>A place to stand in mourning at a memorial, with the game's own mourning anims (Bionics have their own).</summary>
    internal sealed class MemorialSpot : Workable
    {
        private static readonly HashedString[] WorkAnims = { "working_pre", "working_loop" };
        private static readonly HashedString[] PstAnims = { "working_pst" };
        public const float Seconds = 15f;
        private static KAnimFile[] plain;
        private static KAnimFile[] bionic;

        public override void OnPrefabInit()
        {
            base.OnPrefabInit();
            plain ??= new[] { Assets.GetAnim("anim_react_mourning_kanim") };
            bionic ??= new[] { Assets.GetAnim("anim_bionic_react_mourning_kanim") };
            overrideAnims = plain;
            workAnims = WorkAnims;
            workingPstComplete = PstAnims;
            workingPstFailed = PstAnims;
            workAnimPlayMode = KAnim.PlayMode.Loop;
            showProgressBar = false;
            synchronizeAnims = false;
            resetProgressOnStop = true;
            lightEfficiencyBonus = false;
            SetReportType(ReportManager.ReportType.PersonalTime);
            SetWorkTime(Seconds);
            workerStatusItem = Db.Get().ChoreTypes.Mourn.statusItem;
        }

        public override AnimInfo GetAnim(WorkerBase worker)
        {
            overrideAnims = worker != null && worker.TryGetComponent(out MinionIdentity m) && m.model == BionicMinionConfig.MODEL ? bionic : plain;
            return base.GetAnim(worker);
        }
    }
}
