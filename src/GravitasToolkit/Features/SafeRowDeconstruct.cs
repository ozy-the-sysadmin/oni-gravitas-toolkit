using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// A horizontal row of tiles or ladders that is held at one end only (a bridge or ledge over a drop, a ladder run
    /// out over a shaft) is taken apart from its far end back towards the held end, and a Duplicant never stands on the
    /// part of the row that is still to go. In the base game a Duplicant takes the nearest errand first: from the held
    /// end it removes the first two pieces and cannot reach the rest; standing out on the row it removes the pieces
    /// next to it, including the one under its feet or between it and the way back, and strands itself.
    ///
    /// How the base game picks (verified against the U60 source): ChoreConsumer.FindNextChore sorts the errands that
    /// pass their preconditions with Chore.Precondition.Context.CompareTo (priority class, personal priority, player
    /// priority 1-9, chore type, priorityMod, consumer priority, then lower context.cost, then newer chore) and takes the
    /// best. cost is the path cost to the cheapest work cell (ChorePreconditions.CanMoveTo -> Navigator.GetNavigationCost
    /// over the workable's offsets). Tile pieces use OffsetGroups.InvertedStandardTableWithCorners, so the worker may
    /// stand up to 2 cells to either side, on top of the piece itself, or (ladders) inside it.
    ///
    /// What this feature changes, only for a marked run with exactly one held end over open space:
    ///  - Rank. Deconstructable.QueueDeconstruction (player orders and the re-queue at load) puts single-cell tile
    ///    pieces (FoundationTile or LadderTile layer) on a pending list. Before the next errand check reads them, the
    ///    contiguous horizontal run of marked pieces of the same layer around each one is found (a scan along the row
    ///    from the new orders only), and both ends are tested: an end is held when a Duplicant can stand or climb in the
    ///    cell beyond it or the cell above that (the Duplicant nav table: Floor, Ladder or Pole). Rank = distance from
    ///    the held end. Runs held at both ends or at neither, and runs lying on solid ground, get nothing.
    ///  - Order. A precondition on each such errand adds (run length - rank) x 40 to context.cost, i.e. more than one
    ///    step of walking per rank (a floor step costs 10, a sideways ladder step 15), so among errands the player gave
    ///    the same priority the farthest piece of the run comes first. Higher priorities still win.
    ///    Measured: an 8-tile row held at one end, one Duplicant, cleared far end first in 11-13 game seconds; the base
    ///    game removed the 2 pieces next to the ledge and could not reach the other 6 (or, with the Duplicant on the row
    ///    and the drag made towards the ledge, cut the row between itself and the ledge and fell).
    ///  - Work cells. The piece's offset table loses the cells on the row from the piece outward (offsets with dy 0 or
    ///    +1 on the far side, dx 0 included): the Duplicant works from the held side, standing on a piece that stays.
    ///  - Two Duplicants. The same precondition refuses a piece while another Duplicant holds an errand further out on
    ///    the run (it may be standing beyond it). Work on such a run is therefore one Duplicant at a time.
    ///
    /// Not covered: vertical shafts, rows that bend, digging, a row whose other end only reaches a dead end (it counts
    /// as held at both ends: base game), rows reached from below anyway (they are still ordered, which only adds a
    /// walk), and building. Building was checked: the game builds a row nearest first, outward from
    /// where the Duplicant comes from, and a new tile never fills the cell a Duplicant stands in on top of the row, so
    /// there is no stranding mechanism of the same kind to fix there.
    ///
    /// Data: one small object per piece of a ranked run, dropped when its errand is done or cancelled, all of it on
    /// scene load and when the option is turned off (offset tables restored). Nothing is saved; after a load the game
    /// re-queues the orders and the runs are ranked again. Turned on in game, it applies to orders placed from then on.
    /// </summary>
    [FeatureInfo(FeatureCategory.Duplicants, "sprite:action_deconstruct|building:Ladder",
        Summary = "Rows held at one end are taken apart from the far end, so Duplicants keep their way back.", Stage = FeatureStage.Alpha)]
    internal sealed class SafeRowDeconstruct : Feature
    {
        private static LocString WaitText = "Another Duplicant is working further out on this row";

        /// <summary>Extra path cost per rank: more than one step along the row (floor 10, ladder sideways 15).</summary>
        private const int RankCost = 40;

        /// <summary>Longest run looked at; longer rows are left to the base game.</summary>
        private const int MaxRun = 128;

        private static SafeRowDeconstruct instance;

        private static readonly Dictionary<Deconstructable, Member> members = new Dictionary<Deconstructable, Member>();
        private static readonly List<Deconstructable> pending = new List<Deconstructable>();
        private static readonly HashSet<int> seen = new HashSet<int>();
        private static readonly List<Deconstructable> runBuffer = new List<Deconstructable>();

        /// <summary>Filtered offset tables, per original table (shared per building def by the game) and side.</summary>
        private static readonly Dictionary<CellOffset[][], CellOffset[][]>[] filtered =
        {
            new Dictionary<CellOffset[][], CellOffset[][]>(), new Dictionary<CellOffset[][], CellOffset[][]>(),
        };

        private static NavTable navTable;

        /// <summary>Made on each use, so its description is read after a translation has loaded.</summary>

        private static Chore.Precondition RowOrder => new Chore.Precondition
        {
            id = "GravitasToolkit.SafeRowDeconstruct",
            description = WaitText,
            // Before CanMoveTo (sort order 0), so a pending rank is applied before the path cost is read.
            sortOrder = -1,
            fn = CheckRowOrder,
            canExecuteOnAnyThread = false,
        };

        public SafeRowDeconstruct()
        {
            instance = this;
        }

        public override string Id => "SafeRowDeconstruct";

        public override bool IsWanted(Options options) => options.SafeRowDeconstruct;

        protected override void InstallPatches()
        {
            Prefix(AccessTools.Method(typeof(Deconstructable), nameof(Deconstructable.QueueDeconstruction), new[] { typeof(bool) }),
                nameof(QueueDeconstruction_Prefix), "Deconstructable.QueueDeconstruction");
            Postfix(AccessTools.Method(typeof(Deconstructable), nameof(Deconstructable.QueueDeconstruction), new[] { typeof(bool) }),
                nameof(QueueDeconstruction_Postfix), "Deconstructable.QueueDeconstruction");
            Postfix(AccessTools.Method(typeof(Deconstructable), nameof(Deconstructable.CancelDeconstruction)),
                nameof(CancelDeconstruction_Postfix), "Deconstructable.CancelDeconstruction");
            Postfix(AccessTools.Method(typeof(Deconstructable), nameof(Deconstructable.OnCompleteWork)),
                nameof(OnCompleteWork_Postfix), "Deconstructable.OnCompleteWork");
            ForgetOnSceneLoad(() =>
            {
                members.Clear();
                pending.Clear();
                navTable = null;
            });
        }

        protected override void OnActiveChanged()
        {
            if (Active)
            {
                return;
            }
            foreach (KeyValuePair<Deconstructable, Member> pair in members)
            {
                Restore(pair.Key, pair.Value);
            }
            members.Clear();
            pending.Clear();
        }

        // ---------------------------------------------------------------- patches

        private static void QueueDeconstruction_Prefix(Deconstructable __instance, out Chore __state)
        {
            __state = __instance.chore;
        }

        private static void QueueDeconstruction_Postfix(Deconstructable __instance, Chore __state)
        {
            try
            {
                Chore chore = __instance.chore;
                if (!instance.Active || chore == null || chore == __state || !IsRowPiece(__instance, out _))
                {
                    return;
                }
                chore.AddPrecondition(RowOrder, __instance);
                pending.Add(__instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("SafeRowDeconstruct.Queue", e);
            }
        }

        private static void CancelDeconstruction_Postfix(Deconstructable __instance)
        {
            try
            {
                if (members.TryGetValue(__instance, out Member member))
                {
                    Restore(__instance, member);
                    members.Remove(__instance);
                    // The run may now be split: rank what is left again.
                    foreach (Deconstructable other in member.Run.Pieces)
                    {
                        if (other != null && other != __instance && other.chore != null)
                        {
                            pending.Add(other);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SafeRowDeconstruct.Cancel", e);
            }
        }

        private static void OnCompleteWork_Postfix(Deconstructable __instance)
        {
            try
            {
                if (members.Count == 0 || !members.TryGetValue(__instance, out Member member))
                {
                    return;
                }
                members.Remove(__instance);
                // Finished before a piece farther out (the player raised its priority): the run is split, rank the
                // rest again as on a cancel. In the usual order, from the far end, nothing changes.
                Deconstructable[] pieces = member.Run.Pieces;
                bool farLeft = false;
                for (int i = member.Rank; i < pieces.Length && !farLeft; i++)
                {
                    farLeft = pieces[i] != null && pieces[i].chore != null;
                }
                if (!farLeft)
                {
                    return;
                }
                foreach (Deconstructable other in pieces)
                {
                    if (other != null && other != __instance && other.chore != null)
                    {
                        pending.Add(other);
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SafeRowDeconstruct.Complete", e);
            }
        }

        // ---------------------------------------------------------------- precondition

        // Main thread only (CanMoveTo is too, so this errand was waiting for the main thread anyway).
        private static bool CheckRowOrder(ref Chore.Precondition.Context context, object data)
        {
            try
            {
                if (!instance.Active)
                {
                    return true;
                }
                if (pending.Count != 0)
                {
                    Flush();
                }
                if (!(data is Deconstructable piece) || !members.TryGetValue(piece, out Member member))
                {
                    return true;
                }
                Deconstructable[] pieces = member.Run.Pieces;
                ChoreDriver self = context.consumerState.choreDriver;
                for (int i = member.Rank; i < pieces.Length; i++)
                {
                    Deconstructable further = pieces[i];
                    Chore chore = further == null ? null : further.chore;
                    if (chore != null && chore.driver != null && chore.driver != self)
                    {
                        return false;
                    }
                }
                context.cost += (pieces.Length - member.Rank) * RankCost;
                return true;
            }
            catch (Exception e)
            {
                Log.WarnOnce("SafeRowDeconstruct.Check", e);
                return true;
            }
        }

        // ---------------------------------------------------------------- ranking

        private static void Flush()
        {
            seen.Clear();
            for (int i = 0; i < pending.Count; i++)
            {
                Deconstructable piece = pending[i];
                if (piece == null || piece.chore == null || !IsRowPiece(piece, out Building building))
                {
                    continue;
                }
                int cell = Grid.PosToCell(piece);
                if (seen.Contains(cell))
                {
                    continue;
                }
                RankRun(cell, building.Def.TileLayer);
            }
            pending.Clear();
            seen.Clear();
        }

        private static void RankRun(int cell, ObjectLayer layer)
        {
            int left = cell;
            int right = cell;
            int length = 1;
            while (length < MaxRun && Marked(Grid.CellLeft(left), layer, cell) != null)
            {
                left = Grid.CellLeft(left);
                length++;
            }
            while (length < MaxRun && Marked(Grid.CellRight(right), layer, cell) != null)
            {
                right = Grid.CellRight(right);
                length++;
            }
            runBuffer.Clear();
            bool overOpen = false;
            for (int c = left; ; c = Grid.CellRight(c))
            {
                seen.Add(c);
                runBuffer.Add(Marked(c, layer, cell));
                int below = Grid.CellBelow(c);
                if (Grid.IsValidCell(below) && !Grid.Solid[below])
                {
                    overOpen = true;
                }
                if (c == right)
                {
                    break;
                }
            }
            bool heldLeft = Held(Grid.CellLeft(left), cell);
            bool heldRight = Held(Grid.CellRight(right), cell);
            if (heldLeft == heldRight || !overOpen || length >= MaxRun)
            {
                // Base game behaviour: forget what an earlier ranking of these pieces set.
                foreach (Deconstructable piece in runBuffer)
                {
                    if (piece != null && members.TryGetValue(piece, out Member old))
                    {
                        Restore(piece, old);
                        members.Remove(piece);
                    }
                }
                return;
            }
            // Pieces in rank order: index 0 next to the held end.
            Deconstructable[] pieces = runBuffer.ToArray();
            if (heldRight)
            {
                Array.Reverse(pieces);
            }
            Run run = new Run(pieces);
            int away = heldLeft ? 1 : -1;
            for (int i = 0; i < pieces.Length; i++)
            {
                Deconstructable piece = pieces[i];
                if (piece == null)
                {
                    continue;
                }
                if (!members.TryGetValue(piece, out Member member))
                {
                    member = new Member();
                    members[piece] = member;
                }
                member.Run = run;
                member.Rank = i + 1;
                if (member.Away != away)
                {
                    Filter(piece, member, away);
                }
            }
        }

        /// <summary>The marked single-cell tile piece of this layer in the cell (same world as the start), or null.</summary>
        private static Deconstructable Marked(int cell, ObjectLayer layer, int start)
        {
            if (!Grid.IsValidCell(cell) || Grid.WorldIdx[cell] != Grid.WorldIdx[start])
            {
                return null;
            }
            GameObject go = Grid.Objects[cell, (int)layer];
            if (go == null || !go.TryGetComponent(out Deconstructable piece) || piece.chore == null)
            {
                return null;
            }
            return IsRowPiece(piece, out _) ? piece : null;
        }

        /// <summary>True when a Duplicant can stand or climb in the cell beyond the end of the run, or the one above it.</summary>
        private static bool Held(int beyond, int start)
        {
            if (navTable == null)
            {
                navTable = Pathfinding.Instance.GetNavGrid("MinionNavGrid").NavTable;
            }
            for (int k = 0; k < 2; k++, beyond = Grid.CellAbove(beyond))
            {
                if (Grid.IsValidCell(beyond) && Grid.WorldIdx[beyond] == Grid.WorldIdx[start]
                    && (navTable.IsValid(beyond, NavType.Floor) || navTable.IsValid(beyond, NavType.Ladder) || navTable.IsValid(beyond, NavType.Pole)))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsRowPiece(Deconstructable piece, out Building building)
        {
            building = piece.GetComponent<Building>();
            if (building == null)
            {
                return false;
            }
            BuildingDef def = building.Def;
            return def.IsTilePiece && def.WidthInCells == 1 && def.HeightInCells == 1
                && (def.TileLayer == ObjectLayer.FoundationTile || def.TileLayer == ObjectLayer.LadderTile);
        }

        // ---------------------------------------------------------------- work cells

        private static void Filter(Deconstructable piece, Member member, int away)
        {
            CellOffset[][] current = CurrentTable(piece);
            if (current == null)
            {
                return;
            }
            if (member.Original == null)
            {
                member.Original = current;
            }
            Dictionary<CellOffset[][], CellOffset[][]> cache = filtered[away > 0 ? 1 : 0];
            if (!cache.TryGetValue(member.Original, out CellOffset[][] table))
            {
                List<CellOffset[]> rows = new List<CellOffset[]>(member.Original.Length);
                foreach (CellOffset[] row in member.Original)
                {
                    CellOffset at = row[0];
                    // On the row (inside a ladder, or on top of a piece) from this piece outward: never stand there.
                    if ((at.y == 0 || at.y == 1) && at.x * away >= 0)
                    {
                        continue;
                    }
                    rows.Add(row);
                }
                table = rows.ToArray();
                cache[member.Original] = table;
            }
            piece.SetOffsetTable(table);
            member.Away = away;
        }

        private static void Restore(Deconstructable piece, Member member)
        {
            if (piece != null && member.Away != 0 && member.Original != null)
            {
                piece.SetOffsetTable(member.Original);
            }
            member.Away = 0;
        }

        private static CellOffset[][] CurrentTable(Workable workable)
        {
            return workable.offsetTracker is OffsetTableTracker tracker ? tracker.table : null;
        }

        private sealed class Run
        {
            /// <summary>Index = rank - 1; index 0 is next to the held end.</summary>
            public readonly Deconstructable[] Pieces;

            public Run(Deconstructable[] pieces)
            {
                Pieces = pieces;
            }
        }

        private sealed class Member
        {
            public Run Run;
            public int Rank;

            /// <summary>The side away from the held end the offsets are filtered for (+1 right, -1 left), 0 = not filtered.</summary>
            public int Away;

            public CellOffset[][] Original;
        }
    }
}
