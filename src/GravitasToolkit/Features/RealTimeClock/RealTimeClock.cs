using System;
using HarmonyLib;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The computer's time at the end of the colony meters, after the frame rate (<see cref="ClockMeter"/>, icon from
    /// <see cref="ClockFace"/>). Added when a colony's meter row spawns and when the option is turned on in a colony;
    /// removed at once when it is turned off. Reads the clock only; nothing is saved.
    /// </summary>
    [FeatureInfo(FeatureCategory.Interface, "sprite:icon_schedule|sprite:icon_clock",
        Summary = "Shows your computer's time next to the frame rate at the top of the screen.",
        IdeaBy = "nidaren", IdeaMod = "Real Time Clock")]
    internal sealed class RealTimeClock : Feature
    {
        private static RealTimeClock instance;

        public RealTimeClock()
        {
            instance = this;
        }

        public override string Id => "RealTimeClock";

        public override string[] ConflictingMods => new[] { "nid-RealTimeClock" };

        public override bool IsWanted(Options options) => options.RealTimeClock;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(MeterScreen), nameof(MeterScreen.OnSpawn)), nameof(MeterScreen_OnSpawn_Postfix), "MeterScreen.OnSpawn");
        }

        private static void MeterScreen_OnSpawn_Postfix()
        {
            if (!instance.Active)
            {
                return;
            }
            try
            {
                ClockMeter.Create();
            }
            catch (Exception e)
            {
                Log.WarnOnce("RealTimeClock.Spawn", e);
            }
        }

        protected override void OnActiveChanged()
        {
            if (!Active)
            {
                ClockMeter.RemoveCurrent();
            }
            else if (MeterScreen.Instance != null)
            {
                ClockMeter.Create();
            }
        }

        public override void OnOptionsChanged()
        {
            if (ClockMeter.Current != null)
            {
                ClockMeter.Current.Refresh(true);
            }
        }
    }

    /// <summary>The clock's texts.</summary>
    internal static class ClockText
    {
        public static LocString TipTime = "Time: {0}";
        public static LocString TipSession = "Played this session: {0}";
        public static LocString TipColony = "Played in this colony: {0}";
        public static LocString HoursMinutes = "{0} h {1} min";
        public static LocString Minutes = "{0} min";
    }
}
