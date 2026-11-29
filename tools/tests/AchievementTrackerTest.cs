// GravitasToolkit AchievementTracker: button, window, pins, HUD list, and that nothing about the achievements changes.
// Run:  <toolbox>\harness\oniprobe.ps1 test tools\tests\AchievementTrackerTest.cs
// Prints one line per achievement (state, closeness, main line): compare with the colony summary (pause menu).
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using GravitasToolkit.Features;
using UnityEngine;

namespace OniTests
{
    public static class AchievementTrackerTest
    {
        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("AchievementTracker", output);
            AchievementTracker feature = Kit.Feature("AchievementTracker") as AchievementTracker;
            if (!r.Require(feature != null && feature.Active, "feature is active", feature == null ? "not registered" : "broken=" + feature.Broken))
            {
                r.Summary();
                yield break;
            }
            ColonyAchievementTracker tracker = SaveGame.Instance.ColonyAchievementTracker;
            var before = new Dictionary<string, string>();
            foreach (var pair in tracker.achievements)
            {
                before[pair.Key] = pair.Value.success + "/" + pair.Value.failed;
            }
            bool debugBefore = Game.Instance.debugWasUsed;
            bool sandboxBefore = SaveGame.Instance.sandboxEnabled;
            AchievementTrackerData data = AchievementTrackerData.Instance;
            r.Require(data != null, "pin data component on SaveGame", "");
            var pinsBefore = new List<string>(data.PinnedIds);

            // 1. The button sits in the top-left row.
            Transform row = TopLeftControlScreen.Instance.secondaryRow;
            r.Check(row != null && row.Find("GravitasToolkitAchievementTrackerButton") != null, "button under the colony name", "");

            // 2. Window opens with one row per achievement.
            Kit.Unpause();
            feature.ToggleWindow();
            yield return Kit.RealSeconds(2.5f);
            r.Check(feature.window != null && feature.window.IsOpen, "window open", "");
            List<AchievementInfo> all = AchievementProgress.All();
            r.Equal(Db.Get().ColonyAchievements.resources.Count, all.Count, "one entry per achievement");
            AchievementInfo firstInProgress = null;
            foreach (AchievementInfo info in all)
            {
                ProgressLine main = info.MainLine();
                r.Info(info.Id + ": " + info.State + " " + Mathf.RoundToInt(info.Fraction * 100f) + "% lines=" + info.LineCount
                    + (info.UnavailableReason != null ? " (" + info.UnavailableReason + ")" : "")
                    + " | " + (main != null ? main.Text.Replace("\n", " / ") + (main.HasNumbers ? " [" + main.Current + "/" + main.Target + "]" : "") : "-"));
                if (firstInProgress == null && info.State == AchievementState.InProgress)
                {
                    firstInProgress = info;
                }
                // Earned / failed must match the game's own record exactly.
                if (tracker.achievements.TryGetValue(info.Id, out ColonyAchievementStatus status) && info.State != AchievementState.Unavailable)
                {
                    r.Check((info.State == AchievementState.Earned) == status.success && (info.State == AchievementState.Failed) == (!status.success && status.failed),
                        "state of " + info.Id + " matches the game", info.State + " vs " + status.success + "/" + status.failed);
                }
            }
            // With the argument "shots", time to take: oniprobe.ps1 send "screenshot" (from a second shell).
            if (arg == "shots") { yield return Kit.RealSeconds(15f); }

            // 3. Pin one: the HUD list shows it.
            if (firstInProgress != null)
            {
                data.SetPinned(firstInProgress.Id, true);
                feature.OnWindowPinsChanged();
                yield return Kit.RealSeconds(2f);
                r.Check(feature.hud.Visible, "HUD list visible with a pin", "");
                // With "shots": oniprobe.ps1 send "screenshot?x=900&y=0&w=760&h=300&maxw=0" (top centre).
                if (arg == "shots") { yield return Kit.RealSeconds(15f); }
            }

            // 4. Cost of one refresh with the window open and a pin.
            Stopwatch watch = Stopwatch.StartNew();
            for (int i = 0; i < 10; i++)
            {
                feature.dirty = true;
                feature.Refresh();
            }
            watch.Stop();
            r.Info("refresh with window open: " + (watch.Elapsed.TotalMilliseconds / 10).ToString("0.00") + " ms");

            // 5. Close and unpin: no ticking left.
            feature.ToggleWindow();
            data.PinnedIds.Clear();
            data.PinnedIds.AddRange(pinsBefore);
            feature.OnWindowPinsChanged();
            yield return Kit.RealSeconds(2f);
            r.Check(feature.window == null, "window closed", "");
            if (pinsBefore.Count == 0)
            {
                r.Check(!feature.hud.Visible && !feature.ticking, "nothing pinned: HUD hidden, no per-frame work", "ticking=" + feature.ticking);
            }

            // 6. Read-only: nothing about the achievements or the debug/sandbox flags changed.
            int changed = 0;
            foreach (var pair in tracker.achievements)
            {
                string now = pair.Value.success + "/" + pair.Value.failed;
                if (before.TryGetValue(pair.Key, out string was) && was != now)
                {
                    r.Info("changed during the test (game progress?): " + pair.Key + " " + was + " -> " + now);
                    changed++;
                }
            }
            r.Info(changed + " achievement states changed during the test (only real game progress should do that)");
            r.Equal(debugBefore, Game.Instance.debugWasUsed, "debugWasUsed untouched");
            r.Equal(sandboxBefore, SaveGame.Instance.sandboxEnabled, "sandboxEnabled untouched");
            r.Summary();
        }
    }
}
