// Steps for the settings of the interface options: SteamDeck (the column), PcHud (alerts, panels), PipPlantNotice (how
// long a notice stays), AchievementTracker (which achievements are announced). What is on screen is read from the objects
// the interface draws.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Database;
using GravitasToolkit.Core;
using GravitasToolkit.Features;
using OniTests.Acceptance;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using PcUi = GravitasToolkit.Features.PcHud;

namespace OniTests
{
    public static class InterfaceSettingsSteps
    {
        /// <summary>Sets an option as the options screen does; put back after.</summary>
        private static void SetForScenario(string property, object value)
        {
            object old = typeof(Options).GetProperty(property).GetValue(Options.Instance);
            ScenarioContext.OnCleanup(() => TestLab.SetOpt(property + "=" + Convert.ToString(old, CultureInfo.InvariantCulture), null));
            TestLab.SetOpt(property + "=" + Convert.ToString(value, CultureInfo.InvariantCulture), null);
        }

        private static Transform OnOverlay(string path) =>
            GameScreenManager.Instance != null ? GameScreenManager.Instance.ssOverlayCanvas.transform.Find(path) : null;

        /// <summary>Alerts with a title each, as the game raises them, from the Printing Pod; cleared after.</summary>
        [Given("{int} different alerts are raised in the colony")]
        public static IEnumerator AlertsRaised(int count)
        {
            ScenarioContext.SetupOnly("raising alerts");
            Notifier notifier = Expect.NotNull(Components.Telepads.Items.FirstOrDefault(), "a Printing Pod").gameObject.AddOrGet<Notifier>();
            for (int i = 1; i <= count; i++)
            {
                Notification alert = new Notification("Test alert " + i, NotificationType.BadMinor, expires: false);
                ScenarioContext.OnCleanup(() =>
                {
                    if (alert.Notifier != null) alert.Clear();
                });
                notifier.Add(alert);
            }
            yield return Kit.Frames(10);
        }

        // ---------------------------------------------------------------- SteamDeck: the column

        private static Transform DeckColumn() => OnOverlay("GravitasToolkitDeckHud/Column");

        [Given("the Deck's column shows {int} alerts")]
        public static void DeckAlertsShown(int rows)
        {
            ScenarioContext.SetupOnly("changing a setting");
            SetForScenario(nameof(Options.SteamDeckAlertsShown), rows);
        }

        private static int DeckAlertRows()
        {
            Transform plate = DeckColumn() != null ? DeckColumn().Find("Alerts") : null;
            return plate == null ? -1 : plate.Cast<Transform>().Count(t => t.gameObject.activeInHierarchy && Regex.IsMatch(t.name, @"^Alert\d+$"));
        }

        [Then("the Deck's column lists {int} alerts and how many more there are")]
        public static IEnumerator DeckColumnLists(int rows)
        {
            yield return Wait.Until(() => DeckAlertRows() == rows, 5f, rows + " alerts in the Deck's column (it lists " + DeckAlertRows() + ")");
            Transform more = DeckColumn().Find("Alerts/More");
            Expect.That(more != null && more.gameObject.activeInHierarchy, "the Deck's column has no \"+n more\" line");
        }

        [Then("the Deck's column stays enlarged without a touch")]
        public static IEnumerator DeckColumnEnlarged()
        {
            yield return Wait.Until(() => DeckColumn() != null && DeckColumn().localScale.x > 1.5f, 5f, "the Deck's column at its large size");
            // Past the 8 s a touch would enlarge it for.
            float end = Time.realtimeSinceStartup + 9f;
            while (Time.realtimeSinceStartup < end) yield return null;
            Expect.That(DeckColumn().localScale.x > 1.5f, "the Deck's column shrank to " + DeckColumn().localScale.x);
        }

        // ---------------------------------------------------------------- PcHud: alerts and panels

        private static Transform PcAlertsPanel() => OnOverlay("GravitasToolkitPcHud/PartAlerts/Alerts");

        private static int PcAlertRows() => PcAlertsPanel() == null ? -1 : PcAlertsPanel().Cast<Transform>().Count(t => t.name == "Row");

        [Given("the PC interface lists {int} alerts")]
        public static void PcAlertRowsSet(int rows)
        {
            ScenarioContext.SetupOnly("changing a setting");
            SetForScenario(nameof(Options.PcHudAlertRows), rows);
        }

        [Then("the PC interface's alerts list shows {int} rows")]
        public static IEnumerator PcAlertsListShows(int rows)
        {
            yield return Wait.Until(() => PcAlertRows() == rows, 5f, rows + " rows in the PC interface's alerts list");
        }

        [When("the player clicks the number of further alerts under the PC interface's list")]
        public static IEnumerator ClicksMoreAlerts()
        {
            Transform more = PcAlertsPanel() != null ? PcAlertsPanel().Find("More") : null;
            PcUi.PcButton button = Expect.NotNull(more != null ? more.GetComponent<PcUi.PcButton>() : null, "a \"+n\" to click under the alerts");
            button.OnPointerClick(new PointerEventData(UnityEngine.EventSystems.EventSystem.current) { button = PointerEventData.InputButton.Left });
            yield return Kit.Frames(5);
        }

        [Then("the PC interface's alerts list shows more than {int} rows")]
        public static IEnumerator PcAlertsListShowsMore(int rows)
        {
            yield return Wait.Until(() => PcAlertRows() > rows, 5f, "more than " + rows + " rows in the PC interface's alerts list");
        }

        [When("the player sets the PC interface's panels to {word}")]
        public static void PcPanels(string panels) => SetForScenario(nameof(Options.PcHudPanels), Enum.Parse(typeof(PcHudPanels), panels));

        private static float PcAlertsOpacity() => PcAlertsPanel() == null ? -1f : PcAlertsPanel().GetComponent<Image>().color.a;

        [Then("the PC interface's alerts panel is solid")]
        public static IEnumerator PcPanelSolid()
        {
            yield return Wait.Until(() => PcAlertsOpacity() >= 0.999f, 5f, "a solid alerts panel");
        }

        [Then("the PC interface's alerts panel is see-through")]
        public static IEnumerator PcPanelSeeThrough()
        {
            yield return Wait.Until(() => PcAlertsOpacity() >= 0.6f && PcAlertsOpacity() < 0.8f, 5f, "a see-through alerts panel");
        }

        // ---------------------------------------------------------------- PipPlantNotice

        [Given("Pip planting notices stay for {int} seconds")]
        public static void PipNoticeStays(int seconds)
        {
            ScenarioContext.SetupOnly("changing a setting");
            SetForScenario(nameof(Options.PipPlantNoticeSeconds), seconds);
        }

        /// <summary>At speed 1, a second of game time is the second of unpaused play a notice's time counts in.</summary>
        [Then("the Pip planting notice has gone by itself within {int} seconds")]
        public static IEnumerator PipNoticeGone(int seconds)
        {
            string title = Names.Plain(PipPlantNotice.Title);
            yield return Wait.GameTime(seconds, () => !NotificationManager.Instance.notifications.Any(n => Names.Plain(n.titleText) == title),
                "the Pip planting notice gone", 1);
        }

        // ---------------------------------------------------------------- AchievementTracker

        private sealed class NeverAgain : ColonyAchievementRequirement
        {
            public override bool Success() => false;

            public override bool Fail() => true;
        }

        [Given("the achievement tracker announces {word}")]
        public static void AnnouncesKinds(string kinds)
        {
            ScenarioContext.SetupOnly("changing a setting");
            SetForScenario(nameof(Options.AchievementTrackerToast), true);
            SetForScenario(nameof(Options.AchievementTrackerToastKinds), Enum.Parse(typeof(AchievementNews), kinds));
        }

        private static Transform AchievementToast() => OnOverlay("GravitasToolkitAchievementToast");

        /// <summary>
        /// The game's own check of an achievement, on a record of its own with a requirement that can no longer be met: the
        /// colony's achievements are untouched.
        /// </summary>
        [When("the game finds that an achievement can no longer be earned")]
        public static IEnumerator AchievementLost()
        {
            ColonyAchievement achievement = Db.Get().ColonyAchievements.resources.First(a => !a.isVictoryCondition && !a.Disabled && a.requirementChecklist.Count > 0);
            ColonyAchievementRequirement lost = new NeverAgain();
            achievement.requirementChecklist.Add(lost);
            try
            {
                new ColonyAchievementStatus(achievement.Id).UpdateAchievement();
            }
            finally
            {
                achievement.requirementChecklist.Remove(lost);
            }
            yield return Kit.Frames(5);
        }

        [Then("an achievement announcement drops from the top of the screen")]
        public static IEnumerator AnnouncementShown()
        {
            yield return Wait.Until(() => AchievementToast() != null, 3f, "an achievement announcement");
        }

        [Then("no achievement announcement appears")]
        public static IEnumerator NoAnnouncement()
        {
            float end = Time.realtimeSinceStartup + 2f;
            while (Time.realtimeSinceStartup < end)
            {
                Expect.That(AchievementToast() == null, "an achievement was announced");
                yield return null;
            }
        }
    }
}
