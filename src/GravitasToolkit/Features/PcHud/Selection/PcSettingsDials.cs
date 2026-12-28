using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>The Settings tab: switches, sliders, timers, directions and doors.</summary>
    internal static class PcSettingsDials
    {
        /// <summary>Another object is selected.</summary>
        public static void Reset()
        {
        }

        /// <summary>Draws a setting; false when it is not one of these.</summary>
        public static bool Draw(PcPage page, SideScreenContent screen, GameObject target, System.Action redraw)
        {
            return false;
        }

        /// <summary>A number that changes when the card must be drawn again for this setting; 0 for one of another kind.</summary>
        public static int Shape(SideScreenContent screen, GameObject target)
        {
            return 0;
        }
    }
}
