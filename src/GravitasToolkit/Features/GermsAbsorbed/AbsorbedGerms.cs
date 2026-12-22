using System;
using System.Collections.Generic;
using System.Text;
using GravitasToolkit.Core;
using Klei.AI;
using KSerialization;
using UnityEngine;
using T = GravitasToolkit.Features.GermsAbsorbedText;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// One Duplicant's absorbed germs, per tracked germ type (<see cref="AbsorbedGermRules"/>), saved by germ id; an id
    /// whose germ is not tracked in this game stays in the save, unused. On every Duplicant prefab while Germs Absorbed
    /// is on (and on the stored copy of a Duplicant kept in minion storage), only where saved while it is off.
    ///
    /// Intake comes from the game's exposure callbacks (<see cref="OnBreath"/>, <see cref="OnInjected"/>) and, at Hardy and
    /// Virulent, from germs on the body; at Default at most the germ's reference dose a cycle. Every second the amount clears (5 % a cycle, x3 asleep, x5 doctored, none while sick with the germ's
    /// illness and not doctored) and the status line follows it. A cure sets it to 0. Past the threshold the Duplicant
    /// falls sick at the next wake-up through the game's own path (<see cref="ContractOnWaking"/>). The thresholds are the
    /// level's times the Duplicant's constitution, drawn once (<see cref="AbsorbedGermRules.Spread"/>).
    ///
    /// The type name (namespace + class) is the key of the saved data; do not rename or move it.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed partial class AbsorbedGerms : KMonoBehaviour, ISim1000ms, StoredMinionIdentity.IStoredMinionExtension
    {
        private const float EventShownSeconds = 120f;

        [Serialize]
        private Dictionary<HashedString, float> amounts = new Dictionary<HashedString, float>();

        /// <summary>Scales this Duplicant's thresholds; 0 until drawn.</summary>
        [Serialize]
        private float constitution;

        /// <summary>The constitution, drawn on first use.</summary>
        private float Constitution
        {
            get
            {
                if (constitution <= 0f)
                {
                    constitution = 1f + UnityEngine.Random.Range(-AbsorbedGermRules.Spread, AbsorbedGermRules.Spread);
                }
                return constitution;
            }
        }

        /// <summary>Germs absorbed in the cycle <see cref="absorbedCycle"/>, by germ id, for the Default level's limit.</summary>
        [Serialize]
        private Dictionary<HashedString, float> absorbedThisCycle = new Dictionary<HashedString, float>();

        [Serialize]
        private int absorbedCycle = -1;

        /// <summary>What a tracked germ did lately on this Duplicant; also the data of its status line. Not saved.</summary>
        internal sealed class GermState
        {
            public AbsorbedGerms Owner;
            public AbsorbedGerm Germ;
            public float LastIntake = float.NegativeInfinity;
            public float BreathingThisSecond;
            public float BreathingRate;
            public float SkinRate;
            public float SkinCarry;
            public float LastEvent;
            public float LastEventTime = float.NegativeInfinity;
            public Tag LastEventSource;
            public bool HasSource;
            public Tag LastSource;
            public Sickness.InfectionVector LastVector;
            public Vector3 LastPosition;
            public Guid Status;
            public bool StatusWarns;
            public int StatusPercent = -1;
            public string StatusText;
            public string RowName;
            public long TooltipKey = -1;
            public string Tooltip;
            public long ImmuneKey = -1;
            public string ImmuneText;
            public string ImmuneTooltip;

            // The illness's stage and what it shows (AbsorbedGermsStages).
            public int Stage;
            public float SecondsToDeath = -1f;
            public float NextPuff;
            public float NextVomit;
            public Reactable Puff;
            public IllnessStage PuffStage;
            public Action<GameObject> OnPuffed;
            public Chore Vomit;
            public Notification Note;
            public StageAlert Alert;
            public StatusItem Hooked;
            public Func<string, object, string> HookedName;
            public Func<string, object, string> HookedTooltip;
            public Func<string, object, string> NameCallback;
            public Func<string, object, string> TooltipCallback;
            public string StageTitle;
            public int TitleKey = -1;
            public int StageTooltipKey = -1;
            public string StageTooltipGame;
            public string StageTooltip;

            // Internal Contamination (a contaminant germ): its status line and the radiation stage it is at.
            public Guid Contamination;
            public string ContaminationText;
            public int ContaminationShown = -1;
            public int RadStage;
        }

        private static readonly Action<object, object> OnCuredDelegate = (component, data) => ((AbsorbedGerms)component).OnCured(data);

        private static readonly StringBuilder text = new StringBuilder();
        private static StatusItem statusItem;
        private static StatusItem statusItemWarning;

        private GermState[] states;
        private GermExposureMonitor.Instance monitor;
        private Sicknesses sicknesses;
        private KPrefabID prefabId;
        private KSelectable selectable;
        private PrimaryElement body;
        private AttributeInstance germResistance;
        private AttributeInstance doctored;
        private AttributeInstance airConsumption;
        private bool stored;
        private bool normalized;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            stored = GetComponent<StoredMinionIdentity>() != null;
            if (!stored)
            {
                Subscribe((int)GameHashes.SicknessCured, OnCuredDelegate, this);
            }
        }

        /// <summary>Finds the game parts this works with; false on a stored copy or before the Duplicant's monitors start.</summary>
        private bool Bind()
        {
            if (monitor != null)
            {
                return true;
            }
            if (stored)
            {
                return false;
            }
            monitor = gameObject.GetSMI<GermExposureMonitor.Instance>();
            MinionModifiers modifiers = GetComponent<MinionModifiers>();
            if (monitor == null || modifiers == null)
            {
                monitor = null;
                return false;
            }
            sicknesses = modifiers.sicknesses;
            prefabId = GetComponent<KPrefabID>();
            selectable = GetComponent<KSelectable>();
            body = GetComponent<PrimaryElement>();
            germResistance = Db.Get().Attributes.GermResistance.Lookup(gameObject);
            doctored = Db.Get().Attributes.DoctoredLevel.Lookup(gameObject);
            airConsumption = Db.Get().Attributes.AirConsumptionRate.Lookup(gameObject);
            BindStages();
            BindContamination();
            List<AbsorbedGerm> germs = AbsorbedGermRules.All;
            states = new GermState[germs.Count];
            for (int i = 0; i < germs.Count; i++)
            {
                states[i] = new GermState { Owner = this, Germ = germs[i] };
            }
            return true;
        }

        // ---- Values ---------------------------------------------------------------------------------

        internal float Amount(AbsorbedGerm germ)
        {
            return amounts.TryGetValue(germ.Id, out float value) ? value : 0f;
        }

        /// <summary>Sets the amount; below 1 germ the entry goes. Tests use it to set up a Duplicant.</summary>
        internal void SetAmount(AbsorbedGerm germ, float value)
        {
            if (value < 1f)
            {
                amounts.Remove(germ.Id);
            }
            else
            {
                amounts[germ.Id] = value;
            }
        }

        /// <summary>The saved amounts by germ id, tracked or not (for tests).</summary>
        internal Dictionary<HashedString, float> SavedAmounts => amounts;

        private float Resistance => germResistance != null ? germResistance.GetTotalValue() : 0f;

        internal bool IsSick(AbsorbedGerm germ) => sicknesses != null && germ.Sickness != null && sicknesses.Has(germ.Sickness);

        /// <summary>
        /// The game's own gates: innate immunity, required and excluded traits, the recovery effects. A contaminant: the
        /// colony's level tracks it and the Duplicant has the game's radiation.
        /// </summary>
        internal bool CanAbsorb(AbsorbedGerm germ)
        {
            if (!Bind())
            {
                return false;
            }
            if (germ.Contaminant != null)
            {
                return CanBeContaminated && germ.TrackedAt(GermDifficulty.Level);
            }
            return !monitor.IsImmuneToDisease(germ.Exposure.sickness_id) && GermsAbsorbed.ValidForTraits(monitor, germ.Exposure);
        }

        /// <summary>From <see cref="AbsorbedGermRules.AtRiskShare"/> of the threshold up to it, not sick: worth a look.</summary>
        internal bool AtRisk(AbsorbedGerm germ)
        {
            if (germ.Sickness == null)
            {
                return false;
            }
            float amount = Amount(germ);
            float threshold = Threshold(germ);
            return amount >= threshold * AbsorbedGermRules.AtRiskShare && amount < threshold && !IsSick(germ) && CanAbsorb(germ);
        }

        /// <summary>The Default level's limit for this cycle is used up: more of this germ is not absorbed until the next.</summary>
        internal bool CycleLimitReached(AbsorbedGerm germ)
        {
            float limit = germ.CycleLimit(GermDifficulty.Level);
            return !float.IsPositiveInfinity(limit) && absorbedCycle == GameClock.Instance.GetCycle()
                && absorbedThisCycle.TryGetValue(germ.Id, out float taken) && taken >= limit * Epsilon;
        }

        /// <summary>Past the threshold, not sick yet: the next wake-up makes the Duplicant sick (never for a contaminant).</summary>
        internal bool SickOnWaking(AbsorbedGerm germ)
        {
            return germ.Sickness != null && Amount(germ) >= Threshold(germ) && !IsSick(germ) && CanAbsorb(germ);
        }

        internal float ClearanceMultiplier(AbsorbedGerm germ)
        {
            if (doctored != null && doctored.GetTotalValue() > 0f)
            {
                return AbsorbedGermRules.DoctoredClearance;
            }
            if (IsSick(germ))
            {
                return 0f;
            }
            return prefabId != null && prefabId.HasTag(GameTags.Asleep) ? AbsorbedGermRules.AsleepClearance : 1f;
        }

        /// <summary>Germs a second, intake and growth less clearance.</summary>
        internal float NetRate(AbsorbedGerm germ)
        {
            if (!Bind())
            {
                return 0f;
            }
            GermState state = states[germ.Index];
            float clearing = Amount(germ) * AbsorbedGermRules.ClearancePerCycle * ClearanceMultiplier(germ) / Constants.SECONDS_PER_CYCLE;
            return state.BreathingRate + state.SkinRate + GrowthRate(germ) - clearing;
        }

        // ---- Intake ---------------------------------------------------------------------------------

        /// <summary>One meal, drink or tube ride of a tracked germ, as the game's exposure monitor saw it.</summary>
        internal void OnInjected(AbsorbedGerm germ, int count, Tag source, Sickness.InfectionVector vector)
        {
            if (!Bind() || !germ.Takes(vector) || !CanAbsorb(germ))
            {
                return;
            }
            float taken = count - germ.Floor(GermDifficulty.Level);
            if (taken > 0f)
            {
                Absorb(germ, taken * germ.Share(Resistance), source, vector);
            }
        }

        /// <summary>
        /// One breath of gas carrying a tracked germ. Counted as a standard breath at the gas's concentration: the germs
        /// per kg above the floor, times the air a Duplicant breathes at the base rate in that time. So a Duplicant who
        /// breathes more (Polluted Oxygen's "Yucky Lungs", Mouth Breather) or a longer sim step does not absorb more,
        /// as the game's exposure, which counts seconds in germy air, does not depend on them either.
        /// </summary>
        internal void OnBreath(AbsorbedGerm germ, float kg, int count, Tag source)
        {
            if (kg <= 0f || !Bind() || !germ.Takes(Sickness.InfectionVector.Inhalation) || !CanAbsorb(germ))
            {
                return;
            }
            float rate = airConsumption != null ? airConsumption.GetTotalValue() : 0f;
            float baseRate = AbsorbedGermRules.BaseBreathPerSecond;
            float standardKg = kg * baseRate / (rate > 0f ? rate : baseRate);
            float perKg = count / kg - germ.FloorPerKg(GermDifficulty.Level);
            if (perKg > 0f)
            {
                Absorb(germ, perKg * standardKg * germ.Share(Resistance), source, Sickness.InfectionVector.Inhalation);
            }
        }

        private void Absorb(AbsorbedGerm germ, float germs, Tag source, Sickness.InfectionVector vector)
        {
            if (germs <= 0f)
            {
                return;
            }
            float limit = germ.CycleLimit(GermDifficulty.Level);
            if (!float.IsPositiveInfinity(limit))
            {
                int cycle = GameClock.Instance.GetCycle();
                if (cycle != absorbedCycle)
                {
                    absorbedThisCycle.Clear();
                    absorbedCycle = cycle;
                }
                absorbedThisCycle.TryGetValue(germ.Id, out float taken);
                germs = Math.Min(germs, limit - taken);
                if (germs <= 0f)
                {
                    return;
                }
                absorbedThisCycle[germ.Id] = taken + germs;
            }
            float before = Amount(germ);
            float cap = germ.Cap(GermDifficulty.Level, Threshold(germ));
            amounts[germ.Id] = Math.Min(before + germs, Math.Max(before, cap));
            GermState state = states[germ.Index];
            float now = GameClock.Instance.GetTime();
            state.LastIntake = now;
            if (vector == Sickness.InfectionVector.Inhalation)
            {
                state.BreathingThisSecond += germs;
            }
            else if (source.IsValid)
            {
                state.LastEvent = germs;
                state.LastEventTime = now;
                state.LastEventSource = source;
            }
            state.HasSource = true;
            state.LastSource = source;
            state.LastVector = vector;
            state.LastPosition = transform.GetPosition();
        }

        // ---- Every second ---------------------------------------------------------------------------

        public void Sim1000ms(float dt)
        {
            if (!GermsAbsorbed.On || !Bind())
            {
                return;
            }
            try
            {
                if (prefabId.HasTag(GameTags.Dead))
                {
                    if (!died)
                    {
                        died = true;
                        StopStages();
                    }
                    return;
                }
                if (!normalized)
                {
                    Normalize();
                }
                GermLevel level = GermDifficulty.Level;
                float now = GameClock.Instance.GetTime();
                KeepLastCycle();
                List<AbsorbedGerm> germs = AbsorbedGermRules.All;
                for (int i = 0; i < germs.Count && !died; i++)
                {
                    AbsorbedGerm germ = germs[i];
                    GermState state = states[i];
                    state.BreathingRate = dt > 0f ? state.BreathingThisSecond / dt : 0f;
                    state.BreathingThisSecond = 0f;
                    TakeFromSkin(germ, state, level, dt);
                    Clear(germ, dt, ClearanceMultiplier(germ));
                    if (germ.Contaminant != null)
                    {
                        Contaminate(germ, state, dt);
                    }
                    else
                    {
                        Course(germ, state, level, dt, now);
                    }
                    UpdateStatus(germ, state, now);
                }
                if (!died)
                {
                    Behaviours(now);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermsAbsorbed.Tick", e);
            }
        }

        /// <summary>Hand to mouth: a share of the tracked germ on the body (illnesses caught by eating or contact).</summary>
        private void TakeFromSkin(AbsorbedGerm germ, GermState state, GermLevel level, float dt)
        {
            state.SkinRate = 0f;
            float share = AbsorbedGermRules.SkinSharePerSecond[(int)level];
            if (share <= 0f || !germ.FromSkin || body == null || body.DiseaseIdx != germ.DiseaseIndex || body.DiseaseCount <= 0)
            {
                return;
            }
            state.SkinCarry += body.DiseaseCount * share * dt;
            int take = (int)state.SkinCarry;
            if (take <= 0)
            {
                return;
            }
            state.SkinCarry -= take;
            if (!CanAbsorb(germ))
            {
                return;
            }
            body.ModifyDiseaseCount(-take, "GermsAbsorbed.Skin");
            float absorbed = take * germ.Share(Resistance);
            Absorb(germ, absorbed, Tag.Invalid, Sickness.InfectionVector.Contact);
            state.SkinRate = dt > 0f ? absorbed / dt : 0f;
        }

        /// <summary>Exponential clearance over <paramref name="seconds"/> at <paramref name="multiplier"/> times the base rate.</summary>
        internal void Clear(AbsorbedGerm germ, float seconds, float multiplier)
        {
            float amount = Amount(germ);
            if (amount <= 0f || multiplier <= 0f)
            {
                return;
            }
            SetAmount(germ, amount * (float)Math.Exp(-AbsorbedGermRules.ClearancePerCycle * multiplier * seconds / Constants.SECONDS_PER_CYCLE));
        }

        private void UpdateStatus(AbsorbedGerm germ, GermState state, float now)
        {
            float amount = Amount(germ);
            float threshold = Threshold(germ);
            bool show = amount >= 1f && threshold > 0f && !IsSick(germ) && state.Contamination == Guid.Empty
                && (now - state.LastIntake <= AbsorbedGermRules.RecentSeconds || amount >= threshold * AbsorbedGermRules.StatusFromShare);
            if (show)
            {
                int percent = (int)(amount / threshold * 100f);
                if (percent != state.StatusPercent || state.StatusText == null)
                {
                    state.StatusPercent = percent;
                    state.StatusText = string.Format(percent >= 100 && germ.Sickness != null ? T.StatusLineWaking : T.StatusLine, RowName(state), percent);
                }
                bool warns = amount >= threshold * AbsorbedGermRules.AtRiskShare && germ.Sickness != null;
                if (state.Status != Guid.Empty && warns != state.StatusWarns)
                {
                    state.Status = selectable.RemoveStatusItem(state.Status);
                }
                if (state.Status == Guid.Empty && selectable != null)
                {
                    state.StatusWarns = warns;
                    state.Status = selectable.AddStatusItem(warns ? StatusLineWarning : StatusLine, state);
                }
            }
            else if (state.Status != Guid.Empty)
            {
                state.Status = selectable.RemoveStatusItem(state.Status);
            }
        }

        private static string RowName(GermState state)
        {
            return state.RowName ?? (state.RowName = string.Format(T.RowName, state.Germ.Name));
        }

        /// <summary>The name of this germ's rows ("Absorbed Slimelung").</summary>
        internal string RowName(AbsorbedGerm germ) => Bind() ? RowName(states[germ.Index]) : string.Format(T.RowName, germ.Name);

        private static StatusItem StatusLine => statusItem ?? (statusItem = NewStatusItem("GravitasToolkitGermsAbsorbed", StatusItem.IconType.Info, NotificationType.Neutral));

        /// <summary>The same line in yellow, from <see cref="AbsorbedGermRules.AtRiskShare"/> of the threshold.</summary>
        private static StatusItem StatusLineWarning => statusItemWarning ?? (statusItemWarning = NewStatusItem("GravitasToolkitGermsAbsorbedRisk", StatusItem.IconType.Exclamation, NotificationType.BadMinor));

        private static StatusItem NewStatusItem(string id, StatusItem.IconType icon, NotificationType type)
        {
            return new StatusItem(id, "", "", "", icon, type, allow_multiples: true, OverlayModes.Disease.ID, status_overlays: 2)
            {
                resolveStringCallback = (str, data) => (data as GermState)?.StatusText ?? str,
                resolveTooltipCallback = (str, data) => data is GermState s ? s.Owner.Tooltip(s.Germ, withClick: true) : str,
                statusItemClickCallback = FocusLastExposure,
            };
        }

        /// <summary>As the game's exposure lines: the camera goes to the last intake and the germ overlay opens.</summary>
        private static void FocusLastExposure(object data)
        {
            if (!(data is GermState state) || !state.HasSource)
            {
                return;
            }
            GameUtil.FocusCamera(state.LastPosition);
            if (OverlayScreen.Instance != null && OverlayScreen.Instance.mode == OverlayModes.None.ID)
            {
                OverlayScreen.Instance.ToggleOverlay(OverlayModes.Disease.ID);
            }
        }

        /// <summary>Takes the game's Contact and Exposed states off tracked germs (their status lines go with them).</summary>
        private void Normalize()
        {
            normalized = true;
            List<AbsorbedGerm> germs = AbsorbedGermRules.All;
            for (int i = 0; i < germs.Count; i++)
            {
                if (germs[i].Exposure == null)
                {
                    continue;
                }
                string id = germs[i].Exposure.germ_id;
                GermExposureMonitor.ExposureState current = monitor.GetExposureState(id);
                if (current == GermExposureMonitor.ExposureState.Contact || current == GermExposureMonitor.ExposureState.Exposed)
                {
                    monitor.SetExposureState(id, GermExposureMonitor.ExposureState.None);
                }
            }
        }

        /// <summary>A setting changed: the cached texts are written again when next shown.</summary>
        internal void ForgetTexts()
        {
            if (states == null)
            {
                return;
            }
            foreach (GermState state in states)
            {
                state.Tooltip = null;
                state.StageTooltipKey = -1;
            }
        }

        /// <summary>Turned off: status lines and everything a stage shows or does go; the amounts and stage counts stay, unused.</summary>
        internal void Stop()
        {
            normalized = false;
            if (states == null)
            {
                return;
            }
            foreach (GermState state in states)
            {
                if (state.Status != Guid.Empty)
                {
                    state.Status = selectable.RemoveStatusItem(state.Status);
                }
            }
            StopStages();
        }

        protected override void OnCleanUp()
        {
            try
            {
                StopStages();
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermsAbsorbed.CleanUp", e);
            }
            base.OnCleanUp();
        }

        // ---- Falling sick and recovering -----------------------------------------------------------

        /// <summary>
        /// Right before the game's wake-up check: a tracked germ past its threshold is marked contracted, with its last
        /// source, so the game makes the Duplicant sick with its usual "Contracted by" text.
        /// </summary>
        internal void ContractOnWaking()
        {
            if (!Bind())
            {
                return;
            }
            List<AbsorbedGerm> germs = AbsorbedGermRules.All;
            for (int i = 0; i < germs.Count; i++)
            {
                AbsorbedGerm germ = germs[i];
                if (!SickOnWaking(germ))
                {
                    continue;
                }
                string id = germ.Exposure.germ_id;
                GermExposureMonitor.ExposureState current = monitor.GetExposureState(id);
                if (current == GermExposureMonitor.ExposureState.Sick || current == GermExposureMonitor.ExposureState.Contracted)
                {
                    continue;
                }
                GermState state = states[i];
                if (state.HasSource)
                {
                    monitor.lastDiseaseSources[germ.Id] = new GermExposureMonitor.Instance.DiseaseSourceInfo(
                        state.LastSource, state.LastVector, 1f, state.LastPosition);
                }
                monitor.SetExposureState(id, GermExposureMonitor.ExposureState.Contracted);
            }
        }

        private void OnCured(object data)
        {
            try
            {
                if (!(data is SicknessInstance cured) || !Bind())
                {
                    return;
                }
                List<AbsorbedGerm> germs = AbsorbedGermRules.All;
                for (int i = 0; i < germs.Count; i++)
                {
                    if (germs[i].Sickness == cured.Sickness)
                    {
                        amounts.Remove(germs[i].Id);
                        states[i].StatusPercent = -1;
                        OnStagesCured(germs[i], states[i]);
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("GermsAbsorbed.Cured", e);
            }
        }

        // ---- Texts ----------------------------------------------------------------------------------

        /// <summary>The figure shown for an amount: exact below 1,000, else to the hundred.</summary>
        internal static int Shown(float amount)
        {
            return amount < 1000f ? Mathf.RoundToInt(amount) : Mathf.RoundToInt(amount / 100f) * 100;
        }

        /// <summary>
        /// A germ count in a few characters, as the game shortens large figures: exact below 1,000, "7.4k" below 10,000,
        /// "74k" below a million, then "1.2M" / "12M".
        /// </summary>
        internal static string Short(float amount)
        {
            if (amount < 999.5f)
            {
                return Mathf.RoundToInt(amount).ToString("N0");
            }
            if (amount < 999500f)
            {
                return string.Format(T.Thousands, (amount / 1000f).ToString(amount < 9950f ? "0.#" : "0"));
            }
            return string.Format(T.Millions, (amount / 1000000f).ToString(amount < 9950000f ? "0.#" : "0"));
        }

        /// <summary>The tooltip of the row and the status line; rebuilt only when a figure in it changes.</summary>
        internal string Tooltip(AbsorbedGerm germ, bool withClick)
        {
            if (!Bind())
            {
                return "";
            }
            GermState state = states[germ.Index];
            GermLevel level = GermDifficulty.Level;
            float now = GameClock.Instance.GetTime();
            float amount = Amount(germ);
            float threshold = Threshold(germ);
            float resistance = Resistance;
            float multiplier = ClearanceMultiplier(germ);
            float growth = GrowthRate(germ) * Constants.SECONDS_PER_CYCLE;
            int highest = germ.Contaminant != null ? 0 : HighestStage(germ, level);
            bool recentEvent = now - state.LastEventTime <= EventShownSeconds;
            bool waking = SickOnWaking(germ);
            bool limited = CycleLimitReached(germ);
            bool contaminant = germ.Contaminant != null;
            long key = Shown(amount);
            key = key * 31 + (long)threshold;
            key = key * 31 + Mathf.RoundToInt(state.BreathingRate);
            key = key * 31 + Mathf.RoundToInt(state.SkinRate);
            key = key * 31 + Mathf.RoundToInt(growth);
            key = key * 8 + highest;
            key = key * 31 + (recentEvent ? Mathf.RoundToInt(state.LastEvent) + 1 : 0);
            key = key * 31 + (int)multiplier;
            key = key * 31 + Mathf.RoundToInt(resistance * 100f);
            key = key * 8 + (limited ? 4 : 0) + (waking ? 2 : 0) + (withClick && state.HasSource ? 1 : 0);
            if (contaminant)
            {
                key = key * 1009 + Mathf.RoundToInt(RadsPerCycle(germ));
                key = key * 5 + state.RadStage;
            }
            if (key == state.TooltipKey && state.Tooltip != null)
            {
                return state.Tooltip;
            }
            text.Clear();
            if (contaminant && state.Contamination != Guid.Empty)
            {
                // Contaminated, the line is the condition's: its name heads the tooltip, the germs' name follows.
                text.Append("<b>").Append(germ.SicknessName).Append("</b>\n").Append(RowName(state)).Append(": ");
            }
            else
            {
                text.Append("<b>").Append(RowName(state)).Append("</b>\n");
            }
            if (threshold > 0f)
            {
                text.AppendFormat(T.TipValue, Shown(amount), threshold);
            }
            else
            {
                text.Append(Shown(amount).ToString("N0"));
            }
            if (state.BreathingRate >= 0.5f)
            {
                text.Append('\n').AppendFormat(T.TipBreathing, state.BreathingRate);
            }
            if (state.SkinRate >= 0.5f)
            {
                text.Append('\n').AppendFormat(T.TipSkin, state.SkinRate);
            }
            if (recentEvent)
            {
                text.Append('\n').AppendFormat(T.TipEvent, STRINGS.UI.StripLinkFormatting(state.LastEventSource.ProperName()), state.LastEvent);
            }
            if (growth >= 0.5f)
            {
                text.Append('\n').AppendFormat(T.TipGrowing, growth);
            }
            if (multiplier > 0f)
            {
                int percent = Mathf.RoundToInt(AbsorbedGermRules.ClearancePerCycle * multiplier * 100f);
                LocString clearing = multiplier >= AbsorbedGermRules.DoctoredClearance ? T.TipClearingDoctored
                    : multiplier >= AbsorbedGermRules.AsleepClearance ? T.TipClearingAsleep : T.TipClearing;
                text.Append('\n').AppendFormat(clearing, percent);
            }
            if (resistance != 0f && !contaminant)
            {
                text.Append('\n').AppendFormat(T.TipResistance, Db.Get().Attributes.GermResistance.Name,
                    GameUtil.AddPositiveSign(GameUtil.GetFormattedSimple(resistance), resistance > 0f), germ.Share(resistance));
            }
            if (limited)
            {
                text.Append('\n').Append(T.TipCycleLimit);
            }
            if (waking)
            {
                text.Append('\n').Append(T.TipSickOnWaking);
            }
            if (contaminant)
            {
                AppendContamination(text, germ);
            }
            for (int stage = 2; stage <= Math.Min(highest, 3) && !contaminant; stage++)
            {
                float at = threshold * (stage == 2 ? AbsorbedGermRules.Stage2At : AbsorbedGermRules.Stage3At);
                text.Append('\n').AppendFormat(T.TipStageAt, germ.Stages.Stage(stage)?.Name, at);
            }
            if (withClick && state.HasSource)
            {
                text.Append("\n\n").Append(T.TipClick);
            }
            state.TooltipKey = key;
            state.Tooltip = text.ToString();
            return state.Tooltip;
        }

        /// <summary>The germ's line of the immune system panel and its tooltip; rebuilt only when a figure changes.</summary>
        internal string ImmuneText(AbsorbedGerm germ, out string tooltip)
        {
            tooltip = "";
            if (!Bind())
            {
                return "";
            }
            GermState state = states[germ.Index];
            float threshold = Threshold(germ);
            float resistance = Resistance;
            float share = CanAbsorb(germ) ? germ.Share(resistance) : 0f;
            long key = (long)threshold * 1000 + Mathf.RoundToInt(share * 100f) * 2 + (resistance != 0f ? 1 : 0);
            if (key != state.ImmuneKey || state.ImmuneText == null)
            {
                state.ImmuneKey = key;
                // The game's own lines keep the germ's codex link: so do these.
                string name = GermSensorFilter.GermName(germ.Disease);
                state.ImmuneText = resistance != 0f || share <= 0f
                    ? string.Format(T.ImmuneLineShare, name, threshold, share)
                    : string.Format(T.ImmuneLine, name, threshold);
                state.ImmuneTooltip = "<b>" + germ.Name + "</b>\n" + string.Format(T.ImmuneTipSickAt, threshold) + "\n"
                    + string.Format(T.ImmuneTipShare, Mathf.RoundToInt(share * 100f));
            }
            tooltip = state.ImmuneTooltip;
            return state.ImmuneText;
        }

        // ---- Minion storage: the stored copy is another object ------------------------------------

        public void PushTo(StoredMinionIdentity destination)
        {
            if (destination != null)
            {
                AbsorbedGerms copy = destination.gameObject.AddOrGet<AbsorbedGerms>();
                copy.amounts = new Dictionary<HashedString, float>(amounts);
                copy.constitution = constitution;
                copy.peaks = new Dictionary<HashedString, int>(peaks);
                copy.untreated = new Dictionary<HashedString, float>(untreated);
                copy.deathAfter = deathAfter;
            }
        }

        public void PullFrom(StoredMinionIdentity source)
        {
            AbsorbedGerms stored = source != null ? source.GetComponent<AbsorbedGerms>() : null;
            if (stored != null && stored.amounts != null)
            {
                amounts = new Dictionary<HashedString, float>(stored.amounts);
                constitution = stored.constitution;
                peaks = new Dictionary<HashedString, int>(stored.peaks ?? new Dictionary<HashedString, int>());
                untreated = new Dictionary<HashedString, float>(stored.untreated ?? new Dictionary<HashedString, float>());
                deathAfter = stored.deathAfter;
            }
        }

        public void AddStoredMinionGameObjectRequirements(GameObject storedMinionGameObject)
        {
            storedMinionGameObject.AddOrGet<AbsorbedGerms>();
        }
    }
}
