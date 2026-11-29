using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// When a Duplicant is entombed, or the floor under it disappears, it goes back to a spot it stood on moments ago
    /// instead of the first open cell the game tries, which can be a pocket on the far side of a wall or hole.
    ///
    /// How the base game rescues (FallMonitor, a state machine on every Duplicant and on Rovers/Biobots):
    ///  - Entombed (its cell or the cell above turned solid or Duplicant-impassable): TryEntombedEscape teleports it,
    ///    in this order, to the cell behind it, above-behind, below-behind, then 7 fixed neighbours, then the last 3
    ///    cells its own monitor saw it enter, then any neighbour with 2 open cells as Floor; else it is stuck and gets
    ///    the Entombed errand. Neighbours come before history, so a gap in a wall wins over the corridor it came from.
    ///  - Losing its footing: AttemptInitialRecovery/Recover plays the first escape transition of the nav grid that is
    ///    valid (a short animated step or hop), in array order; with none it falls.
    ///
    /// This feature keeps its own short history per Duplicant, written from a TransitionDriver override layer when a
    /// move ends (one ring-buffer write, no allocation, main thread, Duplicants only), and:
    ///  - prefixes TryEntombedEscape: the most recent remembered spot that is still usable and connected to the colony
    ///    (MinionGroupProber), else the most recent usable one, gets the same instant move the game does
    ///    (FallMonitor.Instance.MoveToCell); with none, the game's own search runs unchanged.
    ///  - prefixes Recover: among the game's own valid escape transitions, the one that lands on the most recent
    ///    remembered spot is played; with none, the game's own choice runs unchanged. Same animation and emote.
    /// Nothing is saved; the layer exists only while the option is on.
    /// </summary>
    [FeatureInfo(FeatureCategory.Duplicants, "sprite:status_item_entombed|sprite:icon_action_dig",
        Summary = "An entombed Duplicant is moved back to a spot it stood on moments ago instead of into a nearby pocket.", IdeaBy = "Peter Han", IdeaMod = "AI Improvements")]
    internal sealed class StuckRecovery : Feature
    {
        /// <summary>Spots remembered per Duplicant. A walking Duplicant writes about two a second, so this covers the
        /// last few seconds of movement; older spots are rarely within <see cref="MaxRescueDistance"/> anyway.</summary>
        private const int HistorySize = 8;

        /// <summary>Furthest a remembered spot may be from the entombed cell, in cells on either axis. The game's own
        /// rescue moves a Duplicant 1 cell, or to its last cells at any distance; 4 keeps this a step back, never a
        /// trip, so it cannot be used to pass Duplicants through walls.</summary>
        private const int MaxRescueDistance = 4;

        private static StuckRecovery instance;

        public StuckRecovery()
        {
            instance = this;
        }

        public override string Id => "StuckRecovery";

        public override bool IsWanted(Options options) => options.StuckRecovery;

        protected override void InstallPatches()
        {
            // Both models (MinionConfig and BionicMinionConfig) call it from their OnSpawn, once per Duplicant.
            Postfix(AccessTools.Method(typeof(BaseMinionConfig), nameof(BaseMinionConfig.BaseOnSpawn)),
                nameof(BaseOnSpawn_Postfix), "BaseMinionConfig.BaseOnSpawn");
            Prefix(AccessTools.Method(typeof(FallMonitor.Instance), nameof(FallMonitor.Instance.TryEntombedEscape)),
                nameof(TryEntombedEscape_Prefix), "FallMonitor.Instance.TryEntombedEscape");
            Prefix(AccessTools.Method(typeof(FallMonitor.Instance), nameof(FallMonitor.Instance.Recover)),
                nameof(Recover_Prefix), "FallMonitor.Instance.Recover");
        }

        protected override void OnActiveChanged()
        {
            foreach (MinionIdentity minion in Components.LiveMinionIdentities.Items)
            {
                if (minion != null && minion.TryGetComponent(out Navigator navigator))
                {
                    if (Active)
                    {
                        Attach(navigator);
                    }
                    else
                    {
                        navigator.transitionDriver.overrideLayers.RemoveAll(layer => layer is History);
                    }
                }
            }
        }

        private static void Attach(Navigator navigator)
        {
            if (navigator.transitionDriver != null && Find(navigator) == null)
            {
                navigator.transitionDriver.overrideLayers.Add(new History(navigator));
            }
        }

        private static History Find(Navigator navigator)
        {
            List<TransitionDriver.OverrideLayer> layers = navigator.transitionDriver?.overrideLayers;
            if (layers == null)
            {
                return null;
            }
            for (int i = layers.Count - 1; i >= 0; i--)
            {
                if (layers[i] is History history)
                {
                    return history;
                }
            }
            return null;
        }

        private static void BaseOnSpawn_Postfix(GameObject go)
        {
            try
            {
                if (instance.Active && go != null && go.TryGetComponent(out Navigator navigator))
                {
                    Attach(navigator);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("StuckRecovery.BaseOnSpawn", e);
            }
        }

        // Runs once when the monitor enters entombed.recovering; robots have no History and keep the game's search.
        private static bool TryEntombedEscape_Prefix(FallMonitor.Instance __instance)
        {
            try
            {
                if (!instance.Active)
                {
                    return true;
                }
                Navigator navigator = __instance.navigator;
                History history = navigator == null ? null : Find(navigator);
                if (history == null)
                {
                    return true;
                }
                int from = Grid.PosToCell(__instance.transform.GetPosition());
                if (!Grid.IsValidCell(from))
                {
                    return true;
                }
                if (!history.PickRescue(from, __instance.IsIncapacitated(), out int cell, out NavType navType))
                {
                    return true;
                }
                // The game's MoveToCell keeps the current nav type, so set the spot's own first, at the new position
                // (SetCurrentNavType reads the position for the anchor cell). MoveToCell then stops the navigator,
                // which plays that nav type's idle, re-runs the entombed/falling test and leaves the entombed state.
                __instance.transform.SetPosition(Grid.CellToPosCBC(cell, Grid.SceneLayer.Move));
                navigator.SetCurrentNavType(navType);
                __instance.MoveToCell(cell);
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("StuckRecovery.TryEntombedEscape", e);
                return true;
            }
        }

        // Runs once when the monitor enters recoverinitialfall (AttemptInitialRecovery found a valid escape move).
        private static bool Recover_Prefix(FallMonitor.Instance __instance)
        {
            try
            {
                if (!instance.Active)
                {
                    return true;
                }
                Navigator navigator = __instance.navigator;
                History history = navigator == null ? null : Find(navigator);
                if (history == null)
                {
                    return true;
                }
                int from = Grid.PosToCell(navigator);
                if (!Grid.IsValidCell(from) || !history.PickEscape(navigator, from, out int index, out bool toLeft))
                {
                    return true;
                }
                __instance.flipRecoverEmote = toLeft;
                navigator.BeginTransition(navigator.NavGrid.transitions[index]);
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("StuckRecovery.Recover", e);
                return true;
            }
        }

        /// <summary>
        /// One Duplicant's recent spots. As an override layer it is called by that Duplicant's TransitionDriver only:
        /// EndTransition runs once per move, after a completed move has set the end nav type and position, or when a
        /// move is cut short (then the position is mid-move and is kept only if it is a valid cell for the nav type).
        /// </summary>
        private sealed class History : TransitionDriver.OverrideLayer
        {
            // The base class keeps no reference to its navigator.
            private readonly Navigator owner;
            private readonly int[] cells = new int[HistorySize];
            private readonly NavType[] navTypes = new NavType[HistorySize];
            private int newest = -1;
            private int count;

            public History(Navigator navigator) : base(navigator)
            {
                owner = navigator;
            }

            // Runs inside the game's TransitionDriver loop for every move of this Duplicant: a few reads, one write.
            public override void EndTransition(Navigator navigator, Navigator.ActiveTransition transition)
            {
                try
                {
                    NavType navType = navigator.CurrentNavType;
                    // Standing spots only: not tubes, jet-suit flight, swimming (liquid level changes) or teleporters.
                    if (navType != NavType.Floor && navType != NavType.Ladder && navType != NavType.Pole)
                    {
                        return;
                    }
                    int cell = Grid.PosToCell(navigator);
                    if (!Grid.IsValidCell(cell) || (count > 0 && cells[newest] == cell && navTypes[newest] == navType)
                        || Grid.HasDoor[cell] || !navigator.NavGrid.NavTable.IsValid(cell, navType))
                    {
                        return;
                    }
                    newest = (newest + 1) % HistorySize;
                    cells[newest] = cell;
                    navTypes[newest] = navType;
                    if (count < HistorySize)
                    {
                        count++;
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("StuckRecovery.History", e);
                }
            }

            /// <summary>The most recent usable spot connected to the colony, else the most recent usable one.</summary>
            public bool PickRescue(int from, bool incapacitated, out int cell, out NavType navType)
            {
                cell = Grid.InvalidCell;
                navType = NavType.Floor;
                NavTable navTable = owner == null || owner.NavGrid == null ? null : owner.NavGrid.NavTable;
                if (navTable == null)
                {
                    return false;
                }
                MinionGroupProber prober = MinionGroupProber.Get();
                bool found = false;
                for (int age = 0; age < count; age++)
                {
                    int i = (newest - age + HistorySize) % HistorySize;
                    int candidate = cells[i];
                    NavType candidateNav = navTypes[i];
                    // An incapacitated Duplicant is laid on the floor by the game; never hang it on a ladder.
                    if ((incapacitated && candidateNav != NavType.Floor) || !IsUsable(candidate, candidateNav, from, MaxRescueDistance, navTable))
                    {
                        continue;
                    }
                    if (prober == null || prober.IsReachable(candidate))
                    {
                        cell = candidate;
                        navType = candidateNav;
                        return true;
                    }
                    if (!found)
                    {
                        found = true;
                        cell = candidate;
                        navType = candidateNav;
                    }
                }
                return found;
            }

            /// <summary>The escape transition the game would accept that lands on the most recent remembered spot.</summary>
            public bool PickEscape(Navigator navigator, int from, out int index, out bool toLeft)
            {
                index = -1;
                toLeft = false;
                NavGrid navGrid = navigator.NavGrid;
                NavGrid.Transition[] transitions = navGrid.transitions;
                NavType start = navigator.CurrentNavType;
                Vector2I origin = Grid.CellToXY(from);
                for (int age = 0; age < count; age++)
                {
                    int i = (newest - age + HistorySize) % HistorySize;
                    int target = cells[i];
                    // Escape moves reach at most 2 cells; the transition check below validates the landing itself.
                    if (!IsUsable(target, navTypes[i], from, 2, navGrid.NavTable))
                    {
                        continue;
                    }
                    Vector2I xy = Grid.CellToXY(target);
                    int dx = xy.x - origin.x;
                    int dy = xy.y - origin.y;
                    for (int t = 0; t < transitions.Length; t++)
                    {
                        if (transitions[t].isEscape && transitions[t].start == start && transitions[t].x == dx && transitions[t].y == dy
                            && transitions[t].IsValid(from, navGrid.NavTable) == target)
                        {
                            index = t;
                            toLeft = dx < 0;
                            return true;
                        }
                    }
                }
                return false;
            }

            /// <summary>Still a place to stand: same world, close by, valid for that nav type now, and neither the cell
            /// nor the head cell would entomb (the test FallMonitor.UpdateFalling applies), and not a door.</summary>
            private static bool IsUsable(int cell, NavType navType, int from, int maxDistance, NavTable navTable)
            {
                if (cell == from || !Grid.IsValidCell(cell) || Grid.WorldIdx[cell] != Grid.WorldIdx[from])
                {
                    return false;
                }
                Vector2I a = Grid.CellToXY(cell);
                Vector2I b = Grid.CellToXY(from);
                if (Math.Abs(a.x - b.x) > maxDistance || Math.Abs(a.y - b.y) > maxDistance)
                {
                    return false;
                }
                int above = Grid.CellAbove(cell);
                return Grid.IsValidCell(above) && navTable.IsValid(cell, navType) && !Grid.HasDoor[cell]
                    && !Blocks(cell) && !Blocks(above);
            }

            private static bool Blocks(int cell)
            {
                return (Grid.Solid[cell] && !Grid.DupePassable[cell]) || Grid.DupeImpassable[cell];
            }
        }
    }
}
