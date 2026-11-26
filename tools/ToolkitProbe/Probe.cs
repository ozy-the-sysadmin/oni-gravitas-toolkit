using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using KMod;
using UnityEngine;

namespace ToolkitProbe
{
    /// <summary>
    /// Developer-only test harness for GravitasToolkit (never shipped). On load: optional one-shot save auto-load
    /// (autoload.txt written by tools\probe.ps1), the in-process input patches, a log watcher, the driver object and
    /// the loopback HTTP server (port from port.txt, default 8770).
    /// </summary>
    public sealed class Probe : UserMod2
    {
        public const string Tag = "[ToolkitProbe] ";
        public static string OutDir = Path.Combine(Path.GetTempPath(), "ToolkitProbe");
        public static string ContentPath = "";

        /// <summary>
        /// Background mode (tools\probe.ps1 -Background): set when the game's user folder holds
        /// <see cref="BackgroundMarker"/>. probe.ps1 writes that file only into an isolated run home (Moono's
        /// --run-home redirects Documents there), never into the owner's profile, so a normal launch never sees it.
        /// </summary>
        public static bool Background;
        public const string BackgroundMarker = "toolkitprobe-background.cfg";
        private static PropertyInfo focusSleep;
        private static bool focusSleepWarned;

        // Log watcher counters (written from any thread).
        public static int ModWarnings, ModLines, Errors, Exceptions, Asserts;
        private static readonly object ringLock = new object();
        private static readonly LinkedList<string> ring = new LinkedList<string>();

        public override void OnLoad(Harmony harmony)
        {
            try
            {
                ContentPath = mod.ContentPath;
                int port = 8770;
                ReadBackgroundMarker(ref port);
                string portFile = Path.Combine(OutDir, "port.txt");
                if (!Background && File.Exists(portFile))
                {
                    port = int.Parse(File.ReadAllText(portFile).Trim());
                }
                if (Background)
                {
                    // The game's own App.LateUpdate sleeps up to 33 ms a frame while unfocused; a background run is never
                    // focused. In memory only: GenericGameSettings is never saved here.
                    Application.runInBackground = true;
                    KeepFocusSleepOff();
                }
                // Outside the mod folder: a changed file in a Dev mod's folder can make the game reset its enabled state.
                string autoload = Path.Combine(OutDir, "autoload.txt");
                if (File.Exists(autoload))
                {
                    string save = File.ReadAllText(autoload).Trim();
                    File.Delete(autoload);
                    if (save.Length > 0)
                    {
                        // MainMenu.OnSpawn loads this path and deletes the key (the game's own DLC-switch reload path).
                        KPlayerPrefs.SetString("AutoResumeSaveFile", save);
                        Debug.Log(Tag + "will auto-load " + save);
                    }
                }
                VirtualInput.Install(harmony);
                Runner.InstallResolver();
                GameObject go = new GameObject("ToolkitProbeDriver");
                UnityEngine.Object.DontDestroyOnLoad(go);
                go.AddComponent<Driver>();
                Server.Start(port);
                Debug.Log(Tag + "loaded; serving on http://127.0.0.1:" + port + "/  input patches: " + VirtualInput.PatchReport +
                    (Background ? "  background mode, state in " + OutDir : ""));
            }
            catch (Exception e)
            {
                Warn("load failed: " + e);
            }
        }

        public static void Warn(string msg) => Debug.LogWarning(Tag + msg);

        /// <summary>
        /// Reads &lt;game user folder&gt;\toolkitprobe-background.cfg ("key=value" lines: state=&lt;dir&gt;, port=&lt;n&gt;) if it
        /// exists. The game user folder is Util.RootFolder() (Documents\Klei\OxygenNotIncluded), which Moono's --run-home
        /// moves into the run home.
        /// </summary>
        private static void ReadBackgroundMarker(ref int port)
        {
            string marker = Path.Combine(Util.RootFolder(), BackgroundMarker);
            if (!File.Exists(marker))
            {
                return;
            }
            Background = true;
            foreach (string raw in File.ReadAllLines(marker))
            {
                int eq = raw.IndexOf('=');
                if (eq <= 0)
                {
                    continue;
                }
                string key = raw.Substring(0, eq).Trim(), value = raw.Substring(eq + 1).Trim();
                if (key == "state" && value.Length > 0)
                {
                    OutDir = value;
                }
                else if (key == "port" && int.TryParse(value, out int p))
                {
                    port = p;
                }
            }
            System.IO.Directory.CreateDirectory(OutDir);
        }

        /// <summary>Background mode: keeps GenericGameSettings.sleepWhenOutOfFocus off (cheap check, called every frame).</summary>
        public static void KeepFocusSleepOff()
        {
            try
            {
                Klei.GenericGameSettings settings = Klei.GenericGameSettings.instance;
                if (settings == null || !settings.sleepWhenOutOfFocus)
                {
                    return;
                }
                // Reflection, as McDrive does: the setter is private in the game (publicized only at compile time).
                if (focusSleep == null)
                {
                    focusSleep = typeof(Klei.GenericGameSettings).GetProperty("sleepWhenOutOfFocus",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                }
                focusSleep.GetSetMethod(true).Invoke(settings, new object[] { false });
                Debug.Log(Tag + "sleepWhenOutOfFocus switched off in memory (background mode)");
            }
            catch (Exception e)
            {
                if (!focusSleepWarned)
                {
                    focusSleepWarned = true;
                    Warn("could not switch sleepWhenOutOfFocus off: " + e.Message);
                }
            }
        }

        // Klei's Debug.Log/LogWarning write to stdout (Player.log), not through Unity's log callbacks, so the counters
        // come from reading Player.log incrementally (main thread, on status/log requests).
        private static long logPos;
        private static string partial = "";

        public static void PollLog()
        {
            string path = Application.consoleLogPath;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                return;
            }
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (fs.Length < logPos)
                {
                    logPos = 0;
                    partial = "";
                }
                if (fs.Length == logPos)
                {
                    return;
                }
                fs.Seek(logPos, SeekOrigin.Begin);
                string text;
                using (StreamReader sr = new StreamReader(fs))
                {
                    text = partial + sr.ReadToEnd();
                }
                logPos = new FileInfo(path).Length;
                int last = text.LastIndexOf('\n');
                partial = last < 0 ? text : text.Substring(last + 1);
                if (last < 0)
                {
                    return;
                }
                foreach (string raw in text.Substring(0, last).Split('\n'))
                {
                    string line = raw.TrimEnd('\r');
                    bool keep = false;
                    if (line.Contains("[GravitasToolkit]"))
                    {
                        ModLines++;
                        if (line.Contains("[WARNING]"))
                        {
                            ModWarnings++;
                            keep = true;
                        }
                    }
                    if (line.Contains("[ERROR]"))
                    {
                        Errors++;
                        keep = true;
                    }
                    if (line.Contains("Exception") && !line.Contains("[INFO]"))
                    {
                        Exceptions++;
                        keep = true;
                    }
                    if (line.Contains("Assert"))
                    {
                        Asserts++;
                        keep = true;
                    }
                    if (line.Contains("[ToolkitProbe]") && line.Contains("[WARNING]"))
                    {
                        keep = true;
                    }
                    if (keep)
                    {
                        ring.AddLast(line.Length > 600 ? line.Substring(0, 600) + "..." : line);
                        while (ring.Count > 300)
                        {
                            ring.RemoveFirst();
                        }
                    }
                }
            }
        }
        public static List<string> RecentLog(int n, string filter)
        {
            List<string> all;
            lock (ringLock)
            {
                all = new List<string>(ring);
            }
            if (!string.IsNullOrEmpty(filter))
            {
                all = all.FindAll(l => l.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0);
            }
            return all.Count > n ? all.GetRange(all.Count - n, n) : all;
        }
    }
}
