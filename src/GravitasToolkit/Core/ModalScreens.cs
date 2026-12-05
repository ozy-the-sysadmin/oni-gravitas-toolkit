using System.Collections.Generic;

namespace GravitasToolkit.Core
{
    /// <summary>
    /// The game's modal screens (pause menu, Duplicant pick, Printing Pod, dialogs) as KScreenManager stacks them, and the
    /// mod's options window (a PLib dialog, which does not count itself as modal).
    /// </summary>
    internal static class ModalScreens
    {
        /// <summary>
        /// Whether a modal screen other than <paramref name="except"/> is shown. Hidden modals (the pause menu, the
        /// Printing Pod's screen) stay on the stack with their object inactive.
        /// </summary>
        public static bool AnyShown(KScreen except = null)
        {
            if (OptionsScreen.IsOpen)
            {
                return true;
            }
            KScreenManager manager = KScreenManager.Instance;
            List<KScreen> stack = manager != null ? manager.screenStack : null;
            if (stack == null)
            {
                return false;
            }
            for (int i = stack.Count - 1; i >= 0; i--)
            {
                KScreen screen = stack[i];
                if (screen != null && screen != except && screen.IsModal() && screen.IsScreenActive())
                {
                    return true;
                }
            }
            return false;
        }
    }
}
