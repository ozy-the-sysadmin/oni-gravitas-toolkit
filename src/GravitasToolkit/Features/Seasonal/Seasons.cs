using GravitasToolkit.Core;

namespace GravitasToolkit.Features.Seasonal
{
    /// <summary>
    /// The seasons of the seasonal content (documentation/seasonal-content.md), on the player's clock. Read when a
    /// menu or picker is drawn; the date is checked at most once a minute.
    /// </summary>
    internal static class Seasons
    {
        private static System.DateTime checkedAt = System.DateTime.MinValue;
        private static bool christmasDate;

        /// <summary>Christmas content is offered: 1 December to 6 January, or every day with its "all year" option.</summary>
        internal static bool Christmas
        {
            get
            {
                if (Options.Instance.SeasonalChristmasAllYear)
                {
                    return true;
                }
                System.DateTime now = System.DateTime.Now;
                if ((now - checkedAt).TotalSeconds > 60 || now < checkedAt)
                {
                    checkedAt = now;
                    christmasDate = IsChristmas(now);
                }
                return christmasDate;
            }
        }

        internal static bool IsChristmas(System.DateTime date) => date.Month == 12 || (date.Month == 1 && date.Day <= 6);
    }
}
