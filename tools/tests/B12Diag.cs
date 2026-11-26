// Batch 12 (2026-11-19): the quit stall (PITFALLS #230). Finds SaveLoadRoots that are destroyed but still registered in
// SaveLoader.Instance.saveManager (what makes Game.StopBE throw), and who destroys SaveLoadRoots while a scene change runs.
// Steps (';'-separated):
//   scan                 stale (destroyed but registered) SaveLoadRoots now, per list tag
//   arm                  installs diagnostics that stay for the session (Harmony id ToolkitTests.B12Diag): App.LoadScene prefix (first)
//                        and a handler put FIRST in App.OnPreLoadScene, both log a scan with the frame number; KMonoBehaviour.OnDestroy
//                        and TracesExtesions.DeleteObject prefixes log SaveLoadRoot destroys while KMonoBehaviour.isLoadingScene is
//                        true (first 12, with stack); a watcher scans every 120 frames in a colony and logs new stale entries.
//   disarm               removes all of it
// (Batch 15: the PerfMonitor parts, step oldpath and the monitor state in log lines, went with the feature's removal.)
// All log lines start with "[ToolkitProbe] B12DIAG".
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace ToolkitTests
{
    public static class B12Diag
    {
        private const string HId = "ToolkitTests.B12Diag";

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("B12Diag " + arg, o);
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                o.Append("> ").Append(step).Append('\n');
                switch (step)
                {
                    case "scan": o.Append("  ").Append(DiagState.Scan("scan")).Append('\n'); break;
                    case "arm": DiagState.Arm(o, r); break;
                    case "disarm": DiagState.Disarm(o); break;
                    default: r.Check(false, "known step " + step); break;
                }
                yield return null;
            }
            r.Summary();
        }
    }

    /// <summary>Lives in the test assembly for the session; its static handlers outlive the test call.</summary>
    public static class DiagState
    {
        private const string HId = "ToolkitTests.B12Diag";
        private static Harmony harmony;
        private static bool armed;
        private static int destroyLogs;
        private static int destroysInWindow;
        private static readonly HashSet<int> knownStale = new HashSet<int>();
        private static GameObject watcher;

        public static string Scan(string where)
        {
            try
            {
                if (SaveLoader.Instance == null || SaveLoader.Instance.saveManager == null) return "no SaveLoader";
                var lists = SaveLoader.Instance.saveManager.GetLists();
                int total = 0, stale = 0;
                var byTag = new Dictionary<string, int>();
                var ids = new List<string>();
                foreach (KeyValuePair<Tag, List<SaveLoadRoot>> kv in lists)
                {
                    foreach (SaveLoadRoot root in kv.Value)
                    {
                        total++;
                        if ((object)root != null && root == null)
                        {
                            stale++;
                            string tag = kv.Key.Name;
                            byTag.TryGetValue(tag, out int n);
                            byTag[tag] = n + 1;
                            if (ids.Count < 10) ids.Add(tag + "#" + root.GetInstanceID());
                        }
                        else if ((object)root == null)
                        {
                            stale++;
                            byTag.TryGetValue("<null ref>", out int n);
                            byTag["<null ref>"] = n + 1;
                        }
                    }
                }
                return where + ": frame " + Time.frameCount + " isLoadingScene=" + KMonoBehaviour.isLoadingScene + " App.isLoading=" + App.isLoading
                    + " roots=" + total + " stale=" + stale + (stale > 0 ? " [" + string.Join(", ", byTag.Select(kv => kv.Key + "=" + kv.Value).ToArray()) + "] ids " + string.Join(", ", ids.ToArray()) : "")
                    + " destroysInWindow=" + destroysInWindow;
            }
            catch (Exception e)
            {
                return where + ": scan threw " + e.GetType().Name + " " + e.Message;
            }
        }

        private static void Log(string s) => Debug.Log("[ToolkitProbe] B12DIAG " + s);

        public static void Arm(StringBuilder o, Report r)
        {
            if (armed) { o.Append("  already armed\n"); return; }
            harmony = new Harmony(HId);
            harmony.Patch(AccessTools.Method(typeof(App), nameof(App.LoadScene)),
                prefix: new HarmonyMethod(typeof(DiagState), nameof(LoadScenePrefix)) { priority = Priority.First });
            harmony.Patch(AccessTools.Method(typeof(KMonoBehaviour), "OnDestroy"),
                prefix: new HarmonyMethod(typeof(DiagState), nameof(OnDestroyPrefix)));
            harmony.Patch(AccessTools.Method(typeof(TracesExtesions), "DeleteObject", new[] { typeof(GameObject) }),
                prefix: new HarmonyMethod(typeof(DiagState), nameof(DeletePrefix)));
            App.OnPreLoadScene = (System.Action)Delegate.Combine(new System.Action(PreLoadFirst), App.OnPreLoadScene);
            watcher = new GameObject("B12DiagWatcher");
            UnityEngine.Object.DontDestroyOnLoad(watcher);
            watcher.AddComponent<DiagWatcher>();
            armed = true;
            r.Check(App.OnPreLoadScene.GetInvocationList()[0].Method.Name == nameof(PreLoadFirst), "diag handler is first in App.OnPreLoadScene");
            o.Append("  armed; ").Append(Scan("at arm")).Append('\n');
            Log("armed; " + Scan("at arm"));
        }

        public static void Disarm(StringBuilder o)
        {
            if (!armed) { o.Append("  not armed\n"); return; }
            harmony.UnpatchAll(HId);
            App.OnPreLoadScene = (System.Action)Delegate.Remove(App.OnPreLoadScene, new System.Action(PreLoadFirst));
            if (watcher != null) UnityEngine.Object.Destroy(watcher);
            armed = false;
            o.Append("  disarmed\n");
        }

        private struct DeleteRecord { public int Frame; public string Name; public string Stack; }
        private static readonly DeleteRecord[] ring = new DeleteRecord[48];
        private static int ringNext;
        private static int loadSceneFrame = -1;
        public static int Purged;
        public static int StaleQuits;

        public static void LoadScenePrefix(string scene_name)
        {
            destroysInWindow = 0;
            destroyLogs = 0;
            loadSceneFrame = Time.frameCount;
            Log("App.LoadScene(" + scene_name + ") " + Scan("before LoadScene"));
        }

        public static void PreLoadFirst()
        {
            destroyLogs = 99;
            Log("OnPreLoadScene first handler (before Game.StopBE): " + Scan("before StopBE") + " paused=" + (Time.timeScale == 0f));
            // Who asked for the destruction of SaveLoadRoots in this frame and the one before (requests made before
            // App.LoadScene are carried out after it, while isLoadingScene is already true).
            var sb = new StringBuilder();
            for (int k = 0; k < ring.Length; k++)
            {
                DeleteRecord d = ring[(ringNext + k) % ring.Length];
                if (d.Name != null && d.Frame >= loadSceneFrame - 1) sb.Append("\n  delete requested frame ").Append(d.Frame).Append(' ').Append(d.Name).Append(" from:").Append(d.Stack);
            }
            if (sb.Length > 0) Log("SaveLoadRoot deletes requested around App.LoadScene (frame " + loadSceneFrame + "):" + sb);
            // Take destroyed roots out of the lists, so this test session does not stall (harness only).
            if (SaveLoader.Instance == null) return;
            int purged = 0;
            foreach (KeyValuePair<Tag, List<SaveLoadRoot>> kv in SaveLoader.Instance.saveManager.GetLists())
                purged += kv.Value.RemoveAll(x => (object)x == null || x == null);
            if (purged > 0) { Purged += purged; StaleQuits++; Log("purged " + purged + " destroyed SaveLoadRoot(s) from the save lists to avoid the stall (harness)"); }
        }

        public static void OnDestroyPrefix(KMonoBehaviour __instance)
        {
            if (!KMonoBehaviour.isLoadingScene || !(__instance is SaveLoadRoot)) return;
            destroysInWindow++;
            if (destroyLogs >= 12) return;
            destroyLogs++;
            string name;
            try { name = __instance.name; } catch (Exception) { name = "?"; }
            Log("SaveLoadRoot destroyed during scene change (no OnCleanUp): " + name + "#" + __instance.GetInstanceID() + " frame " + Time.frameCount
                + " App.isLoading=" + App.isLoading + "\n" + Environment.StackTrace);
        }

        public static void DeletePrefix(GameObject go)
        {
            if (go == null || KMonoBehaviour.isLoadingScene || Game.Instance == null || go.GetComponent<SaveLoadRoot>() == null) return;
            string[] st = Environment.StackTrace.Split('\n');
            var sb = new StringBuilder();
            for (int k = 3; k < st.Length && k < 11; k++) sb.Append("\n    ").Append(st[k].Trim());
            ring[ringNext] = new DeleteRecord { Frame = Time.frameCount, Name = go.name, Stack = sb.ToString() };
            ringNext = (ringNext + 1) % ring.Length;
        }

        public static void Watch()
        {
            if (Game.Instance == null || KMonoBehaviour.isLoadingScene || SaveLoader.Instance == null) return;
            try
            {
                foreach (KeyValuePair<Tag, List<SaveLoadRoot>> kv in SaveLoader.Instance.saveManager.GetLists())
                {
                    foreach (SaveLoadRoot root in kv.Value)
                    {
                        if ((object)root != null && root == null && knownStale.Add(root.GetInstanceID()))
                        {
                            Log("watcher: new stale SaveLoadRoot in list " + kv.Key.Name + " #" + root.GetInstanceID() + " frame " + Time.frameCount);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Log("watcher threw " + e.Message);
            }
        }
    }

    public sealed class DiagWatcher : MonoBehaviour
    {
        private void Update()
        {
            if (Time.frameCount % 120 == 0) DiagState.Watch();
        }
    }
}
