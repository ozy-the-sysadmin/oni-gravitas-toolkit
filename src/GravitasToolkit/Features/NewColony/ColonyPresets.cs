using System;
using System.Collections.Generic;
using System.IO;
using GravitasToolkit.Core;
using GravitasToolkit.Features.Blueprints;
using UnityEngine;

namespace GravitasToolkit.Features.NewColony
{
    /// <summary>A saved colony setup: its file name is its name, its text a settings code (<see cref="ColonyCode"/>).</summary>
    internal sealed class ColonyPreset
    {
        public string Name;
        public string Path;
        public string Code;
    }

    /// <summary>
    /// Colony presets: one <c>&lt;name&gt;.txt</c> file per preset under Documents\Klei\OxygenNotIncluded\ColonyPresets
    /// (Util.RootFolder(), as the blueprint library), holding a settings code, so players share them as files or as text.
    /// A file dropped in the folder is listed. Short file IO on a player action only; errors are returned, never thrown.
    /// </summary>
    internal static class ColonyPresets
    {
        public const string FolderName = "ColonyPresets";
        private const string Extension = ".txt";

        public const int MaxNameLength = BlueprintLibrary.MaxNameLength;

        /// <summary>Settings codes are a few kilobytes; anything far larger is not one.</summary>
        private const long MaxFileBytes = 1 << 20;

        private static string rootPath;

        private static string Hidden(string text) => PrivatePaths.Hide(text, RootPath);

        public static string RootPath => rootPath ?? (rootPath = System.IO.Path.GetFullPath(System.IO.Path.Combine(Util.RootFolder(), FolderName)));

        /// <summary>The presets on disk, by name; unreadable or oversized files are left out.</summary>
        public static List<ColonyPreset> List()
        {
            List<ColonyPreset> result = new List<ColonyPreset>();
            try
            {
                if (!Directory.Exists(RootPath))
                {
                    return result;
                }
                foreach (string file in Directory.GetFiles(RootPath, "*" + Extension))
                {
                    try
                    {
                        if (new FileInfo(file).Length > MaxFileBytes)
                        {
                            continue;
                        }
                        result.Add(new ColonyPreset
                        {
                            Name = System.IO.Path.GetFileNameWithoutExtension(file),
                            Path = file,
                            Code = File.ReadAllText(file).Trim(),
                        });
                    }
                    catch (Exception e)
                    {
                        Log.Warn("NewColony: could not read the preset " + Hidden(file) + ": " + Hidden(e.Message));
                    }
                }
            }
            catch (Exception e)
            {
                Log.Warn("NewColony: could not list " + Hidden(RootPath) + ": " + Hidden(e.Message));
            }
            result.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
            return result;
        }

        /// <summary>A valid file name made from any text, or null when nothing usable is left.</summary>
        public static string SafeName(string text)
        {
            string name = BlueprintLibrary.MakeSafeName(text, string.Empty);
            return name.Length > 0 ? name : null;
        }

        public static bool Exists(string name)
        {
            string safe = SafeName(name);
            return safe != null && File.Exists(PathOf(safe));
        }

        private static string PathOf(string name) => System.IO.Path.Combine(RootPath, name + Extension);

        /// <summary>Writes (or replaces) a preset; returns the name used, or null on failure.</summary>
        public static string Save(string name, string code)
        {
            string safe = SafeName(name);
            if (safe == null || string.IsNullOrEmpty(code))
            {
                return null;
            }
            try
            {
                Directory.CreateDirectory(RootPath);
                File.WriteAllText(PathOf(safe), code + Environment.NewLine);
                return safe;
            }
            catch (Exception e)
            {
                Log.Warn("NewColony: could not save the preset " + safe + ": " + Hidden(e.Message));
                return null;
            }
        }

        /// <summary>Renames a preset; false when the new name is taken, invalid or the file cannot be moved.</summary>
        public static bool Rename(ColonyPreset preset, string name)
        {
            string safe = SafeName(name);
            if (preset == null || safe == null)
            {
                return false;
            }
            string target = PathOf(safe);
            bool caseOnly = string.Equals(target, preset.Path, StringComparison.OrdinalIgnoreCase);
            if (target == preset.Path || (!caseOnly && File.Exists(target)))
            {
                return target == preset.Path;
            }
            try
            {
                if (caseOnly)
                {
                    // Windows file names ignore case: go through a temporary name.
                    string temp = preset.Path + ".rename";
                    File.Move(preset.Path, temp);
                    File.Move(temp, target);
                }
                else
                {
                    File.Move(preset.Path, target);
                }
                return true;
            }
            catch (Exception e)
            {
                Log.Warn("NewColony: could not rename the preset " + preset.Name + ": " + Hidden(e.Message));
                return false;
            }
        }

        public static bool Delete(ColonyPreset preset)
        {
            try
            {
                File.Delete(preset.Path);
                return true;
            }
            catch (Exception e)
            {
                Log.Warn("NewColony: could not delete the preset " + preset.Name + ": " + Hidden(e.Message));
                return false;
            }
        }

        /// <summary>Opens the folder in the system's file manager (created first).</summary>
        public static void OpenFolder()
        {
            try
            {
                Directory.CreateDirectory(RootPath);
                Application.OpenURL(new Uri(RootPath).AbsoluteUri);
            }
            catch (Exception e)
            {
                Log.Warn("NewColony: could not open " + Hidden(RootPath) + ": " + Hidden(e.Message));
            }
        }
    }
}
