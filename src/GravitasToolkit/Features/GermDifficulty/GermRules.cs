using System;
using System.Collections.Generic;
using Klei.AI;
using Klei.AI.DiseaseGrowthRules;

namespace GravitasToolkit.Features
{
    /// <summary>The colony's Germs level (the "Germs" game setting). Default is the base game.</summary>
    internal enum GermLevel
    {
        Default,
        Hardy,
        Virulent,
    }

    /// <summary>
    /// What each Germs level changes, as data, and the database edits that apply it. Every table is indexed by
    /// <see cref="GermLevel"/> (Default, Hardy, Virulent); Default is always the base game's value.
    ///
    /// Growth rules are changed on the germ's own rule objects (so the codex shows the true half-lives) and folded again
    /// into its per-element arrays, which items, buildings and pipes read live; cells get them when the disease table is
    /// sent to the native sim. Germs and sicknesses are matched by id: a missing id is skipped, and every germ or
    /// sickness not named here keeps its rules (the set of germs is open).
    /// </summary>
    internal static class GermRules
    {
        /// <summary>A rule of one germ whose half-life (seconds; negative = growth) a level changes.</summary>
        internal sealed class HalfLife
        {
            public readonly string Germ;
            public readonly Func<GrowthRule, bool> Growth;
            public readonly Func<ExposureRule, bool> Exposure;
            public readonly float[] Seconds;

            public HalfLife(string germ, Func<GrowthRule, bool> growth, Func<ExposureRule, bool> exposure, float hardy, float virulent)
            {
                Germ = germ;
                Growth = growth;
                Exposure = exposure;
                Seconds = new[] { float.NaN, hardy, virulent };
            }
        }

        /// <summary>Slimelung in Oxygen cells and objects: 2 cycles, then 5 (Klei's value on solids and in a breath), then 10.</summary>
        internal static readonly HalfLife SlimeInOxygen = new HalfLife("SlimeLung",
            r => r is ElementGrowthRule e && e.element == SimHashes.Oxygen, null, 3000f, 6000f);

        /// <summary>Slimelung in every liquid (the game's liquid-state rule): sieves and electrolysers keep it longer.</summary>
        internal static readonly HalfLife SlimeInLiquid = new HalfLife("SlimeLung",
            r => r is StateGrowthRule s && s.state == Element.State.Liquid, null, 2000f, 3000f);

        /// <summary>Slimelung on a Duplicant standing in Oxygen (an exposure rule): up to Klei's "slow" 12,000 s.</summary>
        internal static readonly HalfLife SlimeOnBodyInOxygen = new HalfLife("SlimeLung",
            null, r => r is ElementExposureRule e && e.element == SimHashes.Oxygen, 6000f, 12000f);

        /// <summary>Food Poisoning growth on food (the Edible tag rule): doubles in 20 cycles, then 10, then 5. Cold still kills it.</summary>
        internal static readonly HalfLife FoodGermsOnFood = new HalfLife("FoodPoisoning",
            r => r is TagGrowthRule t && t.tag == GameTags.Edible, null, -6000f, -3000f);

        private static readonly HalfLife[] halfLives = { SlimeInOxygen, SlimeInLiquid, SlimeOnBodyInOxygen, FoodGermsOnFood };

        /// <summary>Food Poisoning (the sickness), by id: length in seconds (2 and 2.5 cycles).</summary>
        internal const string FoodSicknessId = "FoodSickness";
        internal static readonly float[] FoodSicknessSeconds = { float.NaN, 1200f, 1500f };

        /// <summary>Food Poisoning's stamina drain per cycle (vanilla -30; -50 is Klei's Major radiation step).</summary>
        internal static readonly float[] FoodSicknessStaminaPerCycle = { float.NaN, -40f, -50f };

        /// <summary>Recovery speed of an untreated pathogen sickness (not doctored), Minor and Major.</summary>
        internal static readonly float[] UntreatedMinorCure = { 1f, 1f / 2f, 1f / 3f };
        internal static readonly float[] UntreatedMajorCure = { 1f, 3f / 4f, 2f / 3f };

        /// <summary>Germs of its own sickness a sick body grows to, per kg of body (0 = none).</summary>
        internal static readonly float[] SickBodyGermsPerKg = { 0f, 100f, 400f };

        /// <summary>Share of the germs a plant drank during its growth that its harvest carries.</summary>
        internal static readonly float[] IrrigationShare = { 0f, 0.001f, 0.01f };

        /// <summary>Wading in germy liquid puts its germs on the Duplicant.</summary>
        internal static readonly bool[] WadingPicksUpGerms = { false, false, true };

        /// <summary>Multiplier on the germs biomes are generated with (template cells keep theirs).</summary>
        internal static readonly float[] WorldgenGerms = { 1f, 2f, 3f };

        // ---- Database snapshot ------------------------------------------------------------------

        private sealed class DiseaseState
        {
            public Disease Disease;
            public ElemGrowthInfo[] Growth;
            public ElemExposureInfo[] Exposure;
            public float?[] GrowthHalfLives;
            public float?[] ExposureHalfLives;
        }

        private sealed class SicknessState
        {
            public Sickness Sickness;
            public float Duration;
            public AttributeModifier Stamina;
            public float StaminaValue;
        }

        private static List<DiseaseState> diseases;
        private static SicknessState foodSickness;

        /// <summary>
        /// The game's values, taken the first time a level is applied (after every mod finished building the database),
        /// so restoring them undoes only this feature.
        /// </summary>
        internal static void EnsureSnapshot()
        {
            if (diseases != null)
            {
                return;
            }
            diseases = new List<DiseaseState>();
            foreach (Disease d in Db.Get().Diseases.resources)
            {
                DiseaseState s = new DiseaseState
                {
                    Disease = d,
                    Growth = (ElemGrowthInfo[])d.elemGrowthInfo.Clone(),
                    Exposure = (ElemExposureInfo[])d.elemExposureInfo.Clone(),
                    GrowthHalfLives = new float?[d.growthRules?.Count ?? 0],
                    ExposureHalfLives = new float?[d.exposureRules?.Count ?? 0],
                };
                for (int i = 0; i < s.GrowthHalfLives.Length; i++)
                {
                    s.GrowthHalfLives[i] = d.growthRules[i].populationHalfLife;
                }
                for (int i = 0; i < s.ExposureHalfLives.Length; i++)
                {
                    s.ExposureHalfLives[i] = d.exposureRules[i].populationHalfLife;
                }
                diseases.Add(s);
            }
            Sickness food = Db.Get().Sicknesses.TryGet(FoodSicknessId);
            if (food != null)
            {
                AttributeModifier stamina = Array.Find(food.GetSicknessComponent<AttributeModifierSickness>()?.Modifers ?? Array.Empty<AttributeModifier>(),
                    m => m.AttributeId == Db.Get().Amounts.Stamina.deltaAttribute.Id);
                foodSickness = new SicknessState { Sickness = food, Duration = food.sicknessDuration, Stamina = stamina, StaminaValue = stamina?.Value ?? 0f };
            }
        }

        /// <summary>Puts every value this class changes back to the game's own; nothing to do before the first apply.</summary>
        internal static void Restore()
        {
            if (diseases == null)
            {
                return;
            }
            foreach (DiseaseState s in diseases)
            {
                Disease d = s.Disease;
                for (int i = 0; i < s.GrowthHalfLives.Length; i++)
                {
                    d.growthRules[i].populationHalfLife = s.GrowthHalfLives[i];
                }
                for (int i = 0; i < s.ExposureHalfLives.Length; i++)
                {
                    d.exposureRules[i].populationHalfLife = s.ExposureHalfLives[i];
                }
                Array.Copy(s.Growth, d.elemGrowthInfo, s.Growth.Length);
                Array.Copy(s.Exposure, d.elemExposureInfo, s.Exposure.Length);
            }
            if (foodSickness != null)
            {
                foodSickness.Sickness.sicknessDuration = foodSickness.Duration;
                foodSickness.Stamina?.SetValue(foodSickness.StaminaValue);
            }
        }

        /// <summary>The game's values, then the level's changes on top. Does not tell the native sim (see GermDifficulty).</summary>
        internal static void Apply(GermLevel level)
        {
            EnsureSnapshot();
            Restore();
            if (level == GermLevel.Default)
            {
                return;
            }
            int l = (int)level;
            foreach (DiseaseState s in diseases)
            {
                bool changed = false;
                foreach (HalfLife h in halfLives)
                {
                    if (h.Germ != s.Disease.Id)
                    {
                        continue;
                    }
                    for (int i = 0; h.Growth != null && i < s.GrowthHalfLives.Length; i++)
                    {
                        if (h.Growth(s.Disease.growthRules[i]))
                        {
                            s.Disease.growthRules[i].populationHalfLife = h.Seconds[l];
                            changed = true;
                        }
                    }
                    for (int i = 0; h.Exposure != null && i < s.ExposureHalfLives.Length; i++)
                    {
                        if (h.Exposure(s.Disease.exposureRules[i]))
                        {
                            s.Disease.exposureRules[i].populationHalfLife = h.Seconds[l];
                            changed = true;
                        }
                    }
                }
                if (changed)
                {
                    // The arrays already hold every rule; applying all of them again in order puts the changed ones in
                    // and lets the rules after them win where they did before.
                    foreach (GrowthRule r in s.Disease.growthRules)
                    {
                        r.Apply(s.Disease.elemGrowthInfo);
                    }
                    foreach (ExposureRule r in s.Disease.exposureRules)
                    {
                        r.Apply(s.Disease.elemExposureInfo);
                    }
                }
            }
            if (foodSickness != null)
            {
                foodSickness.Sickness.sicknessDuration = FoodSicknessSeconds[l];
                foodSickness.Stamina?.SetValue(FoodSicknessStaminaPerCycle[l] / Constants.SECONDS_PER_CYCLE);
            }
        }

        /// <summary>A half-life at a level: the level's value, or the game's own for Default (NaN when the germ is absent).</summary>
        internal static float Seconds(HalfLife h, GermLevel level)
        {
            if (level != GermLevel.Default)
            {
                return h.Seconds[(int)level];
            }
            EnsureSnapshot();
            foreach (DiseaseState s in diseases)
            {
                if (s.Disease.Id != h.Germ)
                {
                    continue;
                }
                for (int i = 0; h.Growth != null && i < s.GrowthHalfLives.Length; i++)
                {
                    if (h.Growth(s.Disease.growthRules[i]) && s.GrowthHalfLives[i].HasValue)
                    {
                        return s.GrowthHalfLives[i].Value;
                    }
                }
                for (int i = 0; h.Exposure != null && i < s.ExposureHalfLives.Length; i++)
                {
                    if (h.Exposure(s.Disease.exposureRules[i]) && s.ExposureHalfLives[i].HasValue)
                    {
                        return s.ExposureHalfLives[i].Value;
                    }
                }
            }
            return float.NaN;
        }

        /// <summary>Food Poisoning's length at a level in seconds, the game's own for Default (NaN when absent).</summary>
        internal static float FoodSicknessLength(GermLevel level)
        {
            EnsureSnapshot();
            return level != GermLevel.Default ? FoodSicknessSeconds[(int)level] : foodSickness?.Duration ?? float.NaN;
        }
    }
}
