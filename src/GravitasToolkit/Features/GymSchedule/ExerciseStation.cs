using System;
using System.Collections.Generic;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// On every Manual Generator (prefab component, added only when the feature was on at start-up). While the
    /// generator stands in a Gym it offers one Exercise errand: a WorkChore on the generator that only passes during
    /// an Exercise shift (IsScheduledTime with the Exercise block type) and outranks Work errands (PriorityClass.high,
    /// like the game's recreation errands). The game's own chore choice then sends each Duplicant to the nearest free
    /// one, or leaves them to their Work errands when none is free or reachable. Not saved: rebuilt from room events.
    /// </summary>
    [SkipSaveFileSerialization]
    internal sealed class ExerciseStation : KMonoBehaviour
    {
        /// <summary>Every station that exists, for option changes.</summary>
        internal static readonly HashSet<ExerciseStation> All = new HashSet<ExerciseStation>();

        /// <summary>Stations whose generator stands in a Gym, by generator: the only ones the generator patches look at.</summary>
        internal static readonly Dictionary<ManualGenerator, ExerciseStation> InGym = new Dictionary<ManualGenerator, ExerciseStation>();

        private static readonly Action<object, object> OnUpdateRoom = (component, data) => ((ExerciseStation)component).UpdateRoom(data as Room);
        private static readonly Action<object> RecreateNextFrame = data => ((ExerciseStation)data).AfterComplete();

        internal ManualGenerator generator;
        private bool inGym;
        private Chore chore;

        /// <summary>The game's own Generate Power errand that was given the "generator free" precondition last.</summary>
        private Chore taggedVanillaChore;

        // The Duplicant on the Exercise errand, from its start to its end.
        private Chore trackedChore;
        private WorkerBase exerciser;
        private Schedulable exerciserSchedule;
        private WorldContainer exerciserWorld;
        private int checkedHour = -1;
        private bool exerciseHour;
        private StatusItem generatorStatus;

        private Action<Chore> onBegin;
        private Action<Chore> onEnd;
        private Action<Chore> onComplete;

        internal Chore Chore => chore;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            try
            {
                generator = GetComponent<ManualGenerator>();
                if (generator == null)
                {
                    return;
                }
                onBegin = OnChoreBegin;
                onEnd = OnChoreEnd;
                onComplete = OnChoreComplete;
                All.Add(this);
                Subscribe((int)GameHashes.UpdateRoom, OnUpdateRoom, this);
            }
            catch (Exception e)
            {
                Log.WarnOnce("GymSchedule.StationSpawn", e);
            }
        }

        protected override void OnCleanUp()
        {
            try
            {
                All.Remove(this);
                if (generator != null)
                {
                    InGym.Remove(generator);
                }
                CancelChore("Building removed");
            }
            catch (Exception e)
            {
                Log.WarnOnce("GymSchedule.StationCleanUp", e);
            }
            base.OnCleanUp();
        }

        private void UpdateRoom(Room room)
        {
            try
            {
                bool now = room != null && GymSchedule.Gym != null && room.roomType == GymSchedule.Gym;
                if (now != inGym)
                {
                    inGym = now;
                    if (now)
                    {
                        InGym[generator] = this;
                    }
                    else
                    {
                        InGym.Remove(generator);
                    }
                }
                Refresh();
            }
            catch (Exception e)
            {
                Log.WarnOnce("GymSchedule.StationRoom", e);
            }
        }

        /// <summary>Offers the errand while the generator is in a Gym and Exercise shifts are on; withdraws it otherwise.</summary>
        internal void Refresh()
        {
            bool want = inGym && GymSchedule.Offered();
            if (want && chore == null)
            {
                CreateChore();
            }
            else if (!want && chore != null)
            {
                CancelChore(GymSchedule.ChoreCancelReason);
            }
        }

        private void CreateChore()
        {
            chore = new WorkChore<ManualGenerator>(GymSchedule.ExerciseChoreType, generator, null,
                run_until_complete: true, on_complete: onComplete, on_begin: onBegin, on_end: onEnd,
                allow_in_red_alert: false, schedule_block: GymSchedule.ExerciseBlockType, ignore_schedule_block: false,
                only_when_operational: true, override_anims: null, is_preemptable: false, allow_in_context_menu: true,
                // Not the building's priority: the errand is a shift activity, ranked like the game's recreation errands.
                allow_prioritization: false, priority_class: PriorityScreen.PriorityClass.high);
            // Remote Workers and robots have no schedule, so IsScheduledTime would let them through.
            chore.AddPrecondition(ChorePreconditions.instance.IsMinion);
            chore.AddPrecondition(GymSchedule.InGymPrecondition, this);
            chore.AddPrecondition(GymSchedule.GeneratorFreePrecondition, this);
        }

        private void CancelChore(string reason)
        {
            Chore old = chore;
            chore = null;
            if (old != null)
            {
                old.Cancel(reason);
            }
        }

        internal bool InGymAndOffered => inGym && GymSchedule.Offered();

        /// <summary>
        /// Gives the game's own Generate Power errand on this generator the "generator free" precondition, so a
        /// Duplicant sent to recharge the batteries never walks onto a wheel someone is exercising on, and the
        /// other way round. Called from the generator's 200 ms update while it is in a Gym; cheap when nothing changed.
        /// </summary>
        internal void TagVanillaChore(Chore vanilla)
        {
            if (vanilla == null || ReferenceEquals(vanilla, taggedVanillaChore))
            {
                return;
            }
            taggedVanillaChore = vanilla;
            vanilla.AddPrecondition(GymSchedule.GeneratorFreePrecondition, this);
        }

        /// <summary>True when no other Duplicant is on, or headed for, this generator through another errand.</summary>
        internal bool IsFreeFor(Chore asking, ChoreDriver driver, WorkerBase worker)
        {
            Chore other = ReferenceEquals(asking, chore) ? generator.chore : chore;
            if (other != null && other.driver != null && other.driver != driver)
            {
                return false;
            }
            return generator.worker == null || generator.worker == worker;
        }

        // ---- The Duplicant on the errand ----------------------------------------------------------------

        private void OnChoreBegin(Chore c)
        {
            if (c == null || c.driver == null)
            {
                return;
            }
            trackedChore = c;
            exerciser = c.driver.GetComponent<WorkerBase>();
            exerciserSchedule = c.driver.GetComponent<Schedulable>();
            exerciserWorld = c.driver.gameObject.GetMyWorld();
            checkedHour = -1;
            // The worker shows the workable's status while it works, which would be "Generating power".
            generatorStatus = generator.GetWorkerStatusItem();
            generator.SetWorkerStatusItem(GymSchedule.ExercisingStatus);
        }

        private void OnChoreEnd(Chore c)
        {
            if (ReferenceEquals(c, trackedChore))
            {
                trackedChore = null;
                exerciser = null;
                exerciserSchedule = null;
                exerciserWorld = null;
                generator.SetWorkerStatusItem(generatorStatus);
            }
        }

        private void OnChoreComplete(Chore c)
        {
            if (!ReferenceEquals(c, chore))
            {
                return;
            }
            chore = null;
            // Offer the next errand once this one has finished ending (the game is inside Chore.Succeed here).
            GameScheduler.Instance.ScheduleNextGameTick("GravitasToolkit.GymSchedule", RecreateNextFrame, this);
        }

        private void AfterComplete()
        {
            try
            {
                if (this != null && generator != null)
                {
                    Refresh();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("GymSchedule.Recreate", e);
            }
        }

        /// <summary>
        /// For ManualGenerator.OnWorkTick: true when this worker is here on the Exercise errand, and then whether to
        /// keep running. The game would stop the wheel once the batteries are full; an Exercise run goes on until the
        /// shift ends, red alert sounds, or the Gym or the option goes away.
        /// </summary>
        internal bool IsExercising(WorkerBase worker, out bool keepGoing)
        {
            keepGoing = false;
            if (worker == null || !ReferenceEquals(worker, exerciser))
            {
                return false;
            }
            if (!InGymAndOffered || (exerciserWorld != null && exerciserWorld.IsRedAlert()))
            {
                return true;
            }
            // The schedule is read once per in-game hour (25 s): blocks change only on the hour.
            int hour = ScheduleManager.GetCurrentHour();
            if (hour != checkedHour)
            {
                checkedHour = hour;
                exerciseHour = exerciserSchedule != null && ScheduleManager.Instance != null
                    && ScheduleManager.Instance.IsAllowed(exerciserSchedule, GymSchedule.ExerciseBlockType);
            }
            keepGoing = exerciseHour;
            return true;
        }
    }
}
