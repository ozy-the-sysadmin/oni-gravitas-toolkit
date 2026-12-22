using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using Klei.AI;
using TUNING;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// A germ type whose absorption is tracked: an illness germ, with the numbers derived from its exposure entry, or a
    /// contaminant (<see cref="Contaminant"/>, no illness: radiation germs), with the numbers of its data entry.
    /// </summary>
    internal sealed class AbsorbedGerm
    {
        /// <summary>Position in <see cref="AbsorbedGermRules.All"/>, the index of the per-germ arrays of the UI and components.</summary>
        public int Index;
        public byte DiseaseIndex;
        public Disease Disease;
        /// <summary>The game's exposure entry; may be null for a contaminant.</summary>
        public ExposureType Exposure;

        /// <summary>The illness it causes; null for a contaminant.</summary>
        public Sickness Sickness;

        /// <summary>Set for a germ that makes no illness but harms once absorbed (Internal Contamination).</summary>
        public Contaminant Contaminant;

        /// <summary>The vanilla resistance rating the share curve starts from (r0 in the design).</summary>
        public float BaseRating;

        /// <summary>Germs absorbed that make a Duplicant sick at the Default level (two significant figures).</summary>
        public float DefaultThreshold;

        /// <summary>The reference dose the threshold is calibrated on; at Default also the most absorbed in one cycle.</summary>
        public float ReferenceDose;

        /// <summary>Caught by breathing: the hover card shows the inhaled rate.</summary>
        public bool Inhaled;

        /// <summary>Caught by eating or contact: germs on the body are taken in at Hardy and Virulent.</summary>
        public bool FromSkin;

        /// <summary>The key of this germ's line in the Details tab's immune system panel.</summary>
        public string ImmuneLabelKey;

        public HashedString Id => Disease.id;

        /// <summary>The germ's name without the codex link the game wraps it in.</summary>
        public string Name => STRINGS.UI.StripLinkFormatting(GermSensorFilter.GermName(Disease));

        /// <summary>The illness's name without its codex link (a contaminant's condition: "Internal Contamination").</summary>
        public string SicknessName => Sickness != null ? STRINGS.UI.StripLinkFormatting(Sickness.Name) : Contaminant.Name;

        /// <summary>The illness's severity; a contaminant counts as major.</summary>
        public Sickness.Severity Severity => Sickness != null ? Sickness.severity : Sickness.Severity.Major;

        /// <summary>Absorbed at this level: an illness germ always, a contaminant only where its data gives a threshold.</summary>
        public bool TrackedAt(GermLevel level) => Contaminant == null || Threshold(level) > 0f;

        /// <summary>False for a contaminant while the Internal Contamination setting is off.</summary>
        public bool Enabled => Contaminant == null || Options.Instance.GermsAbsorbedContamination;

        /// <summary>Taken in through this way: an illness's own vectors; a contaminant by any.</summary>
        public bool Takes(Sickness.InfectionVector vector) => Sickness == null || Sickness.infectionVectors.Contains(vector);

        /// <summary>The illness's stages (its own, or the generic ones of a germ from another mod).</summary>
        public IllnessStages Stages => IllnessStageTable.For(Sickness);

        /// <summary>
        /// The level's threshold: sick from it (an illness, times the player's setting), contaminated from it (a contaminant;
        /// 0 where not tracked).
        /// </summary>
        public float Threshold(GermLevel level) => Contaminant != null ? (Enabled ? Contaminant.Threshold[(int)level] : 0f)
            : AbsorbedGermRules.TwoFigures(DefaultThreshold * AbsorbedGermRules.ThresholdScale[(int)level] * (Options.Instance.GermsAbsorbedThreshold / 100f));

        /// <summary>Absorbed germs stop rising there: 3 thresholds, a contaminant where it adds its most rads.</summary>
        public float Cap(GermLevel level, float threshold) => Contaminant != null ? Contaminant.Cap(level) : threshold * AbsorbedGermRules.CapInThresholds;

        /// <summary>
        /// The most absorbed in one cycle: at Default an illness germ's reference dose, the dose of the game's highest
        /// exposure tier, so no exposure makes a Duplicant sick sooner than the game's odds; no limit on Hardy and Virulent.
        /// </summary>
        public float CycleLimit(GermLevel level) => level == GermLevel.Default && Contaminant == null ? ReferenceDose : float.PositiveInfinity;

        /// <summary>Germs of one meal, drink or tube ride (or of one standard breath) that are not absorbed.</summary>
        public float Floor(GermLevel level) => (Contaminant != null ? Contaminant.FloorGerms : Exposure.exposure_threshold) * AbsorbedGermRules.FloorScale[(int)level];

        /// <summary>The floor of a breath as a concentration: air at or below it gives nothing (Slimelung at Default: 5,000/kg).</summary>
        public float FloorPerKg(GermLevel level) => Floor(level) * AbsorbedGermRules.BreathsPerSecond / AbsorbedGermRules.BaseBreathPerSecond;

        /// <summary>Share of the germs taken in that is absorbed, for a Germ Resistance total: the ratio of the game's contraction chances.</summary>
        public float Share(float resistance)
        {
            if (Contaminant != null)
            {
                // Not a pathogen: the immune system does not stop it (Radiation Resistance acts on its rads instead).
                return 1f;
            }
            float baseChance = GermExposureMonitor.GetContractionChance(BaseRating);
            return baseChance <= 0f ? 0f : GermExposureMonitor.GetContractionChance(BaseRating + resistance) / baseChance;
        }
    }

    /// <summary>
    /// The germs Germs Absorbed tracks and its numbers. Tracked: every germ with an exposure entry that names a sickness
    /// and does not infect at once (base game: Food Poisoning, Slimelung, Zombie Spores; a germ another mod adds with such
    /// an entry too), read from the game's tables after the database is built; then the contaminants of
    /// <see cref="Contaminant.All"/> present in the game (radiation germs with Spaced Out: Internal Contamination, Hardy
    /// and Virulent only). Allergies and Smelled Flowers (infect at once) and other germs without a sickness keep the
    /// game's rules.
    ///
    /// The Default threshold makes a Duplicant who takes the game's reference dose every cycle fall sick, on average, as
    /// late as the game's odds say (1 / chance cycles), given the clearance:
    /// T = dose x (1 - (1 - q) ^ (1 / chance)) / q, q = average clearance per cycle, rounded to two figures. Reference
    /// dose: inhaled 35 s (the game reaches its highest exposure tier in 35 s) in gas at 10,000 germs/kg; eaten one Mush
    /// Bar (1,000 germs, the Microbe Musher's). Hardy and Virulent scale it by Klei's steps of the Disease setting (about
    /// x2/3 and x1/2), and the player's setting scales the result. At Default a cycle absorbs at most the reference dose (<see cref="AbsorbedGerm.CycleLimit"/>). Each
    /// Duplicant's thresholds are the level's times its own constitution, drawn once within <see cref="Spread"/>, so a
    /// crew exposed together does not fall sick on the same morning.
    /// </summary>
    internal static class AbsorbedGermRules
    {
        public const float ClearancePerCycle = 0.05f;
        public const float AsleepClearance = 3f;
        public const float DoctoredClearance = 5f;

        /// <summary>Absorbed germs stop rising at three thresholds.</summary>
        public const float CapInThresholds = 3f;

        /// <summary>Status line while not sick: shown when germs were absorbed in this many seconds, or from half the threshold.</summary>
        public const float RecentSeconds = 10f;
        public const float StatusFromShare = 0.5f;

        /// <summary>From this share of the threshold the status line turns yellow and the Duplicant counts as at risk.</summary>
        public const float AtRiskShare = 0.75f;

        /// <summary>A Duplicant's constitution scales its thresholds by 1 ± this at most.</summary>
        public const float Spread = 0.15f;

        internal static readonly float[] ThresholdScale = { 1f, 2f / 3f, 0.5f };
        internal static readonly float[] FloorScale = { 1f, 0.5f, 0.25f };

        /// <summary>Share of a tracked germ on the body taken in per second (hand to mouth).</summary>
        internal static readonly float[] SkinSharePerSecond = { 0f, 0.0001f, 0.0003f };

        /// <summary>The highest illness stage at each level: Default keeps the game's illness, Hardy stops at 2.</summary>
        internal static readonly int[] HighestStage = { 1, 2, 4 };

        /// <summary>While sick and not doctored, absorbed germs grow by this share of the threshold a cycle...</summary>
        internal static readonly float[] GrowthPerCycle = { 0f, 0.1f, 0.2f };

        /// <summary>...up to this many thresholds (growth alone reaches stage 2 on Hardy and stage 3 on Virulent).</summary>
        internal static readonly float[] GrowthCap = { 1f, 1.5f, 2f };

        /// <summary>Absorbed germs, in thresholds, from which stage 2 and stage 3 begin.</summary>
        public const float Stage2At = 1.5f;
        public const float Stage3At = 2f;

        /// <summary>Seconds at stage 3 or 4 without treatment before stage 4 (a lethal illness).</summary>
        public const float Stage4After = Constants.SECONDS_PER_CYCLE;

        /// <summary>Seconds at stage 3 or 4 without treatment before death; infinite while untreated illness cannot kill.</summary>
        public static float DeathAfter => Options.Instance.GermsAbsorbedDeath
            ? Options.Instance.GermsAbsorbedDeathCycles * Constants.SECONDS_PER_CYCLE : float.PositiveInfinity;

        /// <summary>The death time of a colony saved without one.</summary>
        public const float UsualDeathAfter = 3f * Constants.SECONDS_PER_CYCLE;

        /// <summary>Seconds before death from which the stage-4 notification becomes the last warning.</summary>
        public const float LastWarning = Constants.SECONDS_PER_CYCLE;

        /// <summary>The lowest illness stage that raises an alert, by <see cref="IllnessAlerts"/>.</summary>
        internal static readonly int[] AlertFrom = { 2, 3, 4 };

        /// <summary>Breaths a second: the breather consumes air every 200 ms.</summary>
        public const float BreathsPerSecond = 5f;

        /// <summary>Air a Duplicant breathes a second at the base rate (kg).</summary>
        public static float BaseBreathPerSecond => DUPLICANTSTATS.STANDARD.BaseStats.OXYGEN_USED_PER_SECOND;

        private const float ReferenceSeconds = 35f;
        private const float ReferenceGasGermsPerKg = 10000f;
        private const float ReferenceMealGerms = 1000f;

        /// <summary>The game's digestion rating bonus for the lowest exposure tier: one germy meal adds the tier-1 chance.</summary>
        private const float DigestionTierBonus = 3f;

        /// <summary>Average clearance per cycle on the default schedule (3 of 24 blocks asleep).</summary>
        private const float AverageClearance = ClearancePerCycle * (21f + AsleepClearance * 3f) / 24f;

        private static List<AbsorbedGerm> all;
        private static AbsorbedGerm[] byDiseaseIndex;

        /// <summary>The tracked germs, built from the database on first use in a session.</summary>
        public static List<AbsorbedGerm> All
        {
            get
            {
                if (all == null)
                {
                    Build();
                }
                return all;
            }
        }

        /// <summary>The tracked germ of a disease index, or null (index 255 or an untracked germ).</summary>
        public static AbsorbedGerm ForIndex(byte diseaseIndex)
        {
            if (all == null)
            {
                Build();
            }
            return diseaseIndex < byDiseaseIndex.Length ? byDiseaseIndex[diseaseIndex] : null;
        }

        public static bool IsTracked(ExposureType exposure)
        {
            List<AbsorbedGerm> germs = All;
            GermLevel level = GermDifficulty.Level;
            for (int i = 0; i < germs.Count; i++)
            {
                if (germs[i].Exposure == exposure && germs[i].TrackedAt(level))
                {
                    return true;
                }
            }
            return false;
        }

        private static void Build()
        {
            Db db = Db.Get();
            all = new List<AbsorbedGerm>();
            byDiseaseIndex = new AbsorbedGerm[db.Diseases.Count];
            foreach (ExposureType exposure in GERM_EXPOSURE.TYPES)
            {
                if (exposure == null || exposure.sickness_id == null || exposure.infect_immediately)
                {
                    continue;
                }
                Disease disease = db.Diseases.TryGet(exposure.germ_id);
                Sickness sickness = db.Sicknesses.TryGet(exposure.sickness_id);
                if (disease == null || sickness == null || sickness.infectionVectors == null)
                {
                    continue;
                }
                int diseaseIndex = db.Diseases.GetIndex(disease.id);
                if (diseaseIndex < 0 || diseaseIndex >= byDiseaseIndex.Length || byDiseaseIndex[diseaseIndex] != null)
                {
                    continue;
                }
                List<Sickness.InfectionVector> vectors = sickness.infectionVectors;
                bool inhaled = vectors.Contains(Sickness.InfectionVector.Inhalation);
                bool eatenOnly = !inhaled && !vectors.Contains(Sickness.InfectionVector.Contact);
                AbsorbedGerm germ = new AbsorbedGerm
                {
                    Index = all.Count,
                    DiseaseIndex = (byte)diseaseIndex,
                    Disease = disease,
                    Exposure = exposure,
                    Sickness = sickness,
                    BaseRating = exposure.base_resistance + (eatenOnly ? DigestionTierBonus : 0f),
                    Inhaled = inhaled,
                    FromSkin = vectors.Contains(Sickness.InfectionVector.Digestion) || vectors.Contains(Sickness.InfectionVector.Contact),
                    ImmuneLabelKey = "disease_" + disease.Id,
                };
                float floor = exposure.exposure_threshold;
                float dose = eatenOnly
                    ? ReferenceMealGerms - floor
                    : ReferenceSeconds * (BaseBreathPerSecond * ReferenceGasGermsPerKg - BreathsPerSecond * floor);
                float chance = GermExposureMonitor.GetContractionChance(germ.BaseRating);
                germ.ReferenceDose = Math.Max(1f, dose);
                germ.DefaultThreshold = TwoFigures(germ.ReferenceDose
                    * (1f - (float)Math.Pow(1f - AverageClearance, 1f / Math.Max(chance, 0.001f))) / AverageClearance);
                byDiseaseIndex[diseaseIndex] = germ;
                all.Add(germ);
            }
            foreach (Contaminant contaminant in Contaminant.All)
            {
                Disease disease = db.Diseases.TryGet(contaminant.GermId);
                int diseaseIndex = disease != null ? db.Diseases.GetIndex(disease.id) : -1;
                if (diseaseIndex < 0 || diseaseIndex >= byDiseaseIndex.Length || byDiseaseIndex[diseaseIndex] != null || !contaminant.Available())
                {
                    // Absent (radiation off, no Spaced Out), or another mod gave the germ an illness, which then wins.
                    continue;
                }
                AbsorbedGerm germ = new AbsorbedGerm
                {
                    Index = all.Count,
                    DiseaseIndex = (byte)diseaseIndex,
                    Disease = disease,
                    Exposure = FindExposure(disease.Id),
                    Contaminant = contaminant,
                    Inhaled = true,
                    FromSkin = true,
                    ImmuneLabelKey = "disease_" + disease.Id,
                };
                byDiseaseIndex[diseaseIndex] = germ;
                all.Add(germ);
            }
            Log.Info("germs absorbed: " + all.Count + " germ types tracked");
        }

        /// <summary>The game's exposure entry of a germ, if it has one (radiation germs have one with no illness).</summary>
        private static ExposureType FindExposure(string germId)
        {
            foreach (ExposureType exposure in GERM_EXPOSURE.TYPES)
            {
                if (exposure != null && exposure.germ_id == germId)
                {
                    return exposure;
                }
            }
            return null;
        }

        /// <summary>Rounded to two significant figures, halves up.</summary>
        internal static float TwoFigures(float value)
        {
            if (value <= 0f)
            {
                return 0f;
            }
            double step = Math.Pow(10.0, Math.Floor(Math.Log10(value)) - 1.0);
            return (float)(Math.Round(value / step, MidpointRounding.AwayFromZero) * step);
        }
    }
}
