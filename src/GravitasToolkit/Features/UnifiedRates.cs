using System;
using HarmonyLib;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Shows every rate both ways: "1.2 kg/s (720 kg/cycle)" for a per-second rate, "(1.2 kg/s) 720 kg/cycle" for a
    /// per-cycle one. Covers masses, units, calories and rads.
    ///
    /// The game's rate texts come from four GameUtil functions (GetFormattedByTag, GetFormattedCaloriesForItem and the
    /// shorter overloads all end in them): GetFormattedMass, GetFormattedUnits, GetFormattedCalories (the overload with
    /// showSuffix) and GetFormattedRads. Each gets a postfix that, for a per-second or per-cycle time slice, calls the
    /// function again with the other slice (a guard lets that call through unchanged) and joins the two.
    /// A few texts write the formatter structs into a KleiStringBuilder directly (geyser emission, Ice Liquefier melt
    /// rate, Mechanical Surfboard, Vertical Wind Tunnel, diamond drill): those cannot be reached from here, because
    /// KleiStringBuilder is a ref struct built against netstandard 2.1 that this mod cannot name. Texts written without a
    /// formatter (the radiation overlay's "Rads per cycle") stay as they are too.
    /// A rate with its unit suffix hidden is left alone: its time suffix is hidden too, so the pair would read as two bare
    /// numbers.
    /// </summary>
    [FeatureInfo(FeatureCategory.Information, "sprite:icon_category_food|sprite:overlay_materials", IdeaBy = "Sgt_Imalas", IdeaMod = "Unified Rate Formatting")]
    internal sealed class UnifiedRates : Feature
    {
        /// <summary>Units per second below 0.01 (a few per cycle): four decimals instead of the standard two.</summary>
        private const string SmallFormat = "#,##0.####";

        private static UnifiedRates instance;

        /// <summary>True while a postfix calls its function for the other half, so that call returns the plain text.</summary>
        [ThreadStatic]
        private static bool writing;

        public UnifiedRates()
        {
            instance = this;
        }

        public override string Id => "UnifiedRates";

        public override string[] ConflictingMods => new[] { "MultiTimeDisplays" };

        public override bool IsWanted(Options options) => options.UnifiedRates;

        protected override void InstallPatches()
        {
            Type slice = typeof(GameUtil.TimeSlice);
            Postfix(AccessTools.Method(typeof(GameUtil), nameof(GameUtil.GetFormattedMass),
                    new[] { typeof(float), slice, typeof(GameUtil.MetricMassFormat), typeof(bool), typeof(string) }),
                nameof(Mass_Postfix), "GameUtil.GetFormattedMass");
            Postfix(AccessTools.Method(typeof(GameUtil), nameof(GameUtil.GetFormattedUnits),
                    new[] { typeof(float), slice, typeof(bool), typeof(string) }),
                nameof(Units_Postfix), "GameUtil.GetFormattedUnits");
            Postfix(AccessTools.Method(typeof(GameUtil), nameof(GameUtil.GetFormattedCalories),
                    new[] { typeof(float), typeof(bool), slice, typeof(bool) }),
                nameof(Calories_Postfix), "GameUtil.GetFormattedCalories");
            Postfix(AccessTools.Method(typeof(GameUtil), nameof(GameUtil.GetFormattedRads), new[] { typeof(float), slice }),
                nameof(Rads_Postfix), "GameUtil.GetFormattedRads");
        }

        /// <summary>Whether a text with this time slice gets both rates: feature on, a rate, and not our own call.</summary>
        private static bool Wants(GameUtil.TimeSlice timeSlice)
        {
            return !writing && instance.Active
                && (timeSlice == GameUtil.TimeSlice.PerSecond || timeSlice == GameUtil.TimeSlice.PerCycle);
        }

        private static GameUtil.TimeSlice Other(GameUtil.TimeSlice timeSlice)
        {
            return timeSlice == GameUtil.TimeSlice.PerSecond ? GameUtil.TimeSlice.PerCycle : GameUtil.TimeSlice.PerSecond;
        }

        /// <summary>"rate (other)" for a per-second rate, "(other) rate" for a per-cycle one: per second always first.</summary>
        private static string Join(string rate, string other, GameUtil.TimeSlice timeSlice)
        {
            return timeSlice == GameUtil.TimeSlice.PerSecond ? rate + " (" + other + ")" : "(" + other + ") " + rate;
        }

        private static void Mass_Postfix(float mass, GameUtil.TimeSlice timeSlice, GameUtil.MetricMassFormat massFormat,
            bool includeSuffix, string floatFormat, ref string __result)
        {
            if (!includeSuffix || float.IsInfinity(mass) || mass == float.MinValue || !Wants(timeSlice))
            {
                return;
            }
            writing = true;
            try
            {
                __result = Join(__result, GameUtil.GetFormattedMass(mass, Other(timeSlice), massFormat, includeSuffix, floatFormat), timeSlice);
            }
            catch (Exception e)
            {
                Log.WarnOnce("UnifiedRates.Mass", e);
            }
            finally
            {
                writing = false;
            }
        }

        private static void Units_Postfix(float units, GameUtil.TimeSlice timeSlice, bool displaySuffix,
            string floatFormatOverride, ref string __result)
        {
            if (!Wants(timeSlice))
            {
                return;
            }
            writing = true;
            try
            {
                // The value is per second; a few units per cycle are thousandths per second, which the standard
                // format rounds to 0.
                string format = floatFormatOverride;
                if (string.IsNullOrEmpty(format) && units != 0f && Math.Abs(units) < 0.01f)
                {
                    format = SmallFormat;
                }
                if (timeSlice == GameUtil.TimeSlice.PerSecond)
                {
                    __result = Join(GameUtil.GetFormattedUnits(units, timeSlice, displaySuffix, format),
                        GameUtil.GetFormattedUnits(units, GameUtil.TimeSlice.PerCycle, displaySuffix, floatFormatOverride), timeSlice);
                }
                else
                {
                    __result = Join(__result, GameUtil.GetFormattedUnits(units, GameUtil.TimeSlice.PerSecond, displaySuffix, format), timeSlice);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("UnifiedRates.Units", e);
            }
            finally
            {
                writing = false;
            }
        }

        private static void Calories_Postfix(float calories, bool showSuffix, GameUtil.TimeSlice timeSlice, bool forceKcal,
            ref string __result)
        {
            if (!showSuffix || !Wants(timeSlice))
            {
                return;
            }
            writing = true;
            try
            {
                __result = Join(__result, GameUtil.GetFormattedCalories(calories, showSuffix, Other(timeSlice), forceKcal), timeSlice);
            }
            catch (Exception e)
            {
                Log.WarnOnce("UnifiedRates.Calories", e);
            }
            finally
            {
                writing = false;
            }
        }

        private static void Rads_Postfix(float rads, GameUtil.TimeSlice timeSlice, ref string __result)
        {
            if (!Wants(timeSlice))
            {
                return;
            }
            writing = true;
            try
            {
                __result = Join(__result, GameUtil.GetFormattedRads(rads, Other(timeSlice)), timeSlice);
            }
            catch (Exception e)
            {
                Log.WarnOnce("UnifiedRates.Rads", e);
            }
            finally
            {
                writing = false;
            }
        }
    }
}
