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

        /// <summary>An eye: shows where something is.</summary>
        public static Sprite Eye => UiGlyphs.Make("PcEye", p =>
        {
            p.Arc(8f, 13f, 8f, -141.3f, -38.7f, 1.4f);
            p.Arc(8f, 3f, 8f, 38.7f, 141.3f, 1.4f);
            p.Disc(8f, 8f, 2.2f);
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

        // ---- Management windows ----

        /// <summary>Levels 0-5 of an errand: barred, two arrows down ... two arrows up.</summary>
        public static Sprite Level(int level)
        {
            switch (level)
            {
                case 0: return UiGlyphs.Make("PcLevel0", p =>
                {
                    p.Ring(8f, 8f, 5.9f, 2.1f);
                    p.Line(4f, 12f, 12f, 4f, 2.1f);
                }, S);
                case 1: return UiGlyphs.Make("PcLevel1", p =>
                {
                    p.Poly(2.4f, 3.1f, 3.1f, 8f, 7.6f, 12.9f, 3.1f);
                    p.Poly(2.4f, 3.1f, 8.4f, 8f, 12.9f, 12.9f, 8.4f);
                }, S);
                case 2: return UiGlyphs.Make("PcLevel2", p => p.Poly(2.4f, 3.1f, 5.8f, 8f, 10.2f, 12.9f, 5.8f), S);
                case 4: return UiGlyphs.Make("PcLevel4", p => p.Poly(2.4f, 3.1f, 10.2f, 8f, 5.8f, 12.9f, 10.2f), S);
                case 5: return UiGlyphs.Make("PcLevel5", p =>
                {
                    p.Poly(2.4f, 3.1f, 7.6f, 8f, 3.1f, 12.9f, 7.6f);
                    p.Poly(2.4f, 3.1f, 12.9f, 8f, 8.4f, 12.9f, 12.9f);
                }, S);
                default: return UiGlyphs.Make("PcLevel3", p => p.Line(3.6f, 8f, 12.4f, 8f, 2.4f), S);
            }
        }

        /// <summary>Three heads and shoulders: everyone.</summary>
        public static Sprite People => UiGlyphs.Make("PcPeople", p =>
        {
            p.Disc(3.9f, 6f, 1.7f);
            p.Disc(12.1f, 6f, 1.7f);
            p.Disc(8f, 5f, 2.3f);
            p.Arc(3.9f, 11.6f, 2.3f, 180f, 360f, 1.6f);
            p.Arc(12.1f, 11.6f, 2.3f, 180f, 360f, 1.6f);
            p.Arc(8f, 12.4f, 3.2f, 180f, 360f, 2.2f);
        }, S);

        /// <summary>The arrow that puts something back.</summary>
        public static Sprite PutBack => UiGlyphs.Make("PcPutBack", p =>
        {
            p.Poly(1.8f, 5.6f, 2.8f, 2.4f, 6f, 5.6f, 9.2f);
            p.Line(2.4f, 6f, 9.6f, 6f, 1.8f);
            p.Arc(9.6f, 9.6f, 3.6f, -90f, 90f, 1.8f);
            p.Line(9.6f, 13.2f, 6.4f, 13.2f, 1.8f);
        }, S);

        /// <summary>A pen: rename.</summary>
        public static Sprite Pen => UiGlyphs.Make("PcPen", p =>
        {
            p.Line(4.2f, 11.8f, 11.6f, 4.4f, 3f);
            p.Triangle(2f, 14f, 3f, 10.2f, 5.8f, 13f);
        }, S);

        public static Sprite Bell => UiGlyphs.Make("PcBell", PaintBell, S);

        public static Sprite BellOff => UiGlyphs.Make("PcBellOff", p =>
        {
            PaintBell(p);
            p.Line(2f, 2f, 14f, 14f, 1.6f);
        }, S);

        private static void PaintBell(UiGlyphs.Painter p)
        {
            p.Arc(8f, 6.6f, 3.8f, 180f, 360f, 1.5f);
            p.Poly(1.5f, 4.2f, 6.6f, 4.2f, 10f, 2.8f, 12f, 13.2f, 12f, 11.8f, 10f, 11.8f, 6.6f);
            p.Line(6.8f, 14.2f, 9.2f, 14.2f, 1.5f);
        }

        /// <summary>A crescent: Night Owl.</summary>
        public static Sprite Moon => UiGlyphs.Make("PcMoon", p =>
        {
            p.Arc(8f, 8f, 5.4f, 20f, 250f, 1.8f);
            p.Arc(10.6f, 5.6f, 4.6f, 55f, 215f, 1.8f);
        }, S);

        /// <summary>A sun: Early Bird.</summary>
        public static Sprite Sun => UiGlyphs.Make("PcSun", p =>
        {
            p.Disc(8f, 8f, 3.1f);
            for (int i = 0; i < 8; i++)
            {
                float x = Mathf.Cos(i * Mathf.PI / 4f), y = Mathf.Sin(i * Mathf.PI / 4f);
                p.Line(8f + x * 5f, 8f + y * 5f, 8f + x * 7f, 8f + y * 7f, 1.5f);
            }
        }, S);

        /// <summary>An arrow up: one place up a list.</summary>
        public static Sprite MoveUp => UiGlyphs.Make("PcMoveUp", p =>
        {
            p.Line(8f, 13.5f, 8f, 3.5f, 2f);
            p.Line(3.5f, 7.5f, 8f, 3f, 2f);
            p.Line(12.5f, 7.5f, 8f, 3f, 2f);
        }, S);

        /// <summary>An arrow up to a bar: to the top of a list.</summary>
        public static Sprite MoveTop => UiGlyphs.Make("PcMoveTop", p =>
        {
            p.Line(2.7f, 2.2f, 13.3f, 2.2f, 2f);
            p.Line(8f, 14.2f, 8f, 5.8f, 2f);
            p.Line(4f, 9.4f, 8f, 5.4f, 2f);
            p.Line(12f, 9.4f, 8f, 5.4f, 2f);
        }, S);

        /// <summary>A stroke across an icon.</summary>
        public static Sprite Left => UiGlyphs.Make("PcLeft", p =>
        {
            p.Line(9.8f, 3.2f, 5f, 8f, 1.9f);
            p.Line(5f, 8f, 9.8f, 12.8f, 1.9f);
        }, S);

        public static Sprite Right => UiGlyphs.Make("PcRight", p =>
        {
            p.Line(6.2f, 3.2f, 11f, 8f, 1.9f);
            p.Line(11f, 8f, 6.2f, 12.8f, 1.9f);
        }, S);

        /// <summary>An arrow to what comes out.</summary>
        public static Sprite To => UiGlyphs.Make("PcTo", p =>
        {
            p.Line(1.5f, 8f, 14f, 8f, 1.6f);
            p.Line(10f, 3.8f, 14.2f, 8f, 1.6f);
            p.Line(14.2f, 8f, 10f, 12.2f, 1.6f);
        }, S);

        public static Sprite Slash => UiGlyphs.Make("PcSlash", p => p.Line(2.5f, 13.5f, 13.5f, 2.5f, 1.5f), S);
    }
}
