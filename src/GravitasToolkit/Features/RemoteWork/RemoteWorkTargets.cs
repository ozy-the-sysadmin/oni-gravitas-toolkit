using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// More remote work targets, through the game's own mechanism: an IRemoteDockWorkTarget registered in
    /// Components.RemoteDockWorkTargets for the object's world, whose RemoteDockChore is the workable's own
    /// chore. The dock lists it if it is within reach (RemoteWorkerDock.considerProvider), RemoteChore offers
    /// that chore to the Duplicant at the controller, evaluated for the robot, and the robot does the work
    /// with the Duplicant's attributes and skills, like any machine job.
    ///
    /// - Plants: Harvestable (its chore exists while the plant is ready and marked for harvest; the game's
    ///   "harvest when ready" setting decides) and Uprootable for plants in a planter, farm tile or
    ///   hydroponic tile (uprooting a wild plant removes it from the world, so it stays a Duplicant job).
    ///   The crop drops where the plant stands, as when a Duplicant harvests.
    /// - Switches: Toggleable (manual switches, building enable/disable, the other toggle errands).
    ///
    /// Each target is made once, when its workable spawns, and dropped when it is cleaned up: no scan. Only
    /// when the feature's prefabs were set up at start-up and the colony has the Bionic Booster Pack active.
    /// It is in Components.RemoteDockWorkTargets only while the feature is on (turning it off takes every
    /// target out, so docks see the game's own targets only); the farming and switch options are read when the
    /// dock asks (the getter returns null), so they switch at run time. Nothing is saved. Uses
    /// Workable.OnSpawn/OnCleanUp (Uprootable and Toggleable go through them) and Harvestable.OnSpawn, which
    /// does not call the base.
    /// </summary>
    internal sealed partial class RemoteWork
    {
        internal enum TargetKind
        {
            Machine,
            Plant,
            /// <summary>Uprooting a planted plant: the same plant as its Harvestable, so it is not counted twice.</summary>
            Uproot,
            Switch,
        }

        private static bool targetsBroken;

        private static readonly Dictionary<Workable, WorkTarget> extraTargets = new Dictionary<Workable, WorkTarget>();

        internal static bool FarmingOn => IsOn && !targetsBroken && Opt.RemoteWorkFarming;

        internal static bool SwitchesOn => IsOn && !targetsBroken && Opt.RemoteWorkSwitches;

        private void InstallTargetPatches()
        {
            PatchPart(AccessTools.Method(typeof(Workable), nameof(Workable.OnSpawn)),
                null, nameof(WorkableSpawn_Postfix), "Workable.OnSpawn", ref targetsBroken);
            PatchPart(AccessTools.Method(typeof(Harvestable), nameof(Harvestable.OnSpawn)),
                null, nameof(WorkableSpawn_Postfix), "Harvestable.OnSpawn", ref targetsBroken);
            PatchPart(AccessTools.Method(typeof(Workable), nameof(Workable.OnCleanUp)),
                null, nameof(WorkableCleanUp_Postfix), "Workable.OnCleanUp", ref targetsBroken);
            PatchPart(AccessTools.Method(typeof(Workable), nameof(Workable.GetAnim), new[] { typeof(WorkerBase) }),
                null, nameof(GetAnim_Postfix), "Workable.GetAnim", ref targetsBroken);
            PatchPart(AccessTools.Method(typeof(Harvestable), nameof(Harvestable.OnCompleteWork)),
                nameof(HarvestComplete_Prefix), null, "Harvestable.OnCompleteWork", ref targetsBroken);

            // The robot's own working loop for harvesting and uprooting (see PlayOwnWorkAnim_Prefix).
            PatchPart(AccessTools.Method(typeof(StandardWorker), nameof(StandardWorker.StartWork), new[] { typeof(WorkerBase.StartWorkInfo) }),
                nameof(PlayOwnWorkAnim_Prefix), null, nameof(PlayOwnWorkAnim_Finalizer), "StandardWorker.StartWork", ref workAnimBroken);
            PatchPart(AccessTools.Method(typeof(StandardWorker), nameof(StandardWorker.StartPlayingPostAnim)),
                nameof(PlayOwnWorkAnim_Prefix), null, nameof(PlayOwnWorkAnim_Finalizer), "StandardWorker.StartPlayingPostAnim", ref workAnimBroken);
            PatchPart(AccessTools.Method(typeof(StandardWorker), nameof(StandardWorker.StopWork)),
                nameof(PlayOwnWorkAnim_Prefix), null, nameof(PlayOwnWorkAnim_Finalizer), "StandardWorker.StopWork", ref workAnimBroken);
        }

        private static bool workAnimBroken;

        /// <summary>-1 not checked yet, 0 the robot has no working loop, 1 it has.</summary>
        private static int workLoopState = -1;

        /// <summary>A plain string: HashedString.ToString() gives the hex hash ("0xF1C038C7"), which matches no animation name.</summary>
        private const string WorkLoopAnim = "working_loop";

        /// <summary>
        /// A plant plays no work animation of its own: Duplicants are animated by the multitool, which the robot cannot
        /// use (see GetAnim_Postfix). Without it, StandardWorker hands the workable's default "working_pre/loop" to the
        /// plant (synchronizeAnims) and the robot stands still in its walk pose. While the robot starts, finishes or stops
        /// such work, synchronizeAnims is lowered so the game plays those animations on the robot itself instead, from
        /// the Duplicant plant-tending file added to its animations (RemoteWorkReach.WorkAnimFile). Restored at once afterwards,
        /// so Duplicants are not affected. Left alone if the robot's files have no working loop.
        /// </summary>
        private static void PlayOwnWorkAnim_Prefix(StandardWorker __instance, object[] __args, ref Workable __state)
        {
            __state = null;
            try
            {
                if (!(__instance is RemoteWorker) || !IsOn)
                {
                    return;
                }
                // StartWork stores its StartWorkInfo only once it runs: before that GetWorkable() is the previous (none).
                Workable workable = __args != null && __args.Length > 0 && __args[0] is WorkerBase.StartWorkInfo info
                    ? info.workable : __instance.GetWorkable();
                if (workable == null || !workable.synchronizeAnims || !(workable is Harvestable || workable is Uprootable)
                    || !RobotHasWorkLoop(__instance))
                {
                    return;
                }
                workable.synchronizeAnims = false;
                __state = workable;
            }
            catch (Exception e)
            {
                Log.WarnOnce("RemoteWork.PlayOwnWorkAnim", e);
            }
        }

        private static Exception PlayOwnWorkAnim_Finalizer(Exception __exception, Workable __state)
        {
            if (!ReferenceEquals(__state, null))
            {
                __state.synchronizeAnims = true;
            }
            return __exception;
        }

        private static bool RobotHasWorkLoop(StandardWorker robot)
        {
            if (workLoopState < 0)
            {
                KBatchedAnimController controller = robot.GetComponent<KBatchedAnimController>();
                bool has = controller != null && controller.AnimFiles != null && HasAnim(controller.AnimFiles, WorkLoopAnim);
                workLoopState = has ? 1 : 0;
                if (!has)
                {
                    Log.Warn("RemoteWork: the Remote Worker has no working_loop animation; it keeps its pose while harvesting.");
                }
            }
            return workLoopState == 1;
        }

        /// <summary>
        /// The harvest event handlers read the harvester as a Duplicant: SeedProducer its seed-chance attribute
        /// converter, PlantFiberProducer its skill perks (both throw on the robot). The robot works with its operator's
        /// skills, so the operator is recorded as the harvester (none when nobody is at the controller).
        /// </summary>
        private static void HarvestComplete_Prefix(ref WorkerBase worker)
        {
            try
            {
                if (!(worker is RemoteWorker))
                {
                    return;
                }
                RemoteWorkerSM sm = worker.GetComponent<RemoteWorkerSM>();
                RemoteWorkerDock dock = sm != null ? sm.HomeDepot : null;
                worker = dock != null ? dock.GetActiveTerminalWorker() : null;
            }
            catch (Exception e)
            {
                Log.WarnOnce("RemoteWork.HarvestComplete", e);
                worker = null;
            }
        }

        /// <summary>
        /// Harvesting and uprooting play the Duplicant "multitool" (a state machine that snaps a tool onto the worker's
        /// arm). The Remote Worker has no SnapOn or Facing: the tool's start throws inside StandardWorker.StartWork,
        /// the worker stays Idle with the workable set, and the job never completes (seen: robot stuck harvesting for
        /// good). For the robot the multitool is left out; it plays its plain working animation instead.
        /// </summary>
        private static void GetAnim_Postfix(WorkerBase worker, ref Workable.AnimInfo __result)
        {
            try
            {
                // Not tied to the option: a robot already harvesting when it is turned off must still finish.
                if (__result.smi != null && worker is RemoteWorker)
                {
                    __result.smi = null;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RemoteWork.GetAnim", e);
            }
        }

        private static void WorkableSpawn_Postfix(Workable __instance)
        {
            try
            {
                TargetKind kind;
                if (__instance is Harvestable)
                {
                    kind = TargetKind.Plant;
                }
                else if (__instance is Uprootable)
                {
                    kind = TargetKind.Uproot;
                }
                else if (__instance is Toggleable)
                {
                    kind = TargetKind.Switch;
                }
                else
                {
                    return;
                }
                // Prefabs set up at start-up, and a colony with the Bionic Booster Pack active (no dock can exist otherwise).
                if (!prefabsReady || !SaveHasBionic() || extraTargets.ContainsKey(__instance))
                {
                    return;
                }
                var target = new WorkTarget(__instance, kind, __instance.GetMyWorldId());
                extraTargets.Add(__instance, target);
                if (IsOn)
                {
                    target.Register();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RemoteWork.WorkableSpawn", e);
            }
        }

        /// <summary>Puts every target into the game's list when the feature is on, and takes them all out when it is off.</summary>
        private static void SyncTargetRegistration(bool on)
        {
            foreach (WorkTarget target in extraTargets.Values)
            {
                if (on)
                {
                    target.Register();
                }
                else
                {
                    target.Unregister();
                }
            }
        }

        /// <summary>Drops targets whose workable is gone without OnCleanUp (a safety net; leaving a colony empties the list).</summary>
        private static void PurgeTargets()
        {
            if (extraTargets.Count == 0)
            {
                return;
            }
            var gone = new List<Workable>();
            foreach (Workable workable in extraTargets.Keys)
            {
                if (workable == null)
                {
                    gone.Add(workable);
                }
            }
            foreach (Workable workable in gone)
            {
                extraTargets.Remove(workable);
            }
        }

        private static void WorkableCleanUp_Postfix(Workable __instance)
        {
            try
            {
                if (extraTargets.Count == 0 || !extraTargets.TryGetValue(__instance, out WorkTarget target))
                {
                    return;
                }
                extraTargets.Remove(__instance);
                target.Unregister();
            }
            catch (Exception e)
            {
                Log.WarnOnce("RemoteWork.WorkableCleanUp", e);
            }
        }

        /// <summary>A plant or switch the Remote Worker may work at. Not a component: nothing is saved or added to the object.</summary>
        internal sealed class WorkTarget : IRemoteDockWorkTarget
        {
            public readonly Workable Workable;
            public readonly TargetKind Kind;
            public readonly int WorldId;

            /// <summary>In Components.RemoteDockWorkTargets now.</summary>
            private bool registered;

            public WorkTarget(Workable workable, TargetKind kind, int worldId)
            {
                Workable = workable;
                Kind = kind;
                WorldId = worldId;
            }

            public void Register()
            {
                if (!registered)
                {
                    registered = true;
                    Components.RemoteDockWorkTargets.Add(WorldId, this);
                }
            }

            public void Unregister()
            {
                if (registered)
                {
                    registered = false;
                    Components.RemoteDockWorkTargets.Remove(WorldId, this);
                }
            }

            /// <summary>The option for this kind of target is on.</summary>
            public bool Enabled => Kind == TargetKind.Switch ? SwitchesOn : FarmingOn;

            public IApproachable Approachable => Workable;

            /// <summary>May be read off the main thread by the chore system: plain field reads only.</summary>
            public Chore RemoteDockChore
            {
                get
                {
                    try
                    {
                        if (ReferenceEquals(Workable, null) || !Enabled)
                        {
                            return null;
                        }
                        switch (Workable)
                        {
                            case Harvestable harvestable:
                                return harvestable.chore;
                            case Uprootable uprootable:
                                return uprootable.planterStorage != null ? uprootable.chore : null;
                            case Toggleable toggleable:
                                List<KeyValuePair<IToggleHandler, Chore>> toggles = toggleable.targets;
                                if (toggles == null)
                                {
                                    return null;
                                }
                                for (int i = 0; i < toggles.Count; i++)
                                {
                                    Chore chore = toggles[i].Value;
                                    if (chore != null)
                                    {
                                        return chore;
                                    }
                                }
                                return null;
                            default:
                                return null;
                        }
                    }
                    catch (Exception e)
                    {
                        Log.WarnOnce("RemoteWork.DockChore", e);
                        return null;
                    }
                }
            }
        }
    }
}
