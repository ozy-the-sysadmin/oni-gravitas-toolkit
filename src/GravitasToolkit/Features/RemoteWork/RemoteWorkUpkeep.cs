using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Upkeep: oil, gunk and power.
    ///
    /// Oil: the robot burns RemoteWorkerOilMonitor.CONSUMPTION_RATE_KG_PER_S (1/30 kg/s, 20 kg per cycle of
    /// use) in RemoteWorkerSM.TickResources and turns it 1:1 into Liquid Gunk; running dry has no effect in the
    /// game. Here the rate is an option (default 2.5 kg per cycle of use) and a dry robot works slower
    /// (StandardWorker.Work's dt is scaled, as a work-speed attribute would). The dock accepts what its
    /// ConduitConsumer accepts: elements tagged LubricatingOil (Crude Oil and Phyto Oil in U60).
    ///
    /// Pipes optional: BuildingLoader gives the dock RequireInputs (oil pipe connected and carrying something)
    /// and RequireOutputs (gunk pipe connected and empty). RequireInputs has a switch for the conduit part;
    /// RequireOutputs has ignoreFullPipe but no switch for "connected", so its UpdateConnectionState is
    /// prefixed for docks. Oil can then also come by hand: a ManualDeliveryKG (Operating supply errand) for
    /// LubricatingOil, paused while an oil pipe is connected. Gunk that no pipe takes is dropped at the dock as
    /// a bottle once 20 kg have collected (50 kg when a gunk pipe is connected but backed up).
    ///
    /// Power: neither building ever calls Operational.SetActive in U60, so both draw 0 W. Here the dock is
    /// active while its robot is controlled and the controller while a Duplicant works at it. The controller's
    /// ElementConverter (databanks, 1/75 kg/s while active) is kept from running: same-asteroid control stays
    /// free, off-world control is billed separately (RemoteWorkOffWorld.cs).
    /// </summary>
    internal sealed partial class RemoteWork
    {
        private static LocString DryName = "No lubricant: works at {0}% speed";
        private static LocString DryTooltip = "The Remote Worker has run out of lubricating oil and works at {0}% speed until it gets more. It refills from its dock each time it returns there.\n\nThe dock takes Crude Oil or Phyto Oil, by pipe or delivered in bottles. Phyto Oil is pressed from Slime at a Plant Pulverizer, so no Oil Well is needed; outposts can be supplied by rocket.";
        private static LocString DockDryName = "Remote Worker out of lubricant";
        private const string DeliveryReason = "GravitasToolkit remote work";

        private const float SecondsPerCycle = 600f;
        private const float OilDeliveryCapacityKg = 50f;
        private const float OilRefillKg = 25f;
        private const float GunkDropKg = 20f;
        private const float GunkDropBackedUpKg = 50f;

        private static bool upkeepBroken;
        private static bool powerBroken;

        private static StatusItem workerDryItem;
        private static StatusItem dockDryItem;

        /// <summary>Converters of Remote Controllers, kept from consuming databanks.</summary>
        private static readonly HashSet<ElementConverter> terminalConverters = new HashSet<ElementConverter>();

        /// <summary>Pipes optional, oil by hand, low oil use, slower when dry.</summary>
        internal static bool LightUpkeep => IsOn && !upkeepBroken && Opt.RemoteWorkLightUpkeep;

        internal static bool RealPower => IsOn && !powerBroken && Opt.RemoteWorkRealPower;

        private static float DrySpeed => Mathf.Clamp(Opt.RemoteWorkDrySpeed, 10, 100) / 100f;

        private void InstallUpkeepPatches()
        {
            PatchPart(AccessTools.Method(typeof(RemoteWorkerSM), nameof(RemoteWorkerSM.TickResources)),
                nameof(TickResources_Prefix), null, "RemoteWorkerSM.TickResources", ref upkeepBroken);
            PatchPart(AccessTools.Method(typeof(StandardWorker), nameof(StandardWorker.Work), new[] { typeof(float) }),
                nameof(Work_Prefix), null, "StandardWorker.Work", ref upkeepBroken);
            PatchPart(AccessTools.Method(typeof(RequireOutputs), nameof(RequireOutputs.UpdateConnectionState)),
                nameof(UpdateConnectionState_Prefix), null, "RequireOutputs.UpdateConnectionState", ref upkeepBroken);
            PatchPart(AccessTools.Method(typeof(RemoteWorkerDock.WorkerOilRefiller), nameof(RemoteWorkerDock.WorkerOilRefiller.OnWorkTick)),
                nameof(OilRefillerTick_Prefix), null, "RemoteWorkerDock.WorkerOilRefiller.OnWorkTick", ref upkeepBroken);

            PatchPart(AccessTools.Method(typeof(RemoteWorkerDock), nameof(RemoteWorkerDock.StartWorking)),
                null, nameof(DockWorking_Postfix), "RemoteWorkerDock.StartWorking", ref powerBroken);
            PatchPart(AccessTools.Method(typeof(RemoteWorkerDock), nameof(RemoteWorkerDock.StopWorking)),
                null, nameof(DockWorking_Postfix), "RemoteWorkerDock.StopWorking", ref powerBroken);
            PatchPart(AccessTools.Method(typeof(RemoteWorkTerminal), nameof(RemoteWorkTerminal.OnStartWork)),
                null, nameof(TerminalStartWork_Postfix), "RemoteWorkTerminal.OnStartWork", ref powerBroken);
            PatchPart(AccessTools.Method(typeof(RemoteWorkTerminal), nameof(RemoteWorkTerminal.OnStopWork)),
                null, nameof(TerminalStopWork_Postfix), "RemoteWorkTerminal.OnStopWork", ref powerBroken);
            PatchPart(AccessTools.Method(typeof(ElementConverter), nameof(ElementConverter.ConvertMass)),
                nameof(ConvertMass_Prefix), null, "ElementConverter.ConvertMass", ref powerBroken);
        }

        private static void AddOilDelivery(GameObject go)
        {
            Storage storage = go.GetComponent<Storage>();
            if (storage == null || go.GetComponent<ManualDeliveryKG>() != null)
            {
                return;
            }
            ManualDeliveryKG delivery = go.AddComponent<ManualDeliveryKG>();
            delivery.SetStorage(storage);
            delivery.RequestedItemTag = GameTags.LubricatingOil;
            delivery.capacity = OilDeliveryCapacityKg;
            delivery.refillMass = OilRefillKg;
            delivery.MinimumMass = 1f;
            delivery.choreTypeIDHash = Db.Get().ChoreTypes.MachineFetch.IdHash;
            delivery.operationalRequirement = Operational.State.Functional;
        }

        // ---- Oil --------------------------------------------------------------------------------

        /// <summary>The game's TickResources with the oil rate from the options.</summary>
        private static bool TickResources_Prefix(RemoteWorkerSM __instance, float dt)
        {
            try
            {
                if (!LightUpkeep)
                {
                    return true;
                }
                __instance.power.ApplyDeltaEnergy(RemoteWorkerCapacitor.POWER_USE_RATE_J_PER_S * dt);
                float rate = Mathf.Max(0f, Opt.RemoteWorkOilPerCycle) / SecondsPerCycle;
                if (rate > 0f)
                {
                    Storage storage = __instance.storage;
                    storage.ConsumeAndGetDisease(GameTags.LubricatingOil, rate * dt, out float consumed,
                        out Klei.SimUtil.DiseaseInfo disease, out float temperature);
                    if (consumed > 0f)
                    {
                        storage.AddElement(SimHashes.LiquidGunk, consumed, temperature, disease.idx, disease.count, keep_zero_mass: true);
                    }
                }
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("RemoteWork.TickResources", e);
                return true;
            }
        }

        /// <summary>A dry Remote Worker works slower, as a lower work-speed attribute would make it.</summary>
        private static void Work_Prefix(StandardWorker __instance, ref float dt)
        {
            if (dt <= 0f || !(__instance is RemoteWorker))
            {
                return;
            }
            try
            {
                if (LightUpkeep)
                {
                    WorkerInfo info = __instance.GetComponent<WorkerInfo>();
                    if (info != null && info.Dry)
                    {
                        dt *= DrySpeed;
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RemoteWork.Work", e);
            }
        }

        /// <summary>
        /// The game's refill step at the dock ends only when the robot's tank is full, so a robot back at a dock with no
        /// oil would stay in it for good (never available for work). With pipes optional a dry dock is normal: the step
        /// ends once the dock has nothing left to give, and the robot goes on working at its dry speed.
        /// </summary>
        private static bool OilRefillerTick_Prefix(RemoteWorkerDock.WorkerOilRefiller __instance, ref bool __result)
        {
            try
            {
                if (!LightUpkeep || __instance.storage == null || __instance.storage.GetMassAvailable(GameTags.LubricatingOil) > 0f)
                {
                    return true;
                }
                __result = true;
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("RemoteWork.OilRefiller", e);
                return true;
            }
        }

        /// <summary>With pipes optional, a dock counts as connected to a gunk pipe whether or not it is.</summary>
        private static bool UpdateConnectionState_Prefix(RequireOutputs __instance)
        {
            try
            {
                if (!LightUpkeep || __instance.GetComponent<RemoteWorkerDock>() == null)
                {
                    return true;
                }
                __instance.connected = RequireOutputs.IsConnected(__instance.utilityCell, __instance.conduitType);
                __instance.previouslyConnected = true;
                __instance.operational.SetFlag(RequireOutputs.outputConnectedFlag, true);
                __instance.hasPipeGuid = __instance.selectable.ToggleStatusItem(Db.Get().BuildingStatusItems.NeedLiquidOut,
                    __instance.hasPipeGuid, false, __instance);
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("RemoteWork.UpdateConnectionState", e);
                return true;
            }
        }

        // ---- Power ------------------------------------------------------------------------------

        private static void DockWorking_Postfix(RemoteWorkerDock __instance)
        {
            try
            {
                DockInfo info = __instance.GetComponent<DockInfo>();
                if (info != null)
                {
                    info.UpdateActive();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RemoteWork.DockWorking", e);
            }
        }

        private static void TerminalStartWork_Postfix(RemoteWorkTerminal __instance)
        {
            SetTerminalWorking(__instance, true);
        }

        private static void TerminalStopWork_Postfix(RemoteWorkTerminal __instance)
        {
            SetTerminalWorking(__instance, false);
        }

        private static void SetTerminalWorking(RemoteWorkTerminal terminal, bool working)
        {
            try
            {
                TerminalLink link = terminal.GetComponent<TerminalLink>();
                if (link != null)
                {
                    link.UpdateActive(working);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RemoteWork.TerminalWorking", e);
            }
        }

        /// <summary>The controller's own databank converter would charge 8 databanks per cycle even next door.</summary>
        private static bool ConvertMass_Prefix(ElementConverter __instance)
        {
            // Cheapest test first: this runs for every element converter in the colony.
            return terminalConverters.Count == 0 || !terminalConverters.Contains(__instance) || !IsOn;
        }

        // ---- Status items -------------------------------------------------------------------------

        private static void EnsureUpkeepStatusItems()
        {
            if (workerDryItem != null)
            {
                return;
            }
            workerDryItem = new StatusItem("GravitasToolkitRemoteWorkerDry", DryName, DryTooltip, "",
                StatusItem.IconType.Exclamation, NotificationType.BadMinor, false, OverlayModes.None.ID);
            workerDryItem.resolveStringCallback = (str, data) => string.Format(str, Mathf.RoundToInt(DrySpeed * 100f));
            workerDryItem.resolveTooltipCallback = (str, data) => string.Format(str, Mathf.RoundToInt(DrySpeed * 100f));
            dockDryItem = new StatusItem("GravitasToolkitRemoteDockDry", DockDryName, DryTooltip, "",
                StatusItem.IconType.Exclamation, NotificationType.BadMinor, false, OverlayModes.None.ID);
            dockDryItem.resolveTooltipCallback = (str, data) => string.Format(str, Mathf.RoundToInt(DrySpeed * 100f));
        }

        /// <summary>On the Remote Worker: whether it has oil left, and the status line when it has none. Not saved.</summary>
        [SkipSaveFileSerialization]
        internal sealed class WorkerInfo : KMonoBehaviour, ISim1000ms
        {
            private static readonly List<WorkerInfo> All = new List<WorkerInfo>();

#pragma warning disable CS0649 // Filled in by the game when the component spawns.
            [MyCmpGet]
            private Storage storage;

            [MyCmpGet]
            private KSelectable selectable;
#pragma warning restore CS0649

            private Guid dryGuid;

            public bool Dry => storage != null && storage.GetMassAvailable(GameTags.LubricatingOil) < 0.001f;

            public static void ApplyAllNow()
            {
                All.RemoveAll(x => x == null);
                bool on = IsOn;
                foreach (WorkerInfo info in All)
                {
                    if (!on && info.selectable != null)
                    {
                        info.dryGuid = info.selectable.RemoveStatusItem(info.dryGuid);
                    }
                    SetScheduled(info, on);
                }
            }

            /// <summary>Called before another scene loads: the colony's robots are gone, without OnCleanUp.</summary>
            public static void ForgetAll()
            {
                All.Clear();
            }

            protected override void OnSpawn()
            {
                base.OnSpawn();
                All.Add(this);
                if (!IsOn)
                {
                    SetScheduled(this, false);
                }
                AttachClimbWatchdog(gameObject);
            }

            protected override void OnCleanUp()
            {
                All.Remove(this);
                ForgetClimber(gameObject);
                base.OnCleanUp();
            }

            public void Sim1000ms(float dt)
            {
                try
                {
                    if (selectable == null)
                    {
                        return;
                    }
                    EnsureStatusItems();
                    dryGuid = selectable.ToggleStatusItem(workerDryItem, dryGuid, LightUpkeep && Dry, this);
                }
                catch (Exception e)
                {
                    Log.WarnOnce("RemoteWork.WorkerInfo", e);
                }
            }
        }

        /// <summary>The dock's status lines, plumbing rules, oil delivery, gunk bottles and power state. Not saved.</summary>
        [SkipSaveFileSerialization]
        internal sealed class DockInfo : KMonoBehaviour, ISim1000ms
        {
            private static readonly List<DockInfo> All = new List<DockInfo>();

#pragma warning disable CS0649 // Filled in by the game when the component spawns.
            [MyCmpGet]
            private RemoteWorkerDock dock;

            [MyCmpGet]
            private KSelectable selectable;

            [MyCmpGet]
            private Operational operational;

            [MyCmpGet]
            private Storage storage;

            [MyCmpGet]
            private RequireInputs requireInputs;

            [MyCmpGet]
            private RequireOutputs requireOutputs;

            [MyCmpGet]
            private ConduitConsumer consumer;

            [MyCmpGet]
            private ConduitDispenser dispenser;

            [MyCmpGet]
            private ManualDeliveryKG delivery;
#pragma warning restore CS0649

            private Guid inReachGuid;
            private Guid noneGuid;
            private Guid dryGuid;

            /// <summary>-1 never applied, else whether pipes were last made optional.</summary>
            private int plumbingApplied = -1;

            private RemoteWorkerSM cachedWorker;
            private Navigator cachedNavigator;
            private bool cachedBoxGrid;

            public RemoteWorkerDock Dock => dock;

            public static void ApplyAllNow()
            {
                // A safety net; leaving a colony empties the list (ForgetAll).
                All.RemoveAll(x => x == null);
                terminalConverters.RemoveWhere(x => x == null);
                bool on = IsOn;
                foreach (DockInfo info in All)
                {
                    try
                    {
                        // Restores the game's values first (plumbing, delivery, power state), then stops ticking when off.
                        info.Apply();
                        info.Refresh();
                        info.SetVisualizer(on);
                        SetScheduled(info, on);
                    }
                    catch (Exception e)
                    {
                        Log.WarnOnce("RemoteWork.DockInfo.Apply", e);
                    }
                }
            }

            /// <summary>Called before another scene loads: the colony's docks are gone, without OnCleanUp.</summary>
            public static void ForgetAll()
            {
                All.Clear();
            }

            protected override void OnSpawn()
            {
                base.OnSpawn();
                All.Add(this);
                Subscribe((int)GameHashes.OperationalChanged, OnOperationalChanged);
                bool on = IsOn;
                // The prefab carries the reach of the options; a dock spawned while off shows the game's.
                SetVisualizer(on);
                if (on)
                {
                    Apply();
                    Refresh();
                }
                else
                {
                    // Off: leave the game's plumbing rules alone; only the added oil delivery is held.
                    if (delivery != null)
                    {
                        delivery.Pause(true, DeliveryReason);
                    }
                    SetScheduled(this, false);
                }
            }

            protected override void OnCleanUp()
            {
                All.Remove(this);
                base.OnCleanUp();
            }

            /// <summary>The range display: this feature's reach and callback when on, the game's own when off.</summary>
            private void SetVisualizer(bool on)
            {
                SetVisualizerRange(gameObject);
                RangeVisualizer visualizer = GetComponent<RangeVisualizer>();
                if (visualizer != null)
                {
                    // The game sets its floor-row callback when the dock is instantiated; this one replaces it while on.
                    visualizer.BlockingCb = on ? DisplayBlocked : (Func<int, bool>)RemoteWorkerDockConfig.DockPathBlockingCB;
                }
            }

            private void OnOperationalChanged(object _)
            {
                try
                {
                    if (IsOn)
                    {
                        UpdateActive();
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("RemoteWork.DockOperational", e);
                }
            }

            public void Sim1000ms(float dt)
            {
                try
                {
                    Apply();
                    DropGunk();
                    if (selectable != null)
                    {
                        EnsureStatusItems();
                        RemoteWorkerSM worker = dock != null ? dock.RemoteWorker : null;
                        WorkerInfo workerInfo = worker != null ? worker.GetComponent<WorkerInfo>() : null;
                        bool dry = LightUpkeep && workerInfo != null && workerInfo.Dry
                            && storage != null && storage.GetMassAvailable(GameTags.LubricatingOil) < 0.001f;
                        dryGuid = selectable.ToggleStatusItem(dockDryItem, dryGuid, dry, this);
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("RemoteWork.DockInfo", e);
                }
            }

            /// <summary>Applies the plumbing rule, the oil delivery and the power state for the current options.</summary>
            private void Apply()
            {
                bool optional = LightUpkeep;
                // Never applied and not wanted: the game's own state is untouched, nothing to restore.
                bool untouched = plumbingApplied == -1 && !optional;
                if (!untouched && plumbingApplied != (optional ? 1 : 0) && (requireOutputs == null || requireOutputs.isSpawned))
                {
                    plumbingApplied = optional ? 1 : 0;
                    if (requireInputs != null)
                    {
                        requireInputs.RequiresInputConduit = !optional;
                    }
                    if (requireOutputs != null)
                    {
                        requireOutputs.ignoreFullPipe = optional;
                        requireOutputs.UpdateConnectionState(force_update: true);
                        requireOutputs.UpdatePipeRoomState(force_update: true);
                    }
                }
                if (dispenser != null)
                {
                    // The gunk ConduitDispenser sets its own "output_conduit" requirement on every conduit tick from
                    // whether a pipe is there. Without a pipe it has nothing to do: take it off the dock's Operational
                    // (it then skips both the flag and dispensing) and keep the flag met.
                    bool waive = optional && !dispenser.IsConnected;
                    if (waive && dispenser.operational != null)
                    {
                        dispenser.operational = null;
                        operational.SetFlag(ConduitDispenser.outputConduitFlag, true);
                    }
                    else if (!waive && dispenser.operational == null)
                    {
                        dispenser.operational = operational;
                        operational.SetFlag(ConduitDispenser.outputConduitFlag, dispenser.IsConnected);
                    }
                }
                if (delivery != null)
                {
                    // A connected oil pipe supplies the dock; bottles only when there is none.
                    delivery.Pause(!optional || (consumer != null && consumer.IsConnected), DeliveryReason);
                }
                UpdateActive();
            }

            /// <summary>Gunk that no pipe takes leaves the dock as a bottle, so it never piles up unseen.</summary>
            private void DropGunk()
            {
                if (!LightUpkeep || storage == null)
                {
                    return;
                }
                float gunk = storage.GetMassAvailable(SimHashes.LiquidGunk);
                float limit = dispenser != null && dispenser.IsConnected ? GunkDropBackedUpKg : GunkDropKg;
                if (gunk >= limit)
                {
                    storage.DropSome(SimHashes.LiquidGunk.CreateTag(), gunk);
                }
            }

            /// <summary>Active (drawing its 120 W) while its robot is controlled for a job.</summary>
            public void UpdateActive()
            {
                if (operational == null || dock == null)
                {
                    return;
                }
                RemoteWorkerSM worker = dock.RemoteWorker;
                bool active = RealPower && operational.IsOperational && dock.terminal != null
                    && worker != null && worker.ActivelyControlled;
                operational.SetActive(active);
            }

            public void Refresh()
            {
                if (!isSpawned || selectable == null || dock == null)
                {
                    return;
                }
                EnsureStatusItems();
                bool show = IsOn;
                bool any = AnyOperable(dock);
                inReachGuid = selectable.ToggleStatusItem(inReachItem, inReachGuid, show && any, this);
                noneGuid = selectable.ToggleStatusItem(noneInReachItem, noneGuid, show && !any, this);
                if (!show)
                {
                    // Sim1000ms, which keeps this one up to date, stops while the feature is off.
                    dryGuid = selectable.ToggleStatusItem(dockDryItem, dryGuid, false, this);
                }
            }

            /// <summary>
            /// RangeVisualizer.BlockingCb for this dock: with box reach, a cell is shown where the robot can stand
            /// (its path probe); otherwise the game's own floor-row rule.
            /// </summary>
            public bool DisplayBlocked(int cell)
            {
                if (!Grid.IsValidCell(cell))
                {
                    return true;
                }
                if (!BoxReach)
                {
                    return RemoteWorkerDockConfig.DockPathBlockingCB(cell);
                }
                RemoteWorkerSM worker = dock != null ? dock.RemoteWorker : null;
                if (worker != cachedWorker)
                {
                    cachedWorker = worker;
                    cachedNavigator = worker != null ? worker.GetComponent<Navigator>() : null;
                    cachedBoxGrid = cachedNavigator != null && IsBoxGrid(cachedNavigator.NavGridName);
                }
                if (cachedNavigator != null && cachedBoxGrid)
                {
                    return cachedNavigator.GetNavigationCost(cell) == -1;
                }
                return Grid.Solid[cell];
            }
        }
    }
}
