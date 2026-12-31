// Steps for the two story Duplicants (MinnowDiver, JorgeEngineer) and for Duplicants short of breath in a liquid
// (PreferBreathingStations).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GravitasToolkit.Features;
using Klei.AI;
using OniTests.Acceptance;
using UnityEngine;

namespace OniTests
{
    public static class StoryAndDivingSteps
    {
        private static GameObject Dupe() => ScenarioContext.Get("the Duplicant");

        private static AmountInstance Breath() => Db.Get().Amounts.Breath.Lookup(Dupe());

        // ---------------------------------------------------------------- who joins

        /// <summary>As the end of a story brings one: the personality as it is, no extra trait, the colony's default priorities.</summary>
        private static IEnumerator Join(string personality, string name, int x, string trait = null)
        {
            ScenarioContext.SetupOnly("bringing a Duplicant");
            Personality who = Db.Get().Personalities.TryGet(personality) ?? throw new Exception("the game has no personality " + personality);
            var stats = new MinionStartingStats(who, null, "AncientKnowledge");
            if (trait != null) stats.Traits.Add(Db.Get().traits.TryGet(trait) ?? throw new Exception("no trait " + trait));
            GameObject prefab = Assets.GetPrefab(BaseMinionConfig.GetMinionIDForModel(stats.personality.model));
            GameObject go = Util.KInstantiate(prefab);
            go.name = prefab.name;
            Immigration.Instance.ApplyDefaultPersonalPriorities(go);
            go.transform.SetLocalPosition(Grid.CellToPosCBC(Lab.Cell(x, 1), Grid.SceneLayer.Move));
            go.SetActive(true);
            stats.Apply(go);
            ScenarioContext.Add(name, go);
            yield return Kit.Frames(5);
            TestLab.FillDupe(go.GetComponent<MinionIdentity>());
        }

        [Given("Minnow has joined the colony in the lab")]
        public static IEnumerator MinnowJoins() => Join("MINNOW", "the Duplicant", Lab.W / 2);

        [Given("Jorge has joined the colony in the lab")]
        public static IEnumerator JorgeJoins() => Join("JORGE", "the Duplicant", Lab.W / 2);

        [Given("a Duplicant stands {int} cells along the lab floor")]
        public static IEnumerator DupeStands(int x) => LabDupes.New("the Duplicant", x);

        // ---------------------------------------------------------------- chatting

        /// <summary>The game lets nobody chat in a colony's first cycles; the acceptance save is one.</summary>
        [Given("a Charismatic Duplicant and another Duplicant in the lab, free to chat")]
        public static IEnumerator TwoToChat()
        {
            ScenarioContext.SetupOnly("bringing Duplicants");
            ConversationManager.Tuning tuning = TuningData<ConversationManager.Tuning>.Get();
            float first = tuning.cyclesBeforeFirstConversation;
            ScenarioContext.OnCleanup(() => TuningData<ConversationManager.Tuning>.Get().cyclesBeforeFirstConversation = first);
            tuning.cyclesBeforeFirstConversation = 0f;
            yield return LabDupes.New("the first Duplicant", Lab.W / 2);
            yield return LabDupes.New("the second Duplicant", Lab.W / 2 + 1);
            Traits traits = ScenarioContext.Get("the first Duplicant").GetComponent<Traits>();
            if (!traits.HasTrait("Chatty")) traits.Add(Db.Get().traits.TryGet("Chatty"));
            yield return Kit.Frames(3);
        }

        private const string ChatKey = "the chat's pleasant tags";

        /// <summary>
        /// Until a line is spoken in a conversation, not a greeting in passing (which the game counts by itself), then the
        /// few frames in which the trait answers it.
        /// </summary>
        [When("the two Duplicants chat")]
        public static IEnumerator TheyChat()
        {
            GameObject a = ScenarioContext.Get("the first Duplicant"), b = ScenarioContext.Get("the second Duplicant");
            var pleased = new HashSet<string>();
            int spoke = -1, greeted = -100;
            Action<object> heard = data =>
            {
                if (data is ConversationManager.StartedTalkingEvent)
                {
                    if (spoke < 0 && Time.frameCount - greeted > 30)
                    {
                        spoke = Time.frameCount;
                        pleased.Clear();
                    }
                }
                else if (data is MinionIdentity) greeted = Time.frameCount;
            };
            Action<string, object> tagged = (who, data) =>
            {
                TagChangedEventData change = ((Boxed<TagChangedEventData>)data).value;
                if (change.added && change.tag == GameTags.PleasantConversation && spoke >= 0) pleased.Add(who);
            };
            const int talking = -594200555;   // what ConversationManager and the greetings send each Duplicant concerned
            var handles = new List<KeyValuePair<GameObject, int>>
            {
                new KeyValuePair<GameObject, int>(a, a.Subscribe(talking, heard)),
                new KeyValuePair<GameObject, int>(a, a.Subscribe((int)GameHashes.TagsChanged, d => tagged("the first Duplicant", d))),
                new KeyValuePair<GameObject, int>(b, b.Subscribe((int)GameHashes.TagsChanged, d => tagged("the second Duplicant", d))),
            };
            yield return Wait.GameTime(900f, () => spoke >= 0 && Time.frameCount - spoke > 10, "the two Duplicants never spoke to each other");
            foreach (KeyValuePair<GameObject, int> handle in handles)
                if (handle.Key != null) handle.Key.Unsubscribe(handle.Value);
            ScenarioContext.Values[ChatKey] = pleased;
        }

        [Then("the chat was a pleasant conversation for both")]
        public static void PleasantForBoth()
        {
            var pleased = (HashSet<string>)ScenarioContext.Values[ChatKey];
            Expect.That(pleased.Count == 2, "the chat was a pleasant conversation for " + (pleased.Count == 0 ? "nobody" : string.Join(", ", pleased.ToArray()) + " only"));
        }

        // ---------------------------------------------------------------- water

        private static IEnumerator Flood(int depth)
        {
            var cells = new List<int>();
            for (int y = 1; y <= depth; y++)
                for (int x = 1; x < Lab.W - 1; x++)
                {
                    int cell = Lab.Cell(x, y);
                    if (Grid.Solid[cell]) continue;
                    cells.Add(cell);
                    SimMessages.ReplaceElement(cell, SimHashes.Water, CellEventLogger.Instance.SandBoxTool, 1000f, 293f);
                }
            yield return Wait.Until(() => cells.All(c => Grid.Element[c].id == SimHashes.Water), 10f, "the lab to be flooded");
        }

        [Given("the lab is flooded to the ceiling")]
        public static IEnumerator FloodedToCeiling()
        {
            ScenarioContext.SetupOnly("flooding the lab");
            yield return Flood(Lab.H - 2);
        }

        [Given("the lab is flooded {int} cells deep, with a ladder to the air {int} cells along the floor")]
        public static IEnumerator FloodedWithLadder(int depth, int x)
        {
            ScenarioContext.SetupOnly("flooding the lab");
            var log = new System.Text.StringBuilder();
            for (int y = 1; y <= Lab.H - 2; y++)
            {
                GameObject rung = TestLab.Build("Ladder", Lab.Cell(x, y), log, "ladder");
                if (rung == null) throw new Exception("could not place the ladder: " + log.ToString().Trim());
                ScenarioContext.Add("rung " + y, rung);
            }
            for (int y = depth + 1; y <= Lab.H - 2; y++)
                for (int c = 1; c < Lab.W - 1; c++)
                    SimMessages.ReplaceElement(Lab.Cell(c, y), SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1.8f, 293f);
            yield return Flood(depth);
        }

        [When("the Duplicant is down to half its breath")]
        public static void HalfBreath() => Breath().SetValue(Breath().GetMax() / 2f);

        /// <summary>At the pace of anyone standing in good air: 0.9 a second.</summary>
        [Then("the Duplicant gets {int} of its breath back under water within {int} seconds")]
        public static IEnumerator BreathBackUnderWater(int amount, int seconds)
        {
            float wanted = Breath().value + amount;
            yield return Wait.GameTime(seconds, () => Breath().value >= wanted && Grid.IsSubstantialLiquid(Grid.PosToCell(Dupe())),
                () => "breath " + Breath().value.ToString("0") + " of " + Breath().GetMax().ToString("0") + ", in " + Grid.Element[Grid.PosToCell(Dupe())].id);
        }

        // ---------------------------------------------------------------- a suit

        private static SuitTank Tank() => ScenarioContext.Get("the Atmo Suit").GetComponent<SuitTank>();

        private const string TankKey = "the suit's oxygen before";

        [Given("the Duplicant wears an Atmo Suit with {float} kg of Oxygen")]
        public static IEnumerator WearsSuit(float kg)
        {
            ScenarioContext.SetupOnly("dressing a Duplicant");
            GameObject suit = TestLab.Spawn(AtmoSuitConfig.ID, Grid.PosToCell(Dupe()));
            ScenarioContext.Add("the Atmo Suit", suit);
            yield return Kit.Frames(3);
            Storage storage = suit.GetComponent<Storage>();
            storage.ConsumeAllIgnoringDisease();
            storage.AddGasChunk(SimHashes.Oxygen, kg, 293f, byte.MaxValue, 0, false);
            Equipment equipment = Dupe().GetComponent<MinionIdentity>().GetEquipment();
            Equippable equippable = suit.GetComponent<Equippable>();
            equippable.Assign(equipment.GetComponent<IAssignableIdentity>());
            if (!equippable.isEquipped) equipment.Equip(equippable);
            yield return Kit.Frames(3);
            Expect.That(equippable.isEquipped, "the Duplicant does not wear the Atmo Suit");
            ScenarioContext.Values[TankKey] = Tank().GetTankAmount();
        }

        [Then("the Atmo Suit holds less Oxygen than before")]
        public static void SuitUsed()
        {
            float before = (float)ScenarioContext.Values[TankKey], now = Tank().GetTankAmount();
            Expect.That(now < before - 0.5f, "the Atmo Suit holds " + now.ToString("0.0") + " kg of Oxygen, " + before.ToString("0.0") + " before");
        }

        // ---------------------------------------------------------------- the Breathing Station

        private const string StationName = "the Breathing Station";

        private static Storage StationStorage() => ScenarioContext.Get(StationName).GetComponent<Storage>();

        /// <summary>With an empty gas pipe at its input, which it needs to run.</summary>
        [Given("a Breathing Station with {float} kg of Oxygen {int} cells along the lab floor")]
        public static IEnumerator Station(float kg, int x)
        {
            ScenarioContext.SetupOnly("placing a finished building");
            var log = new System.Text.StringBuilder();
            GameObject go = TestLab.Build(UnderwaterBreathingStationConfig.ID, Lab.Cell(x, 1), log, "lab floor");
            if (go == null) throw new Exception("could not place the Breathing Station: " + log.ToString().Trim());
            ScenarioContext.Add(StationName, go);
            GameObject pipe = TestLab.Build("GasConduit", go.GetComponent<Building>().GetUtilityInputCell(), log, "gas input");
            if (pipe == null) throw new Exception("could not place the gas pipe: " + log.ToString().Trim());
            ScenarioContext.Add("the gas pipe", pipe);
            yield return Kit.Frames(5);
            StationStorage().AddGasChunk(SimHashes.Oxygen, kg, 293f, byte.MaxValue, 0, false);
            yield return Kit.Frames(3);
        }

        /// <summary>Its oxygen went down and the breath is back.</summary>
        [Then("the Duplicant catches its breath at the Breathing Station within {int} seconds")]
        public static IEnumerator BreathesAtStation(int seconds)
        {
            Storage storage = StationStorage();
            float before = storage.MassStored(), low = Breath().value;
            yield return Wait.GameTime(seconds, () => storage.MassStored() < before - 0.5f, () => "the Breathing Station still holds " + storage.MassStored().ToString("0.0")
                + " kg of Oxygen; the Duplicant has " + Breath().value.ToString("0") + " of " + Breath().GetMax().ToString("0") + " breath, in " + Grid.Element[Grid.PosToCell(Dupe())].id);
            Expect.That(Breath().value > low + 20f, "the Duplicant has " + Breath().value.ToString("0") + " breath after the station, " + low.ToString("0") + " before");
        }

        [Then("the Breathing Station has more than {float} kg of Oxygen left")]
        public static void StationHolds(float kg)
        {
            float now = StationStorage().MassStored();
            Expect.That(now > kg, "the Breathing Station holds " + now.ToString("0.0") + " kg of Oxygen");
        }

        /// <summary>A click on the checkbox of its side screen.</summary>
        [When("the player unticks {string} on the Breathing Station")]
        public static IEnumerator UntickOnStation(string label)
        {
            GameObject go = ScenarioContext.Get(StationName);
            ScenarioContext.OnCleanup(Kit.Deselect);
            Kit.Select(go);
            yield return Kit.Frames(10);
            SingleCheckboxSideScreen screen = Kit.SideScreen<SingleCheckboxSideScreen>();
            Expect.That(screen != null && Names.Plain(screen.label.text) == label, "the Breathing Station's side screen has no \"" + label + "\" checkbox");
            Expect.That(screen.toggle.isOn, label + " is already unticked");
            screen.toggle.Click();
            yield return Kit.Frames(3);
            Expect.That(!screen.toggle.isOn, label + " is still ticked after a click");
        }

        [Then("the Breathing Station has {string} unticked")]
        public static IEnumerator StationUnticked(string label)
        {
            ScenarioContext.OnCleanup(Kit.Deselect);
            Kit.Select(ScenarioContext.Get(StationName));
            yield return Kit.Frames(10);
            SingleCheckboxSideScreen screen = Kit.SideScreen<SingleCheckboxSideScreen>();
            Expect.That(screen != null && Names.Plain(screen.label.text) == label, "the Breathing Station's side screen has no \"" + label + "\" checkbox");
            Expect.That(!screen.toggle.isOn, label + " is ticked again");
        }
    }
}
