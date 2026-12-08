using System.Globalization;

namespace GravitasToolkit.Features.PerfMonitor
{
    /// <summary>Number formatting shared by the Performance window's pages: invariant culture, times in ms.</summary>
    internal static class PerfFormat
    {
        public static string F(string format, params object[] args) => string.Format(CultureInfo.InvariantCulture, format, args);

        /// <summary>A frame time with its unit: two decimals under 10 ms, one from there.</summary>
        public static string Ms(double ms) => ms < 0.005 ? (string)PerfText.UnderHundredth : F(ms < 10 ? PerfText.Ms2 : PerfText.Ms1, ms);

        /// <summary>The same number without the unit, for a column whose header says ms.</summary>
        public static string MsNumber(double ms) => ms < 0.005 ? (string)PerfText.UnderHundredth : ms.ToString(ms < 10 ? "F2" : "F1", CultureInfo.InvariantCulture);

        /// <summary>A hitch's length: whole ms under a second, else seconds.</summary>
        public static string HitchLength(float ms) => ms < 1000f ? F(PerfText.Ms0, ms) : F(PerfText.Seconds2, ms / 1000f);
    }
}
