using System.Collections.Generic;
using Klei.AI;
using TUNING;
using T = GravitasToolkit.Features.GermsAbsorbedText;

namespace GravitasToolkit.Features
{
    /// <summary>One stage (2 to 4) of an illness: its name, its hidden effect and its symptoms.</summary>
    internal sealed class IllnessStage
    {
        public LocString Name;

        /// <summary>Attribute changes on top of the illness's own, applied unsaved while the stage lasts; null for none.</summary>
        public Effect Effect;

        /// <summary>Seconds between two extra coughs or puffs (0: none), with what they release.</summary>
        public float PuffEvery;
        public SimHashes PuffElement;
        public float PuffKg;
        public int PuffGerms;
        public bool PuffSmall;

        /// <summary>Seconds between two vomits (0: none).</summary>
        public float VomitEvery;

        public bool Shamble;

        /// <summary>The shambling look of the last Zombie Spores stage: sickly skin and spots (<see cref="ZombieWalk"/>).</summary>
        public bool Overgrown;

        /// <summary>Seconds from the end of one trance to the next (0: no trance).</summary>
        public float TranceMin;
        public float TranceMax;

        public IllnessStage(LocString name)
        {
            Name = name;
        }
    }

    /// <summary>The stages 2-4 of one illness and what it leaves after a cure.</summary>
    internal sealed class IllnessStages
    {
        /// <summary>Index 2 to 4; 0 and 1 unused (stage 1 is the game's own illness).</summary>
        public readonly IllnessStage[] Stages = new IllnessStage[5];

        /// <summary>The highest stage this illness reaches on any level: 4 kills, 3 never does.</summary>
        public int HighestStage = 4;

        /// <summary>Growth while untreated as a multiple of the level's, Default / Hardy / Virulent.</summary>
        public float[] GrowthScale = { 1f, 1f, 1f };

        public Effect AfterEffect;

        /// <summary>Threshold of the illness's own germ while <see cref="AfterEffect"/> lasts, as a share of the usual one.</summary>
        public float AfterThresholdScale = 1f;

        public bool Lethal => HighestStage >= 4;

        public IllnessStage Stage(int stage) => stage >= 2 && stage <= 4 ? Stages[stage] : null;
    }

    /// <summary>
    /// The illness ladder's data, keyed by sickness id (an open set): Slimelung, Food Poisoning and Zombie Spores have their
    /// own stages and after-effects; any other tracked illness (another mod's germ) gets the generic Severe / Critical /
    /// Dying and no after-effect. Effects are registered in the game's database at its start, whether the option is on or
    /// not, so an after-effect saved in a colony keeps running out while the option is off; none is ever added then.
    ///
    /// | Illness | 2 | 3 | 4 | After (10 / 20 cycles) |
    /// |---|---|---|---|---|
    /// | Slimelung | Clogged Lungs: Athletics -1, Breath -0.25 x the breath rate, coughs twice as often | Drowning in Slime: Athletics -7 (-10 in all), Breath -0.75 x | Choking: as 3 | Scarred Lungs: oxygen +0.025 kg/s, Athletics -1 |
    /// | Food Poisoning | Dysentery: Bladder +1/3 %/s (+400 %/cycle in all), vomits every 200 s | Dehydrated: as 2, Stamina -25 %/cycle, Athletics -10, vomits every 120 s | none: never lethal | Weak Stomach: sick at half the threshold |
    /// | Zombie Spores | Fungal Fog: shambles, Athletics -5 | Spore Trance: as 2, a trance every 150-300 s | Overgrown: as 2, a trance every 120-180 s, 250 spores every 30 s (in a room at 1.8 kg a cell that is under the 250/kg Zombie Spores need, so a puff dies out in about 90 s; in chlorine half go every 10 s) | Fungal Fatigue: Stamina -25 %/cycle, Learning -2 |
    /// | any other | Severe: Athletics -4, Stamina -25 %/cycle | Critical: Athletics -10, the other 10 attributes of Zombie Spores -5 | Dying: as 3 | none |
    ///
    /// Zombie Spores grows at half rate on Hardy and twice on Virulent. No stage refuses work.
    /// </summary>
    internal static class IllnessStageTable
    {
        public const string SlimeSicknessId = "SlimeSickness";
        public const string FoodSicknessId = "FoodSickness";
        public const string ZombieSicknessId = "ZombieSickness";

        /// <summary>Length of a trance once asleep, seconds.</summary>
        public const float TranceShortest = 30f;
        public const float TranceLongest = 60f;

        /// <summary>After-effect length after peaking at stage 2, and at stage 3 or 4 (seconds).</summary>
        public const float AfterShort = 10f * Constants.SECONDS_PER_CYCLE;
        public const float AfterLong = 20f * Constants.SECONDS_PER_CYCLE;

        private const string EffectPrefix = "GravitasToolkit_";
        private const string TranceChoreId = "GravitasToolkitSporeTrance";
        private const string NarcolepticSleepId = "NarcolepticSleep";

        private static readonly Dictionary<string, IllnessStages> bySickness = new Dictionary<string, IllnessStages>();
        private static IllnessStages generic;

        /// <summary>Every after-effect, for the tests and the immune panel.</summary>
        internal static readonly List<Effect> AfterEffects = new List<Effect>();

        /// <summary>
        /// The errand of a trance, "Spore Trance": the Narcolepsy trait's chore type under its own name, with its urge and
        /// priorities, and no status line of its own (the illness's line already reads "Zombie Spores: Spore Trance").
        /// </summary>
        internal static ChoreType TranceChore { get; private set; }

        /// <summary>
        /// Internal Contamination's after-effect, max health -20 for 10 cycles; registered only where the game has
        /// radiation (Spaced Out), null elsewhere.
        /// </summary>
        internal static Effect IrradiatedMarrow { get; private set; }

        /// <summary>The sleep of a trance: the trait's "Narcoleptic Nap" effect, hidden, so it adds no status line either.</summary>
        internal static Effect TranceSleep { get; private set; }

        /// <summary>The stages of a sickness: its own, or the generic ones.</summary>
        public static IllnessStages For(Sickness sickness)
        {
            if (generic == null)
            {
                Build();
            }
            return sickness != null && bySickness.TryGetValue(sickness.Id, out IllnessStages stages) ? stages : generic;
        }

        /// <summary>Registers the stage and after-effects in the game's database (once, at its start).</summary>
        internal static void Build()
        {
            if (generic != null)
            {
                return;
            }
            Database.Attributes a = Db.Get().Attributes;
            string breath = Db.Get().Amounts.Breath.deltaAttribute.Id;
            string bladder = Db.Get().Amounts.Bladder.deltaAttribute.Id;
            string stamina = Db.Get().Amounts.Stamina.deltaAttribute.Id;
            float breathRate = DUPLICANTSTATS.STANDARD.Breath.BREATH_RATE;
            float quarterStaminaPerSecond = -25f / Constants.SECONDS_PER_CYCLE;

            IllnessStages slime = new IllnessStages();
            slime.Stages[2] = Puffs(new IllnessStage(T.StageSlime2), SimHashes.ContaminatedOxygen, 0.1f, 1000, 20f, small: false);
            slime.Stages[2].Effect = StageEffect("SlimeSickness2", T.StageSlime2, Mod(a.Athletics.Id, -1f, T.StageSlime2), Mod(breath, -0.25f * breathRate, T.StageSlime2));
            slime.Stages[3] = Puffs(new IllnessStage(T.StageSlime3), SimHashes.ContaminatedOxygen, 0.1f, 1000, 20f, small: false);
            slime.Stages[3].Effect = StageEffect("SlimeSickness3", T.StageSlime3, Mod(a.Athletics.Id, -7f, T.StageSlime3), Mod(breath, -0.75f * breathRate, T.StageSlime3));
            slime.Stages[4] = Puffs(new IllnessStage(T.StageSlime4), SimHashes.ContaminatedOxygen, 0.1f, 1000, 20f, small: false);
            slime.Stages[4].Effect = StageEffect("SlimeSickness4", T.StageSlime4, Mod(a.Athletics.Id, -7f, T.StageSlime4), Mod(breath, -0.75f * breathRate, T.StageSlime4));
            slime.AfterEffect = AfterEffect("ScarredLungs", T.AfterScarredLungs, T.AfterScarredLungsTip,
                Mod(a.AirConsumptionRate.Id, 0.025f, T.AfterScarredLungs), Mod(a.Athletics.Id, -1f, T.AfterScarredLungs));
            bySickness[SlimeSicknessId] = slime;

            IllnessStages food = new IllnessStages { HighestStage = 3 };
            food.Stages[2] = new IllnessStage(T.StageFood2) { VomitEvery = 200f };
            food.Stages[2].Effect = StageEffect("FoodSickness2", T.StageFood2, Mod(bladder, 1f / 3f, T.StageFood2));
            food.Stages[3] = new IllnessStage(T.StageFood3) { VomitEvery = 120f };
            food.Stages[3].Effect = StageEffect("FoodSickness3", T.StageFood3, Mod(bladder, 1f / 3f, T.StageFood3),
                Mod(stamina, quarterStaminaPerSecond, T.StageFood3), Mod(a.Athletics.Id, -10f, T.StageFood3));
            food.AfterEffect = AfterEffect("WeakStomach", T.AfterWeakStomach, T.AfterWeakStomachTip);
            food.AfterThresholdScale = 0.5f;
            bySickness[FoodSicknessId] = food;

            IllnessStages zombie = new IllnessStages { GrowthScale = new[] { 1f, 0.5f, 2f } };
            zombie.Stages[2] = new IllnessStage(T.StageZombie2) { Shamble = true };
            zombie.Stages[2].Effect = StageEffect("ZombieSickness2", T.StageZombie2, Mod(a.Athletics.Id, -5f, T.StageZombie2));
            zombie.Stages[3] = new IllnessStage(T.StageZombie3) { Shamble = true, TranceMin = 150f, TranceMax = 300f };
            zombie.Stages[3].Effect = StageEffect("ZombieSickness3", T.StageZombie3, Mod(a.Athletics.Id, -5f, T.StageZombie3));
            zombie.Stages[4] = Puffs(new IllnessStage(T.StageZombie4) { Shamble = true, Overgrown = true, TranceMin = 120f, TranceMax = 180f }, SimHashes.Vacuum, 0f, 250, 30f, small: true);
            zombie.Stages[4].Effect = StageEffect("ZombieSickness4", T.StageZombie4, Mod(a.Athletics.Id, -5f, T.StageZombie4));
            zombie.AfterEffect = AfterEffect("FungalFatigue", T.AfterFungalFatigue, T.AfterFungalFatigueTip,
                Mod(stamina, quarterStaminaPerSecond, T.AfterFungalFatigue), Mod(a.Learning.Id, -2f, T.AfterFungalFatigue));
            bySickness[ZombieSicknessId] = zombie;
            BuildTrance();
            if (DlcManager.FeatureRadiationEnabled())
            {
                IrradiatedMarrow = AfterEffect("IrradiatedMarrow", T.AfterIrradiatedMarrow, T.AfterIrradiatedMarrowTip,
                    Mod(Db.Get().Amounts.HitPoints.maxAttribute.Id, -20f, T.AfterIrradiatedMarrow));
            }

            IllnessStages other = new IllnessStages();
            other.Stages[2] = new IllnessStage(T.StageSevere);
            other.Stages[2].Effect = StageEffect("GenericSickness2", T.StageSevere, Mod(a.Athletics.Id, -4f, T.StageSevere), Mod(stamina, quarterStaminaPerSecond, T.StageSevere));
            other.Stages[3] = new IllnessStage(T.StageCritical) { Effect = CriticalEffect("GenericSickness3", T.StageCritical, a) };
            other.Stages[4] = new IllnessStage(T.StageDying) { Effect = CriticalEffect("GenericSickness4", T.StageDying, a) };
            generic = other;
        }

        private static void BuildTrance()
        {
            ChoreType narcolepsy = Db.Get().ChoreTypes.Narcolepsy;
            TranceChore = Db.Get().ChoreTypes.TryGet(TranceChoreId);
            if (TranceChore == null)
            {
                TranceChore = new ChoreType(TranceChoreId, Db.Get().ChoreTypes, System.Array.Empty<string>(), narcolepsy.urge?.Id, T.StageZombie3, "", "",
                    narcolepsy.interruptExclusion, narcolepsy.priority, narcolepsy.explicitPriority)
                {
                    interruptPriority = narcolepsy.interruptPriority,
                };
                // A chore sets its type's status item as the Duplicant's main line when it starts; none clears that line.
                TranceChore.statusItem = null;
            }
            Effect nap = Db.Get().effects.TryGet(NarcolepticSleepId);
            List<AttributeModifier> modifiers = new List<AttributeModifier>();
            if (nap != null)
            {
                foreach (AttributeModifier modifier in nap.SelfModifiers)
                {
                    modifiers.Add(new AttributeModifier(modifier.AttributeId, modifier.Value, () => T.StageZombie3, modifier.IsMultiplier));
                }
            }
            TranceSleep = Register(new Effect(EffectPrefix + "SporeTranceSleep", T.StageZombie3, "", 0f, show_in_ui: false, trigger_floating_text: false, is_bad: false),
                modifiers.ToArray());
        }

        private static IllnessStage Puffs(IllnessStage stage, SimHashes element, float kg, int germs, float every, bool small)
        {
            stage.PuffElement = element;
            stage.PuffKg = kg;
            stage.PuffGerms = germs;
            stage.PuffEvery = every;
            stage.PuffSmall = small;
            return stage;
        }

        /// <summary>A modifier whose line in the attribute tooltips reads the stage's name when shown.</summary>
        private static AttributeModifier Mod(string attribute, float value, LocString name)
        {
            return new AttributeModifier(attribute, value, () => name);
        }

        private static Effect StageEffect(string id, LocString name, params AttributeModifier[] modifiers)
        {
            Effect effect = new Effect(EffectPrefix + id, name, "", 0f, show_in_ui: false, trigger_floating_text: false, is_bad: true);
            return Register(effect, modifiers);
        }

        private static Effect AfterEffect(string id, LocString name, LocString tooltip, params AttributeModifier[] modifiers)
        {
            Effect effect = new Effect(EffectPrefix + id, name, tooltip, AfterShort, show_in_ui: true, trigger_floating_text: true, is_bad: true);
            AfterEffects.Add(effect);
            return Register(effect, modifiers);
        }

        /// <summary>The generic stage 3: Athletics -10, the other ten attributes Zombie Spores lowers -5.</summary>
        private static Effect CriticalEffect(string id, LocString name, Database.Attributes a)
        {
            Klei.AI.Attribute[] others = { a.Strength, a.Digging, a.Construction, a.Art, a.Caring, a.Learning, a.Machinery, a.Cooking, a.Botanist, a.Ranching };
            List<AttributeModifier> modifiers = new List<AttributeModifier> { Mod(a.Athletics.Id, -10f, name) };
            foreach (Klei.AI.Attribute attribute in others)
            {
                modifiers.Add(Mod(attribute.Id, -5f, name));
            }
            return StageEffect(id, name, modifiers.ToArray());
        }

        private static Effect Register(Effect effect, AttributeModifier[] modifiers)
        {
            foreach (AttributeModifier modifier in modifiers)
            {
                effect.Add(modifier);
            }
            if (Db.Get().effects.TryGet(effect.Id) == null)
            {
                Db.Get().effects.Add(effect);
            }
            return effect;
        }
    }
}
