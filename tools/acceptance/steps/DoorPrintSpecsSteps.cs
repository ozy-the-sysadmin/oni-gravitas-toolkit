// Steps for InstantDoorControl and PrintRefund's accept rule (tools/acceptance/).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GravitasToolkit.Core;
using OniTests.Acceptance;
using UnityEngine;

namespace OniTests
{
    public static class DoorPrintSpecsSteps
    {
        private static GameObject TheBuilding(BuildingDef def) => ScenarioContext.Get("the " + Names.Plain(def.Name));

        private static Door DoorOf(BuildingDef def) =>
            Expect.NotNull(TheBuilding(def).GetComponent<Door>(), "a door in the " + Names.Plain(def.Name));

        /// <summary>Open, Auto or Locked, as the door's side screen names them.</summary>
        private static Door.ControlState DoorSetting(string word)
        {
            switch (word.ToLowerInvariant())
            {
                case "open": return Door.ControlState.Opened;
                case "auto": return Door.ControlState.Auto;
                case "locked": return Door.ControlState.Locked;
                default: throw new Exception("a door setting is Open, Auto or Locked, not " + word);
            }
        }

        private static bool ErrandWaits(Door door) =>
            door.changeStateChore != null
            || door.GetComponent<KSelectable>().HasStatusItem(Db.Get().BuildingStatusItems.ChangeDoorControlState);

        // ---------------------------------------------------------------- InstantDoorControl

        /// <summary>The "Also the enable/disable button" setting, as the options screen sets it; put back after.</summary>
        [Given("enabling and disabling buildings also applies at once")]
        public static void ButtonAlsoInstant()
        {
            bool old = Options.Instance.InstantDoorControlBuildings;
            ScenarioContext.OnCleanup(() =>
            {
                Options.Instance.InstantDoorControlBuildings = old;
                FeatureRegistry.ApplyOptions();
            });
            Options.Instance.InstantDoorControlBuildings = true;
            FeatureRegistry.ApplyOptions();
        }

        /// <summary>
        /// A Lock errand made the game's way (the feature held off for the click), with no Duplicant to do it: the door
        /// still shows its old setting and the "waiting for a Duplicant" line.
        /// </summary>
        [Given("the {building} is waiting for a Duplicant to lock it")]
        public static IEnumerator WaitingToLock(BuildingDef def)
        {
            ScenarioContext.SetupOnly("queueing a door errand");
            Door door = DoorOf(def);
            AcceptanceMod mod = ScenarioContext.Mod ?? throw new Exception("the mod has no AcceptanceMod class");
            const string id = "InstantDoorControl";
            bool was = mod.GetOption(id);
            mod.SetOption(id, false);
            try
            {
                door.QueueStateChange(Door.ControlState.Locked);
            }
            finally
            {
                mod.SetOption(id, was);
            }
            yield return Kit.Frames(3);
            Expect.That(door.CurrentState != Door.ControlState.Locked && ErrandWaits(door),
                "the " + Names.Plain(def.Name) + " is set to " + door.CurrentState + " with " + (ErrandWaits(door) ? "an" : "no") + " errand waiting");
        }

        /// <summary>The setting's button in the door's side screen (DoorToggleSideScreen calls Door.QueueStateChange).</summary>
        [When("the player chooses {word} for the {building}")]
        public static IEnumerator ChoosesDoorSetting(string setting, BuildingDef def)
        {
            DoorOf(def).QueueStateChange(DoorSetting(setting));
            yield return Kit.Frames(3);
        }

        [Then("the {building} is set to {word} within {int} seconds")]
        public static IEnumerator DoorIsSetTo(BuildingDef def, string setting, int seconds)
        {
            Door door = DoorOf(def);
            Door.ControlState want = DoorSetting(setting);
            yield return Wait.GameTime(seconds, () => door.CurrentState == want,
                () => "the " + Names.Plain(def.Name) + " is still set to " + door.CurrentState + " (asked: " + door.RequestedState + ")"
                    + (ErrandWaits(door) ? ", waiting for a Duplicant's errand" : ""));
        }

        [Then("no errand waits at the {building}")]
        public static void NoErrandWaits(BuildingDef def)
        {
            Door door = DoorOf(def);
            Expect.That(!ErrandWaits(door), "the " + Names.Plain(def.Name) + " still waits for a Duplicant to change its setting"
                + (door.changeStateChore == null ? " (only its status line shows)" : ""));
        }

        [Then("the {building} is disabled within {int} seconds")]
        public static IEnumerator BuildingDisabled(BuildingDef def, int seconds)
        {
            BuildingEnabledButton button = Expect.NotNull(TheBuilding(def).GetComponent<BuildingEnabledButton>(), "a Disable Building button on the " + Names.Plain(def.Name));
            yield return Wait.GameTime(seconds, () => !button.IsEnabled,
                () => "the " + Names.Plain(def.Name) + " is still enabled" + (button.WaitingForDisable ? ", waiting for a Duplicant to disable it" : ""));
        }

        // ---------------------------------------------------------------- PrintRefund: printing a Duplicant

        private static ImmigrantScreen Screen => Expect.NotNull(ImmigrantScreen.instance, "the Printing Pod screen");

        /// <summary>
        /// The first Duplicant card of the open offer (a standard Duplicant where there is one: a Bionic one's bonus
        /// battery comes 5 s later), selected with its card, then Print. The printed Duplicant is deleted after.
        /// </summary>
        [When("the player prints a Duplicant from the offer")]
        public static IEnumerator PrintsADuplicant()
        {
            List<CharacterContainer> cards = (Screen.containers ?? new List<ITelepadDeliverableContainer>())
                .OfType<CharacterContainer>().Where(c => c != null && c.stats != null).ToList();
            Expect.That(cards.Count > 0, "the offer has no Duplicant card");
            CharacterContainer card = cards.FirstOrDefault(c => c.stats.personality.model == GameTags.Minions.Models.Standard) ?? cards[0];
            MinionStartingStats stats = card.stats;
            var before = new HashSet<MinionIdentity>(Components.LiveMinionIdentities.Items.Where(m => m != null));
            card.SelectDeliverable();
            yield return Kit.Frames(2);
            Expect.That(Screen.IsSelected(stats), Names.Plain(stats.Name) + " is not selected after a click on its card");
            Expect.That(Screen.proceedButton.isInteractable, "the Print button stays disabled with " + Names.Plain(stats.Name) + " selected");
            Screen.proceedButton.SignalClick(KKeyCode.Mouse0);
            MinionIdentity printed = null;
            yield return Wait.Until(() => (printed = Components.LiveMinionIdentities.Items.FirstOrDefault(m => m != null && !before.Contains(m))) != null,
                10f, "a new Duplicant out of the Printing Pod");
            ScenarioContext.Add("the printed Duplicant", printed.gameObject);
            ScenarioContext.Note("printed " + printed.GetProperName());
        }

        [Then("the next Printables take the full wait")]
        public static void PrintablesFullWait()
        {
            Immigration im = Immigration.Instance;
            Expect.That(!im.ImmigrantsAvailable, "the Printables are still waiting");
            float total = im.GetTotalWaitTime();
            float left = im.GetTimeRemaining();
            Expect.That(Mathf.Abs(left - total) < 5f, "the next Printables come in " + left.ToString("0") + " s of a "
                + total.ToString("0") + " s wait (" + ((1f - left / total) * 100f).ToString("0") + " % sooner)");
        }
    }
}
