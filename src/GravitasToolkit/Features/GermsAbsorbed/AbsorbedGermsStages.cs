using System;
using System.Collections.Generic;
using System.Text;
using GravitasToolkit.Core;
using Klei.AI;
using KSerialization;
using STRINGS;
using UnityEngine;
using T = GravitasToolkit.Features.GermsAbsorbedText;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The illness ladder of one Duplicant (stages 2-4, death, after-effects; data in <see cref="IllnessStageTable"/>).
    ///
    /// While sick and not doctored, absorbed germs grow by a share of the threshold a cycle up to the level's cap (none on
    /// Default). The stage follows the amount: 2 from 1.5 thresholds, 3 from 2; 4 after a cycle at stage 3 untreated; a
    /// lethal illness kills (the game's "Succumbed to Disease") after some cycles at stage 3-4 untreated
    /// (<see cref="AbsorbedGermRules.DeathAfter"/>, a setting; it can be never), a count that doctoring sets back to 0 at
    /// once. Stages are capped by the level (Default 1, Hardy 2, Virulent 4) and by the illness
    /// (Food Poisoning 3). At stage 3-4 untreated the game's own recovery is held (<see cref="HoldsRecovery"/>).
    ///
    /// A stage change applies the stage's hidden effect (not saved, applied again after a load), renames the game's
    /// sickness status line ("Slimelung: Clogged Lungs") and adds a notification. Symptoms (coughs, vomits, shambling,
    /// trances, spore puffs) stop while the Duplicant is doctored. A trance is a sleep on the spot, the Narcolepsy trait's
    /// chore, only where the Duplicant can breathe, out of liquid, between its scalding and freezing temperatures and not
    /// while carrying another Duplicant; the next one comes at least <see cref="IllnessStage.TranceMin"/> seconds after.
    ///
    /// Saved per germ id: the peak stage (for the after-effect on cure) and the seconds spent untreated at stage 3-4; and
    /// the death time those seconds were last counted against.
    /// </summary>
    public sealed partial class AbsorbedGerms
    {
        private const float ShamblePriority = 11f;

        /// <summary>A trance chore that has not put the Duplicant to sleep after this many seconds is given up.</summary>
        private const float TranceWait = 30f;
        private const float TranceRetry = 10f;
        private const float VomitRetry = 10f;
        private const float Epsilon = 0.9999f;

        [Serialize]
        private Dictionary<HashedString, int> peaks = new Dictionary<HashedString, int>();

        [Serialize]
        private Dictionary<HashedString, float> untreated = new Dictionary<HashedString, float>();

        /// <summary><see cref="AbsorbedGermRules.DeathAfter"/> when <see cref="untreated"/> was last counted.</summary>
        [Serialize]
        private float deathAfter = AbsorbedGermRules.UsualDeathAfter;

        /// <summary>What the alert of an illness's stage says.</summary>
        internal enum StageAlert
        {
            None,
            Stage,
            Dying,
            LastCycle,
        }

        private static readonly StringBuilder stageText = new StringBuilder();
        private static readonly Predicate<Chore.PreconditionInstance> IsSleepTime = p => p.condition.id == SleepChore.IsOkayTimeToSleep.id;
        private static readonly Func<List<Notification>, object, string> NotificationTooltip = StageNotificationTooltip;
        private static readonly Func<List<Notification>, object, string> DyingTooltip = DyingNotificationTooltip;
        private static KAnimFile shambleWalk;

        private Effects effects;
        private ChoreConsumer consumer;
        private MinionBrain brain;
        private Navigator navigator;
        private Storage carried;
        private KAnimControllerBase anim;
        private bool shambling;
        private bool shamblingOvergrown;
        private bool died;

        private SleepChore trance;
        private bool tranceExited;
        private float tranceStarted;
        private float tranceEnds = -1f;
        private float nextTrance = -1f;
        private Action<Chore> onTranceExit;

        private void BindStages()
        {
            effects = GetComponent<Effects>();
            consumer = GetComponent<ChoreConsumer>();
            brain = GetComponent<MinionBrain>();
            navigator = GetComponent<Navigator>();
            carried = GetComponent<Storage>();
            anim = GetComponent<KAnimControllerBase>();
        }

        // ---- Values ---------------------------------------------------------------------------------

        /// <summary>
        /// The germ's threshold for this Duplicant: the level's times its constitution (two figures), halved by Weak Stomach
        /// for its own illness.
        /// </summary>
        internal float Threshold(AbsorbedGerm germ)
        {
            float threshold = germ.Threshold(GermDifficulty.Level);
            if (germ.Contaminant != null)
            {
                return threshold;
            }
            threshold = AbsorbedGermRules.TwoFigures(threshold * Constitution);
            IllnessStages stages = germ.Stages;
            if (stages.AfterEffect != null && stages.AfterThresholdScale != 1f && effects != null && effects.HasEffect(stages.AfterEffect.IdHash))
            {
                threshold *= stages.AfterThresholdScale;
            }
            return threshold;
        }

        /// <summary>The illness's stage now: 0 while not sick with it, 1 the game's own illness, up to 4.</summary>
        internal int Stage(AbsorbedGerm germ) => Bind() ? states[germ.Index].Stage : 0;

        /// <summary>Seconds until death at stage 3-4 untreated, or a negative number when nothing counts down.</summary>
        internal float SecondsToDeath(AbsorbedGerm germ) => Bind() ? states[germ.Index].SecondsToDeath : -1f;

        internal int Peak(AbsorbedGerm germ) => peaks.TryGetValue(germ.Id, out int peak) ? peak : 0;

        internal float UntreatedSeconds(AbsorbedGerm germ) => untreated.TryGetValue(germ.Id, out float seconds) ? seconds : 0f;

        /// <summary>Saved values of the ladder by germ id (for tests).</summary>
        internal Dictionary<HashedString, int> SavedPeaks => peaks;

        private bool IsDoctored => doctored != null && doctored.GetTotalValue() > 0f;

        private static int HighestStage(AbsorbedGerm germ, GermLevel level) => Math.Min(AbsorbedGermRules.HighestStage[(int)level], germ.Stages.HighestStage);

        /// <summary>Germs a second the illness adds while untreated (0 when it does not grow now).</summary>
        internal float GrowthRate(AbsorbedGerm germ)
        {
            if (!IsSick(germ) || IsDoctored)
            {
                return 0f;
            }
            GermLevel level = GermDifficulty.Level;
            float threshold = Threshold(germ);
            if (Amount(germ) >= threshold * AbsorbedGermRules.GrowthCap[(int)level])
            {
                return 0f;
            }
            return AbsorbedGermRules.GrowthPerCycle[(int)level] * germ.Stages.GrowthScale[(int)level] * threshold / Constants.SECONDS_PER_CYCLE;
        }

        /// <summary>At stage 3-4 untreated the game's own recovery from the illness waits for treatment.</summary>
        internal bool HoldsRecovery(Sickness sickness)
        {
            if (!Bind() || IsDoctored)
            {
                return false;
            }
            List<AbsorbedGerm> germs = AbsorbedGermRules.All;
            for (int i = 0; i < germs.Count; i++)
            {
                if (germs[i].Sickness == sickness)
                {
                    return states[i].Stage >= 3;
                }
            }
            return false;
        }

        // ---- The course, every second -------------------------------------------------------------

        /// <summary>Where death now comes sooner than when the untreated time was counted, at least one cycle is left.</summary>
        private void KeepLastCycle()
        {
            float after = AbsorbedGermRules.DeathAfter;
            if (after < deathAfter)
            {
                float most = after - AbsorbedGermRules.LastWarning;
                List<AbsorbedGerm> germs = AbsorbedGermRules.All;
                for (int i = 0; i < germs.Count; i++)
                {
                    if (UntreatedSeconds(germs[i]) > most)
                    {
                        untreated[germs[i].Id] = most;
                    }
                }
            }
            deathAfter = after;
        }

        /// <summary>Growth, stage, death count and symptoms of one germ's illness; called after the clearance.</summary>
        private void Course(AbsorbedGerm germ, GermState state, GermLevel level, float dt, float now)
        {
            if (!IsSick(germ))
            {
                if (state.Stage != 0)
                {
                    LeaveStages(state);
                }
                return;
            }
            bool doctoredNow = IsDoctored;
            float threshold = Threshold(germ);
            float amount = Amount(germ);
            IllnessStages stages = germ.Stages;
            float cap = threshold * AbsorbedGermRules.GrowthCap[(int)level];
            if (!doctoredNow && amount < cap)
            {
                amount = Math.Min(amount + GrowthRate(germ) * dt, cap);
                SetAmount(germ, amount);
            }
            int highest = HighestStage(germ, level);
            int stage = amount >= threshold * AbsorbedGermRules.Stage3At * Epsilon ? 3 : amount >= threshold * AbsorbedGermRules.Stage2At * Epsilon ? 2 : 1;
            bool counting = stage >= 3 && !doctoredNow && stages.Lethal && highest >= 4;
            float seconds = counting ? UntreatedSeconds(germ) + dt : 0f;
            if (seconds > 0f)
            {
                untreated[germ.Id] = seconds;
            }
            else
            {
                untreated.Remove(germ.Id);
            }
            if (counting && seconds >= AbsorbedGermRules.Stage4After)
            {
                stage = 4;
            }
            stage = Math.Min(stage, highest);
            if (stage > Peak(germ))
            {
                peaks[germ.Id] = stage;
            }
            bool dying = counting && !float.IsPositiveInfinity(deathAfter);
            state.SecondsToDeath = dying ? deathAfter - seconds : -1f;
            if (stage != state.Stage)
            {
                ChangeStage(germ, state, stage, now);
            }
            else if (state.Alert != AlertFor(state))
            {
                // The last cycle began, or a setting changed.
                RemoveNotification(state);
                AddNotification(germ, state);
            }
            if (stage >= 2)
            {
                Hook(germ, state);
                UpdateStageTitle(germ, state);
            }
            if (dying && seconds >= deathAfter)
            {
                Die();
                return;
            }
            IllnessStage current = stages.Stage(stage);
            if (current != null && !doctoredNow)
            {
                Symptoms(germ, state, current, now);
            }
            else if (state.Puff != null)
            {
                CleanUpPuff(state);
            }
        }

        private void ChangeStage(AbsorbedGerm germ, GermState state, int stage, float now)
        {
            int before = state.Stage;
            IllnessStages stages = germ.Stages;
            Effect old = stages.Stage(before)?.Effect;
            state.Stage = stage;
            if (old != null && !EffectInUse(old))
            {
                effects.Remove(old);
            }
            IllnessStage current = stages.Stage(stage);
            if (current?.Effect != null)
            {
                effects.Add(current.Effect, should_save: false);
            }
            if (current != null)
            {
                state.NextPuff = now + current.PuffEvery / 2f;
                state.NextVomit = now + current.VomitEvery / 2f;
            }
            CleanUpPuff(state);
            RemoveNotification(state);
            if (stage > before)
            {
                AddNotification(germ, state);
            }
            else
            {
                state.Alert = AlertFor(state);
            }
            if (stage < 2)
            {
                Unhook(state);
            }
            state.TitleKey = -1;
        }

        /// <summary>Another illness at a generic stage uses the same effect: it stays while one still needs it.</summary>
        private bool EffectInUse(Effect effect)
        {
            for (int i = 0; i < states.Length; i++)
            {
                if (states[i].Germ.Stages.Stage(states[i].Stage)?.Effect == effect)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Cured, or no longer sick with it: stage effects, status, notification and symptoms go.</summary>
        private void LeaveStages(GermState state)
        {
            Effect old = state.Germ.Stages.Stage(state.Stage)?.Effect;
            state.Stage = 0;
            state.SecondsToDeath = -1f;
            if (old != null && effects != null && !EffectInUse(old))
            {
                effects.Remove(old);
            }
            RemoveNotification(state);
            Unhook(state);
            CleanUpPuff(state);
            CancelPendingVomit(state);
        }

        private void Die()
        {
            if (died)
            {
                return;
            }
            DeathMonitor.Instance death = gameObject.GetSMI<DeathMonitor.Instance>();
            if (death == null)
            {
                return;
            }
            died = true;
            death.Kill(Db.Get().Deaths.FatalDisease);
            StopStages();
        }

        /// <summary>A cure ends the illness: the after-effect by its peak stage, then the ladder starts over.</summary>
        private void OnStagesCured(AbsorbedGerm germ, GermState state)
        {
            int peak = Peak(germ);
            peaks.Remove(germ.Id);
            untreated.Remove(germ.Id);
            LeaveStages(state);
            Effect after = germ.Stages.AfterEffect;
            if (!GermsAbsorbed.On || !Options.Instance.GermsAbsorbedAfterEffects || peak < 2 || after == null || effects == null)
            {
                return;
            }
            EffectInstance applied = effects.Add(after, should_save: true);
            if (applied != null)
            {
                applied.timeRemaining = peak >= 3 ? IllnessStageTable.AfterLong : IllnessStageTable.AfterShort;
            }
        }

        // ---- Symptoms -----------------------------------------------------------------------------

        private void Symptoms(AbsorbedGerm germ, GermState state, IllnessStage stage, float now)
        {
            bool asleep = prefabId.HasTag(GameTags.Asleep);
            if (stage.PuffEvery > 0f && now >= state.NextPuff && state.Puff == null && !asleep && !prefabId.HasTag(GameTags.NoOxygen))
            {
                state.NextPuff = now + stage.PuffEvery;
                StartPuff(germ, state, stage);
            }
            if (stage.VomitEvery > 0f && now >= state.NextVomit && !asleep)
            {
                if (state.Vomit != null && !state.Vomit.isComplete && state.Vomit.driver != null)
                {
                    // Still vomiting from the last one: this one follows it.
                    state.NextVomit = now + VomitRetry;
                }
                else
                {
                    CancelPendingVomit(state);
                    state.NextVomit = now + stage.VomitEvery;
                    state.Vomit = new VomitChore(Db.Get().ChoreTypes.Vomit, this, Db.Get().DuplicantStatusItems.Vomiting, null);
                }
            }
        }

        /// <summary>A vomit still waiting for the Duplicant is dropped (when the next one is due, or the stage ends).</summary>
        private static void CancelPendingVomit(GermState state)
        {
            Chore vomit = state.Vomit;
            if (vomit == null || vomit.isComplete || vomit.driver != null)
            {
                return;
            }
            state.Vomit = null;
            vomit.Cancel("Stage over");
        }

        /// <summary>A cough (or a small one for spores) through the game's emote; the germs come out when it ends.</summary>
        private void StartPuff(AbsorbedGerm germ, GermState state, IllnessStage stage)
        {
            Emote emote = stage.PuffSmall ? Db.Get().Emotes.Minion.Cough_Small : Db.Get().Emotes.Minion.Cough;
            SelfEmoteReactable reactable = new SelfEmoteReactable(gameObject, "GravitasToolkitPuff", Db.Get().ChoreTypes.Cough, 0f, 0f);
            reactable.SetEmote(emote);
            state.PuffStage = stage;
            if (state.OnPuffed == null)
            {
                state.OnPuffed = go => state.Owner.Puffed(state);
            }
            reactable.RegisterEmoteStepCallbacks(stage.PuffSmall ? "react_small" : "react", null, state.OnPuffed);
            state.Puff = reactable;
        }

        private void Puffed(GermState state)
        {
            IllnessStage stage = state.PuffStage;
            CleanUpPuff(state);
            if (stage == null || !GermsAbsorbed.On)
            {
                return;
            }
            try
            {
                Emit(state.Germ, stage);
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermsAbsorbed.Puff", e);
            }
        }

        /// <summary>
        /// The germs of one cough or puff where the Duplicant stands: with gas (Slimelung's Polluted Oxygen, as the game's
        /// cough) into the cell or an airtight suit; germs alone into the cell's gas, kept in by an airtight suit.
        /// </summary>
        internal void Emit(AbsorbedGerm germ, IllnessStage stage)
        {
            int cell = Grid.PosToCell(gameObject);
            if (!Grid.IsValidCell(cell))
            {
                return;
            }
            Equippable suit = GetComponent<SuitEquipper>()?.IsWearingAirtightSuit();
            if (stage.PuffKg > 0f)
            {
                float temperature = Db.Get().Amounts.Temperature.Lookup(gameObject).value;
                if (suit != null)
                {
                    suit.GetComponent<Storage>().AddGasChunk(stage.PuffElement, stage.PuffKg, temperature, germ.DiseaseIndex, stage.PuffGerms, keep_zero_mass: false);
                }
                else
                {
                    SimMessages.AddRemoveSubstance(cell, stage.PuffElement, CellEventLogger.Instance.Cough, stage.PuffKg, temperature, germ.DiseaseIndex, stage.PuffGerms);
                }
            }
            else if (suit == null)
            {
                SimMessages.ModifyDiseaseOnCell(cell, germ.DiseaseIndex, stage.PuffGerms);
            }
            else
            {
                return;
            }
            PopFXManager.Instance?.SpawnFX(PopFXManager.Instance.sprite_Resource, string.Format(DUPLICANTS.DISEASES.ADDED_POPFX, germ.SicknessName, stage.PuffGerms), transform);
        }

        private static void CleanUpPuff(GermState state)
        {
            Reactable puff = state.Puff;
            state.Puff = null;
            state.PuffStage = null;
            puff?.Cleanup();
        }

        // ---- Shambling and trances (one per Duplicant, from the worst illness that has them) ---------

        /// <summary>The walk of a shambling Duplicant: the zombie walk, or the base game's wounded walk if it could not be built.</summary>
        private static KAnimFile ShambleWalk(bool overgrownLook)
        {
            KAnimFile zombie = ZombieWalk.File(overgrownLook);
            return zombie != null ? zombie : shambleWalk != null ? shambleWalk : shambleWalk = Assets.GetAnim("anim_loco_wounded_kanim");
        }

        private void Behaviours(float now)
        {
            bool shamble = false, overgrownLook = false;
            IllnessStage tranceStage = null;
            if (!IsDoctored && !died)
            {
                for (int i = 0; i < states.Length; i++)
                {
                    IllnessStage stage = states[i].Germ.Stages.Stage(states[i].Stage);
                    if (stage == null)
                    {
                        continue;
                    }
                    shamble |= stage.Shamble;
                    overgrownLook |= stage.Overgrown;
                    if (stage.TranceMax > 0f && (tranceStage == null || stage.TranceMax < tranceStage.TranceMax))
                    {
                        tranceStage = stage;
                    }
                }
            }
            SetShambling(shamble, overgrownLook);
            Trance(tranceStage, now);
        }

        /// <summary>The walk override (and with the zombie walk, its look) on or off; nothing of it is saved.</summary>
        private void SetShambling(bool on, bool overgrownLook = false)
        {
            overgrownLook &= on;
            if ((on == shambling && overgrownLook == shamblingOvergrown) || anim == null)
            {
                return;
            }
            if (shambling)
            {
                KAnimFile old = ShambleWalk(shamblingOvergrown);
                anim.RemoveAnimOverrides(old);
                if (anim is KBatchedAnimController worn && old == ZombieWalk.File(shamblingOvergrown))
                {
                    ZombieWalk.SetLook(worn, false, false);
                }
            }
            shambling = false;
            shamblingOvergrown = false;
            KAnimFile walk = on ? ShambleWalk(overgrownLook) : null;
            if (walk == null)
            {
                return;
            }
            shambling = true;
            shamblingOvergrown = overgrownLook;
            anim.AddAnimOverrides(walk, ShamblePriority);
            if (anim is KBatchedAnimController zombie && walk == ZombieWalk.File(overgrownLook))
            {
                ZombieWalk.SetLook(zombie, true, overgrownLook);
            }
        }

        internal bool Shambling => shambling;

        internal bool InTrance => trance != null;

        private void Trance(IllnessStage stage, float now)
        {
            if (trance != null)
            {
                bool asleep = prefabId.HasTag(GameTags.Asleep);
                if (!tranceExited && asleep && tranceEnds < 0f)
                {
                    tranceEnds = now + UnityEngine.Random.Range(IllnessStageTable.TranceShortest, IllnessStageTable.TranceLongest);
                }
                bool over = tranceExited || stage == null || !SafeForTrance()
                    || (tranceEnds < 0f ? now - tranceStarted > TranceWait : now >= tranceEnds);
                if (over)
                {
                    EndTrance();
                    nextTrance = stage != null ? now + UnityEngine.Random.Range(stage.TranceMin, stage.TranceMax) : -1f;
                }
                return;
            }
            if (stage == null)
            {
                nextTrance = -1f;
                return;
            }
            if (nextTrance < 0f)
            {
                nextTrance = now + UnityEngine.Random.Range(stage.TranceMin, stage.TranceMax);
                return;
            }
            if (now < nextTrance)
            {
                return;
            }
            if (!CanStartTrance())
            {
                nextTrance = now + TranceRetry;
                return;
            }
            StartTrance(now);
        }

        private bool CanStartTrance()
        {
            if (prefabId.HasTag(GameTags.Asleep) || prefabId.HasTag(GameTags.Dead) || prefabId.HasTag(GameTags.Incapacitated) || consumer == null)
            {
                return false;
            }
            Narcolepsy narcolepsy = GetComponent<Narcolepsy>();
            return (narcolepsy == null || !narcolepsy.IsNarcolepsing()) && SafeForTrance();
        }

        /// <summary>
        /// The guard rails of a trance where the Duplicant stands: on a floor, ladder or pole (not in a tube, not flying),
        /// air it can breathe, no liquid at its feet or face, between its scalding and freezing temperatures, not carrying a
        /// Duplicant.
        /// </summary>
        internal bool SafeForTrance()
        {
            int cell = Grid.PosToCell(gameObject);
            if (!Grid.IsValidCell(cell) || brain == null || navigator == null)
            {
                return false;
            }
            NavType nav = navigator.CurrentNavType;
            if (nav != NavType.Floor && nav != NavType.Ladder && nav != NavType.Pole)
            {
                return false;
            }
            const SafeCellQuery.SafeFlags needed = SafeCellQuery.SafeFlags.IsBreathable | SafeCellQuery.SafeFlags.IsNotLiquid | SafeCellQuery.SafeFlags.IsNotLiquidOnMyFace;
            if ((SafeCellQuery.GetFlags(cell, brain) & needed) != needed)
            {
                return false;
            }
            ScaldingMonitor.Instance temperature = gameObject.GetSMI<ScaldingMonitor.Instance>();
            if (temperature != null)
            {
                float here = Grid.Temperature[cell];
                if (temperature.IsScalding() || temperature.IsScolding() || here > temperature.GetScaldingThreshold() || here < temperature.GetScoldingThreshold())
                {
                    return false;
                }
            }
            if (carried != null)
            {
                foreach (GameObject item in carried.items)
                {
                    if (item != null && item.HasTag(GameTags.BaseMinion))
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        /// <summary>
        /// Asleep where it stands: the Narcolepsy trait's chore, as the errand "Spore Trance", on a locator in its own cell,
        /// with no time-to-sleep check. No status line besides the illness's own.
        /// </summary>
        private void StartTrance(float now)
        {
            int cell = Grid.PosToCell(gameObject);
            Sleepable bed = ChoreHelpers.CreateSleepLocator(Grid.CellToPosCBC(cell, Grid.SceneLayer.Move)).GetComponent<Sleepable>();
            bed.effectName = IllnessStageTable.TranceSleep.Id;
            bed.stretchOnWake = false;
            consumer.AddUrge(Db.Get().Urges.Narcolepsy);
            trance = new SleepChore(IllnessStageTable.TranceChore, this, bed.gameObject, bedIsLocator: true, isInterruptable: false);
            trance.preconditions.RemoveAll(IsSleepTime);
            if (onTranceExit == null)
            {
                onTranceExit = chore => tranceExited = true;
            }
            trance.onExit += onTranceExit;
            tranceExited = false;
            tranceStarted = now;
            tranceEnds = -1f;
        }

        private void EndTrance()
        {
            SleepChore chore = trance;
            trance = null;
            tranceEnds = -1f;
            if (chore == null)
            {
                return;
            }
            chore.onExit -= onTranceExit;
            if (!tranceExited)
            {
                chore.Cancel("Spore trance over");
            }
            // A chore cancelled before it started never ran its exit, which frees the locator's cell.
            chore.smi?.DestroyLocator();
            Narcolepsy narcolepsy = GetComponent<Narcolepsy>();
            if (consumer != null && (narcolepsy == null || !narcolepsy.IsNarcolepsing()))
            {
                consumer.RemoveUrge(Db.Get().Urges.Narcolepsy);
            }
        }

        // ---- The game's sickness status line and notifications -------------------------------------

        /// <summary>From stage 2 the game's own status line of the illness shows the stage and our tooltip; given back at stage 1.</summary>
        private void Hook(AbsorbedGerm germ, GermState state)
        {
            StatusItem item = sicknesses.Get(germ.Sickness)?.GetStatusItem();
            if (item == null || item == state.Hooked)
            {
                return;
            }
            Unhook(state);
            state.Hooked = item;
            state.HookedName = item.resolveStringCallback;
            state.HookedTooltip = item.resolveTooltipCallback;
            if (state.NameCallback == null)
            {
                state.NameCallback = (str, data) => state.StageTitle ?? str;
                state.TooltipCallback = (str, data) => state.Owner.StageTooltip(state, state.HookedTooltip != null ? state.HookedTooltip(str, data) : str);
            }
            item.resolveStringCallback = state.NameCallback;
            item.resolveTooltipCallback = state.TooltipCallback;
        }

        private static void Unhook(GermState state)
        {
            StatusItem item = state.Hooked;
            state.Hooked = null;
            state.StageTitle = null;
            if (item != null && item.resolveStringCallback == state.NameCallback)
            {
                item.resolveStringCallback = state.HookedName;
                item.resolveTooltipCallback = state.HookedTooltip;
            }
        }

        private void UpdateStageTitle(AbsorbedGerm germ, GermState state)
        {
            int tenths = state.Stage >= 4 && state.SecondsToDeath >= 0f ? Mathf.CeilToInt(state.SecondsToDeath / Constants.SECONDS_PER_CYCLE * 10f) : -1;
            int key = state.Stage * 100000 + tenths + 1;
            if (key == state.TitleKey && state.StageTitle != null)
            {
                return;
            }
            state.TitleKey = key;
            string name = germ.Stages.Stage(state.Stage)?.Name;
            state.StageTitle = tenths >= 0
                ? string.Format(T.StatusStageCountdown, germ.SicknessName, name, GameUtil.GetFormattedCycles(state.SecondsToDeath))
                : string.Format(T.StatusStage, germ.SicknessName, name);
        }

        /// <summary>The stage, its symptoms and what comes next, above the game's own tooltip of the illness.</summary>
        private string StageTooltip(GermState state, string game)
        {
            AbsorbedGerm germ = state.Germ;
            bool held = state.Stage >= 3 && !IsDoctored;
            int tenths = state.SecondsToDeath >= 0f ? Mathf.CeilToInt(state.SecondsToDeath / Constants.SECONDS_PER_CYCLE * 10f) : -1;
            int key = state.Stage * 100000 + (tenths + 1) * 2 + (held ? 1 : 0);
            if (key == state.StageTooltipKey && game == state.StageTooltipGame)
            {
                return state.StageTooltip;
            }
            IllnessStages stages = germ.Stages;
            IllnessStage stage = stages.Stage(state.Stage);
            StringBuilder s = stageText.Clear();
            s.AppendFormat(T.TipStage, state.Stage, HighestStage(germ, GermDifficulty.Level), stage?.Name).Append('\n');
            if (stage?.Effect != null)
            {
                foreach (AttributeModifier modifier in stage.Effect.SelfModifiers)
                {
                    s.AppendFormat(T.TipModifier, modifier.FetchAttribute()?.Name ?? modifier.AttributeId, modifier.GetFormattedString()).Append('\n');
                }
            }
            if (stage != null && stage.PuffEvery > 0f)
            {
                s.Append(stage.PuffKg > 0f ? T.TipCough : T.TipPuff).Append('\n');
            }
            if (stage != null && stage.VomitEvery > 0f)
            {
                s.AppendFormat(T.TipVomit, Mathf.RoundToInt(Constants.SECONDS_PER_CYCLE / stage.VomitEvery)).Append('\n');
            }
            if (stage != null && stage.Shamble)
            {
                s.Append(T.TipShamble).Append('\n');
            }
            if (stage != null && stage.TranceMax > 0f)
            {
                s.Append(T.TipTrance).Append('\n');
            }
            if (tenths >= 0)
            {
                s.AppendFormat(DUPLICANTS.DISEASES.STATUS_ITEM_TOOLTIP.FATALITY, GameUtil.GetFormattedCycles(state.SecondsToDeath));
            }
            if (held)
            {
                s.Append(DUPLICANTS.DISEASES.STATUS_ITEM_TOOLTIP.DOCTOR_REQUIRED);
            }
            if (stages.AfterEffect != null && Options.Instance.GermsAbsorbedAfterEffects)
            {
                float length = Math.Max(state.Stage, Peak(germ)) >= 3 ? IllnessStageTable.AfterLong : IllnessStageTable.AfterShort;
                s.AppendFormat(T.TipAfter, stages.AfterEffect.Name, GameUtil.GetFormattedCycles(length)).Append('\n');
            }
            string shown = game;
            SicknessInstance instance = held ? sicknesses.Get(germ.Sickness) : null;
            if (instance != null)
            {
                // Recovery waits for treatment: the game's "Time to recovery" would show a time that is not running.
                string duration = string.Format(DUPLICANTS.DISEASES.STATUS_ITEM_TOOLTIP.DURATION, GameUtil.GetFormattedCycles(instance.GetInfectedTimeRemaining()));
                shown = game.Replace(duration, "");
            }
            s.Append('\n').Append(shown);
            state.StageTooltipKey = key;
            state.StageTooltipGame = game;
            state.StageTooltip = s.ToString();
            return state.StageTooltip;
        }

        /// <summary>Stage 4 untreated, death within <see cref="AbsorbedGermRules.LastWarning"/>.</summary>
        private static bool IsLastWarning(GermState state) =>
            state.Stage >= 4 && state.SecondsToDeath >= 0f && state.SecondsToDeath <= AbsorbedGermRules.LastWarning;

        /// <summary>The alert the player's setting asks for at the illness's stage now.</summary>
        private static StageAlert AlertFor(GermState state)
        {
            if (state.Stage < AbsorbedGermRules.AlertFrom[(int)Options.Instance.GermsAbsorbedAlerts])
            {
                return StageAlert.None;
            }
            return IsLastWarning(state) ? StageAlert.LastCycle
                : state.Stage >= 4 && state.SecondsToDeath >= 0f ? StageAlert.Dying : StageAlert.Stage;
        }

        /// <summary>
        /// Stages 2-3, and 4 where it does not kill, name the stage; stage 4 with death next names the Duplicant, and in its
        /// last cycle turns into the game's Duplicant-threatening alarm. One title per Duplicant, so each dying Duplicant has
        /// its own line.
        /// </summary>
        private void AddNotification(AbsorbedGerm germ, GermState state)
        {
            state.Alert = AlertFor(state);
            if (state.Alert == StageAlert.None)
            {
                return;
            }
            Notification note;
            int stage = state.Stage;
            if (state.Alert >= StageAlert.Dying)
            {
                bool last = state.Alert == StageAlert.LastCycle;
                string title = string.Format(last ? T.NotificationDyingSoon : T.NotificationDying, gameObject.GetProperName(), germ.SicknessName);
                note = new Notification(title, last ? NotificationType.DuplicantThreatening : NotificationType.Bad, DyingTooltip, state, expires: false);
            }
            else
            {
                bool major = germ.Sickness.severity > Sickness.Severity.Minor;
                NotificationType type = stage >= 3 || major ? NotificationType.Bad : NotificationType.BadMinor;
                string title = string.Format(T.StatusStage, germ.SicknessName, germ.Stages.Stage(stage)?.Name);
                note = new Notification(title, type, NotificationTooltip, state);
            }
            state.Note = note;
            gameObject.AddOrGet<Notifier>().Add(note);
        }

        private void RemoveNotification(GermState state)
        {
            Notification note = state.Note;
            state.Note = null;
            state.Alert = StageAlert.None;
            if (note != null)
            {
                GetComponent<Notifier>()?.Remove(note);
            }
        }

        private static string StageNotificationTooltip(List<Notification> notes, object data)
        {
            StringBuilder s = stageText.Clear().Append(T.NotificationTip);
            foreach (Notification note in notes)
            {
                s.Append('\n');
                if (note.tooltipData is GermState state && state.SecondsToDeath >= 0f)
                {
                    s.AppendFormat(T.NotificationCountdown, note.NotifierName, GameUtil.GetFormattedCycles(state.SecondsToDeath));
                }
                else
                {
                    s.Append(note.NotifierName);
                }
            }
            return s.ToString();
        }

        private static string DyingNotificationTooltip(List<Notification> notes, object data)
        {
            StringBuilder s = stageText.Clear();
            foreach (Notification note in notes)
            {
                if (note.tooltipData is GermState state && state.SecondsToDeath >= 0f)
                {
                    if (s.Length > 0)
                    {
                        s.Append('\n');
                    }
                    s.AppendFormat(T.NotificationDyingTip, state.Owner.GetProperName(), state.Germ.SicknessName, GameUtil.GetFormattedCycles(state.SecondsToDeath));
                }
            }
            return s.ToString();
        }

        /// <summary>Turned off, dead or cleaned up: everything a stage shows or does goes; the saved values stay.</summary>
        private void StopStages()
        {
            if (states != null)
            {
                foreach (GermState state in states)
                {
                    LeaveStages(state);
                    StopContamination(state);
                }
            }
            SetShambling(false);
            EndTrance();
            nextTrance = -1f;
        }
    }
}
