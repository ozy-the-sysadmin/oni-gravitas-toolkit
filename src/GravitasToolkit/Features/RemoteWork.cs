using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using Klei.AI;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Reworks the Bionic Booster Pack's remote work (Remote Worker Dock + Remote Controller) so that it is
    /// worth building. The Remote Worker does work at a place with empty hands - operating machines, tending
    /// farms, flipping switches - where Duplicants are not; it never builds, digs, mops or carries, and one
    /// Duplicant sits at a controller for every robot that works.
    ///
    /// How the game does it (U60): a dock keeps a list of "remote work targets" on its world
    /// (Components.RemoteDockWorkTargets: Duplicant-operated fabricators, Manual Generator, Oil Well
    /// depressurising, Ice-E Fan, Grooming Station, Compost, Desalinator/Oil Refinery emptying, analysis
    /// stations, Beeta hive harvest). A target is kept when its work cell is on the dock's own row, at most 12
    /// tiles left or right (RemoteWorkerDock.canWork); the list is built when the dock or the target spawns.
    /// The robot walks on the "baby walker" nav grid: flat floor only. The Remote Controller's RemoteChore
    /// offers the Duplicant the target chores of its one linked dock, evaluated for the robot (its reach) with
    /// the Duplicant's skills; the robot then works with the Duplicant's attributes.
    ///
    /// What this feature changes, each part behind its own option (files under Features\RemoteWork\):
    /// - Reach (this file, RemoteWorkReach.cs): a box around the dock; with ladders when the robot's
    ///   animations allow it (checked once at run time), otherwise the dock's floor row as before.
    /// - Follow the work / auto-link / experience share / status lines (this file, RemoteWorkOffWorld.cs).
    /// - Upkeep (RemoteWorkUpkeep.cs): pipes optional, oil delivered by hand, low oil use, slower when dry,
    ///   gunk dropped as a bottle; dock and controller draw their power while a job runs.
    /// - Off-world control (RemoteWorkOffWorld.cs): docks on other asteroids or in rockets, paid in databanks
    ///   by starmap distance.
    /// - More targets (RemoteWorkTargets.cs): harvesting and uprooting planted crops, toggle errands.
    ///
    /// Save data: the controller remembers its home dock in a component; without the mod that component is
    /// skipped on load. The dock gets a ManualDeliveryKG (its pause state is all it saves). Nothing else.
    ///
    /// Off: the prefabs (robot, dock, controller) are changed only when the option is on at start-up, and the
    /// feature acts only in a colony with the Bionic Booster Pack active. Turned off during play, the added
    /// components stay but leave the game's scheduler and restore the game's values; the extra work targets
    /// leave Components.RemoteDockWorkTargets, so docks see exactly the game's targets again.
    /// </summary>
    [FeatureInfo(FeatureCategory.Robots, "building:RemoteWorkerDock|sprite:icon_category_utilities", Tags = FeatureTags.ChangesBalance, Dlc = FeatureDlc.BionicBooster, Title = "Remote work rework", Summary = "Makes the Remote Worker Dock and Remote Controller worth building: longer reach, ladders, light oil use, off-world control, farming and switches.")]
    internal sealed partial class RemoteWork : Feature
    {
        private static LocString InReachName = "In reach: {0}";
        private static LocString InReachTooltip = "The Remote Worker does these jobs when a Duplicant sits at a Remote Controller linked to this dock:{0}\n\n{1}";
        private static LocString NoneInReachName = "Nothing in reach";
        private static LocString NoneInReachTooltip = "{0}\n\nIt operates fabricators and refineries run by Duplicants, the Manual Generator, Ice-E Fan, Grooming Station, Compost, Desalinator and Oil Refinery emptying, Oil Well depressurising, analysis stations and Beeta hives{1}. It never builds, digs, mops or carries.";
        private static LocString FarmingTargetsText = ", harvests and uproots planted crops";
        private static LocString SwitchTargetsText = ", flips switches and enables or disables buildings";
        private static LocString RowReachText = "It walks left and right along this floor only (no ladders, steps or gaps), up to {0} tiles from the dock.";
        private static LocString BoxReachText = "It walks and climbs ladders within {0} tiles left and right and {1} tiles up and down of the dock, by paths it can actually take.";
        private static LocString ClimbingUnavailableText = "Climbing ladders is turned on but not available in this game version (the game log says why).";
        private static LocString MachinesFormat = "{0} machine(s)";
        private static LocString PlantsFormat = "{0} plant(s)";
        private static LocString SwitchesFormat = "{0} toggle errand(s)";
        private static LocString ListSeparator = ", ";
        private static LocString PlantsBullet = "\n    • {0} plant(s) to harvest or uproot when marked";
        private static LocString SwitchesBullet = "\n    • {0} switch or building toggle errand(s) waiting";
        private const string BulletFormat = "\n    • {0}";
        private static LocString NoneName = "none";

        /// <summary>The game's own work distance.</summary>
        internal const int VanillaRange = 12;

        /// <summary>RangeVisualizer draws into a 64-cell texture; a box from -30 to 30 fits.</summary>
        internal const int MaxRange = 30;

        /// <summary>Largest reach up and down; the robot's path probe is sized for it.</summary>
        internal const int MaxHeight = 16;

        private static RemoteWork instance;

        /// <summary>The prefabs were changed at start-up (the option was on then). Without it the feature never acts.</summary>
        private static bool prefabsReady;

        /// <summary>Whether the last <see cref="ApplyAll"/> ran with the feature on.</summary>
        private static bool appliedOn = true;

        /// <summary>Set while this feature changes a controller's link, so that it is not taken as the player's choice.</summary>
        private static bool relinking;

        private static StatusItem inReachItem;
        private static StatusItem noneInReachItem;
        private static StatusItem controlsItem;
        private static readonly StringBuilder text = new StringBuilder();

        /// <summary>Patches for the newer parts go through their own Harmony instance, so that a missing target turns off that part only.</summary>
        private Harmony extraHarmony;

        public RemoteWork()
        {
            instance = this;
        }

        public override string Id => "RemoteWork";

        public override bool IsWanted(Options options) => options.RemoteWork;

        private static Options Opt => Options.Instance;

        private static bool IsOn => instance != null && instance.Active && prefabsReady && SaveHasBionic();

        /// <summary>
        /// The loaded colony has the Bionic Booster Pack active (owning it is not enough). With no colony loaded it
        /// answers true, so values read while prefabs are built follow the options. Plain managed reads: the chore
        /// system may ask from another thread.
        /// </summary>
        private static bool SaveHasBionic()
        {
            if (ReferenceEquals(Game.Instance, null) || ReferenceEquals(SaveLoader.Instance, null))
            {
                return true;
            }
            try
            {
                List<string> dlcIds = SaveLoader.Instance.GameInfo.dlcIds;
                return dlcIds != null && dlcIds.Contains(DlcManager.DLC3_ID);
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Reach left and right of the dock.</summary>
        internal static int Range => IsOn
            ? Mathf.Clamp(Opt.RemoteWorkRange, VanillaRange, MaxRange)
            : VanillaRange;

        private static bool FollowWork => IsOn && Opt.RemoteWorkFollowWork;

        private static bool AutoLink => IsOn && Opt.RemoteWorkAutoLink;

        private static float ExperienceShare => IsOn
            ? Mathf.Clamp(Opt.RemoteWorkExperience, 0, 100) / 100f
            : 0f;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(RemoteWorkerConfig), nameof(RemoteWorkerConfig.CreatePrefab)),
                nameof(WorkerCreatePrefab_Postfix), "RemoteWorkerConfig.CreatePrefab");
            Postfix(AccessTools.Method(typeof(RemoteWorkerDockConfig), nameof(RemoteWorkerDockConfig.DoPostConfigureComplete)),
                nameof(DockComplete_Postfix), "RemoteWorkerDockConfig.DoPostConfigureComplete");
            Postfix(AccessTools.Method(typeof(RemoteWorkerDockConfig), nameof(RemoteWorkerDockConfig.DoPostConfigurePreview)),
                nameof(DockPreview_Postfix), "RemoteWorkerDockConfig.DoPostConfigurePreview");
            Postfix(AccessTools.Method(typeof(RemoteWorkerDockConfig), nameof(RemoteWorkerDockConfig.DoPostConfigureUnderConstruction)),
                nameof(DockUnderConstruction_Postfix), "RemoteWorkerDockConfig.DoPostConfigureUnderConstruction");
            Postfix(AccessTools.Method(typeof(RemoteWorkTerminalConfig), nameof(RemoteWorkTerminalConfig.DoPostConfigureComplete)),
                nameof(TerminalComplete_Postfix), "RemoteWorkTerminalConfig.DoPostConfigureComplete");

            var consider = AccessTools.Method(typeof(RemoteWorkerDock), nameof(RemoteWorkerDock.considerProvider));
            Prefix(consider, nameof(ConsiderProvider_Prefix), "RemoteWorkerDock.considerProvider");
            Postfix(consider, nameof(ProvidersChanged_Postfix), "RemoteWorkerDock.considerProvider");
            Postfix(AccessTools.Method(typeof(RemoteWorkerDock), nameof(RemoteWorkerDock.forgetProvider)),
                nameof(ProvidersChanged_Postfix), "RemoteWorkerDock.forgetProvider");

            Postfix(AccessTools.PropertySetter(typeof(RemoteWorkTerminal), nameof(RemoteWorkTerminal.CurrentDock)),
                nameof(SetCurrentDock_Postfix), "RemoteWorkTerminal.CurrentDock setter");
            Postfix(AccessTools.Method(typeof(RemoteWorkerExperienceProxy), nameof(RemoteWorkerExperienceProxy.AddExperienceWithAptitude)),
                nameof(Experience_Postfix), "RemoteWorkerExperienceProxy.AddExperienceWithAptitude");

            extraHarmony = new Harmony("GravitasToolkit.RemoteWork.Extra");
            // The game clears its Components lists the same way, before any scene is loaded.
            App.OnPreLoadScene = (System.Action)Delegate.Combine(App.OnPreLoadScene, new System.Action(ForgetColony));
            InstallReachPatches();
            InstallUpkeepPatches();
            InstallOffWorldPatches();
            InstallTargetPatches();
        }

        /// <summary>
        /// Patches one method for a sub-part of the feature. A missing target or a failed patch sets
        /// <paramref name="broken"/>, which makes that part keep the game's (or the previous) behaviour.
        /// </summary>
        private void TryPatch(MethodBase target, string prefix, string postfix, string targetName, ref bool broken)
        {
            TryPatch(target, prefix, postfix, null, targetName, ref broken);
        }

        private void TryPatch(MethodBase target, string prefix, string postfix, string finalizer, string targetName, ref bool broken)
        {
            if (broken)
            {
                return;
            }
            if (target == null)
            {
                broken = true;
                Log.Warn("RemoteWork: patch target not found, that part stays off: " + targetName);
                return;
            }
            try
            {
                HarmonyMethod pre = prefix != null ? new HarmonyMethod(AccessTools.Method(typeof(RemoteWork), prefix)) : null;
                HarmonyMethod post = postfix != null ? new HarmonyMethod(AccessTools.Method(typeof(RemoteWork), postfix)) : null;
                HarmonyMethod fin = finalizer != null ? new HarmonyMethod(AccessTools.Method(typeof(RemoteWork), finalizer)) : null;
                extraHarmony.Patch(target, prefix: pre, postfix: post, finalizer: fin);
            }
            catch (Exception e)
            {
                broken = true;
                Log.Warn("RemoteWork: patching " + targetName + " failed, that part stays off: " + e);
            }
        }

        protected override void OnActiveChanged()
        {
            ApplyAll();
        }

        public override void OnOptionsChanged()
        {
            ApplyAll();
        }

        /// <summary>Brings existing objects in line with the options. Does nothing while the feature is off and was off.</summary>
        private static void ApplyAll()
        {
            bool on = IsOn;
            if (!prefabsReady || (!on && !appliedOn))
            {
                return;
            }
            appliedOn = on;
            PurgeTargets();
            try
            {
                SyncTargetRegistration(on);
            }
            catch (Exception e)
            {
                Log.WarnOnce("RemoteWork.SyncTargets", e);
            }
            try
            {
                ApplyRange();
            }
            catch (Exception e)
            {
                Log.WarnOnce("RemoteWork.ApplyRange", e);
            }
            DockInfo.ApplyAllNow();
            WorkerInfo.ApplyAllNow();
            TerminalLink.ApplyAllNow();
        }

        /// <summary>
        /// Leaving a colony (to the main menu or another save) destroys its objects without OnCleanUp
        /// (KMonoBehaviour.OnDestroy calls OnLoadLevel instead while a scene loads), so every static list of this
        /// feature is emptied before the next scene loads (App.OnPreLoadScene, as Components does).
        /// </summary>
        private static void ForgetColony()
        {
            try
            {
                DockInfo.ForgetAll();
                WorkerInfo.ForgetAll();
                TerminalLink.ForgetAll();
                terminalConverters.Clear();
                extraTargets.Clear();
                ForgetClimbers();
            }
            catch (Exception e)
            {
                Log.WarnOnce("RemoteWork.ForgetColony", e);
            }
        }

        /// <summary>
        /// Takes a component of this feature off the game's sim scheduler while the feature is off, and puts it back
        /// when it is on: a component that only exists so the option can be turned back on does not tick.
        /// </summary>
        private static void SetScheduled(KMonoBehaviour component, bool scheduled)
        {
            if (component == null || !component.isSpawned)
            {
                return;
            }
            if (scheduled)
            {
                SimAndRenderScheduler.instance.Add(component, component.simRenderLoadBalance);
            }
            else
            {
                SimAndRenderScheduler.instance.Remove(component);
            }
        }

        /// <summary>Prefab changes happen only when the option is on at start-up; otherwise the game's prefabs stay untouched.</summary>
        private static bool ChangePrefabs()
        {
            if (instance == null || !instance.Active)
            {
                return false;
            }
            prefabsReady = true;
            return true;
        }

        // ---- Prefabs -------------------------------------------------------------------------------

        private static void WorkerCreatePrefab_Postfix(GameObject __result)
        {
            try
            {
                if (__result == null || !ChangePrefabs())
                {
                    return;
                }
                Navigator navigator = __result.GetComponent<Navigator>();
                if (navigator != null)
                {
                    // The path probe decides what the robot can reach; it is sized once, for the largest reach.
                    navigator.maxProbeRadiusX = Math.Max(navigator.maxProbeRadiusX, MaxRange + 1);
                }
                __result.AddOrGet<WorkerInfo>();
                AddWorkAnims(__result);
            }
            catch (Exception e)
            {
                Log.WarnOnce("RemoteWork.WorkerCreatePrefab", e);
            }
        }

        private static void DockComplete_Postfix(GameObject go)
        {
            try
            {
                if (!ChangePrefabs())
                {
                    return;
                }
                go.AddOrGet<DockInfo>();
                AddOilDelivery(go);
                SetVisualizerRange(go);
            }
            catch (Exception e)
            {
                Log.WarnOnce("RemoteWork.DockComplete", e);
            }
        }

        private static void DockPreview_Postfix(GameObject go)
        {
            if (ChangePrefabs())
            {
                SetVisualizerRange(go);
            }
        }

        private static void DockUnderConstruction_Postfix(GameObject go)
        {
            if (ChangePrefabs())
            {
                SetVisualizerRange(go);
            }
        }

        private static void TerminalComplete_Postfix(GameObject go)
        {
            try
            {
                if (!ChangePrefabs())
                {
                    return;
                }
                go.AddOrGet<TerminalLink>();
            }
            catch (Exception e)
            {
                Log.WarnOnce("RemoteWork.TerminalComplete", e);
            }
        }

        // ---- Targets in reach -------------------------------------------------------------------

        /// <summary>
        /// Replaces the game's fixed 12-tile row check with the configured reach. The game calls this again for
        /// targets a dock already has: Cmps.Register replays every registered dock's callback, not only the new
        /// dock's, for each existing target, so each dock built later would list them twice.
        /// </summary>
        private static bool ConsiderProvider_Prefix(RemoteWorkerDock __instance, IRemoteDockWorkTarget provider)
        {
            try
            {
                if (!IsOn || provider == null)
                {
                    return true;
                }
                if (InReach(__instance, provider) && !__instance.providers.Contains(provider))
                {
                    __instance.providers.Add(provider);
                }
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("RemoteWork.ConsiderProvider", e);
                return true;
            }
        }

        private static void ProvidersChanged_Postfix(RemoteWorkerDock __instance)
        {
            try
            {
                DockInfo info = __instance.GetComponent<DockInfo>();
                if (info != null)
                {
                    info.Refresh();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RemoteWork.ProvidersChanged", e);
            }
        }

        /// <summary>Rebuilds every dock's target list and range display for the current reach. Only on option changes.</summary>
        private static void ApplyRange()
        {
            BuildingDef def = Assets.GetBuildingDef(RemoteWorkerDockConfig.ID);
            if (def != null)
            {
                SetVisualizerRange(def.BuildingComplete);
                SetVisualizerRange(def.BuildingPreview);
                SetVisualizerRange(def.BuildingUnderConstruction);
            }
            foreach (int worldId in new List<int>(Components.RemoteWorkerDocks.GetWorldsIds()))
            {
                List<IRemoteDockWorkTarget> targets = Components.RemoteDockWorkTargets.GetItems(worldId);
                foreach (RemoteWorkerDock dock in Components.RemoteWorkerDocks.GetItems(worldId))
                {
                    if (dock == null)
                    {
                        continue;
                    }
                    dock.providers.Clear();
                    foreach (IRemoteDockWorkTarget target in targets)
                    {
                        if (target != null && (IsOn ? InReach(dock, target) : VanillaInReach(dock, target)))
                        {
                            dock.providers.Add(target);
                        }
                    }
                    SetVisualizerRange(dock.gameObject);
                    DockInfo info = dock.GetComponent<DockInfo>();
                    if (info != null)
                    {
                        info.Refresh();
                    }
                }
            }
        }

        private static bool VanillaInReach(RemoteWorkerDock dock, IRemoteDockWorkTarget provider)
        {
            IApproachable approachable = provider.Approachable;
            if (approachable == null)
            {
                return false;
            }
            Grid.CellToXY(Grid.PosToCell(dock), out int x, out int y);
            Grid.CellToXY(approachable.GetCell(), out int x2, out int y2);
            return y == y2 && Math.Abs(x - x2) <= VanillaRange;
        }

        // ---- Work queries -----------------------------------------------------------------------

        /// <summary>What kind of job a target gives, for the status lines.</summary>
        private static TargetKind KindOf(IRemoteDockWorkTarget target)
        {
            return target is WorkTarget extra ? extra.Kind : TargetKind.Machine;
        }

        /// <summary>A target that the robot could ever do work at now (a fabricator that runs by itself never offers a chore).</summary>
        private static bool IsOperable(IRemoteDockWorkTarget target)
        {
            if (target is WorkTarget extra)
            {
                return extra.Enabled;
            }
            ComplexFabricator fabricator = target as ComplexFabricator;
            return fabricator == null || fabricator.duplicantOperated;
        }

        /// <summary>Some target is operable; cheap (box test only), for showing or hiding the status lines.</summary>
        private static bool AnyOperable(RemoteWorkerDock dock)
        {
            foreach (IRemoteDockWorkTarget target in dock.providers)
            {
                if (target != null && IsOperable(target))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>The robot can walk to the target now. Without a robot the box test stands. Main thread only.</summary>
        private static bool Reachable(RemoteWorkerDock dock, IRemoteDockWorkTarget target)
        {
            Navigator navigator = dock.RemoteWorker != null ? dock.RemoteWorker.GetComponent<Navigator>() : null;
            IApproachable approachable = target.Approachable;
            if (navigator == null || approachable == null)
            {
                return approachable != null;
            }
            return navigator.CanReach(approachable);
        }

        private static void CountTargets(RemoteWorkerDock dock, out int machines, out int plants, out int switches)
        {
            machines = 0;
            plants = 0;
            switches = 0;
            foreach (IRemoteDockWorkTarget target in dock.providers)
            {
                if (target == null || !IsOperable(target) || !Reachable(dock, target))
                {
                    continue;
                }
                switch (KindOf(target))
                {
                    case TargetKind.Plant:
                        plants++;
                        break;
                    case TargetKind.Switch:
                        // Only toggle errands waiting now: every building with a Disable button is a potential target.
                        if (target.RemoteDockChore != null)
                        {
                            switches++;
                        }
                        break;
                    case TargetKind.Uproot:
                        break;
                    default:
                        machines++;
                        break;
                }
            }
        }

        /// <summary>Some target the robot can reach offers a chore that nobody has taken yet.</summary>
        private static bool HasWork(RemoteWorkerDock dock)
        {
            foreach (IRemoteDockWorkTarget target in dock.providers)
            {
                Chore chore = target?.RemoteDockChore;
                if (chore != null && !chore.isNull && !chore.isComplete && chore.driver == null && Reachable(dock, target))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>The same checks as RemoteChore's preconditions, for <paramref name="terminal"/>.</summary>
        private static bool Usable(RemoteWorkerDock dock, RemoteWorkTerminal terminal)
        {
            if (dock == null || !dock.IsOperational || !dock.HasWorker())
            {
                return false;
            }
            RemoteWorkerSM worker = dock.RemoteWorker;
            return worker.Available && !worker.RequiresMaintnence && dock.AvailableForWorkBy(terminal);
        }

        // ---- Links --------------------------------------------------------------------------------

        private static void SetCurrentDock_Postfix(RemoteWorkTerminal __instance, RemoteWorkerDock value)
        {
            try
            {
                if (relinking)
                {
                    return;
                }
                TerminalLink link = __instance.GetComponent<TerminalLink>();
                if (link != null)
                {
                    link.SetHomeByPlayer(value);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RemoteWork.SetCurrentDock", e);
            }
        }

        private static void Relink(RemoteWorkTerminal terminal, RemoteWorkerDock dock)
        {
            relinking = true;
            try
            {
                terminal.CurrentDock = dock;
            }
            finally
            {
                relinking = false;
            }
            // Lets an open side screen show the new link.
            terminal.Trigger((int)GameHashes.UIRefresh);
        }

        // ---- Experience -----------------------------------------------------------------------------

        /// <summary>The game drops the robot's experience; hand a share of it to the Duplicant at the controller.</summary>
        private static void Experience_Postfix(RemoteWorkerExperienceProxy __instance, string skillGroupId, float amount, float buildingMultiplier)
        {
            try
            {
                float share = ExperienceShare;
                if (share <= 0f)
                {
                    return;
                }
                RemoteWorkerSM sm = __instance.GetComponent<RemoteWorkerSM>();
                RemoteWorkerDock dock = sm != null ? sm.HomeDepot : null;
                WorkerBase operatorWorker = dock != null ? dock.GetActiveTerminalWorker() : null;
                if (operatorWorker == null)
                {
                    return;
                }
                MinionResume resume = operatorWorker.GetComponent<MinionResume>();
                if (resume != null)
                {
                    resume.AddExperienceWithAptitude(skillGroupId, amount * share, buildingMultiplier);
                }
                // The game gives attribute experience next to skill experience; the robot has no AttributeLevels to receive it.
                WorkerBase robot = __instance.GetComponent<WorkerBase>();
                Workable workable = robot != null ? robot.GetWorkable() : null;
                Klei.AI.Attribute attribute = workable != null ? workable.GetWorkAttribute() : null;
                if (attribute != null && attribute.IsTrainable)
                {
                    AttributeLevels levels = operatorWorker.GetComponent<AttributeLevels>();
                    if (levels != null)
                    {
                        levels.AddExperience(attribute.Id, amount * share, workable.GetAttributeExperienceMultiplier());
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RemoteWork.Experience", e);
            }
        }

        // ---- Status lines -----------------------------------------------------------------------------

        private static void EnsureStatusItems()
        {
            if (inReachItem != null)
            {
                return;
            }
            inReachItem = new StatusItem("GravitasToolkitRemoteDockInReach", InReachName, InReachTooltip, "",
                StatusItem.IconType.Info, NotificationType.Neutral, false, OverlayModes.None.ID);
            inReachItem.resolveStringCallback = (str, data) => string.Format(str, Summary(((DockInfo)data).Dock));
            inReachItem.resolveTooltipCallback = (str, data) => string.Format(str, ListTargets(((DockInfo)data).Dock), ReachText());

            noneInReachItem = new StatusItem("GravitasToolkitRemoteDockNoneInReach", NoneInReachName, NoneInReachTooltip, "",
                StatusItem.IconType.Exclamation, NotificationType.BadMinor, false, OverlayModes.None.ID);
            noneInReachItem.resolveTooltipCallback = (str, data) => string.Format(str, ReachText(),
                (FarmingOn ? FarmingTargetsText : string.Empty) + (SwitchesOn ? SwitchTargetsText : string.Empty));

            controlsItem = new StatusItem("GravitasToolkitRemoteTerminalControls", ControlsName, ControlsTooltip, "",
                StatusItem.IconType.Info, NotificationType.Neutral, false, OverlayModes.None.ID);
            controlsItem.resolveStringCallback = (str, data) =>
            {
                RemoteWorkerDock dock = ((TerminalLink)data).Terminal.CurrentDock;
                return string.Format(str, dock != null ? dock.GetProperName() : NoneName);
            };
            controlsItem.resolveTooltipCallback = (str, data) => ((TerminalLink)data).Tooltip(str);

            EnsureUpkeepStatusItems();
            EnsureOffWorldStatusItems();
        }

        private static string ReachText()
        {
            if (BoxReach)
            {
                return string.Format(BoxReachText, Range, Height);
            }
            string row = string.Format(RowReachText, Range);
            return ClimbingUnavailable ? row + " " + ClimbingUnavailableText : row;
        }

        private static string Summary(RemoteWorkerDock dock)
        {
            CountTargets(dock, out int machines, out int plants, out int switches);
            text.Length = 0;
            if (machines > 0 || (plants == 0 && switches == 0))
            {
                text.AppendFormat(MachinesFormat, machines);
            }
            if (plants > 0)
            {
                if (text.Length > 0)
                {
                    text.Append(ListSeparator);
                }
                text.AppendFormat(PlantsFormat, plants);
            }
            if (switches > 0)
            {
                if (text.Length > 0)
                {
                    text.Append(ListSeparator);
                }
                text.AppendFormat(SwitchesFormat, switches);
            }
            return text.ToString();
        }

        /// <summary>Machines by name; plants and switches as counts, since a farm can hold hundreds.</summary>
        private static string ListTargets(RemoteWorkerDock dock)
        {
            text.Length = 0;
            int plants = 0;
            int switches = 0;
            foreach (IRemoteDockWorkTarget target in dock.providers)
            {
                if (target == null || !IsOperable(target) || !Reachable(dock, target))
                {
                    continue;
                }
                switch (KindOf(target))
                {
                    case TargetKind.Plant:
                        plants++;
                        break;
                    case TargetKind.Switch:
                        // Only toggle errands waiting now: every building with a Disable button is a potential target.
                        if (target.RemoteDockChore != null)
                        {
                            switches++;
                        }
                        break;
                    case TargetKind.Uproot:
                        break;
                    default:
                        Component component = target as Component;
                        if (component != null)
                        {
                            text.AppendFormat(BulletFormat, component.gameObject.GetProperName());
                        }
                        break;
                }
            }
            if (plants > 0)
            {
                text.AppendFormat(PlantsBullet, plants);
            }
            if (switches > 0)
            {
                text.AppendFormat(SwitchesBullet, switches);
            }
            return text.ToString();
        }
    }
}
