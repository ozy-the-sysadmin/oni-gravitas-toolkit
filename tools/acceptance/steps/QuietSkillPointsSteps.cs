// Steps for QuietSkillPoints.feature (tools/acceptance/): the notices about free skill points, before and after the
// player looks at a Duplicant's skill tree.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GravitasToolkit.Core;
using OniTests.Acceptance;
using UnityEngine;
using UnityEngine.UI;
using PcUi = GravitasToolkit.Features.PcHud;

namespace OniTests
{
    public static class QuietSkillPointsSteps
    {
        private static MinionResume Resume() => ScenarioContext.Get("the Duplicant").GetComponent<MinionResume>();

        /// <summary>The status covers the whole colony: every Duplicant's experience is lowered to what they have spent, and given back.</summary>
        [Given("no Duplicant has a free skill point")]
        public static IEnumerator NoFreePoints()
        {
            ScenarioContext.SetupOnly("changing experience");
            var before = new Dictionary<MinionResume, float>();
            foreach (MinionResume resume in Components.MinionResumes.Items.Where(r => r.AvailableSkillpoints > 0).ToList())
            {
                before[resume] = resume.TotalExperienceGained;
                resume.ForceSetSkillPoints(resume.TotalSkillPointsGained - resume.AvailableSkillpoints);
            }
            ScenarioContext.OnCleanup(() =>
            {
                foreach (KeyValuePair<MinionResume, float> kv in before)
                    if (kv.Key != null) kv.Key.totalExperienceGained = kv.Value;
            });
            Game.Instance.Trigger((int)GameHashes.SkillPointAquired, Resume());
            yield return Kit.Frames(3);
            Expect.That(!PodSaysSo(), "the Printing Pod still announces skill points");
        }

        [When("the player looks at the Duplicant's skill tree and closes it")]
        public static IEnumerator LooksAtTree()
        {
            ScenarioContext.OnCleanup(() => { if (ManagementMenu.Instance != null) ManagementMenu.Instance.CloseAll(); });
            ManagementMenu.Instance.OpenSkills(Resume().GetComponent<MinionIdentity>());
            yield return Kit.Frames(10);
            Expect.That(ManagementMenu.Instance.IsScreenOpen(ManagementMenu.Instance.skillsScreen), "the Skills screen did not open");
            ManagementMenu.Instance.CloseAll();
            yield return Kit.Frames(5);
        }

        private static bool PodSaysSo() => Components.RoleStations.Items.Any(s =>
            s.GetComponent<KSelectable>().HasStatusItem(Db.Get().BuildingStatusItems.SkillPointsAvailable));

        private static bool AlertUp()
        {
            string title = STRINGS.MISC.NOTIFICATIONS.SKILL_POINT_EARNED.NAME.Replace("{Duplicant}", Resume().GetProperName());
            return ManagementMenu.Instance.notificationDisplayer.GetNotificationsForAction(global::Action.ManageSkills).Any(n => n.titleText == title);
        }

        private static IEnumerator Notices(bool wanted)
        {
            Expect.That(Components.RoleStations.Count > 0, "the colony has no Printing Pod");
            Expect.That(Resume().AvailableSkillpoints > 0, "the Duplicant has no free skill point");
            yield return Kit.Frames(10);
            Expect.Equal(wanted, PodSaysSo(), "\"Skill Points Available\" on the Printing Pod");
            Expect.Equal(wanted, AlertUp(), "the \"earned a skill point\" alert on the Skills button");
        }

        [Then("the Duplicant's free skill points are announced")]
        public static IEnumerator Announced() => Notices(true);

        [Then("the Duplicant's free skill points are not announced")]
        public static IEnumerator NotAnnounced() => Notices(false);

        [Given("the PC interface is up")]
        public static IEnumerator PcInterfaceUp()
        {
            ScenarioContext.SetupOnly("setting an option");
            bool before = Options.Instance.PcHud;
            ScenarioContext.OnCleanup(() => TestLab.SetOpt("PcHud=" + before, null));
            TestLab.SetOpt("PcHud=true", null);
            yield return Wait.Until(() => SkillsButton() != null, 10f, "the PC interface's Skills button");
        }

        private static Transform SkillsButton()
        {
            PcUi.PcButton button = GameScreenManager.Instance.ssOverlayCanvas.GetComponentsInChildren<PcUi.PcButton>(false)
                .FirstOrDefault(b => b.name.StartsWith("Screen") && b.GetComponentsInChildren<Image>(true).Any(i => i.sprite != null && i.sprite.name == "OverviewUI_jobs_icon"));
            return button != null ? button.transform : null;
        }

        private static bool BadgeUp()
        {
            Transform badge = SkillsButton() != null ? SkillsButton().Find("Badge") : null;
            return badge != null && badge.gameObject.activeInHierarchy;
        }

        [Then("the PC interface's Skills badge is shown")]
        public static IEnumerator BadgeShown()
        {
            yield return Wait.Until(BadgeUp, 5f, "a badge on the PC interface's Skills button");
        }

        [Then("the PC interface's Skills badge is not shown")]
        public static IEnumerator BadgeNotShown()
        {
            yield return Wait.Until(() => SkillsButton() != null && !BadgeUp(), 5f, "no badge on the PC interface's Skills button");
        }
    }
}
