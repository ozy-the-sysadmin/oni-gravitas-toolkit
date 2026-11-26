using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Reach as a box around the dock, with ladders.
    ///
    /// The robot is shaped like a Duplicant and carries the Duplicant locomotion animations
    /// (anim_loco_new_kanim), but walks on "WalkerBabyNavGrid" (flat floor). The game's own "RobotNavGrid"
    /// (used by Rovers) is the Duplicant grid whose validators allow only Floor and Ladder cells: 1x2 bounds,
    /// Duplicant transitions plus a 2-tile step up/down. Its transitions ask for the animations
    /// "&lt;start&gt;_&lt;end&gt;_&lt;dx&gt;_&lt;dy&gt;" (+ "_pre"/"_loop"; a mirrored move keeps the name of the unmirrored one and
    /// is flipped by Facing) and the idles "idle_default" / "ladder_idle".
    ///
    /// Once per game process, when the first Remote Worker is created, every floor/ladder transition is checked
    /// against the robot's own animation files. A missing animation is replaced by the nearest one the robot has
    /// (U60: "climb_up_2_1" becomes "floor_floor_2_1", the animation Duplicants use for the same step); a move is
    /// dropped only when nothing fits, and a missing "_pre" is skipped. The kept set must then be closed: both
    /// idles exist, the robot can climb up and down, get onto a ladder from the floor beside, below and above it,
    /// and get off it onto the floor it stands on and at the top. A non-looping move ends only when its animation
    /// ends (TransitionDriver waits for AnimQueueComplete), so a move without an animation would hold the robot
    /// in place for good; a looping move ends by position. If the set is closed the robot gets RobotNavGrid itself
    /// (nothing changed) or a grid of its own made from the kept set; otherwise it keeps the flat-floor grid, the
    /// reach stays the dock's row, the dock says so, and the log says why. The grid is chosen when a robot is
    /// created or loaded, so turning the option on or off takes effect for existing robots after a colony reload.
    ///
    /// A climbing robot also gets <see cref="ClimbWatchdog"/>: a non-looping move still running after a few
    /// seconds is ended (the robot is put where the move ends) and logged, so a robot can never freeze on a ladder.
    ///
    /// The robot has no Health, so the game treats it like a dropped item for falling: its Pickupable adds gravity
    /// whenever the cell under its feet is not solid, which on a ladder pulled it down the shaft every frame (batch 14).
    /// A climbing robot has that faller turned off and falls only when nothing holds it after its grid changes
    /// (<see cref="CheckClimberSupport"/>).
    /// </summary>
    internal sealed partial class RemoteWork
    {
        private const string BoxGridName = "RobotNavGrid";

        /// <summary>RobotNavGrid's floor/ladder transitions as the Remote Worker can play them. Never saved.</summary>
        private const string RestrictedGridName = "GravitasToolkitRemoteWorkerNavGrid";

        private const string FloorIdle = "idle_default";
        private const string LadderIdle = "ladder_idle";

        /// <summary>
        /// Holds working_pre / working_loop / working_pst (and nothing else), which plain workables (harvesting) play on the
        /// worker: the Duplicant's plant-tending animation. Not anim_construction_default_kanim: the robot has that file
        /// already and it holds no working_* animation (seen in game, batch 13).
        /// </summary>
        private const string WorkAnimFile = "anim_interacts_planttender_kanim";

        private static bool reachBroken;

        /// <summary>
        /// Batches 10-11 saw a climbing robot fall down the shaft and then shuttle between the bottom ladder cell and the
        /// one above it. Cause (batch 14): the robot has no Health, so its Pickupable keeps the item "faller", which adds
        /// gravity whenever the cell under its feet is not solid - every ladder cell. Climbing robots now lose that faller
        /// and fall only when nothing holds them (<see cref="CheckClimberSupport"/>).
        /// </summary>
        private static readonly bool ClimbingEnabled = true;

        /// <summary>Remote Workers on a climbing grid, checked for support when their grid changes.</summary>
        private static readonly List<Navigator> climbers = new List<Navigator>();

        /// <summary>The grid whose updates <see cref="OnClimbGridUpdated"/> listens to (a new one each colony).</summary>
        private static NavGrid hookedGrid;

        private static readonly Action<Transform> OnClimberLandedAction = OnClimberLanded;
        private static int fallReports;

        /// <summary>-1 not checked yet, 0 no climbing, 1 RobotNavGrid as it is, 2 the robot's own grid (<see cref="plannedTransitions"/>).</summary>
        private static int boxNavState = -1;

        /// <summary>The checked floor/ladder transitions, with animations replaced where needed (state 2).</summary>
        private static NavGrid.Transition[] plannedTransitions;

        private static bool IsBoxGrid(string name)
        {
            return name == BoxGridName || name == RestrictedGridName;
        }

        internal static int Height => Mathf.Clamp(Opt.RemoteWorkHeight, 1, MaxHeight);

        /// <summary>Box reach is wanted and the robot's animations allow it.</summary>
        internal static bool BoxReach => IsOn && !reachBroken && Opt.RemoteWorkBoxReach && BoxNavUsable();

        /// <summary>Climbing is wanted but this game version does not allow it (the check has run and failed).</summary>
        internal static bool ClimbingUnavailable => IsOn && Opt.RemoteWorkBoxReach && (reachBroken || boxNavState == 0);

        private void InstallReachPatches()
        {
            TryPatch(AccessTools.Method(typeof(Navigator), nameof(Navigator.OnPrefabInit)),
                nameof(NavigatorPrefabInit_Prefix), null, "Navigator.OnPrefabInit", ref reachBroken);
        }

        internal static bool InReach(RemoteWorkerDock dock, IRemoteDockWorkTarget provider)
        {
            IApproachable approachable = provider.Approachable;
            if (approachable == null)
            {
                return false;
            }
            Grid.CellToXY(Grid.PosToCell(dock), out int x, out int y);
            Grid.CellToXY(approachable.GetCell(), out int x2, out int y2);
            if (Math.Abs(x - x2) > Range)
            {
                return false;
            }
            if (BoxReach)
            {
                return Math.Abs(y - y2) <= Height;
            }
            if (y == y2)
            {
                return true;
            }
            // A crop stands one cell above its planter and a wall switch hangs above the floor: on the row rule such a
            // target counts when a cell it is worked from is on the dock's floor (CanReach decides the rest).
            return provider is WorkTarget && WorkedFromRow(approachable, y);
        }

        private static bool WorkedFromRow(IApproachable approachable, int row)
        {
            int cell = approachable.GetCell();
            IReadOnlyList<CellOffset> offsets = approachable.GetOffsets();
            if (offsets == null)
            {
                return false;
            }
            for (int i = 0; i < offsets.Count; i++)
            {
                int c = Grid.OffsetCell(cell, offsets[i]);
                if (Grid.IsValidCell(c) && Grid.CellRow(c) == row)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Picks the robot's nav grid just before the Navigator builds its path grid from it.</summary>
        private static void NavigatorPrefabInit_Prefix(Navigator __instance)
        {
            try
            {
                if (!IsOn || reachBroken || !Opt.RemoteWorkBoxReach || __instance.GetComponent<RemoteWorkerSM>() == null)
                {
                    return;
                }
                if (BoxNavUsable())
                {
                    string grid = boxNavState == 1 ? BoxGridName : EnsureRestrictedGrid();
                    if (grid != null)
                    {
                        __instance.NavGridName = grid;
                        __instance.maxProbeRadiusY = Math.Max(__instance.maxProbeRadiusY, MaxHeight + 2);
                        // The item faller would pull the robot off every ladder (nothing solid under its feet there);
                        // Duplicants and Rovers have Health, which turns it off for them. Set before Pickupable.OnSpawn.
                        Pickupable pickupable = __instance.GetComponent<Pickupable>();
                        if (pickupable != null)
                        {
                            pickupable.handleFallerComponents = false;
                        }
                        HookGrid(FindNavGrid(grid));
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RemoteWork.NavigatorPrefabInit", e);
            }
        }

        /// <summary>True when the robot can climb: the check passed with RobotNavGrid as it is (1) or with its own grid (2).</summary>
        private static bool BoxNavUsable()
        {
            if (boxNavState >= 0)
            {
                return boxNavState >= 1;
            }
            if (Pathfinding.Instance == null)
            {
                return false;
            }
            try
            {
                boxNavState = PlanClimbing();
            }
            catch (Exception e)
            {
                boxNavState = 0;
                Log.WarnOnce("RemoteWork.BoxNavUsable", e);
            }
            return boxNavState >= 1;
        }

        private static NavGrid FindNavGrid(string id)
        {
            // Pathfinding.GetNavGrid logs an error (the game's crash screen) for an unknown id.
            foreach (NavGrid candidate in Pathfinding.Instance.NavGrids)
            {
                if (candidate != null && candidate.id == id)
                {
                    return candidate;
                }
            }
            return null;
        }

        /// <summary>Checks RobotNavGrid's floor/ladder moves against the robot's animations; returns the new <see cref="boxNavState"/>.</summary>
        private static int PlanClimbing()
        {
            NavGrid grid = FindNavGrid(BoxGridName);
            GameObject prefab = Assets.TryGetPrefab(RemoteWorkerConfig.ID);
            KBatchedAnimController controller = prefab != null ? prefab.GetComponent<KBatchedAnimController>() : null;
            if (grid == null || controller == null || controller.AnimFiles == null)
            {
                Log.Warn("RemoteWork: no " + BoxGridName + " or no Remote Worker animations; the Remote Worker keeps to its floor.");
                return 0;
            }
            KAnimFile[] files = controller.AnimFiles;
            var known = new Dictionary<string, bool>();
            Func<string, bool> has = name =>
            {
                if (!known.TryGetValue(name, out bool found))
                {
                    found = HasAnim(files, name);
                    known[name] = found;
                }
                return found;
            };
            if (!has(FloorIdle) || !has(LadderIdle))
            {
                Log.Warn("RemoteWork: the Remote Worker lacks the floor or ladder idle animation (" + FloorIdle + ", " + LadderIdle
                    + "); it keeps to its floor and its reach stays the dock's row.");
                return 0;
            }

            var kept = new List<NavGrid.Transition>();
            // By nav type pair: kept as they are, kept with another animation, dropped.
            var counts = new SortedDictionary<string, int[]>(StringComparer.Ordinal);
            var replaced = new SortedDictionary<string, string>(StringComparer.Ordinal);
            var dropped = new SortedSet<string>(StringComparer.Ordinal);
            var noPre = new SortedSet<string>(StringComparer.Ordinal);
            bool changed = false;
            foreach (NavGrid.Transition original in grid.transitions)
            {
                if (!IsWalkNav(original.start) || !IsWalkNav(original.end))
                {
                    continue;
                }
                NavGrid.Transition transition = original;
                string pair = transition.start + "->" + transition.end;
                if (!counts.TryGetValue(pair, out int[] count))
                {
                    count = new int[3];
                    counts[pair] = count;
                }
                if (!string.IsNullOrEmpty(transition.preAnim) && !has(transition.preAnim))
                {
                    // TransitionDriver plays the loop alone when there is no pre animation.
                    noPre.Add(transition.preAnim);
                    transition.preAnim = "";
                    changed = true;
                }
                if (has(transition.anim))
                {
                    count[0]++;
                    kept.Add(transition);
                    continue;
                }
                changed = true;
                string substitute = FindSubstitute(transition, has);
                if (substitute == null)
                {
                    count[2]++;
                    dropped.Add(transition.anim + " (" + pair + " " + transition.x + "," + transition.y + ")");
                    continue;
                }
                count[1]++;
                replaced[transition.anim] = substitute;
                transition.anim = substitute;
                kept.Add(transition);
            }

            string fault = ClosureFault(kept);
            var line = new StringBuilder("RemoteWork: Remote Worker floor/ladder moves:");
            foreach (KeyValuePair<string, int[]> entry in counts)
            {
                line.Append(' ').Append(entry.Key).Append(" kept ").Append(entry.Value[0])
                    .Append(", replaced ").Append(entry.Value[1]).Append(", dropped ").Append(entry.Value[2]).Append(';');
            }
            line.Append(" animations replaced: ");
            if (replaced.Count == 0)
            {
                line.Append("none");
            }
            foreach (KeyValuePair<string, string> entry in replaced)
            {
                line.Append(entry.Key).Append(" -> ").Append(entry.Value).Append(' ');
            }
            line.Append("; without pre animation: ").Append(noPre.Count == 0 ? "none" : string.Join(", ", new List<string>(noPre).ToArray()));
            line.Append("; dropped: ").Append(dropped.Count == 0 ? "none" : string.Join(", ", new List<string>(dropped).ToArray()));
            line.Append("; closure: ").Append(fault ?? "ok");
            Log.Info(line.ToString());

            if (fault != null)
            {
                Log.Warn("RemoteWork: the Remote Worker cannot climb safely in this game version (" + fault
                    + "); it keeps to its floor and its reach stays the dock's row.");
                return 0;
            }
            if (!ClimbingEnabled)
            {
                Log.Info("RemoteWork: ladder climbing is turned off in this build (the robot did not get off ladders in game); the Remote Worker keeps to its floor.");
                return 0;
            }
            if (!changed)
            {
                Log.Info("RemoteWork: the Remote Worker has every floor and ladder animation; it uses " + BoxGridName + ".");
                return 1;
            }
            plannedTransitions = kept.ToArray();
            Log.Info("RemoteWork: the Remote Worker climbs with its own grid " + RestrictedGridName + " (" + kept.Count + " moves).");
            return 2;
        }

        private static bool IsWalkNav(NavType type)
        {
            return type == NavType.Floor || type == NavType.Ladder;
        }

        /// <summary>
        /// The nearest animation the robot has for a move whose own animation is missing: the game's default name for
        /// that move (what Duplicants play), a shorter step of the same kind, the same kind in place, and last the idle
        /// of the nav type the move ends in (played once, it still ends the move). Null if none exists.
        /// </summary>
        private static string FindSubstitute(NavGrid.Transition transition, Func<string, bool> has)
        {
            // A mirrored move keeps the unmirrored move's animation name: names use the step's absolute x.
            string kind = transition.start.ToString().ToLowerInvariant() + "_" + transition.end.ToString().ToLowerInvariant();
            int ax = Math.Abs(transition.x);
            int y = transition.y;
            var candidates = new List<string>();
            string plain = kind + "_" + ax + "_" + y;
            if (transition.isLooping)
            {
                candidates.Add(plain + "_loop");
            }
            candidates.Add(plain);
            for (int step = ax - 1; step >= 0; step--)
            {
                candidates.Add(kind + "_" + step + "_" + y);
            }
            if (y != 0)
            {
                candidates.Add(kind + "_" + ax + "_" + Math.Sign(y));
                candidates.Add(kind + "_0_" + Math.Sign(y));
            }
            candidates.Add(kind + "_0_0");
            candidates.Add(transition.end == NavType.Ladder ? LadderIdle : FloorIdle);
            foreach (string candidate in candidates)
            {
                if (candidate != transition.anim && has(candidate))
                {
                    return candidate;
                }
            }
            return null;
        }

        /// <summary>
        /// Null when the kept moves let the robot use ladders without being trapped: walk both ways, climb up and down,
        /// get onto a ladder from the floor it stands on and from the floor above, and get off a ladder onto the floor
        /// it stands on (the bottom, or a floor the shaft passes) and at the top. Otherwise what is missing.
        /// </summary>
        private static string ClosureFault(List<NavGrid.Transition> kept)
        {
            bool Has(NavType start, NavType end, int x, int y)
            {
                foreach (NavGrid.Transition transition in kept)
                {
                    if (transition.start == start && transition.end == end && transition.x == x && transition.y == y)
                    {
                        return true;
                    }
                }
                return false;
            }
            if (!Has(NavType.Floor, NavType.Floor, 1, 0) || !Has(NavType.Floor, NavType.Floor, -1, 0))
            {
                return "no walk";
            }
            if (!Has(NavType.Ladder, NavType.Ladder, 0, 1) || !Has(NavType.Ladder, NavType.Ladder, 0, -1))
            {
                return "no climb up or down";
            }
            if (!Has(NavType.Floor, NavType.Ladder, 0, 0) && !Has(NavType.Floor, NavType.Ladder, 0, 1))
            {
                return "no way onto a ladder from beside or below";
            }
            if (!Has(NavType.Floor, NavType.Ladder, 0, -1))
            {
                return "no way down onto a ladder from the floor above";
            }
            if (!Has(NavType.Ladder, NavType.Floor, 0, 0))
            {
                return "no way off a ladder onto the floor it stands on";
            }
            if (!Has(NavType.Ladder, NavType.Floor, 0, 1))
            {
                return "no way off the top of a ladder";
            }
            return null;
        }

        /// <summary>
        /// The robot's own grid for the current colony, made on first use from <see cref="plannedTransitions"/>, sharing
        /// RobotNavGrid's validators (each grid adds its own dirty-cell callback to a validator's onDirty, so a shared
        /// validator keeps both grids up to date; NavGrid.Clear is never called by the game). Null if it cannot be made;
        /// the robot then keeps its flat-floor grid for good (logged once).
        /// </summary>
        private static string EnsureRestrictedGrid()
        {
            try
            {
                if (FindNavGrid(RestrictedGridName) != null)
                {
                    return RestrictedGridName;
                }
                NavGrid robot = FindNavGrid(BoxGridName);
                if (robot == null || plannedTransitions == null)
                {
                    throw new InvalidOperationException("no " + BoxGridName + " in this colony");
                }
                // The constructor numbers the transitions in the array it is given: give it a copy.
                var transitions = (NavGrid.Transition[])plannedTransitions.Clone();
                // maxLinksPerCell holds the game's value + 1 (NavGrid adds it).
                var grid = new NavGrid(RestrictedGridName, transitions, robot.navTypeData, robot.boundingOffsets,
                    robot.Validators, robot.updateRangeX, robot.updateRangeY, robot.maxLinksPerCell - 1);
                grid.updateEveryFrame = robot.updateEveryFrame;
                Pathfinding.Instance.AddNavGrid(grid);
                return RestrictedGridName;
            }
            catch (Exception e)
            {
                boxNavState = 0;
                Log.Warn("RemoteWork: the Remote Worker's climbing grid could not be made (" + e.Message
                    + "); it keeps to its floor and its reach stays the dock's row.");
                return null;
            }
        }

        /// <summary>Gives a climbing Remote Worker the watchdog (called when the robot spawns).</summary>
        internal static void AttachClimbWatchdog(GameObject robot)
        {
            try
            {
                Navigator navigator = robot != null ? robot.GetComponent<Navigator>() : null;
                if (navigator == null || navigator.transitionDriver == null || !IsBoxGrid(navigator.NavGridName))
                {
                    return;
                }
                if (!climbers.Contains(navigator))
                {
                    climbers.Add(navigator);
                }
                foreach (TransitionDriver.OverrideLayer layer in navigator.transitionDriver.overrideLayers)
                {
                    if (layer is ClimbWatchdog)
                    {
                        return;
                    }
                }
                navigator.transitionDriver.overrideLayers.Add(new ClimbWatchdog(navigator));
            }
            catch (Exception e)
            {
                Log.WarnOnce("RemoteWork.ClimbWatchdog", e);
            }
        }

        /// <summary>Called when a robot is cleaned up.</summary>
        internal static void ForgetClimber(GameObject robot)
        {
            Navigator navigator = robot != null ? robot.GetComponent<Navigator>() : null;
            if (navigator != null)
            {
                climbers.Remove(navigator);
            }
        }

        /// <summary>Called before another scene loads: the colony's robots and grids are gone.</summary>
        private static void ForgetClimbers()
        {
            climbers.Clear();
            hookedGrid = null;
        }

        private static void HookGrid(NavGrid grid)
        {
            if (grid == null || grid == hookedGrid)
            {
                return;
            }
            grid.OnNavGridUpdateComplete = (Action<List<int>>)Delegate.Combine(grid.OnNavGridUpdateComplete,
                new Action<List<int>>(OnClimbGridUpdated));
            hookedGrid = grid;
        }

        /// <summary>
        /// The climbing grid changed (a ladder or tile built or removed, a tile dug): a robot that nothing holds any more
        /// falls. Runs once per grid update, and only looks at the few climbing robots when some cell changed.
        /// </summary>
        private static void OnClimbGridUpdated(List<int> dirtyCells)
        {
            if (dirtyCells == null || dirtyCells.Count == 0 || climbers.Count == 0)
            {
                return;
            }
            try
            {
                for (int i = climbers.Count - 1; i >= 0; i--)
                {
                    Navigator navigator = climbers[i];
                    if (navigator == null)
                    {
                        climbers.RemoveAt(i);
                        continue;
                    }
                    CheckClimberSupport(navigator);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RemoteWork.ClimberSupport", e);
            }
        }

        /// <summary>
        /// In place of the item faller: a climbing robot with neither a ladder at its feet nor a floor (solid, fake floor,
        /// or a ladder or pole top) under them stops its move and falls; on landing it stands on the floor
        /// (<see cref="OnClimberLanded"/>), and its errand or the way home is planned again from there.
        /// </summary>
        private static void CheckClimberSupport(Navigator navigator)
        {
            GameObject robot = navigator.gameObject;
            if (!navigator.isSpawned || GameComps.Gravities.Has(robot))
            {
                return;
            }
            int cell = Grid.PosToCell(navigator);
            if (!Grid.IsValidCell(cell))
            {
                return;
            }
            bool onLadder = Grid.HasLadder[cell];
            bool onFloor = StandsOnFloor(cell);
            if (onLadder || onFloor)
            {
                // Held, but maybe not by what it was using (its ladder cell gone above a ladder top, or its floor gone with
                // a ladder left): it stops and takes the nav type that holds it, so that a path can start from here.
                NavType holds = navigator.CurrentNavType == NavType.Ladder && !onLadder ? NavType.Floor
                    : navigator.CurrentNavType == NavType.Floor && !onFloor ? NavType.Ladder
                    : navigator.CurrentNavType;
                if (holds != navigator.CurrentNavType)
                {
                    navigator.Stop();
                    robot.transform.SetPosition(Grid.CellToPosCBC(cell, navigator.sceneLayer));
                    navigator.SetCurrentNavType(holds);
                }
                return;
            }
            if (fallReports < 8)
            {
                fallReports++;
                Log.Info("RemoteWork: Remote Worker climbing: nothing holds the robot at cell " + cell + " (nav type "
                    + navigator.CurrentNavType + "); it falls.");
            }
            navigator.Stop();
            GameComps.Gravities.Add(robot, Vector2.zero, OnClimberLandedAction);
        }

        /// <summary>Something under the robot's feet it can stand on (as the item faller judges it, plus ladder and pole tops).</summary>
        private static bool StandsOnFloor(int cell)
        {
            if (Grid.Solid[cell])
            {
                return true;
            }
            int below = Grid.CellBelow(cell);
            return !Grid.IsValidCell(below) || Grid.Solid[below] || Grid.FakeFloor[below]
                || (Grid.NavValidatorMasks[below] & (Grid.NavValidatorFlags.Ladder | Grid.NavValidatorFlags.Pole)) != 0;
        }

        private static void OnClimberLanded(Transform transform)
        {
            try
            {
                GameObject robot = transform.gameObject;
                GameComps.Gravities.Remove(robot);
                Navigator navigator = robot.GetComponent<Navigator>();
                if (navigator == null)
                {
                    return;
                }
                int cell = Grid.PosToCell(robot);
                if (navigator.CurrentNavType != NavType.Floor && !Grid.HasLadder[cell])
                {
                    navigator.SetCurrentNavType(NavType.Floor);
                }
                // The reach probe runs every 4 s; refresh it now so that the robot does not count itself lost meanwhile.
                navigator.cachedCell = cell;
                navigator.UpdateProbe(true);
            }
            catch (Exception e)
            {
                Log.WarnOnce("RemoteWork.ClimberLanded", e);
            }
        }

        /// <summary>
        /// On a climbing Remote Worker's transition driver. A non-looping move ends when its animation ends; one still
        /// running after <see cref="LimitSeconds"/> of game time (the robot's moves take about a second) is ended by
        /// the driver on its next update, which puts the robot where the move ends and goes on with the path. Each
        /// such move, and each failed path while on a ladder, is logged a few times per session for the in-game test.
        /// </summary>
        private sealed class ClimbWatchdog : TransitionDriver.OverrideLayer
        {
            private const float LimitSeconds = 4f;
            private const int MaxReports = 8;
            private static int reports;

            private readonly Navigator navigator;
            private float startedAt = -1f;

            public ClimbWatchdog(Navigator navigator)
                : base(navigator)
            {
                this.navigator = navigator;
                navigator.Subscribe((int)GameHashes.NavigationFailed, OnNavigationFailed);
            }

            public override void BeginTransition(Navigator navigator, Navigator.ActiveTransition transition)
            {
                startedAt = transition.isLooping || GameClock.Instance == null ? -1f : GameClock.Instance.GetTime();
            }

            public override void UpdateTransition(Navigator navigator, Navigator.ActiveTransition transition)
            {
                if (startedAt < 0f || transition.isLooping || GameClock.Instance == null
                    || GameClock.Instance.GetTime() - startedAt < LimitSeconds)
                {
                    return;
                }
                try
                {
                    startedAt = -1f;
                    // Read by UpdateTransition right after the layers: the move ends this tick.
                    navigator.transitionDriver.isComplete = true;
                    Report("a move did not end by itself and was ended: " + transition.start + "->" + transition.end
                        + " " + transition.x + "," + transition.y + " anim " + transition.anim + " at cell " + Grid.PosToCell(navigator));
                }
                catch (Exception e)
                {
                    Log.WarnOnce("RemoteWork.ClimbWatchdog.Update", e);
                }
            }

            public override void EndTransition(Navigator navigator, Navigator.ActiveTransition transition)
            {
                startedAt = -1f;
            }

            private void OnNavigationFailed(object data)
            {
                try
                {
                    if (navigator == null || navigator.CurrentNavType == NavType.Floor || navigator.NavGrid == null)
                    {
                        return;
                    }
                    int cell = Grid.PosToCell(navigator);
                    NavGrid grid = navigator.NavGrid;
                    int links = 0;
                    int toFloor = 0;
                    if (Grid.IsValidCell(cell))
                    {
                        for (int i = cell * grid.maxLinksPerCell; i < (cell + 1) * grid.maxLinksPerCell; i++)
                        {
                            NavGrid.Link link = grid.Links[i];
                            if (link.link == Grid.InvalidCell)
                            {
                                break;
                            }
                            if (link.startNavType == navigator.CurrentNavType)
                            {
                                links++;
                                if (link.endNavType == NavType.Floor)
                                {
                                    toFloor++;
                                }
                            }
                        }
                    }
                    Report("path failed while in nav type " + navigator.CurrentNavType + " at cell " + cell
                        + " (valid there: floor " + grid.NavTable.IsValid(cell, NavType.Floor) + ", ladder " + grid.NavTable.IsValid(cell, NavType.Ladder)
                        + "; moves from here " + links + ", of which onto a floor " + toFloor + ")");
                }
                catch (Exception e)
                {
                    Log.WarnOnce("RemoteWork.ClimbWatchdog.NavFailed", e);
                }
            }

            private static void Report(string message)
            {
                if (reports < MaxReports)
                {
                    reports++;
                    Log.Info("RemoteWork: Remote Worker climbing: " + message);
                }
            }
        }

        private static bool HasAnim(KAnimFile[] files, string name)
        {
            foreach (KAnimFile file in files)
            {
                KAnimFileData data = file != null ? file.GetData() : null;
                // GetAnim logs an error (the game's crash screen) when the batch group is missing; check first.
                if (data != null && KAnimBatchManager.Instance().GetBatchGroupData(data.animBatchTag) != null
                    && data.GetAnim(name) != null)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Plain workables (harvesting, uprooting) play "working_pre/loop/pst" from the worker's own files when the
        /// multitool is not used (it never is for the robot). None of the robot's files has them; the plant-tending file
        /// is inserted after its body so these three names resolve there.
        /// </summary>
        private static void AddWorkAnims(GameObject prefab)
        {
            KBatchedAnimController controller = prefab.GetComponent<KBatchedAnimController>();
            KAnimFile workAnims = Assets.GetAnim(WorkAnimFile);
            if (controller == null || controller.AnimFiles == null || workAnims == null)
            {
                return;
            }
            foreach (KAnimFile file in controller.AnimFiles)
            {
                if (file == workAnims)
                {
                    return;
                }
            }
            var files = new List<KAnimFile>(controller.AnimFiles);
            files.Insert(Math.Min(1, files.Count), workAnims);
            controller.AnimFiles = files.ToArray();
        }

        // ---- Range display --------------------------------------------------------------------------

        private static void SetVisualizerRange(GameObject go)
        {
            try
            {
                RangeVisualizer visualizer = go != null ? go.GetComponent<RangeVisualizer>() : null;
                if (visualizer == null)
                {
                    return;
                }
                int range = Range;
                visualizer.RangeMin.x = -range;
                visualizer.RangeMax.x = range;
                bool box = BoxReach;
                int height = box ? Height : 0;
                visualizer.RangeMin.y = -height;
                visualizer.RangeMax.y = height;
                // Line of sight from the dock would hide the other floors; the box shows where the robot can stand instead.
                visualizer.TestLineOfSight = !box;
            }
            catch (Exception e)
            {
                Log.WarnOnce("RemoteWork.SetVisualizerRange", e);
            }
        }
    }
}
