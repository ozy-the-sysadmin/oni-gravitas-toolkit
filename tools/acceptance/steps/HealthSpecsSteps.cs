// Steps for TriageCots.feature and RadPills.feature, each played in the game's own screens and in the PC interface.
using System;
using System.Collections;
using System.Linq;
using GravitasToolkit.Features;
using GravitasToolkit.Features.PcHud;
using Klei.AI;
using OniTests.Acceptance;
using UnityEngine;

namespace OniTests
{
    public static class HealthSpecsSteps
    {
        private const string Pill = "BasicRadPill";

        private static GameObject Dupe() => ScenarioContext.Get("the Duplicant");

        private static Clinic Cot() => Components.Clinics.Items.LastOrDefault() ?? throw new StepFailed("there is no Triage Cot");

        // ---------------------------------------------------------------- Triage Cots

        private static void SetHealth(float share)
        {
            Health health = Dupe().GetComponent<Health>();
            float delta = health.maxHitPoints * share - health.hitPoints;
            health.hitPoints += delta;
            health.OnHealthChanged(delta);
        }

        [When("the Duplicant is down to {int}% health")]
        public static void Hurt(int percent) => SetHealth(percent / 100f);

        [When("the Duplicant is back to full health")]
        public static void Healed() => SetHealth(1f);

        private static IEnumerator SelectCot()
        {
            ScenarioContext.OnCleanup(() => SelectTool.Instance.Select(null));
            SelectTool.Instance.Select(null);
            yield return Kit.Frames(2);
            SelectTool.Instance.Select(Cot().GetComponent<KSelectable>());
        }

        [When("the player gives the Triage Cot to the Duplicant in the game's side screen")]
        public static IEnumerator GiveInGame()
        {
            yield return SelectCot();
            MinionAssignablesProxy who = Dupe().GetComponent<MinionIdentity>().assignableProxy.Get();
            AssignableSideScreenRow row = null;
            yield return Wait.Until(() => (row = UnityEngine.Object.FindObjectsByType<AssignableSideScreenRow>(FindObjectsSortMode.None)
                .FirstOrDefault(one => ReferenceEquals(one.targetIdentity, who))) != null, 10f, "the Duplicant's row in the side screen");
            Expect.That(row.currentState != AssignableSideScreenRow.AssignableState.Disabled, "the Duplicant's row cannot be chosen: " + row.assignmentText.text);
            row.toggle.onClick();
        }

        [When("the player gives the Triage Cot to the Duplicant on the PC interface's card")]
        public static IEnumerator GiveInPcHud()
        {
            yield return Wait.Until(() => PcHudLayer.Shown, 10f, "the PC interface");
            yield return SelectCot();
            string name = "Thing " + Dupe().GetComponent<MinionIdentity>().GetProperName();
            Transform row = null;
            yield return Wait.Until(() => (row = PcHudLayer.Root.GetComponentsInChildren<Transform>().FirstOrDefault(one => one.name == name)) != null, 10f, "the Duplicant's row on the card");
            Expect.That(row.TryGetComponent(out PcButton button) && button.Clicked != null, "the Duplicant's row cannot be chosen");
            button.Clicked();
        }

        [Then("the Duplicant lies in the Triage Cot within {int} seconds")]
        public static IEnumerator Lies(int seconds) =>
            Wait.GameTime(seconds, () => Cot().worker != null && Cot().worker.gameObject == Dupe(), "the Duplicant does not lie in the Triage Cot");

        [Then("the Triage Cot is free within {int} seconds")]
        public static IEnumerator Free(int seconds) =>
            Wait.GameTime(seconds, () => Cot().worker == null && Cot().GetComponent<Assignable>().assignee == null, "the Triage Cot is still taken");

        // ---------------------------------------------------------------- rad pills

        private static bool Taken => Dupe().GetComponent<Effects>().HasEffect("Medicine_BasicRadPill");

        [Given("the Duplicant may take Basic Rad Pills")]
        public static void MayTake()
        {
            ScenarioContext.SetupOnly("allowing a pill");
            DiscoveredResources.Instance.Discover(Pill);
            Dupe().GetComponent<ConsumableConsumer>().SetPermitted(Pill, true);
            Absorbed(0);
        }

        /// <summary>After the choice: a permitted pill lying there is taken at once.</summary>
        [When("a Basic Rad Pill is laid beside the Duplicant")]
        public static void PillLies() => ScenarioContext.Add("the pill", TestLab.Spawn(Pill, Grid.PosToCell(Dupe())));

        private static MultiToggle checkbox;

        [When("the player clicks the Duplicant's Basic Rad Pill checkbox in the game's Consumables table")]
        public static IEnumerator ClickInTable()
        {
            ScenarioContext.OnCleanup(() => ManagementMenu.Instance.CloseAll());
            ManagementMenu.Instance.ToggleScreen(ManagementMenu.Instance.ScreenInfoMatch[ManagementMenu.Instance.consumablesInfo]);
            ConsumablesTableScreen table = ManagementMenu.Instance.consumablesScreen;
            MinionIdentity who = Dupe().GetComponent<MinionIdentity>();
            TableRow row = null;
            yield return Wait.Until(() => (row = table.rows.FirstOrDefault(one => one.rowType == TableRow.RowType.Minion && ReferenceEquals(one.GetIdentity(), who))) != null,
                10f, "the Duplicant's row in the Consumables table");
            checkbox = row.GetWidget(table.columns.Values.OfType<ConsumableInfoTableColumn>().First(one => one.consumable_info.ConsumableId == Pill)).GetComponent<MultiToggle>();
            yield return Kit.Frames(5);
            checkbox.onClick();
        }

        [Then("the checkbox shows {string}")]
        public static void Shows(string what)
        {
            string[] looks = { "never", "every cycle", "when needed" };
            string now = checkbox.CurrentState < looks.Length ? looks[checkbox.CurrentState] : checkbox.CurrentState.ToString();
            ManagementMenu.Instance.CloseAll();
            Expect.Equal(what, now, "the checkbox");
        }

        [When("the player chooses {string} for the Basic Rad Pill in the PC interface")]
        public static IEnumerator ChooseInPcHud(string choice)
        {
            // The choice is for everyone, in a colony the next scenario may share.
            ScenarioContext.OnCleanup(() =>
            {
                if (RadPillRules.Instance != null) RadPillRules.Instance.Everyone = 0;
            });
            ScenarioContext.OnCleanup(() => ManagementMenu.Instance.CloseAll());
            yield return Wait.Until(() => PcHudLayer.Shown, 10f, "the PC interface");
            ManagementMenu.Instance.ToggleScreen(ManagementMenu.Instance.ScreenInfoMatch[ManagementMenu.Instance.consumablesInfo]);
            yield return Press("Medicine", null);
            yield return Press(choice, Pill);
            ManagementMenu.Instance.CloseAll();
        }

        private static IEnumerator Press(string name, string row)
        {
            PcButton button = null;
            yield return Wait.Until(() => (button = PcHudLayer.Root.GetComponentsInChildren<PcButton>()
                .FirstOrDefault(one => one.name == name && (row == null || one.GetComponentsInParent<Transform>().Any(up => up.name == row)))) != null, 5f, "\"" + name + "\" in the Consumables window");
            button.Clicked();
            yield return Kit.Frames(5);
        }

        [When("the Duplicant has absorbed {int} rads")]
        public static void Absorbed(int rads) => Db.Get().Amounts.RadiationBalance.Lookup(Dupe()).SetValue(rads);

        [Then("the Duplicant has not taken the Basic Rad Pill")]
        public static void NotTaken() => Expect.That(!Taken, "the Duplicant took the pill");

        [Then("the Duplicant takes the Basic Rad Pill within {int} seconds")]
        public static IEnumerator Takes(int seconds) => Wait.GameTime(seconds, () => Taken, "the Duplicant did not take the pill");
    }
}
