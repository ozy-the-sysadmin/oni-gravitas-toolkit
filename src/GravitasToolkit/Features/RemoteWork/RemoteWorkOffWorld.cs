using System;
using System.Collections.Generic;
using HarmonyLib;
using KSerialization;
using GravitasToolkit.Core;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Remote Controllers: home dock, follow-the-work, auto-link (same asteroid), and off-world control.
    ///
    /// Off-world: the game has no world check anywhere in remote work. RemoteChore lives on the controller's
    /// world (its GlobalChoreProvider) and reads the dock's target chores by reference; those are evaluated
    /// with the robot's ChoreConsumerState, and the robot stands on the targets' world, so linking a
    /// controller to a dock elsewhere works as it is. What this adds: the side screen lists docks of other
    /// discovered worlds (asteroids and rocket interiors), a precondition on RemoteChore that refuses to start
    /// an off-world job without databanks, and a running charge in databanks while an off-world job runs,
    /// growing with the starmap distance (hexes between the two worlds' current locations; a rocket interior
    /// uses its rocket's). A rocket landed on the controller's own asteroid counts as the same place.
    /// Follow-the-work and auto-link only ever pick docks on the controller's own world; an off-world dock is
    /// linked only by the player.
    ///
    /// The game saves a controller's link itself (RemoteWorkTerminal.dock), so a link to another world would outlive
    /// the option and the mod and keep working for free. It never reaches the save body: a save bracket empties it
    /// while the body is written and puts it back after; the controller's <see cref="TerminalLink"/> keeps it as the
    /// home dock and links it again on load while the feature is on. Off (in game or at start-up), a link to another
    /// world is dropped and the home dock kept for later. Links on the controller's own world are the game's, untouched.
    /// </summary>
    internal sealed partial class RemoteWork
    {
        private static LocString ControlsName = "Controls {0}";
        private static LocString ControlsTooltip = "This Remote Controller drives the Remote Worker of {0}, which has {1} in reach.";
        private static LocString HomeLine = "\nHome dock: {0}.";
        private static LocString FollowLine = "\nWhile nobody is at this controller and its dock has no work waiting, it switches to another dock on this asteroid that has work and no operator, and comes back to its home dock afterwards. Picking a dock below makes it the home dock; picking none keeps the controller unlinked. A controller whose home dock is on another asteroid stays linked to it.";
        private static LocString OffWorldLine = "\n\nThis dock is on {0}, {1} hex(es) away. Operating it costs {2} databank(s) per cycle of work, taken from this controller while the job runs. Control on the same asteroid is free.";
        private static LocString NoDatabanksName = "No Databanks for off-world control";
        private static LocString NoDatabanksTooltip = "The linked dock is on another asteroid or in a rocket, {0} hex(es) away. Off-world jobs cost {1} databank(s) per cycle of work and need at least one databank stored here to start; a job stops when they run out.\n\nDatabanks come from the Data Miner, the Orbital Data Collection Lab, telescopes and space points of interest. Duplicants deliver them on Research supply errands.";
        private static LocString OffWorldDisabledName = "Off-world control is switched off";
        private static LocString OffWorldDisabledTooltip = "The linked dock is on another asteroid or in a rocket, and off-world control is switched off in the Gravitas Toolkit options. Link a dock on this asteroid, or switch the option back on.";
        private static LocString PreconditionText = "No databanks for off-world control";
        /// <summary>Dock (world, distance, cost with the game's name for databanks).</summary>
        private static LocString SideScreenRowFormat = "{0} ({1}, {2} hex(es): {3} {4}/cycle)";
        private static LocString CardPlace = "{0}, distance {1}";
        private static LocString CardCost = "{0} databanks/cycle";
        private static LocString SideScreenRowTooltip = "A dock on {0}, {1} hex(es) away. Operating it costs {2} databank(s) per cycle of work, paid from this controller's storage. Double-click to look at it.";

        private const float VanillaDatabankCapacity = 10f;
        private const float VanillaDatabankRefill = 5f;
        private const float MaxDatabankCapacity = 60f;

        /// <summary>Databanks needed in storage to start an off-world job.</summary>
        private const float DatabanksToStart = 1f;

        private static bool offWorldBroken;

        private static StatusItem noDatabanksItem;
        private static StatusItem offWorldDisabledItem;

        /// <summary>Made on each use, so its description is read after a translation has loaded.</summary>

        private static Chore.Precondition OffWorldPrecondition => new Chore.Precondition
        {
            id = "GravitasToolkitRemoteOffWorldDatabanks",
            description = PreconditionText,
            fn = OffWorldPreconditionFn,
            canExecuteOnAnyThread = false,
        };

        internal static bool OffWorldOn => IsOn && !offWorldBroken && Opt.RemoteWorkOffWorld && DlcManager.FeatureClusterSpaceEnabled();

        private void InstallOffWorldPatches()
        {
            BracketSave(TerminalLink.LeaveOtherWorldLinksOutOfSave, TerminalLink.PutOtherWorldLinksBack);
            PatchPart(AccessTools.Constructor(typeof(RemoteChore), new[] { typeof(RemoteWorkTerminal) }),
                null, nameof(RemoteChoreCtor_Postfix), "RemoteChore(RemoteWorkTerminal)", ref offWorldBroken);
            PatchPart(AccessTools.Method(typeof(RemoteWorkTerminalSidescreen), nameof(RemoteWorkTerminalSidescreen.RefreshOptions)),
                null, nameof(SidescreenRefresh_Postfix), "RemoteWorkTerminalSidescreen.RefreshOptions", ref offWorldBroken);
        }

        /// <summary>Databanks per cycle of work for a distance in hexes.</summary>
        internal static float DatabanksPerCycle(int hexes)
        {
            float cost = Opt.RemoteWorkDatabankBase + Opt.RemoteWorkDatabankPerHex * hexes;
            int cap = Opt.RemoteWorkDatabankCap;
            return cap > 0 ? Mathf.Min(cost, cap) : cost;
        }

        /// <summary>
        /// True when <paramref name="a"/> and <paramref name="b"/> are on different places; then
        /// <paramref name="hexes"/> is the starmap distance between them now. A rocket interior is at its
        /// rocket's location, and one landed on the other object's asteroid is the same place.
        /// </summary>
        internal static bool IsOffWorld(GameObject a, GameObject b, out int hexes)
        {
            hexes = 0;
            int worldA = a.GetMyWorldId();
            int worldB = b.GetMyWorldId();
            if (worldA == worldB || !DlcManager.FeatureClusterSpaceEnabled() || ClusterManager.Instance == null)
            {
                return false;
            }
            WorldContainer containerA = ClusterManager.Instance.GetWorld(worldA);
            WorldContainer containerB = ClusterManager.Instance.GetWorld(worldB);
            if (containerA == null || containerB == null || containerA.ParentWorldId == containerB.ParentWorldId)
            {
                return false;
            }
            hexes = AxialUtil.GetDistance(a.GetMyWorldLocation(), b.GetMyWorldLocation());
            return true;
        }

        /// <summary>The controller's link goes to a dock on another world (rocket interiors included): a link the game cannot make.</summary>
        private static bool LinksOtherWorld(RemoteWorkTerminal terminal)
        {
            RemoteWorkerDock dock = terminal.CurrentDock;
            return dock != null && dock.GetMyWorldId() != terminal.GetMyWorldId();
        }

        private static string WorldName(int worldId)
        {
            WorldContainer world = ClusterManager.Instance != null ? ClusterManager.Instance.GetWorld(worldId) : null;
            return world != null ? world.GetProperName() : NoneName;
        }

        private static string FormatDatabanks(float perCycle)
        {
            return GameUtil.GetFormattedSimple(perCycle);
        }

        private static bool OffWorldPreconditionFn(ref Chore.Precondition.Context context, object data)
        {
            if (!IsOn)
            {
                return true;
            }
            RemoteWorkTerminal terminal = data as RemoteWorkTerminal;
            TerminalLink link = terminal != null ? terminal.GetComponent<TerminalLink>() : null;
            return link == null || link.CanStartJob;
        }

        private static void RemoteChoreCtor_Postfix(RemoteChore __instance, RemoteWorkTerminal terminal)
        {
            try
            {
                // RemoteWorkTerminalSM makes a new RemoteChore after each one (ToggleRecurringChore), so a change of the
                // option reaches the controller's next chore; the billing in TerminalLink covers the one in between.
                if (IsOn)
                {
                    __instance.AddPrecondition(OffWorldPrecondition, terminal);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RemoteWork.RemoteChoreCtor", e);
            }
        }

        /// <summary>The docks of other discovered worlds this controller may be linked to, grouped by world.</summary>
        internal static List<RemoteWorkerDock> OtherDocks(RemoteWorkTerminal terminal)
        {
            var docks = new List<RemoteWorkerDock>();
            if (!OffWorldOn)
            {
                return docks;
            }
            int myWorld = terminal.GetMyWorldId();
            foreach (int worldId in Components.RemoteWorkerDocks.GetWorldsIds())
            {
                WorldContainer world = worldId != myWorld ? ClusterManager.Instance.GetWorld(worldId) : null;
                if (world != null && world.IsDiscovered)
                {
                    docks.AddRange(Components.RemoteWorkerDocks.GetItems(worldId).FindAll(dock => dock != null));
                }
            }
            docks.Sort((x, y) =>
            {
                int byWorld = string.CompareOrdinal(WorldName(x.GetMyWorldId()), WorldName(y.GetMyWorldId()));
                return byWorld != 0 ? byWorld : string.CompareOrdinal(x.GetProperName(), y.GetProperName());
            });
            return docks;
        }

        /// <summary>For the PC interface's card: where a dock of another world is and what operating it costs, with the side screen's tooltip.</summary>
        internal static void Describe(RemoteWorkTerminal terminal, RemoteWorkerDock dock, out string place, out string cost, out string tip)
        {
            bool offWorld = IsOffWorld(terminal.gameObject, dock.gameObject, out int hexes);
            string world = WorldName(dock.GetMyWorldId()), databanks = FormatDatabanks(offWorld ? DatabanksPerCycle(hexes) : 0f);
            place = offWorld ? string.Format(CardPlace, world, hexes) : world;
            cost = offWorld ? string.Format(CardCost, databanks) : string.Empty;
            tip = string.Format(SideScreenRowTooltip, world, hexes, databanks);
        }

        /// <summary>Appends the docks of other worlds, grouped by world, after the game's rows for this world.</summary>
        private static void SidescreenRefresh_Postfix(RemoteWorkTerminalSidescreen __instance)
        {
            try
            {
                RemoteWorkTerminal terminal = __instance.targetTerminal;
                if (!OffWorldOn || terminal == null)
                {
                    return;
                }
                List<RemoteWorkerDock> docks = OtherDocks(terminal);
                if (docks.Count == 0)
                {
                    return;
                }
                int index = 1 + Components.RemoteWorkerDocks.GetItems(terminal.GetMyWorldId()).Count;
                // "Data Banks" in Spaced Out (the only place off-world control exists).
                string unit = STRINGS.UI.StripLinkFormatting(DatabankHelper.NAME_PLURAL);
                foreach (RemoteWorkerDock dock in docks)
                {
                    // A rocket landed on this asteroid is listed with the other worlds but is the same place: free.
                    bool offWorld = IsOffWorld(terminal.gameObject, dock.gameObject, out int hexes);
                    float cost = offWorld ? DatabanksPerCycle(hexes) : 0f;
                    int worldId = dock.GetMyWorldId();
                    string worldName = WorldName(worldId);
                    __instance.SetRow(index, string.Format(SideScreenRowFormat, STRINGS.UI.StripLinkFormatting(dock.GetProperName()),
                        worldName, hexes, FormatDatabanks(cost), unit), Def.GetUISprite(dock.gameObject)?.first, dock);
                    GameObject row = __instance.rowContainer.GetChild(index).gameObject;
                    ToolTip[] tooltips = row.GetComponentsInChildren<ToolTip>();
                    if (tooltips.Length > 0)
                    {
                        tooltips[0].SetSimpleTooltip(string.Format(SideScreenRowTooltip, worldName, hexes, FormatDatabanks(cost)));
                    }
                    MultiToggle toggle = row.GetComponent<MultiToggle>();
                    if (toggle != null)
                    {
                        Vector3 position = dock.transform.GetPosition();
                        toggle.onDoubleClick = () =>
                        {
                            CameraController.Instance.ActiveWorldStarWipe(worldId, position);
                            return true;
                        };
                    }
                    index++;
                }
                for (int i = index; i < __instance.rowContainer.childCount; i++)
                {
                    __instance.rowContainer.GetChild(i).gameObject.SetActive(false);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RemoteWork.SidescreenRefresh", e);
            }
        }

        private static void EnsureOffWorldStatusItems()
        {
            if (noDatabanksItem != null)
            {
                return;
            }
            noDatabanksItem = new StatusItem("GravitasToolkitRemoteNoDatabanks", NoDatabanksName, NoDatabanksTooltip, "",
                StatusItem.IconType.Exclamation, NotificationType.BadMinor, false, OverlayModes.None.ID);
            noDatabanksItem.resolveTooltipCallback = (str, data) =>
            {
                TerminalLink link = (TerminalLink)data;
                return string.Format(str, link.Hexes, FormatDatabanks(DatabanksPerCycle(link.Hexes)));
            };
            offWorldDisabledItem = new StatusItem("GravitasToolkitRemoteOffWorldDisabled", OffWorldDisabledName, OffWorldDisabledTooltip, "",
                StatusItem.IconType.Exclamation, NotificationType.BadMinor, false, OverlayModes.None.ID);
        }

        /// <summary>Ends the Remote Controller's running job, the way a Duplicant leaving it would.</summary>
        private static void EndJob(RemoteWorkTerminal terminal, string reason)
        {
            WorkerBase worker = terminal.worker;
            ChoreDriver driver = worker != null ? worker.GetComponent<ChoreDriver>() : null;
            Chore chore = driver != null ? driver.GetCurrentChore() : null;
            if (chore is RemoteChore)
            {
                chore.Cancel(reason);
            }
        }

        /// <summary>
        /// Remembers the dock the player picked for a Remote Controller (its home), moves the link between
        /// docks while the controller is unused, and bills off-world work. Saved with the controller (the home
        /// dock only).
        /// </summary>
        [SerializationConfig(MemberSerialization.OptIn)]
        internal sealed class TerminalLink : KMonoBehaviour, ISim1000ms
        {
            private static readonly List<TerminalLink> All = new List<TerminalLink>();

            /// <summary>Links taken out of the game's state while a save body is written.</summary>
            private static readonly List<KeyValuePair<RemoteWorkTerminal, Ref<RemoteWorkerDock>>> heldForSave =
                new List<KeyValuePair<RemoteWorkTerminal, Ref<RemoteWorkerDock>>>();

            [Serialize]
            private Ref<RemoteWorkerDock> home = new Ref<RemoteWorkerDock>();

            /// <summary>The player picked "nothing": leave this controller alone.</summary>
            [Serialize]
            private bool unlinkedByPlayer;

#pragma warning disable CS0649 // Filled in by the game when the component spawns.
            [MyCmpGet]
            private RemoteWorkTerminal terminal;

            [MyCmpGet]
            private KSelectable selectable;

            [MyCmpGet]
            private Operational operational;

            [MyCmpGet]
            private Storage storage;

            [MyCmpGet]
            private ManualDeliveryKG delivery;

            [MyCmpGet]
            private ElementConverter converter;
#pragma warning restore CS0649

            private Guid statusGuid;
            private Guid noDatabanksGuid;
            private Guid disabledGuid;

            /// <summary>Read by the RemoteChore precondition (main thread).</summary>
            public bool CanStartJob { get; private set; } = true;

            /// <summary>Distance to the linked dock when it is off-world, else 0.</summary>
            public int Hexes { get; private set; }

            private bool offWorld;

            public RemoteWorkTerminal Terminal => terminal;

            private RemoteWorkerDock Home => home?.Get();

            public static void ApplyAllNow()
            {
                All.RemoveAll(x => x == null || x.terminal == null);
                bool on = IsOn;
                foreach (TerminalLink link in All)
                {
                    try
                    {
                        // Restores the game's values first (power state, databank capacity), then stops ticking when off.
                        link.UpdateActive(link.terminal.worker != null);
                        link.UpdateOffWorld(0f);
                        if (!on)
                        {
                            link.ClearStatusItems();
                        }
                        SetScheduled(link, on);
                    }
                    catch (Exception e)
                    {
                        Log.WarnOnce("RemoteWork.TerminalLink.Apply", e);
                    }
                }
            }

            /// <summary>Called before another scene loads: the colony's controllers are gone, without OnCleanUp.</summary>
            public static void ForgetAll()
            {
                All.Clear();
                heldForSave.Clear();
            }

            /// <summary>
            /// Save bracket, before: empties the game's link field of controllers linked to another world. The field is
            /// set directly, not through CurrentDock, so a running job goes on.
            /// </summary>
            public static void LeaveOtherWorldLinksOutOfSave()
            {
                heldForSave.Clear();
                foreach (TerminalLink link in All)
                {
                    RemoteWorkTerminal terminal = link != null ? link.terminal : null;
                    if (terminal != null && LinksOtherWorld(terminal))
                    {
                        heldForSave.Add(new KeyValuePair<RemoteWorkTerminal, Ref<RemoteWorkerDock>>(terminal, terminal.dock));
                        terminal.dock = new Ref<RemoteWorkerDock>();
                    }
                }
            }

            /// <summary>Save bracket, after: puts back the links taken out.</summary>
            public static void PutOtherWorldLinksBack()
            {
                foreach (KeyValuePair<RemoteWorkTerminal, Ref<RemoteWorkerDock>> held in heldForSave)
                {
                    if (held.Key != null && held.Key.CurrentDock == null)
                    {
                        held.Key.dock = held.Value;
                    }
                }
                heldForSave.Clear();
            }

            protected override void OnSpawn()
            {
                base.OnSpawn();
                All.Add(this);
                if (converter != null)
                {
                    terminalConverters.Add(converter);
                }
                if (!IsOn)
                {
                    SetScheduled(this, false);
                    try
                    {
                        // A save from a version that wrote links to other worlds, loaded with the feature off: no free
                        // off-world work. Nobody works at a controller that is just loading, so the field is simply emptied.
                        if (terminal != null && LinksOtherWorld(terminal))
                        {
                            terminal.dock = new Ref<RemoteWorkerDock>();
                        }
                    }
                    catch (Exception e)
                    {
                        Log.WarnOnce("RemoteWork.TerminalLink.Spawn", e);
                    }
                }
            }

            private void ClearStatusItems()
            {
                if (selectable == null)
                {
                    return;
                }
                statusGuid = selectable.RemoveStatusItem(statusGuid);
                noDatabanksGuid = selectable.RemoveStatusItem(noDatabanksGuid);
                disabledGuid = selectable.RemoveStatusItem(disabledGuid);
            }

            protected override void OnCleanUp()
            {
                All.Remove(this);
                if (converter != null)
                {
                    terminalConverters.Remove(converter);
                }
                base.OnCleanUp();
            }

            public void SetHomeByPlayer(RemoteWorkerDock dock)
            {
                home = new Ref<RemoteWorkerDock>(dock);
                unlinkedByPlayer = dock == null;
            }

            /// <summary>Active (drawing its 120 W) while a Duplicant works at it.</summary>
            public void UpdateActive(bool working)
            {
                if (operational != null)
                {
                    operational.SetActive(RealPower && working && operational.IsOperational);
                }
            }

            public void Sim1000ms(float dt)
            {
                try
                {
                    if (terminal == null)
                    {
                        return;
                    }
                    if (IsOn)
                    {
                        Think();
                    }
                    UpdateActive(terminal.worker != null);
                    UpdateOffWorld(dt);
                    CheckDockStillWorking();
                    if (selectable != null)
                    {
                        EnsureStatusItems();
                        bool linked = IsOn && terminal.CurrentDock != null;
                        statusGuid = selectable.ToggleStatusItem(controlsItem, statusGuid, linked, this);
                        bool disabled = IsOn && offWorld && !OffWorldOn;
                        disabledGuid = selectable.ToggleStatusItem(offWorldDisabledItem, disabledGuid, disabled, this);
                        bool noDatabanks = OffWorldOn && offWorld && DatabanksPerCycle(Hexes) > 0f
                            && storage != null && storage.GetAmountAvailable(DatabankHelper.TAG) < DatabanksToStart;
                        noDatabanksGuid = selectable.ToggleStatusItem(noDatabanksItem, noDatabanksGuid, noDatabanks, this);
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("RemoteWork.TerminalLink", e);
                }
            }

            /// <summary>A job runs: a Duplicant works here and the linked dock's robot is under its control.</summary>
            private bool JobRunning(RemoteWorkerDock dock)
            {
                return dock != null && terminal.worker != null && dock.terminal == terminal
                    && dock.RemoteWorker != null && dock.RemoteWorker.ActivelyControlled;
            }

            /// <summary>With real power, a dock that loses power (or any requirement) mid-job ends the job cleanly.</summary>
            private void CheckDockStillWorking()
            {
                RemoteWorkerDock dock = terminal.CurrentDock;
                if (RealPower && JobRunning(dock) && !dock.IsOperational)
                {
                    EndJob(terminal, "Remote Worker Dock stopped");
                }
            }

            private void UpdateOffWorld(float dt)
            {
                RemoteWorkerDock dock = terminal.CurrentDock;
                offWorld = false;
                Hexes = 0;
                if (IsOn && dock != null && IsOffWorld(gameObject, dock.gameObject, out int hexes))
                {
                    offWorld = true;
                    Hexes = hexes;
                }
                if (!IsOn && LinksOtherWorld(terminal))
                {
                    // Turned off in game: a link to another asteroid is something only this option allows, so it
                    // is dropped rather than left as free off-world work.
                    if (JobRunning(dock))
                    {
                        EndJob(terminal, "Remote work switched off");
                    }
                    Relink(terminal, null);
                }
                if (!offWorld || !IsOn)
                {
                    CanStartJob = true;
                    SetDatabankCapacity(VanillaDatabankCapacity, VanillaDatabankRefill);
                    return;
                }
                if (!OffWorldOn)
                {
                    // The option was turned off while linked off-world: no free off-world work.
                    CanStartJob = false;
                    if (JobRunning(dock))
                    {
                        EndJob(terminal, "Off-world control switched off");
                    }
                    SetDatabankCapacity(VanillaDatabankCapacity, VanillaDatabankRefill);
                    return;
                }
                float perCycle = DatabanksPerCycle(Hexes);
                float capacity = Mathf.Clamp(Mathf.Ceil(perCycle), VanillaDatabankCapacity, MaxDatabankCapacity);
                SetDatabankCapacity(capacity, capacity / 2f);
                if (perCycle <= 0f || storage == null)
                {
                    CanStartJob = true;
                    return;
                }
                if (dt > 0f && JobRunning(dock))
                {
                    float need = perCycle / SecondsPerCycle * dt;
                    float have = storage.GetAmountAvailable(DatabankHelper.TAG);
                    if (have >= need)
                    {
                        storage.ConsumeIgnoringDisease(DatabankHelper.TAG, need);
                    }
                    else
                    {
                        if (have > 0f)
                        {
                            storage.ConsumeIgnoringDisease(DatabankHelper.TAG, have);
                        }
                        EndJob(terminal, NoDatabanksName);
                    }
                }
                CanStartJob = storage.GetAmountAvailable(DatabankHelper.TAG) >= DatabanksToStart;
            }

            private void SetDatabankCapacity(float capacity, float refill)
            {
                if (delivery != null && delivery.capacity != capacity)
                {
                    delivery.capacity = capacity;
                    delivery.refillMass = refill;
                }
            }

            private void Think()
            {
                if (terminal.worker != null || unlinkedByPlayer)
                {
                    return;
                }
                RemoteWorkerDock current = terminal.CurrentDock;
                // A job was handed to the dock's robot (RemoteChore.PrepareChore claims the dock): never switch then.
                if (current != null && current.terminal == terminal)
                {
                    return;
                }
                RemoteWorkerDock homeDock = Home;
                if (homeDock == null && current != null)
                {
                    // Older saves, or the home dock was deconstructed: adopt the current link.
                    home = new Ref<RemoteWorkerDock>(current);
                    homeDock = current;
                }
                int myWorld = this.GetMyWorldId();
                if (current == null && homeDock != null && homeDock.GetMyWorldId() != myWorld)
                {
                    // A link to another world is never saved by the game's own field (see the save bracket): link it again.
                    Relink(terminal, homeDock);
                    return;
                }
                if (current == null && homeDock == null)
                {
                    if (AutoLink)
                    {
                        RemoteWorkerDock nearest = Nearest(false);
                        if (nearest != null)
                        {
                            home = new Ref<RemoteWorkerDock>(nearest);
                            Relink(terminal, nearest);
                        }
                    }
                    return;
                }
                // Only among docks on this asteroid, and only while the home dock is here too: a controller the player
                // linked to a dock elsewhere stays with it.
                if (!FollowWork || (homeDock != null && homeDock.GetMyWorldId() != myWorld)
                    || (current != null && current.GetMyWorldId() != myWorld))
                {
                    return;
                }
                // Home first, so that a chore elsewhere that no operator can take (missing skill) cannot keep the controller away.
                if (homeDock != null && homeDock != current && Usable(homeDock, terminal) && Affordable(homeDock) && HasWork(homeDock))
                {
                    Relink(terminal, homeDock);
                    return;
                }
                if (current != null && Usable(current, terminal) && Affordable(current) && HasWork(current))
                {
                    return;
                }
                RemoteWorkerDock other = Nearest(true);
                if (other != null && other != current)
                {
                    Relink(terminal, other);
                    return;
                }
                if (other == null && homeDock != null && current != homeDock)
                {
                    Relink(terminal, homeDock);
                }
            }

            /// <summary>
            /// The nearest dock on this world. With <paramref name="withWork"/>, only docks this controller
            /// could use now that have work waiting. Docks no other controller is linked to come first.
            /// </summary>
            private RemoteWorkerDock Nearest(bool withWork)
            {
                int worldId = this.GetMyWorldId();
                Vector3 here = transform.GetPosition();
                RemoteWorkerDock best = null;
                bool bestFree = false;
                float bestDistance = float.MaxValue;
                foreach (RemoteWorkerDock dock in Components.RemoteWorkerDocks.GetItems(worldId))
                {
                    if (dock == null || (withWork && !(Usable(dock, terminal) && HasWork(dock))))
                    {
                        continue;
                    }
                    bool free = !LinkedByOther(dock);
                    float distance = (dock.transform.GetPosition() - here).sqrMagnitude;
                    if ((free && !bestFree) || (free == bestFree && distance < bestDistance))
                    {
                        best = dock;
                        bestFree = free;
                        bestDistance = distance;
                    }
                }
                return best;
            }

            /// <summary>An off-world dock can be worked from here now (option on, databanks in storage); a local dock always.</summary>
            private bool Affordable(RemoteWorkerDock dock)
            {
                if (!IsOffWorld(gameObject, dock.gameObject, out int hexes))
                {
                    return true;
                }
                if (!OffWorldOn)
                {
                    return false;
                }
                return DatabanksPerCycle(hexes) <= 0f
                    || (storage != null && storage.GetAmountAvailable(DatabankHelper.TAG) >= DatabanksToStart);
            }

            private bool LinkedByOther(RemoteWorkerDock dock)
            {
                foreach (TerminalLink other in All)
                {
                    if (other != this && other.terminal != null && other.terminal.CurrentDock == dock)
                    {
                        return true;
                    }
                }
                return false;
            }

            public string Tooltip(string format)
            {
                RemoteWorkerDock dock = terminal.CurrentDock;
                if (dock == null)
                {
                    return string.Empty;
                }
                string result = string.Format(format, dock.GetProperName(), Summary(dock));
                if (offWorld && OffWorldOn)
                {
                    result += string.Format(OffWorldLine, WorldName(dock.GetMyWorldId()), Hexes, FormatDatabanks(DatabanksPerCycle(Hexes)));
                }
                if (FollowWork && !unlinkedByPlayer)
                {
                    RemoteWorkerDock homeDock = Home;
                    result += string.Format(HomeLine, homeDock != null ? homeDock.GetProperName() : NoneName) + FollowLine;
                }
                return result;
            }
        }
    }
}
