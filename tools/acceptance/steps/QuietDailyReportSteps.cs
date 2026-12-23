// Steps for QuietDailyReport.feature (tools/acceptance/): whether the "Cycle N report ready" notice comes at night.
using System;
using OniTests.Acceptance;

namespace OniTests
{
    public static class QuietDailyReportSteps
    {
        private static int notices;
        private static int reportsBefore;

        /// <summary>Counted as they come: the notice leaves the list by itself after a while.</summary>
        [Given("the player watches for the daily report's notice")]
        public static void Watch()
        {
            NotificationManager manager = NotificationManager.Instance;
            notices = 0;
            reportsBefore = ReportManager.Instance.reports.Count;
            Action<Notification> count = n =>
            {
                if (n is ManagementMenuNotification menu && menu.targetMenu == global::Action.ManageReport) notices++;
            };
            // By reflection: in the publicized assembly the event and its backing field share one name.
            System.Reflection.EventInfo added = typeof(NotificationManager).GetEvent("notificationAdded");
            added.AddEventHandler(manager, count);
            ScenarioContext.OnCleanup(() => { if (manager != null) added.RemoveEventHandler(manager, count); });
        }

        [Then("a new daily report was made")]
        public static void ReportMade()
        {
            Expect.That(ReportManager.Instance.reports.Count > reportsBefore, "no daily report was made during the cycle");
        }

        [Then("the daily report's notice did not come")]
        public static void NoNotice()
        {
            Expect.Equal(0, notices, "\"report ready\" notices");
        }
    }
}
