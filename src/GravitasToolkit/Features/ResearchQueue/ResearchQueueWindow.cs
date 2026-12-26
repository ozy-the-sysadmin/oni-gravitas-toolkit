using System.Collections.Generic;

namespace GravitasToolkit.Features
{
    /// <summary>What another window needs to show and change the queue: the PC interface's Research window.</summary>
    internal sealed partial class ResearchQueue
    {
        /// <summary>The queue can be put in order, and holds researches of several branches.</summary>
        internal static bool Serves => instance != null && instance.Active && ResearchQueueData.Instance != null;

        /// <summary>What a cancelled row takes with it.</summary>
        internal static string CancelText => CancelRowTooltip;

        /// <summary>Its place, and what a click on it does.</summary>
        internal static string QueuedText(int place, int count) => string.Format(QueuedTooltip, place, count);

        internal static string MoveUpText => MoveUpTooltip;

        internal static string MoveTopText => MoveTopTooltip;

        /// <summary>Copies the queue into <paramref name="into"/>, first to research first; the game's own queue while the option is off.</summary>
        internal static void ListOrder(List<Tech> into)
        {
            BuildOrder();
            into.Clear();
            into.AddRange(order);
        }

        /// <summary>A row that is not only behind researches it needs.</summary>
        internal static bool CanRise(int index)
        {
            BuildOrder();
            return UpOneGap(index) >= 0;
        }

        /// <summary>The first research that keeps the row from going down into a gap, or null.</summary>
        internal static Tech BlockerOf(int index, int gap)
        {
            BuildOrder();
            for (int i = index + 1; i < gap && i < order.Count; i++)
            {
                if (Requires(order[i], order[index]))
                {
                    return order[i];
                }
            }
            return null;
        }

        /// <summary>Moves a row up one place, or to the top.</summary>
        internal static bool Raise(Tech tech, bool top, out string note, out bool refused)
        {
            BuildOrder();
            int gap = top ? 0 : UpOneGap(order.IndexOf(tech));
            return MoveTo(tech, gap, out note, out refused);
        }

        /// <summary>Moves a row into a gap; <paramref name="note"/> says what came along, or what refused it.</summary>
        internal static bool MoveTo(Tech tech, int gap, out string note, out bool refused)
        {
            MoveResult result = Move(tech, gap, out Tech blocker);
            refused = result == MoveResult.Refused;
            note = refused ? NeedsIt(blocker) : result == MoveResult.Moved && carried.Count > 0 ? string.Format(NeededFirstNote, carried.Count) : null;
            return result == MoveResult.Moved;
        }

        internal static string NeedsIt(Tech blocker) => string.Format(NeedsItNote, OniKit.Ui.UiText.Plain(blocker.Name));

        internal static void Empty() => CancelAll();

        /// <summary>Remembers the queue: the returned action puts it back, without what was researched since.</summary>
        internal static System.Action Remember()
        {
            Tech target = Research.Instance.GetTargetResearch()?.tech;
            ResearchQueueData data = Serves ? ResearchQueueData.Instance : null;
            List<string> ids = data != null ? new List<string>(data.TargetIds) : null;
            List<string> needed = data != null ? new List<string>(data.NeededIds) : null;
            return () => PutBack(target, ids, needed);
        }

        private static void PutBack(Tech target, List<string> ids, List<string> needed)
        {
            Research research = Research.Instance;
            if (ids != null && Serves)
            {
                ResearchQueueData data = ResearchQueueData.Instance;
                data.Clear();
                data.TargetIds.AddRange(ids);
                data.NeededIds.AddRange(needed);
                DropDoneTargets(data);
                target = data.TargetIds.Count > 0 ? Db.Get().Techs.Get(data.TargetIds[0]) : target;
            }
            // The game's screen unmarks only what its own queue holds.
            GetScreen().CancelResearch();
            research.SetActiveResearch(target == null || target.IsComplete() ? null : target, clearQueue: true);
        }
    }
}
