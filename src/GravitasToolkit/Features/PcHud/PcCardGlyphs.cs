using OniKit.Ui;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The building card's small marks, one per stat that matters (the mock's .gl): drawn white, tinted by the theme, and
    /// used in every place the stat shows (sort chip, tile, table) so the eye links them. Coordinates in the kit painter's
    /// 16-unit box, y down.
    /// </summary>
    internal static class PcCardGlyphs
    {
        private const int S = 48;

        /// <summary>Overheat: a thermometer.</summary>
        public static Sprite Thermometer => UiGlyphs.Make("PcCardThermo", p =>
        {
            p.Line(6.4f, 3f, 6.4f, 9.6f, 1.4f);
            p.Line(9.6f, 3f, 9.6f, 9.6f, 1.4f);
            p.Arc(8f, 3f, 1.6f, 180f, 360f, 1.4f);
            p.Ring(8f, 12f, 3.2f, 1.4f);
            p.Disc(8f, 12f, 1.6f);
        }, S);

        /// <summary>Conductivity: two chevrons, heat passing through.</summary>
        public static Sprite Chevrons => UiGlyphs.Make("PcCardChevrons", p =>
        {
            p.Poly(2.2f, 1.5f, 3f, 6.5f, 8f, 1.5f, 13f);
            p.Poly(2.2f, 8.5f, 3f, 13.5f, 8f, 8.5f, 13f);
        }, S);

        /// <summary>Heat capacity: a jar, partly full.</summary>
        public static Sprite Jar => UiGlyphs.Make("PcCardJar", p =>
        {
            p.Poly(1.6f, 3f, 3.5f, 3f, 14.5f, 13f, 14.5f, 13f, 3.5f, 3f, 3.5f);
            p.Box(5f, 8f, 11f, 13f);
            p.Line(5.5f, 1.5f, 10.5f, 1.5f, 1.6f);
        }, S);

        /// <summary>Radiation (absorption and blocking): the trefoil.</summary>
        public static Sprite Trefoil => UiGlyphs.Make("PcCardTrefoil", p =>
        {
            p.Disc(8f, 8f, 1.8f);
            Blade(p, -90f);
            Blade(p, 30f);
            Blade(p, 150f);
        }, S);

        private static void Blade(UiGlyphs.Painter p, float deg)
        {
            for (float a = deg - 30f; a < deg + 30f; a += 6f)
            {
                float r0 = a * Mathf.Deg2Rad, r1 = (a + 6f) * Mathf.Deg2Rad;
                p.Triangle(8f + 3f * Mathf.Cos(r0), 8f + 3f * Mathf.Sin(r0), 8f + 7.5f * Mathf.Cos(r0), 8f + 7.5f * Mathf.Sin(r0),
                    8f + 7.5f * Mathf.Cos(r1), 8f + 7.5f * Mathf.Sin(r1));
                p.Triangle(8f + 3f * Mathf.Cos(r0), 8f + 3f * Mathf.Sin(r0), 8f + 7.5f * Mathf.Cos(r1), 8f + 7.5f * Mathf.Sin(r1),
                    8f + 3f * Mathf.Cos(r1), 8f + 3f * Mathf.Sin(r1));
            }
        }

        /// <summary>The mark of a stat, or null when it has none.</summary>
        public static Sprite Of(PcStat stat)
        {
            switch (stat)
            {
                case PcStat.Overheat: return Thermometer;
                case PcStat.Conductivity: return Chevrons;
                case PcStat.HeatCapacity: return Jar;
                case PcStat.Absorption:
                case PcStat.Blocks: return Trefoil;
                default: return null;
            }
        }
    }
}
