using System;
using System.IO;

namespace GravitasToolkit.Core
{
    /// <summary>
    /// One-time copy of the options file written before the mod was renamed. PLib keeps options in
    /// mods\config\&lt;assembly name&gt;\config.json, so the rename moved them to a new folder. At load, if the new file does
    /// not exist and the pre-rename folder has one, it is copied (never moved or deleted). The pre-rename folder is
    /// recognised by a hash of its name, so the old name is not part of this mod.
    /// </summary>
    internal static class ConfigMigration
    {
        /// <summary>FNV-1a (64-bit, UTF-16 code units) of the pre-rename folder name in lower case.</summary>
        private const ulong PreRenameFolderHash = 0x47BDAEEEE8F581DAUL;

        internal static void Run()
        {
            try
            {
                string target = PeterHan.PLib.Options.POptions.GetConfigFilePath(typeof(Options));
                if (string.IsNullOrEmpty(target) || File.Exists(target))
                {
                    return;
                }
                string configRoot = Path.GetDirectoryName(Path.GetDirectoryName(target));
                if (!Directory.Exists(configRoot))
                {
                    return;
                }
                string fileName = Path.GetFileName(target);
                foreach (string dir in Directory.GetDirectories(configRoot))
                {
                    if (Hash(Path.GetFileName(dir).ToLowerInvariant()) != PreRenameFolderHash)
                    {
                        continue;
                    }
                    string source = Path.Combine(dir, fileName);
                    if (File.Exists(source))
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        File.Copy(source, target, false);
                        Log.Info("options copied from the install made before the rename");
                    }
                    return;
                }
            }
            catch (Exception e)
            {
                Log.Warn("could not copy the options of the previous install: " + e.Message);
            }
        }

        private static ulong Hash(string text)
        {
            ulong hash = 14695981039346656037UL;
            foreach (char c in text)
            {
                hash ^= c;
                hash *= 1099511628211UL;
            }
            return hash;
        }
    }
}
