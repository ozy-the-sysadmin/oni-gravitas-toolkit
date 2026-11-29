using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Makes a Duplicant wait for a wash station (Wash Basin, Sink, Hand Sanitizer, Decontamination
    /// Shower, Ore Scrubber) that is in use, instead of walking past it unwashed.
    ///
    /// How washing on the way works in the game: each ready station keeps a "reactable" on its cell.
    /// At the start of every step a Duplicant takes, ReactionMonitor.PollForReactables looks for
    /// reactables in the Duplicant's cell and starts the first one that accepts it; while a reaction
    /// runs, the Duplicant's movement is held. A station's reactable refuses everyone while someone is
    /// using it, so a second Duplicant just carries on.
    ///
    /// The feature runs after that poll. If nothing started, and a station in the cell is busy but
    /// would otherwise have accepted this Duplicant (same test, with the "busy" part left out), the
    /// Duplicant is given a private waiting reaction, modelled on the game's own Duplicant Checkpoint:
    /// it stands idle until the station is free, its route no longer passes here, or a time limit
    /// runs out. When the wait ends the game polls again in the same cell and the Duplicant washes
    /// normally. Other chores can still interrupt the wait, as with a checkpoint.
    /// </summary>
    [FeatureInfo(FeatureCategory.Duplicants, "building:WashBasin", IdeaBy = "Peter Han", IdeaMod = "Queue for Sinks")]
    internal sealed class QueueForSinks : Feature
    {
        /// <summary>Longest a Duplicant waits for one station, in game seconds.</summary>
        private const float MaxWaitSeconds = 20f;

        /// <summary>After giving up, how long a Duplicant ignores busy stations, in game seconds.</summary>
        private const float GiveUpCooldownSeconds = 30f;

        private static readonly HashedString WaitId = new HashedString("GravitasToolkitQueueForSink");
        private static readonly HashedString WaitAnim = new HashedString("anim_idle_distracted_kanim");

        private static QueueForSinks instance;

        /// <summary>Game time at which each Duplicant (by instance id) last gave up waiting.</summary>
        private readonly Dictionary<int, float> gaveUpAt = new Dictionary<int, float>();

        public QueueForSinks()
        {
            instance = this;
        }

        public override string Id => "QueueForSinks";

        public override string[] ConflictingMods => new[] { "PeterHan.QueueForSink" };

        public override bool IsWanted(Options options) => options.QueueForSinks;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(ReactionMonitor.Instance), nameof(ReactionMonitor.Instance.PollForReactables)),
                nameof(PollForReactables_Postfix), "ReactionMonitor.Instance.PollForReactables");
        }

        private static void PollForReactables_Postfix(ReactionMonitor.Instance __instance, Navigator.ActiveTransition transition)
        {
            // This runs inside the Duplicant's movement code: nothing may escape.
            try
            {
                if (instance.Active && !__instance.IsReacting())
                {
                    instance.TryQueue(__instance, transition);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("QueueForSinks.PollForReactables", e);
            }
        }

        private void TryQueue(ReactionMonitor.Instance monitor, Navigator.ActiveTransition transition)
        {
            GameObject dupe = monitor.gameObject;
            float now = GameClock.Instance.GetTime();
            int dupeId = dupe.GetInstanceID();
            if (gaveUpAt.TryGetValue(dupeId, out float gaveUp))
            {
                if (now - gaveUp < GiveUpCooldownSeconds)
                {
                    return;
                }
                gaveUpAt.Remove(dupeId);
            }

            // The same lookup the game just did: reactables registered on the Duplicant's cell.
            Grid.CellToXY(Grid.PosToCell(dupe), out int x, out int y);
            ListPool<ScenePartitionerEntry, QueueForSinks>.PooledList entries = ListPool<ScenePartitionerEntry, QueueForSinks>.Allocate();
            GameScenePartitioner.Instance.GatherEntries(x, y, 1, 1,
                GameScenePartitioner.Instance.objectLayers[(int)monitor.def.ReactionLayer], entries);
            WorkableReactable busyStation = null;
            foreach (ScenePartitionerEntry entry in entries)
            {
                if (entry.obj is WorkableReactable reactable && reactable.IsReacting && reactable.workable != null
                    && IsWashStation(reactable.workable) && WouldAcceptIfFree(reactable, dupe, transition))
                {
                    busyStation = reactable;
                    break;
                }
            }
            entries.Recycle();

            if (busyStation != null)
            {
                WaitReactable wait = new WaitReactable(busyStation.workable, busyStation.choreType, dupe);
                if (!monitor.TryReact(wait, now, transition))
                {
                    wait.Cleanup();
                }
            }
        }

        private static bool IsWashStation(Workable workable)
        {
            return workable.GetComponent<HandSanitizer>() != null || workable.GetComponent<OreScrubber>() != null;
        }

        /// <summary>Runs the station's own acceptance test for this Duplicant as if nobody were using it.</summary>
        private static bool WouldAcceptIfFree(WorkableReactable station, GameObject dupe, Navigator.ActiveTransition transition)
        {
            GameObject user = station.reactor;
            station.reactor = null;
            try
            {
                return station.CanBegin(dupe, transition);
            }
            finally
            {
                station.reactor = user;
            }
        }

        private static bool IsFree(Workable workable)
        {
            HandSanitizer sanitizer = workable.GetComponent<HandSanitizer>();
            if (sanitizer != null)
            {
                return sanitizer.smi != null && sanitizer.smi.IsInsideState(sanitizer.smi.sm.ready.free);
            }
            OreScrubber scrubber = workable.GetComponent<OreScrubber>();
            return scrubber != null && scrubber.smi != null && scrubber.smi.IsInsideState(scrubber.smi.sm.ready.free);
        }

        /// <summary>One Duplicant standing in line for one station.</summary>
        private sealed class WaitReactable : Reactable
        {
            private readonly Workable station;
            private readonly GameObject intended;
            private Navigator navigator;
            private float startTime;
            private bool animating;

            public WaitReactable(Workable station, ChoreType choreType, GameObject intended)
                : base(station.gameObject, WaitId, choreType, 1, 1)
            {
                this.station = station;
                this.intended = intended;
                // Like the Duplicant Checkpoint: more important chores may still take the Duplicant away.
                preventChoreInterruption = false;
                // The base class registers every reactable on its cell; this one is for one Duplicant only.
                GameScenePartitioner.Instance.Free(ref partitionerEntry);
            }

            public override bool InternalCanBegin(GameObject new_reactor, Navigator.ActiveTransition transition)
            {
                return reactor == null && new_reactor == intended;
            }

            protected override void InternalBegin()
            {
                navigator = reactor.GetComponent<Navigator>();
                startTime = GameClock.Instance.GetTime();
                KBatchedAnimController anim = reactor.GetComponent<KBatchedAnimController>();
                KAnimFile idle = Assets.GetAnim(WaitAnim);
                if (anim != null && idle != null)
                {
                    anim.AddAnimOverrides(idle, 1f);
                    anim.Play("idle_pre");
                    anim.Queue("idle_default", KAnim.PlayMode.Loop);
                    animating = true;
                }
            }

            public override void Update(float dt)
            {
                try
                {
                    if (station == null || navigator == null || IsFree(station))
                    {
                        Cleanup();
                        return;
                    }
                    if (GameClock.Instance.GetTime() - startTime > MaxWaitSeconds)
                    {
                        if (reactor != null)
                        {
                            instance.gaveUpAt[reactor.GetInstanceID()] = GameClock.Instance.GetTime();
                        }
                        Cleanup();
                        return;
                    }
                    // The Duplicant's errand may have changed while it stood here.
                    navigator.AdvancePath(trigger_advance: false);
                    if (!navigator.path.IsValid())
                    {
                        Cleanup();
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("QueueForSinks.Wait", e);
                    Cleanup();
                }
            }

            // Called twice by Reactable.End, so it must be safe to repeat.
            protected override void InternalEnd()
            {
                if (animating && reactor != null)
                {
                    animating = false;
                    KBatchedAnimController anim = reactor.GetComponent<KBatchedAnimController>();
                    KAnimFile idle = Assets.GetAnim(WaitAnim);
                    if (anim != null && idle != null)
                    {
                        anim.RemoveAnimOverrides(idle);
                    }
                }
            }

            protected override void InternalCleanup()
            {
            }
        }
    }
}
