using System.Collections.Generic;

namespace GravitasToolkit.Features.NewColony
{
    /// <summary>
    /// Linear undo/redo of whole setups. Push the setup as it is BEFORE an edit, with a short label of the
    /// edit ("new seed", "world traits of Folia"); a new push clears the redo side. Snapshots are deep
    /// copies, so the caller keeps editing its own instance.
    /// </summary>
    public sealed class ColonySetupHistory
    {
        private struct Step
        {
            public string Label;
            public ColonySetup Setup;
        }

        private readonly List<Step> undo = new List<Step>();
        private readonly List<Step> redo = new List<Step>();

        /// <summary>Most steps kept (oldest dropped first).</summary>
        public int Limit = 200;

        public bool CanUndo => undo.Count > 0;
        public bool CanRedo => redo.Count > 0;
        public int UndoCount => undo.Count;
        public int RedoCount => redo.Count;

        /// <summary>Label of the step Undo would revert, or null.</summary>
        public string UndoLabel => undo.Count > 0 ? undo[undo.Count - 1].Label : null;

        /// <summary>Label of the step Redo would re-apply, or null.</summary>
        public string RedoLabel => redo.Count > 0 ? redo[redo.Count - 1].Label : null;

        public void Push(string label, ColonySetup before)
        {
            if (before == null)
            {
                return;
            }
            undo.Add(new Step { Label = label, Setup = before.Clone() });
            if (undo.Count > Limit)
            {
                undo.RemoveAt(0);
            }
            redo.Clear();
        }

        /// <summary>Returns the setup before the last step (a copy), or null; <paramref name="current"/> goes to the redo side.</summary>
        public ColonySetup Undo(ColonySetup current)
        {
            if (undo.Count == 0 || current == null)
            {
                return null;
            }
            Step step = undo[undo.Count - 1];
            undo.RemoveAt(undo.Count - 1);
            redo.Add(new Step { Label = step.Label, Setup = current.Clone() });
            return step.Setup.Clone();
        }

        /// <summary>Returns the setup after the last undone step (a copy), or null.</summary>
        public ColonySetup Redo(ColonySetup current)
        {
            if (redo.Count == 0 || current == null)
            {
                return null;
            }
            Step step = redo[redo.Count - 1];
            redo.RemoveAt(redo.Count - 1);
            undo.Add(new Step { Label = step.Label, Setup = current.Clone() });
            return step.Setup.Clone();
        }

        public void Clear()
        {
            undo.Clear();
            redo.Clear();
        }
    }
}
