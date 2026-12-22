namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Player-facing text of the PC interface's alerts list and screens bar, keyed under STRINGS.GRAVITASTOOLKIT.PC_HUD.ALERTS
    /// (documentation/translations.md). Read when drawn. The alerts' titles and tooltips, the screens' names and keys are
    /// the game's own.
    /// </summary>
    internal static class PcAlertsText
    {
        public static LocString News = "News";
        public static LocString NewsTip = "Click to read the next one";
        public static LocString NewsDismiss = "Dismiss every news item";
        public static LocString Stepper = "{0} / {1}";
        public static LocString StepperTip = "Click to go to the next one";
        public static LocString MoreTip = "Click to list more alerts";
        public static LocString ShowLess = "show less";
        public static LocString HiddenShow = "show";
        public static LocString DismissTip = "Right-click: dismiss until the game raises it again";
        public static LocString Show = "Show";
        public static LocString Menu = "Menu";
        public static LocString MenuKey = "Esc";
    }
}
