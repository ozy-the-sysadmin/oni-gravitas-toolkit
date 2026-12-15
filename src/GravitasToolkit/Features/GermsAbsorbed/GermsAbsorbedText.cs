namespace GravitasToolkit.Features
{
    /// <summary>Texts of Germs Absorbed: the Duplicant's rows, status line, immune panel, hover line and the Sickness diagnostic.</summary>
    internal static class GermsAbsorbedText
    {
        public static LocString RowName = "Absorbed {0}";
        public static LocString Thousands = "{0}k";
        public static LocString Millions = "{0}M";
        /// <summary>The status line and the Condition row: {1} is the share of the amount that makes them sick.</summary>
        public static LocString StatusLine = "{0}: {1}%";
        public static LocString StatusLineWaking = "{0}: {1}%, sick on waking";
        public static LocString TipValue = "{0:N0} / {1:N0}";
        public static LocString TipBreathing = "Breathing: +{0:N0}/s";
        public static LocString TipSkin = "Skin, until washed: +{0:N0}/s";
        public static LocString TipEvent = "{0}: +{1:N0}";
        public static LocString TipClearing = "Clearing: -{0}%/cycle";
        public static LocString TipClearingAsleep = "Clearing, asleep: -{0}%/cycle";
        public static LocString TipClearingDoctored = "Clearing, doctored: -{0}%/cycle";
        public static LocString TipResistance = "{0} {1}: ×{2:0.00}";
        public static LocString TipSickOnWaking = "Sick on waking";
        public static LocString TipCycleLimit = "No more absorbed this cycle";
        public static LocString TipClick = "<i>Click to jump to the last exposure location</i>";
        public static LocString ImmuneTitle = "IMMUNE SYSTEM";
        public static LocString ImmuneLine = "    • {0}: {1:N0}";
        public static LocString ImmuneLineShare = "    • {0}: {1:N0} · ×{2:0.00}";
        public static LocString ImmuneTipSickAt = "Sick at: {0:N0}";
        public static LocString ImmuneTipShare = "Share absorbed: {0}%";
        public static LocString Inhaled = "Inhaled: +{0:N0}/s";
        public static LocString InhaledSick = "Inhaled: +{0:N0}/s, sick in {1}";

        public static LocString DiagnosticName = "Sickness";
        public static LocString DiagnosticCheckSick = "Check sick";
        public static LocString DiagnosticIllness = "    • {0}: <b>{1}</b>";
        public static LocString DiagnosticWaking = "    • Sick on waking: <b>{0}</b>";
        public static LocString DiagnosticAtRisk = "    • At risk: <b>{0}</b>";
        public static LocString DiagnosticNone = "    • No sickness";
        public static LocString DiagnosticStage = ", {0}";
        public static LocString DiagnosticCountdown = ", <b>{0}</b>";

        public static LocString StageSlime2 = "Clogged Lungs";
        public static LocString StageSlime3 = "Drowning in Slime";
        public static LocString StageSlime4 = "Choking";
        public static LocString StageFood2 = "Dysentery";
        public static LocString StageFood3 = "Dehydrated";
        public static LocString StageZombie2 = "Fungal Fog";
        public static LocString StageZombie3 = "Spore Trance";
        public static LocString StageZombie4 = "Overgrown";
        public static LocString StageSevere = "Severe";
        public static LocString StageCritical = "Critical";
        public static LocString StageDying = "Dying";

        public static LocString AfterScarredLungs = "Scarred Lungs";
        public static LocString AfterScarredLungsTip = "Slimelung left scars: this Duplicant uses more oxygen and moves slower.";
        public static LocString AfterWeakStomach = "Weak Stomach";
        public static LocString AfterWeakStomachTip = "Food Poisoning comes back at half the usual germs.";
        public static LocString AfterFungalFatigue = "Fungal Fatigue";
        public static LocString AfterFungalFatigueTip = "Worn out by Zombie Spores: this Duplicant tires faster and learns slower.";

        public static LocString StatusStage = "{0}: {1}";
        public static LocString StatusStageCountdown = "{0}: {1}, {2}";
        public static LocString TipStage = "<b>Stage {0} of {1}: {2}</b>";
        public static LocString TipModifier = "    • {0}: {1}";
        public static LocString TipCough = "    • Coughs twice as often";
        public static LocString TipPuff = "    • Puffs out spores";
        public static LocString TipVomit = "    • Vomits {0} times a cycle";
        public static LocString TipShamble = "    • Shambles";
        public static LocString TipTrance = "    • Falls into a trance every few minutes";
        public static LocString TipAfter = "After recovery: {0}, {1}";
        public static LocString TipGrowing = "Growing: +{0:N0}/cycle";
        public static LocString TipStageAt = "{0} at {1:N0}";
        public static LocString NotificationTip = "These Duplicants are getting sicker:";
        public static LocString NotificationCountdown = "{0}: {1}";
        public static LocString NotificationDying = "{0} is dying of {1}";
        public static LocString NotificationDyingSoon = "{0} will die of {1} within a cycle";
        public static LocString NotificationDyingTip = "Without a doctor at a Triage Cot or medicine, {0} dies of {1} in {2}.";

        public static LocString ContaminationName = "Internal Contamination";
        public static LocString ContaminationStatus = "{0}: +{1}";
        public static LocString ContaminationNotificationTip = "These Duplicants are irradiated from the inside:";
        public static LocString TipRads = "Irradiating: +{0}";
        public static LocString TipRadiationResistance = "{0}: -{1}";
        public static LocString TipMarrow = "If it reaches Extreme: {0}, {1}";
        public static LocString RowValueNoThreshold = "{0}: {1}";
        public static LocString AfterIrradiatedMarrow = "Irradiated Marrow";
        public static LocString AfterIrradiatedMarrowTip = "Radioactive Contaminants damaged this Duplicant's bone marrow: lower maximum health.";
    }
}
