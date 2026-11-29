namespace GravitasToolkit.Features
{
    /// <summary>Texts of Germs Absorbed: the Duplicant's rows, status line, immune panel, hover line and the Sickness diagnostic.</summary>
    internal static class GermsAbsorbedText
    {
        public static LocString RowName = "Absorbed {0}";
        public static LocString RowValue = "{0}: {1:N0} / {2:N0}";
        public static LocString StatusLine = "{0}: {1}%";
        public static LocString TipValue = "{0:N0} / {1:N0}";
        public static LocString TipBreathing = "Breathing: +{0:N0}/s";
        public static LocString TipSkin = "Skin: +{0:N0}/s";
        public static LocString TipEvent = "{0}: +{1:N0}";
        public static LocString TipClearing = "Clearing: -{0}%/cycle";
        public static LocString TipClearingAsleep = "Clearing, asleep: -{0}%/cycle";
        public static LocString TipClearingDoctored = "Clearing, doctored: -{0}%/cycle";
        public static LocString TipResistance = "{0} {1}: ×{2:0.00}";
        public static LocString TipSickOnWaking = "Sick on waking";
        public static LocString TipClick = "<i>Click to jump to the last exposure location</i>";
        public static LocString ImmuneTitle = "IMMUNE SYSTEM";
        public static LocString ImmuneLine = "    • {0}: {1:N0}";
        public static LocString ImmuneLineShare = "    • {0}: {1:N0} · ×{2:0.00}";
        public static LocString ImmuneTipSickAt = "Sick at: {0:N0}";
        public static LocString ImmuneTipShare = "Share absorbed: {0}%";
        public static LocString Inhaled = "Inhaled: +{0:N0}/s";

        public static LocString DiagnosticName = "Sickness";
        public static LocString DiagnosticCheckSick = "Check sick";
        public static LocString DiagnosticIllness = "    • {0}: <b>{1}</b>";
        public static LocString DiagnosticWaking = "    • Sick on waking: <b>{0}</b>";
        public static LocString DiagnosticNone = "    • No sickness";
    }
}
