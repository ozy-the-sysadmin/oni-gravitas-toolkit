using OniKit.Ui;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The few shapes the PC interface draws itself (white, tinted by the theme): speed controls, the warning triangle and
    /// its mark, the attention dot, the search lens. Everything with a game meaning (buildings, tools, overlays,
    /// materials) uses the game's own sprites.
    /// </summary>
    internal static class PcGlyphs
    {
        /// <summary>Painted at 48 px; coordinates in the kit painter's 16-unit box.</summary>
        private const int S = 48;

        public static Sprite Pause => UiGlyphs.Make("PcPause", p =>
        {
            p.Box(4f, 2f, 7f, 14f);
            p.Box(9f, 2f, 12f, 14f);
        }, S);

        public static Sprite Play1 => UiGlyphs.Make("PcPlay1", p => p.Triangle(4f, 1.667f, 13.333f, 8f, 4f, 14.333f), S);

        public static Sprite Play2 => UiGlyphs.Make("PcPlay2", p =>
        {
            p.Triangle(1f, 3f, 8f, 8f, 1f, 13f);
            p.Triangle(8f, 3f, 15f, 8f, 8f, 13f);
        }, S);

        public static Sprite Play3 => UiGlyphs.Make("PcPlay3", p =>
        {
            p.Triangle(0.333f, 4f, 5.333f, 8f, 0.333f, 12f);
            p.Triangle(5.333f, 4f, 10.333f, 8f, 5.333f, 12f);
            p.Triangle(10.333f, 4f, 15.333f, 8f, 10.333f, 12f);
        }, S);

        /// <summary>The warning triangle's body (tinted danger); <see cref="WarnMark"/> is drawn over it (tinted on-danger).</summary>
        public static Sprite Warn => UiGlyphs.Make("PcWarn", p => p.Triangle(8f, 1f, 15.333f, 14.667f, 0.667f, 14.667f), S);

        public static Sprite WarnMark => UiGlyphs.Make("PcWarnMark", p =>
        {
            p.Line(8f, 5.667f, 8f, 10f, 1.667f);
            p.Disc(8f, 12.333f, 1f);
        }, S);

        public static Sprite Dot => UiGlyphs.Make("PcDot", p => p.Disc(8f, 8f, 7.333f), S);

        public static Sprite Ring => UiGlyphs.Make("PcRing", p => p.Ring(8f, 8f, 6.667f, 1f), S);

        public static Sprite Lens => UiGlyphs.Make("PcLens", p =>
        {
            p.Ring(6.667f, 6.667f, 4.333f, 1.667f);
            p.Line(10f, 10f, 14.333f, 14.333f, 1.833f);
        }, S);

        public static Sprite Shift => UiGlyphs.Make("PcShift", p =>
        {
            p.Triangle(8f, 1f, 15.5f, 8.5f, 0.5f, 8.5f);
            p.Box(5f, 8f, 6f, 7f);
        }, S);

        public static Sprite ArrowDown => UiGlyphs.Make("PcArrowDown", p => p.Triangle(2f, 3.333f, 14f, 3.333f, 8f, 13.333f), S);

        public static Sprite Cross => UiGlyphs.Make("PcCross", p =>
        {
            p.Line(4f, 4f, 12f, 12f, 1.5f);
            p.Line(12f, 4f, 4f, 12f, 1.5f);
        }, S);

        /// <summary>A push pin.</summary>
        public static Sprite Pin => UiGlyphs.Make("PcPin", p =>
        {
            p.Box(5f, 12.5f, 11f, 14.5f);
            p.Box(6f, 7f, 10f, 13f);
            p.Box(3.5f, 5.5f, 12.5f, 7.5f);
            p.Line(8f, 6f, 8f, 1f, 1.5f);
        }, S);

        public static Sprite Chevron => UiGlyphs.Make("PcChevron", p => p.Triangle(3.333f, 5.667f, 12.667f, 5.667f, 8f, 11f), S);

        /// <summary>A full disc with a sector cut out: drawn with Image.fillAmount for the cycle's progress.</summary>
        public static Sprite Disc => UiGlyphs.Make("PcDisc", p => p.Disc(8f, 8f, 7.833f), S);
    }
}
