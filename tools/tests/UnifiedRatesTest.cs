// UnifiedRates: every per-second rate also shows per cycle and the other way round.
// arg: steps separated by ';' (default "off;on;kinds;small;plain;tags;offagain")
//   off       option off: the game's own text
//   on        per second: "rate (per cycle)"; per cycle: "(per second) rate"
//   kinds     units, calories and rads joined the same way
//   small     a unit per cycle shows its per-second value with four decimals, not 0
//   plain     no time slice, or the unit suffix hidden: unchanged
//   tags      GetFormattedByTag (mass, units and calories items) joined once, not twice
//   offagain  option off gives back the single rate at once
using System.Collections;
using System.Text;
using GravitasToolkit.Core;

namespace OniTests
{
    public static class UnifiedRatesTest
    {
        const GameUtil.TimeSlice S = GameUtil.TimeSlice.PerSecond;
        const GameUtil.TimeSlice C = GameUtil.TimeSlice.PerCycle;

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("UnifiedRates", o);
            bool was = Options.Instance.UnifiedRates;
            string massS = null, massC = null, unitS = null, unitC = null, kcalS = null, kcalC = null, radS = null, radC = null;
            string oxygenC = null, rationS = null;
            try
            {
                foreach (string step in (string.IsNullOrEmpty(arg) ? "off;on;kinds;small;plain;tags;offagain" : arg).Split(';'))
                {
                    switch (step)
                    {
                        case "off":
                            TestLab.SetOpt("UnifiedRates=False", o);
                            yield return Kit.Frames(2);
                            massS = GameUtil.GetFormattedMass(1.25f, S);
                            massC = GameUtil.GetFormattedMass(1.25f, C);
                            unitS = GameUtil.GetFormattedUnits(0.5f, S);
                            unitC = GameUtil.GetFormattedUnits(0.5f, C);
                            kcalS = GameUtil.GetFormattedCalories(1666.67f, S);
                            kcalC = GameUtil.GetFormattedCalories(1666.67f, C);
                            radS = GameUtil.GetFormattedRads(0.2f, S);
                            radC = GameUtil.GetFormattedRads(0.2f, C);
                            oxygenC = GameUtil.GetFormattedByTag(SimHashes.Oxygen.CreateTag(), 0.1f, C);
                            rationS = GameUtil.GetFormattedByTag("FieldRation", 0.001f, S);
                            r.Info("off: " + massS + " | " + massC + " | " + unitS + " | " + kcalC + " | " + radC + " | " + oxygenC + " | " + rationS);
                            r.Check(!massS.Contains("("), "off: plain per second");
                            break;
                        case "on":
                            TestLab.SetOpt("UnifiedRates=True", o);
                            yield return Kit.Frames(2);
                            r.Equal(massS + " (" + massC + ")", GameUtil.GetFormattedMass(1.25f, S), "mass per second");
                            r.Equal("(" + massS + ") " + massC, GameUtil.GetFormattedMass(1.25f, C), "mass per cycle");
                            break;
                        case "kinds":
                            r.Equal(unitS + " (" + unitC + ")", GameUtil.GetFormattedUnits(0.5f, S), "units");
                            r.Equal("(" + kcalS + ") " + kcalC, GameUtil.GetFormattedCalories(1666.67f, C), "calories");
                            r.Equal(radS + " (" + radC + ")", GameUtil.GetFormattedRads(0.2f, S), "rads");
                            break;
                        case "small":
                        {
                            string text = GameUtil.GetFormattedUnits(1f / 600f, C);
                            r.Info("1 unit per cycle: " + text);
                            r.Check(text.StartsWith("(0.0017"), "per-second part not rounded to 0", text);
                            break;
                        }
                        case "plain":
                            r.Equal(GameUtil.GetFormattedMass(1.25f), GameUtil.GetFormattedMass(1.25f, GameUtil.TimeSlice.None), "no time slice unchanged");
                            r.Check(!GameUtil.GetFormattedMass(1.25f, S, GameUtil.MetricMassFormat.UseThreshold, false).Contains("("), "hidden suffix unchanged");
                            r.Check(!GameUtil.GetFormattedCalories(1666.67f, false, C).Contains("("), "hidden calorie suffix unchanged");
                            break;
                        case "tags":
                        {
                            string oxygen = GameUtil.GetFormattedByTag(SimHashes.Oxygen.CreateTag(), 0.1f, C);
                            string ration = GameUtil.GetFormattedByTag("FieldRation", 0.001f, S);
                            r.Info("by tag: " + oxygen + " | " + ration);
                            r.Check(oxygen.EndsWith(oxygenC) && Count(oxygen, '(') == 1, "mass item joined once");
                            r.Check(ration.StartsWith(rationS) && Count(ration, '(') == 1, "calorie item joined once");
                            break;
                        }
                        case "offagain":
                            TestLab.SetOpt("UnifiedRates=False", o);
                            yield return Kit.Frames(2);
                            r.Equal(massS, GameUtil.GetFormattedMass(1.25f, S), "off again: single rate");
                            break;
                    }
                }
            }
            finally
            {
                TestLab.SetOpt("UnifiedRates=" + was, o);
            }
            r.Summary();
        }

        static int Count(string s, char c)
        {
            int n = 0;
            foreach (char x in s) if (x == c) n++;
            return n;
        }
    }
}
