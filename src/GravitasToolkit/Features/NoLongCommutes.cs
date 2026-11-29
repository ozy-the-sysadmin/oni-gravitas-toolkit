using System;
using HarmonyLib;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Removes the "Long Commutes" alert. In this build it exists only as one of Tutorial's warning
    /// items: Tutorial.Render1000ms asks Tutorial.LongTravelTimes() once a second whether travel over
    /// the last three cycles' reports stayed at or under 40% of the time; when it says no, the alert is
    /// added (BadMinor, the yellow one). There is no colony diagnostic or tracker for it.
    ///
    /// The feature makes that check answer "fine". The same loop then clears an alert already on screen
    /// within a second, so the toggle works live in both directions without touching the UI.
    /// </summary>
    [FeatureInfo(FeatureCategory.Interface, "sprite:iconWarning", IdeaBy = "Cairath", IdeaMod = "No 'Long Commutes'")]
    internal sealed class NoLongCommutes : Feature
    {
        private static NoLongCommutes instance;

        public NoLongCommutes()
        {
            instance = this;
        }

        public override string Id => "NoLongCommutes";

        public override bool IsWanted(Options options) => options.NoLongCommutes;

        protected override void InstallPatches()
        {
            Prefix(AccessTools.Method(typeof(Tutorial), nameof(Tutorial.LongTravelTimes)),
                nameof(LongTravelTimes_Prefix), "Tutorial.LongTravelTimes");
        }

        // The method returns true when travel is acceptable; skipping it also skips its report scan.
        private static bool LongTravelTimes_Prefix(ref bool __result)
        {
            try
            {
                if (instance.Active)
                {
                    __result = true;
                    return false;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("NoLongCommutes.LongTravelTimes", e);
            }
            return true;
        }
    }
}
