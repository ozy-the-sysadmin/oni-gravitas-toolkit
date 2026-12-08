namespace GravitasToolkit.Core
{
    internal static class DlcNames
    {
        /// <summary>The DLC's name as the game writes it, or the id itself when it names no DLC.</summary>
        public static string Title(string id)
        {
            string title = DlcManager.IsDlcId(id) ? DlcManager.GetDlcTitleNoFormatting(id) : null;
            return string.IsNullOrEmpty(title) ? id : title;
        }
    }
}
