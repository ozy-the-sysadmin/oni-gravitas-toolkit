// Steps for the notices a click answers: GeyserNotice (a geyser out of dormancy) and OpenPrintables (new Printables).
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using OniTests.Acceptance;
using UnityEngine;

namespace OniTests
{
    public static class NoticeClickSteps
    {
        private static Notification Posted(string title) => NotificationManager.Instance.notifications.Concat(NotificationManager.Instance.pendingNotifications)
            .FirstOrDefault(n => n.titleText != null && Names.Plain(n.titleText) == title);

        /// <summary>A click on its row of the game's list, which stands behind the PC interface's too.</summary>
        private static IEnumerator Click(string title)
        {
            NotificationScreen.Entry row = null;
            yield return Wait.Until(() => (row = NotificationScreen.Instance.entries.FirstOrDefault(e => e.notifications.Any(n => n.titleText != null && Names.Plain(n.titleText) == title))) != null,
                10f, "the alert \"" + title + "\" in the list");
            NotificationScreen.Instance.OnClick(row);
            yield return Kit.Frames(5);
        }

        // ---------------------------------------------------------------- GeyserNotice

        private static Geyser TheGeyser() => ScenarioContext.Get("the geyser").GetComponent<Geyser>();

        private static string ActiveAgain() => "Active again: " + Names.Plain(TheGeyser().GetProperName());

        /// <summary>The geyser's clock moved to the last seconds of its dormant time: the game's own timer wakes it.</summary>
        [Given("the geyser is dormant for {int} more seconds")]
        public static IEnumerator DormantFor(int seconds)
        {
            ScenarioContext.SetupOnly("moving a geyser's clock");
            Geyser geyser = TheGeyser();
            geyser.ShiftTimeTo(Geyser.TimeShiftStep.DormantState);
            // A second past the boundary: right on it, the geyser can still count as active.
            geyser.AlterTime(geyser.timeShift + geyser.RemainingActiveTime() + 1f);
            yield return null;
            geyser.AlterTime(geyser.timeShift + geyser.RemainingDormantTime() - seconds);
            geyser.smi.GoTo(geyser.smi.sm.dormant);
            yield return Kit.Frames(3);
            Expect.That(Mathf.Abs(geyser.RemainingDormantTime() - seconds) < 2f, "the geyser stays dormant for " + geyser.RemainingDormantTime().ToString("0") + " s");
            Expect.That(Posted(ActiveAgain()) == null, "the notice is there already");
        }

        [Then("a notice says the geyser is active again")]
        public static IEnumerator SaysActive()
        {
            yield return Wait.Until(() => Posted(ActiveAgain()) != null, 5f, "a notice \"" + ActiveAgain() + "\" (the geyser is in state " + TheGeyser().smi.GetCurrentState().name + ")");
        }

        [When("the player clicks the notice about the geyser")]
        public static IEnumerator ClicksGeyserNotice()
        {
            CameraController.Instance.SetPosition(TheGeyser().transform.position + new Vector3(40f, 0f, 0f));
            yield return Kit.Frames(3);
            yield return Click(ActiveAgain());
        }

        [Then("the camera is on the geyser")]
        public static IEnumerator CameraOnGeyser()
        {
            yield return Wait.Until(() => Vector2.Distance(CameraController.Instance.transform.position, TheGeyser().transform.position) < 12f, 10f, "the camera on the geyser");
        }

        // ---------------------------------------------------------------- OpenPrintables

        [When("the player clicks the alert about new Printables")]
        public static IEnumerator ClicksPrintables()
        {
            Telepad pod = Components.Telepads.Items.First(t => t != null);
            StatusItem alert = Db.Get().BuildingStatusItems.NewDuplicantsAvailable;
            yield return Wait.Until(() => pod.GetComponent<KSelectable>().HasStatusItem(alert), 5f, "the Printing Pod to announce its Printables");
            yield return Click(Names.Plain(alert.notificationText));
        }

        [Then("the Printables window is open")]
        public static IEnumerator PrintablesOpen()
        {
            yield return Wait.Until(() => ImmigrantScreen.instance != null && ImmigrantScreen.instance.IsScreenActive() && ImmigrantScreen.instance.gameObject.activeInHierarchy, 5f, "the Printables window");
        }
    }
}
