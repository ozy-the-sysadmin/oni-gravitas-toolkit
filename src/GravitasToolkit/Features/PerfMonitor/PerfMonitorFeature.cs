using System;
using System.Reflection;
using HarmonyLib;
using PeterHan.PLib.Options;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.PerfMonitor
{
    /// <summary>
    /// Frame rate badge and Performance window (badge, Colony, Frame and Hitches tabs). One per-frame callback
    /// (<see cref="Ticker"/>), subscribed only while the option is on, measures (<see cref="PerfTrack"/>,
    /// <see cref="PerfHitches"/>, <see cref="PerfFrame"/>) and keeps the overlay (<see cref="PerfOverlay"/>) in the current
    /// scene. Reads game state only; its Harmony patches only read the clock: one on the game's save call (applied the first
    /// time the option is on), and the Frame tab's timers, which exist only while the Frame or Hitches tab shows or a
    /// recording runs (<see cref="PerfFrame"/>).
    /// </summary>
    [FeatureInfo(FeatureCategory.Interface, "sprite:icon_display_screen_status|sprite:icon_gear")]
    internal sealed class PerfMonitorFeature : Feature
    {
        private bool subscribed;
        private bool loggedEnv;
        private static bool vsyncApplied;

        public override string Id => "PerfMonitor";

        public override bool IsWanted(Options options) => options.PerfMonitor;

        protected override void InstallPatches()
        {
            UpdateSubscription();
        }

        protected override void OnActiveChanged()
        {
            UpdateSubscription();
        }

        public override void OnOptionsChanged()
        {
            Options o = Options.Instance;
            if (o != null && o.PerfMonitorResetPosition)
            {
                o.PerfMonitorResetPosition = false;
                o.PerfMonitorBadgePlace = null;
                o.PerfMonitorWindowPlace = null;
                SaveOptions();
                PerfOverlay o2 = PerfOverlay.Current; if (o2 != null) { o2.ResetPlaces(); }
            }
        }

        public static void SaveOptions()
        {
            try
            {
                POptions.WriteSettings(Options.Instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("PerfMonitor.Save", e);
            }
        }

        private void UpdateSubscription()
        {
            if (Active && !subscribed)
            {
                subscribed = true;
                if (!everSubscribed)
                {
                    everSubscribed = true;
                    // The game's start-up can be timed only when the badge was on before the main menu came up.
                    PerfHitches.StartupMeasurable = MainMenu.Instance == null && Game.Instance == null;
                }
                PerfTrack.ResetAll();
                PatchSaveOnce();
                PerfHitches.Listening = true;
                Ticker.Update += OnFrame;
            }
            else if (!Active && subscribed)
            {
                subscribed = false;
                PerfHitches.Listening = false;
                Ticker.Update -= OnFrame;
                PerfOverlay.RemoveCurrent();
                PerfRecord.Acc = null;
                PerfScan.Shutdown();
                PerfFrame.Shutdown();
            }
        }

        private static bool everSubscribed;
        private static bool savePatchTried;

        /// <summary>
        /// The Hitches tab's "Saving" cause: a pass-through prefix and postfix on SaveLoader.Save(string, bool, bool) that
        /// only note the time (the save itself is not touched). Applied the first time the feature is switched on, so a
        /// player who never uses it has no patch at all. If it cannot be applied, saves are counted as Unknown and the rest
        /// of the feature works as before.
        /// </summary>
        private static void PatchSaveOnce()
        {
            if (savePatchTried)
            {
                return;
            }
            savePatchTried = true;
            try
            {
                MethodBase target = AccessTools.Method(typeof(SaveLoader), nameof(SaveLoader.Save), new[] { typeof(string), typeof(bool), typeof(bool) });
                if (target == null)
                {
                    Log.Warn("PerfMonitor: SaveLoader.Save(string, bool, bool) not found; saves will show as Unknown on the Hitches tab");
                    return;
                }
                Harmony h = new Harmony("GravitasToolkit.PerfMonitor");
                h.Patch(target,
                    prefix: new HarmonyMethod(AccessTools.Method(typeof(PerfMonitorFeature), nameof(SaveStarted))),
                    postfix: new HarmonyMethod(AccessTools.Method(typeof(PerfMonitorFeature), nameof(SaveEnded))));
            }
            catch (Exception e)
            {
                Log.WarnOnce("PerfMonitor.SavePatch", e);
            }
        }

        private static void SaveStarted(bool isAutoSave)
        {
            try
            {
                PerfHitches.OnSaveStart(isAutoSave);
            }
            catch (Exception)
            {
            }
        }

        private static void SaveEnded()
        {
            try
            {
                PerfHitches.OnSaveEnd();
            }
            catch (Exception)
            {
            }
        }

        /// <summary>The feature's own main-thread time per frame, summed in Stopwatch ticks with the frame count (tests
        /// read and clear them): this callback (measuring included) plus the overlay's Update.</summary>
        public static long CostTicks;
        public static long CostFrames;

        /// <summary>The feature's own main-thread time since start (never cleared; the Frame tab books it per frame).</summary>
        public static long TotalCostTicks;

        private void OnFrame()
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                OnFrameInner();
            }
            finally
            {
                long spent = System.Diagnostics.Stopwatch.GetTimestamp() - t0;
                CostTicks += spent;
                TotalCostTicks += spent;
                CostFrames++;
            }
        }

        /// <summary>Vertical sync from the Frame tab's switch: set now and remembered in Gravitas Toolkit's config.</summary>
        public static void SetVsync(bool on)
        {
            QualitySettings.vSyncCount = on ? 1 : 0;
            Options.Instance.PerfMonitorVsync = on ? 1 : 0;
            SaveOptions();
            Log.Info("PerfMonitor: vertical sync turned " + (on ? "on" : "off") + " on the Frame tab");
        }

        /// <summary>The player's vertical sync choice, applied when the badge starts (never touched if not chosen, or while
        /// Moono's own setting decides).</summary>
        private static void ApplyVsyncChoice()
        {
            try
            {
                int v = Options.Instance.PerfMonitorVsync;
                if (v >= 0 && PerfEnvironment.MoonoVsyncOverride() < 0 && QualitySettings.vSyncCount != v)
                {
                    QualitySettings.vSyncCount = v;
                    Log.Info("PerfMonitor: vertical sync " + (v > 0 ? "on" : "off") + " as chosen on the Frame tab");
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PerfMonitor.Vsync", e);
            }
        }

        private void OnFrameInner()
        {
            if (!vsyncApplied)
            {
                vsyncApplied = true;
                ApplyVsyncChoice();
            }
            PerfOverlay current = PerfOverlay.Current;
            bool needed = PerfRecord.Recording || PerfScan.NeedsTimers || (current != null && current.isActiveAndEnabled && current.Window.TimersWanted && PerfTrack.InColony);
            PerfFrame.Tick(needed, Time.unscaledDeltaTime, TotalCostTicks);
            PerfScan.Tick(Time.unscaledDeltaTime);
            if (!loggedEnv)
            {
                loggedEnv = true;
                Log.Info("PerfMonitor: Moono " + PerfEnvironment.OnMoono + " (" + PerfEnvironment.MoonoSign + ")");
            }
            PerfTrack.Tick();
            PerfOverlay overlay = PerfOverlay.Current;
            bool show = ShouldShow();
            if (overlay == null)
            {
                if (show && KScreenManager.Instance != null)
                {
                    PerfOverlay.Create();
                }
                return;
            }
            if (overlay.gameObject.activeSelf != show)
            {
                // Hidden and shown again with the window as it was (the game hides the interface for a moment, for
                // example for the autosave's picture).
                overlay.gameObject.SetActive(show);
            }
        }

        /// <summary>In a colony or on the main menu, unless the interface is hidden or a load is in progress.</summary>
        private static bool ShouldShow()
        {
            LoadingOverlay loading = LoadingOverlay.instance;
            if (loading != null && loading.isActiveAndEnabled)
            {
                return false;
            }
            if (App.isLoading || KMonoBehaviour.isLoadingScene)
            {
                return false;
            }
            if (Game.Instance != null)
            {
                return !DebugHandler.HideUI;
            }
            MainMenu menu = MainMenu.Instance;
            return menu != null && menu.isActiveAndEnabled && !menu.m_screenshotMode;
        }
    }
}
