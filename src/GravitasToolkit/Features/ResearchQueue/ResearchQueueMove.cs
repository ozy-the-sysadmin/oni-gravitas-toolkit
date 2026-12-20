using System.Collections.Generic;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Reordering the queue from the Queue box. A research never sits above one it needs: moved up, it takes the queued
    /// research it needs from the rows it passes along, landing just above it in their order; moved down, it cannot pass
    /// a row that needs it (the move is refused). A move writes the shown order into <see cref="ResearchQueueData"/>, one
    /// target per row, the rows that are there only because another needs them marked as such; row 1 becomes the game's
    /// target at once (points are kept per research by the game, so nothing earned is lost).
    /// </summary>
    internal sealed partial class ResearchQueue
    {
        internal enum MoveResult
        {
            None,
            Moved,
            Refused,
        }

        private static readonly List<Tech> moveScratch = new List<Tech>();

        /// <summary>The rows carried along by the last move, flashed by the panel.</summary>
        private static readonly List<Tech> carried = new List<Tech>();

        /// <summary>
        /// Moves <paramref name="tech"/> into <paramref name="gap"/> (0: above row 1, <c>order.Count</c>: below the last).
        /// Refused when a row it would pass going down needs it (<paramref name="blocker"/>: the first such row).
        /// </summary>
        private static MoveResult Move(Tech tech, int gap, out Tech blocker)
        {
            blocker = null;
            carried.Clear();
            Research research = Research.Instance;
            ResearchQueueData data = ResearchQueueData.Instance;
            if (research == null || data == null || !instance.Active)
            {
                return MoveResult.None;
            }
            Sync(resume: false);
            BuildOrder();
            int from = order.IndexOf(tech);
            if (from < 0)
            {
                return MoveResult.None;
            }
            gap = gap < 0 ? 0 : gap > order.Count ? order.Count : gap;
            if (gap == from || gap == from + 1)
            {
                return MoveResult.None;
            }
            moveScratch.Clear();
            if (gap < from)
            {
                for (int i = 0; i < gap; i++)
                {
                    moveScratch.Add(order[i]);
                }
                for (int i = gap; i < from; i++)
                {
                    if (Requires(tech, order[i]))
                    {
                        moveScratch.Add(order[i]);
                        carried.Add(order[i]);
                    }
                }
                if (carried.Count == from - gap)
                {
                    // Every row it passes is one it needs: it stays where it is.
                    carried.Clear();
                    return MoveResult.None;
                }
                moveScratch.Add(tech);
                for (int i = gap; i < order.Count; i++)
                {
                    if (i != from && (i > from || !carried.Contains(order[i])))
                    {
                        moveScratch.Add(order[i]);
                    }
                }
            }
            else
            {
                for (int i = from + 1; i < gap; i++)
                {
                    if (Requires(order[i], tech))
                    {
                        blocker = order[i];
                        return MoveResult.Refused;
                    }
                }
                for (int i = 0; i < gap; i++)
                {
                    if (i != from)
                    {
                        moveScratch.Add(order[i]);
                    }
                }
                moveScratch.Add(tech);
                for (int i = gap; i < order.Count; i++)
                {
                    moveScratch.Add(order[i]);
                }
            }
            Commit(research, data, tech);
            return MoveResult.Moved;
        }

        /// <summary>The gap "up one" moves a row into: above the nearest row above it that it does not need; -1 if none.</summary>
        private static int UpOneGap(int index)
        {
            Tech tech = order[index];
            for (int i = index - 1; i >= 0; i--)
            {
                if (!Requires(tech, order[i]))
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>Writes <see cref="moveScratch"/> as the list of targets and hands row 1 to the game.</summary>
        private static void Commit(Research research, ResearchQueueData data, Tech moved)
        {
            List<string> ids = data.TargetIds;
            List<string> needed = data.NeededIds;
            // A row the player placed is wanted for itself; one that was not listed came in as needed.
            foreach (Tech tech in moveScratch)
            {
                if (tech != moved && !ids.Contains(tech.Id) && !needed.Contains(tech.Id))
                {
                    needed.Add(tech.Id);
                }
            }
            needed.Remove(moved.Id);
            ids.Clear();
            foreach (Tech tech in moveScratch)
            {
                ids.Add(tech.Id);
            }
            moveScratch.Clear();
            data.PruneNeeded();
            Tech first = Db.Get().Techs.Get(ids[0]);
            if (research.GetTargetResearch()?.tech != first)
            {
                // Refreshes the screen through ResearchScreen.OnActiveResearchChanged.
                research.SetActiveResearch(first, clearQueue: true);
            }
            else
            {
                RefreshScreen();
            }
        }
    }
}
