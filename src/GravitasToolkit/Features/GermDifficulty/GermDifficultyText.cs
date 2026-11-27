using System;
using TUNING;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Texts of the Germs world setting: its row in the game's settings screen and in the New colony window, and the
    /// "?" table of that window, whose numbers are read from <see cref="GermRules"/> (the game's own for Default).
    /// </summary>
    internal static class GermDifficultyText
    {
        public static LocString Name = "Germs";
        public static LocString Tooltip = "How long germs live, where they travel and what an untreated sickness costs";
        public static LocString LevelDefault = "Default";
        public static LocString LevelDefaultTooltip = "Germs behave as usual";
        public static LocString LevelHardy = "Hardy";
        public static LocString LevelHardyTooltip = "Germs linger longer and the sick need care";
        public static LocString LevelVirulent = "Virulent";
        public static LocString LevelVirulentTooltip = "Germs linger, spread through food and water, and the untreated suffer";

        public static LocString HelpIntro = "How long germs live, where they travel and what an untreated sickness costs.";
        public static LocString RowSlimeInOxygen = "Slimelung half-life in oxygen";
        public static LocString RowFoodGerms = "Germs on warm food double in";
        public static LocString RowUntreated = "Untreated sickness lasts";
        public static LocString RowFoodPoisoning = "Food Poisoning";
        public static LocString RowPatientCarries = "Food Poisoning patient carries";
        public static LocString RowIrrigation = "Irrigation germs reaching the harvest";
        public static LocString RowWading = "Wading picks up germs";
        public static LocString RowWorldgen = "Germs at the start";
        public static LocString CyclesFormat = "{0} cycles";
        public static LocString TimesFormat = "×{0}";
        public static LocString PercentFormat = "{0} %";
        public static LocString Yes = "yes";
        public static LocString No = "no";
        public static LocString HelpStacks = "Stacks with Disease.";
        public static LocString HelpIronGut = "Iron Gut stays immune.";
        public static LocString HelpTreated = "A doctor or medicine cures at the usual speed; Zombie Spores untreated lasts {0} and {1}.";

        private static readonly GermLevel[] Levels = { GermLevel.Default, GermLevel.Hardy, GermLevel.Virulent };

        /// <summary>One row per part, one column per level (Default, Hardy, Virulent); the Default column carries the unit.</summary>
        internal static string[][] HelpRows()
        {
            float bodyKg = DUPLICANTSTATS.STANDARD.BaseStats.DEFAULT_MASS;
            return new[]
            {
                Row(RowSlimeInOxygen, l => Cycles(GermRules.Seconds(GermRules.SlimeInOxygen, l), l)),
                Row(RowFoodGerms, l => Cycles(-GermRules.Seconds(GermRules.FoodGermsOnFood, l), l)),
                Row(RowUntreated, l => Times(1f / GermRules.UntreatedMinorCure[(int)l])),
                Row(RowFoodPoisoning, l => Cycles(GermRules.FoodSicknessLength(l), l)),
                Row(RowPatientCarries, l => Number(GermRules.SickBodyGermsPerKg[(int)l] * bodyKg)),
                Row(RowIrrigation, l => GermRules.IrrigationShare[(int)l] == 0f ? Number(0f) : string.Format(PercentFormat, Number(GermRules.IrrigationShare[(int)l] * 100f))),
                Row(RowWading, l => GermRules.WadingPicksUpGerms[(int)l] ? Yes : No),
                Row(RowWorldgen, l => Times(GermRules.WorldgenGerms[(int)l])),
            };
        }

        /// <summary>The lines under the table.</summary>
        internal static string HelpAfter()
        {
            string treated = string.Format(HelpTreated,
                Times(1f / GermRules.UntreatedMajorCure[(int)GermLevel.Hardy]), Times(1f / GermRules.UntreatedMajorCure[(int)GermLevel.Virulent]));
            return HelpStacks + " " + HelpIronGut + " " + treated;
        }

        private static string[] Row(string label, Func<GermLevel, string> value)
        {
            string[] row = new string[Levels.Length + 1];
            row[0] = label;
            for (int i = 0; i < Levels.Length; i++)
            {
                row[i + 1] = value(Levels[i]);
            }
            return row;
        }

        private static string Cycles(float seconds, GermLevel level)
        {
            string n = Number(seconds / Constants.SECONDS_PER_CYCLE);
            return level == GermLevel.Default ? string.Format(CyclesFormat, n) : n;
        }

        private static string Times(float factor) => string.Format(TimesFormat, Number(factor));

        private static string Number(float value) => float.IsNaN(value) ? "-" : GameUtil.FloatToString(value, "#,0.##");
    }
}
