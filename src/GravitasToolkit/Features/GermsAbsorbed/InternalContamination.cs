using System;
using System.Collections.Generic;
using System.Text;
using GravitasToolkit.Core;
using Klei.AI;
using STRINGS;
using UnityEngine;
using T = GravitasToolkit.Features.GermsAbsorbedText;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// A germ that makes no illness but harms once absorbed: past its threshold the Duplicant is contaminated and the
    /// absorbed germs add rads every second, so the harm, the stages and death are the game's radiation sickness
    /// (RadiationMonitor: Minor 100, Major 300, Extreme 600, Deadly 900 rads, x the Radiation setting). Data by germ id (an
    /// open set); a germ absent from the database (radiation germs without Spaced Out) is never tracked.
    ///
    /// | Radioactive Contaminants | Default | Hardy | Virulent |
    /// |---|---|---|---|
    /// | Contaminated from (absorbed) | not tracked | 30,000 | 15,000 |
    /// | Rads a cycle | | 1 per 1,500 absorbed | 1 per 750 |
    /// | At the threshold / highest | | 20 / 600 rads a cycle | same |
    ///
    /// The rate is the design's (a dose of D germs gives about D / 97 rads at Hardy, D / 48 at Virulent with the
    /// clearance; a radbolt leaves 50 germs per rad on what it hits); the threshold is where that reaches 20 rads a cycle,
    /// a fifth of a toilet visit's recovery: below it the body copes. Floor: 1 germ per event (the game's exposure entry).
    /// Germ Resistance does not cut intake; Radiation Resistance cuts the rads, as for the radiation of a cell.
    /// </summary>
    internal sealed class Contaminant
    {
        public string GermId;

        /// <summary>Absorbed germs from which the Duplicant is contaminated, per level; 0 where the germ is not tracked.</summary>
        public float[] Threshold;

        /// <summary>Absorbed germs that add one rad a cycle, per level.</summary>
        public float[] GermsPerRad;

        /// <summary>Absorbed germs stop rising where they add this many rads a cycle.</summary>
        public float MaxRadsPerCycle;

        public float FloorGerms;

        /// <summary>Absorbed germs stop rising where they add <see cref="MaxRadsPerCycle"/>.</summary>
        public float Cap(GermLevel level) => MaxRadsPerCycle * GermsPerRad[(int)level];

        public string Name => T.ContaminationName;

        /// <summary>The game has what the harm goes through (Spaced Out's radiation).</summary>
        public bool Available() => DlcManager.FeatureRadiationEnabled();

        public static readonly Contaminant[] All =
        {
            new Contaminant
            {
                GermId = "RadiationSickness",
                Threshold = new[] { 0f, 30000f, 15000f },
                GermsPerRad = new[] { 0f, 1500f, 750f },
                MaxRadsPerCycle = 600f,
                FloorGerms = 1f,
            },
        };
    }

    /// <summary>
    /// Internal Contamination on one Duplicant (<see cref="Contaminant"/>): the rads, the status line "Internal
    /// Contamination: +20 rads/cycle", a notification when it starts, and the after-effect Irradiated Marrow (max health
    /// -20 for 10 cycles) when a radiation sickness that reached Extreme while contaminated ends. Clearance as for every
    /// absorbed germ (5 % a cycle, x3 asleep, x5 doctored), never held: a doctor clears it five times as fast, and Rad
    /// Pills (the game's radiation recovery) take away the rads it adds. Saved per germ id: the worst radiation stage of
    /// the current episode, kept from the moment the Duplicant is contaminated until the radiation sickness ends.
    /// </summary>
    public sealed partial class AbsorbedGerms
    {
        private const float MarrowLength = 10f * Constants.SECONDS_PER_CYCLE;

        private static StatusItem contaminationStatus;
        private static readonly Func<List<Notification>, object, string> ContaminationNoteTooltip = ContaminationNotificationTooltip;

        private AmountInstance radiation;
        private AttributeInstance radiationResistance;
        private RadiationMonitor.Instance radiationMonitor;

        private void BindContamination()
        {
            radiation = Db.Get().Amounts.RadiationBalance.Lookup(gameObject);
            radiationResistance = Db.Get().Attributes.RadiationResistance.Lookup(gameObject);
            radiationMonitor = gameObject.GetSMI<RadiationMonitor.Instance>();
        }

        /// <summary>The Duplicant can take in a contaminant: it has the game's radiation.</summary>
        private bool CanBeContaminated => radiation != null;

        /// <summary>Contaminated by this germ now: past its threshold at the colony's level.</summary>
        internal bool Contaminated(AbsorbedGerm germ)
        {
            float threshold = germ.Threshold(GermDifficulty.Level);
            return germ.Contaminant != null && threshold > 0f && Amount(germ) >= threshold;
        }

        /// <summary>Rads a cycle this germ adds now, after Radiation Resistance (0 when not contaminated).</summary>
        internal float RadsPerCycle(AbsorbedGerm germ)
        {
            if (!Bind() || !CanBeContaminated || !Contaminated(germ))
            {
                return 0f;
            }
            float perRad = germ.Contaminant.GermsPerRad[(int)GermDifficulty.Level];
            float resistance = radiationResistance != null ? Mathf.Clamp01(radiationResistance.GetTotalValue()) : 0f;
            return perRad > 0f ? Amount(germ) / perRad * (1f - resistance) : 0f;
        }

        /// <summary>The game's radiation stage now: 0 none, 1 Minor, 2 Major, 3 Extreme, 4 Deadly.</summary>
        internal int RadiationStage()
        {
            if (radiation == null)
            {
                return 0;
            }
            float scale = radiationMonitor != null ? radiationMonitor.difficultySettingMod : 1f;
            float rads = radiation.value / scale;
            return rads >= 900f ? 4 : rads >= 600f ? 3 : rads >= 300f ? 2 : rads >= 100f ? 1 : 0;
        }

        /// <summary>The name of a radiation stage, the game's own ("Major Radiation Sickness"); null for none.</summary>
        internal static string RadiationStageName(int stage)
        {
            switch (stage)
            {
                case 1: return DUPLICANTS.MODIFIERS.RADIATIONEXPOSUREMINOR.NAME;
                case 2: return DUPLICANTS.MODIFIERS.RADIATIONEXPOSUREMAJOR.NAME;
                case 3: return DUPLICANTS.MODIFIERS.RADIATIONEXPOSUREEXTREME.NAME;
                case 4: return DUPLICANTS.MODIFIERS.RADIATIONEXPOSUREDEADLY.NAME;
                default: return null;
            }
        }

        /// <summary>Every second, after the clearance: rads, status, notification and the episode's worst stage.</summary>
        private void Contaminate(AbsorbedGerm germ, GermState state, float dt)
        {
            if (!CanBeContaminated)
            {
                return;
            }
            if (!germ.Enabled)
            {
                // Turned off: the episode is forgotten, so no after-effect comes of it later.
                peaks.Remove(germ.Id);
            }
            bool contaminated = Contaminated(germ);
            float rads = RadsPerCycle(germ);
            if (rads > 0f)
            {
                radiation.ApplyDelta(rads / Constants.SECONDS_PER_CYCLE * dt);
            }
            int stage = RadiationStage();
            int peak = Peak(germ);
            if (contaminated || peak > 0)
            {
                if (stage == 0 && peak >= 3)
                {
                    // The radiation sickness of this episode reached Extreme while contaminated, and has ended.
                    AddMarrow();
                    peak = 0;
                }
                peak = stage == 0 && !contaminated ? 0 : Math.Max(Math.Max(peak, stage), 1);
                if (peak > 0)
                {
                    peaks[germ.Id] = peak;
                }
                else
                {
                    peaks.Remove(germ.Id);
                }
            }
            state.RadStage = contaminated ? stage : 0;
            if (contaminated && state.Contamination == Guid.Empty)
            {
                state.Contamination = selectable.AddStatusItem(ContaminationStatus, state);
            }
            else if (!contaminated && state.Contamination != Guid.Empty)
            {
                StopContamination(state);
            }
            bool alert = contaminated && Options.Instance.GermsAbsorbedAlerts != IllnessAlerts.DyingOnly;
            if (alert && state.Note == null)
            {
                state.Note = new Notification(germ.SicknessName, NotificationType.Bad, ContaminationNoteTooltip, state);
                gameObject.AddOrGet<Notifier>().Add(state.Note);
            }
            else if (!alert && state.Note != null)
            {
                RemoveNotification(state);
            }
            if (contaminated)
            {
                int shown = Mathf.RoundToInt(rads);
                if (shown != state.ContaminationShown || state.ContaminationText == null)
                {
                    state.ContaminationShown = shown;
                    state.ContaminationText = string.Format(T.ContaminationStatus, germ.SicknessName, GameUtil.GetFormattedRads(shown / Constants.SECONDS_PER_CYCLE, GameUtil.TimeSlice.PerCycle));
                }
            }
        }

        private void AddMarrow()
        {
            Effect marrow = IllnessStageTable.IrradiatedMarrow;
            if (marrow == null || effects == null || !Options.Instance.GermsAbsorbedAfterEffects)
            {
                return;
            }
            EffectInstance applied = effects.Add(marrow, should_save: true);
            if (applied != null)
            {
                applied.timeRemaining = MarrowLength;
            }
        }

        /// <summary>The contamination's status line and notification go (no longer contaminated, option off, cleaned up).</summary>
        private void StopContamination(GermState state)
        {
            if (state.Contamination != Guid.Empty && selectable != null)
            {
                selectable.RemoveStatusItem(state.Contamination);
            }
            state.Contamination = Guid.Empty;
            state.ContaminationText = null;
            state.ContaminationShown = -1;
            state.RadStage = 0;
            if (state.Germ.Contaminant != null)
            {
                RemoveNotification(state);
            }
        }

        private static StatusItem ContaminationStatus
        {
            get
            {
                if (contaminationStatus == null)
                {
                    contaminationStatus = new StatusItem("GravitasToolkitInternalContamination", "", "", "", StatusItem.IconType.Exclamation,
                        NotificationType.BadMinor, allow_multiples: true, OverlayModes.Radiation.ID, status_overlays: 2)
                    {
                        resolveStringCallback = (str, data) => (data as GermState)?.ContaminationText ?? str,
                        resolveTooltipCallback = (str, data) => data is GermState s ? s.Owner.Tooltip(s.Germ, withClick: false) : str,
                    };
                }
                return contaminationStatus;
            }
        }

        /// <summary>The tooltip lines of a contaminant, after the value and the intake lines.</summary>
        private void AppendContamination(StringBuilder s, AbsorbedGerm germ)
        {
            float threshold = germ.Threshold(GermDifficulty.Level);
            float rads = RadsPerCycle(germ);
            if (rads > 0f)
            {
                s.Append('\n').AppendFormat(T.TipRads, GameUtil.GetFormattedRads(rads / Constants.SECONDS_PER_CYCLE, GameUtil.TimeSlice.PerCycle));
                float resistance = radiationResistance != null ? radiationResistance.GetTotalValue() : 0f;
                if (resistance > 0f)
                {
                    s.Append('\n').AppendFormat(T.TipRadiationResistance, Db.Get().Attributes.RadiationResistance.Name, GameUtil.GetFormattedPercent(resistance * 100f));
                }
                string stage = RadiationStageName(RadiationStage());
                if (stage != null)
                {
                    s.Append('\n').Append(stage);
                }
                if (Options.Instance.GermsAbsorbedAfterEffects)
                {
                    s.Append('\n').AppendFormat(T.TipMarrow, IllnessStageTable.IrradiatedMarrow?.Name, GameUtil.GetFormattedCycles(MarrowLength));
                }
            }
            else if (threshold > 0f)
            {
                s.Append('\n').AppendFormat(T.TipStageAt, germ.SicknessName, threshold);
            }
        }

        private static string ContaminationNotificationTooltip(List<Notification> notes, object data)
        {
            StringBuilder s = stageText.Clear().Append(T.ContaminationNotificationTip);
            foreach (Notification note in notes)
            {
                s.Append('\n').Append(note.NotifierName);
            }
            return s.ToString();
        }
    }
}
