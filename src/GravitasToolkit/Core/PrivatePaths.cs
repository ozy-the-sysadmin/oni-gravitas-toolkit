using System.IO;

namespace GravitasToolkit.Core
{
    /// <summary>Paths fit for the log: never the user's own folders.</summary>
    internal static class PrivatePaths
    {
        /// <summary>
        /// <paramref name="text"/> (a path, or an error message that quotes one) with every path under
        /// <paramref name="root"/> written from the root's own name on, e.g. "blueprints\Base\Farm.blueprint".
        /// </summary>
        public static string Hide(string text, string root)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(root))
            {
                return text;
            }
            string parent = Path.GetDirectoryName(root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            return string.IsNullOrEmpty(parent) ? text : text.Replace(parent + Path.DirectorySeparatorChar, string.Empty);
        }
    }
}
