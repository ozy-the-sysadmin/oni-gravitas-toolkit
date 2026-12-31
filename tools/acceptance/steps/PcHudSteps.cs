// Steps for PcHud.feature: the windows, the selection card, the pop-ups and the research notice of the PC interface.
// They click what is drawn, found by the name the player reads, and check the colony or what the interface shows.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GravitasToolkit.Core;
using GravitasToolkit.Features.PcHud;
using OniTests.Acceptance;
using UnityEngine;
using UnityEngine.EventSystems;

namespace OniTests
{
    public static class PcHudSteps
    {
        // ---------------------------------------------------------------- finding and clicking

        private static RectTransform Root() => PcHudLayer.Shown && PcHudLayer.Root != null ? PcHudLayer.Root : throw new StepFailed("the PC interface is not up");

        /// <summary>The interface is drawn a moment after its option is turned on.</summary>
        private static IEnumerator Up() => Wait.Until(() => PcHudLayer.Shown, 10f, "the PC interface");

        private static IEnumerable<Transform> All(Transform under) => under.GetComponentsInChildren<Transform>(false);

        /// <summary>What a child of this name reads.</summary>
        private static string TextOf(Transform of, string child = "Name")
        {
            Transform label = of != null ? of.Find(child) : null;
            return label != null && label.TryGetComponent(out LocText text) ? Names.Plain(text.text) : null;
        }

        private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        private static void Click(Transform what, string name)
        {
            PcButton button = what != null ? what.GetComponent<PcButton>() : null;
            Expect.That(button != null, "no " + name + " to click");
            OniProbe.VirtualInput.WithFocus(() =>
            {
                button.OnPointerClick(new PointerEventData(UnityEngine.EventSystems.EventSystem.current) { button = PointerEventData.InputButton.Left });
                return true;
            });
        }

        private static string ReadOf(Transform root) => string.Join(" | ", Kit.Texts(root.gameObject).Where(t => t.Length > 0).Take(40).ToArray());

        // ---------------------------------------------------------------- the windows

        private static readonly Dictionary<string, global::Action> Screens = new Dictionary<string, global::Action>
        {
            { "Vitals", global::Action.ManageVitals }, { "Consumables", global::Action.ManageConsumables }, { "Priorities", global::Action.ManagePriorities },
            { "Skills", global::Action.ManageSkills }, { "Schedule", global::Action.ManageSchedule }, { "Research", global::Action.ManageResearch },
            { "Reports", global::Action.ManageReport }, { "Database", global::Action.ManageDatabase },
        };

        private static Transform Window()
        {
            Transform part = Root().Find("PartWindows");
            return part != null ? part.Find("Window") : null;
        }

        private static string WindowTitle()
        {
            Transform window = Window();
            return window == null ? null : TextOf(window, "Title") ?? TextOf(window.Find("Head"), "Title");
        }

        private static void ClickScreen(string screen)
        {
            int at = screen == "Menu" ? ManagementMenu.Instance.toggleInfo.Count : ManagementMenu.Instance.toggleInfo.ToList().FindIndex(info => info.hotKey == Screens[screen]);
            Transform button = Root().Find("PartScreensBar/Screens/Screen" + at);
            Click(button, screen + " button on the PC interface");
        }

        private static IEnumerator Open(string screen)
        {
            ScenarioContext.OnCleanup(() => { if (ManagementMenu.Instance != null) ManagementMenu.Instance.CloseAll(); });
            yield return Up();
            if (WindowTitle() != screen) ClickScreen(screen);
            yield return Wait.Until(() => WindowTitle() == screen, 10f, "the PC interface's " + screen + " window");
            yield return Kit.Frames(5);
        }

        [When("the player clicks the PC interface's {word} button")]
        public static IEnumerator ClicksScreen(string screen)
        {
            ScenarioContext.OnCleanup(() =>
            {
                if (ManagementMenu.Instance != null) ManagementMenu.Instance.CloseAll();
                if (PauseScreen.Instance != null && PauseScreen.Instance.gameObject.activeSelf) PauseScreen.Instance.Show(false);
            });
            yield return Up();
            ClickScreen(screen);
            yield return Kit.Frames(5);
        }

        [Then("the PC interface's {word} window is open")]
        public static IEnumerator WindowOpen(string screen)
        {
            yield return Wait.Until(() => WindowTitle() == screen, 10f, "the PC interface's " + screen + " window");
            yield return Kit.Frames(10);
            Expect.Equal(screen, WindowTitle(), "the window open after a moment");
            Expect.That(Kit.Texts(Window().gameObject).Count > 2, "the " + screen + " window is empty");
            ManagementMenu.ScreenData active = ManagementMenu.Instance.activeScreen;
            Expect.That(active != null && PcWindows.Replaces(active.screen), "the game's own " + screen + " screen shows too");
        }

        [Then("no window of the PC interface is open")]
        public static IEnumerator NoWindow()
        {
            yield return Wait.Until(() => Window() == null && ManagementMenu.Instance.activeScreen == null, 5f, "the window to close");
        }

        // ---------------------------------------------------------------- moving a window

        private const string LeftAt = "where the player left the window";

        [Given("the PC interface's Priorities window was never moved")]
        public static void NeverMoved()
        {
            ScenarioContext.SetupOnly("forgetting a window's place");
            const string key = nameof(PcPrioritiesWindow);
            Dictionary<string, float[]> places = Options.Instance.WindowPlaces;
            places.TryGetValue(key, out float[] before);
            ScenarioContext.OnCleanup(() =>
            {
                if (before != null) Options.Instance.WindowPlaces[key] = before;
                else Options.Instance.WindowPlaces.Remove(key);
                PeterHan.PLib.Options.POptions.WriteSettings(Options.Instance);
            });
            places.Remove(key);
        }

        /// <summary>200 pixels to the left and 40 down, with the mouse on the title.</summary>
        [When("the player drags the Priorities window by its title and opens it again")]
        public static IEnumerator DragsWindow()
        {
            yield return Open("Priorities");
            WindowMove move = Window().GetComponentInChildren<WindowMove>();
            Expect.That(move != null, "the Priorities window has no title to move it by");
            Vector2 opened = Window().position;
            var corners = new Vector3[4];
            ((RectTransform)move.transform).GetWorldCorners(corners);
            Vector2 from = (corners[0] + corners[2]) / 2f;
            var e = new PointerEventData(UnityEngine.EventSystems.EventSystem.current) { button = PointerEventData.InputButton.Left, pressPosition = from, position = from };
            move.OnInitializePotentialDrag(e);
            move.OnBeginDrag(e);
            e.position = from + new Vector2(-200f, -40f);
            move.OnDrag(e);
            move.OnEndDrag(e);
            yield return Kit.Frames(5);
            Vector2 left = Window().position;
            Expect.That((left - opened).magnitude > 100f, "the window did not follow the mouse (moved by " + (left - opened) + ")");
            ScenarioContext.Values[LeftAt] = left;
            ManagementMenu.Instance.CloseAll();
            yield return Wait.Until(() => Window() == null, 5f, "the window to close");
            yield return Open("Priorities");
        }

        [Then("the Priorities window is where the player left it")]
        public static void WhereLeft()
        {
            Vector2 left = (Vector2)ScenarioContext.Values[LeftAt], now = Window().position;
            Expect.That((now - left).magnitude < 2f, "the window opened at " + now + ", left at " + left);
        }

        // ---------------------------------------------------------------- Priorities

        private static ChoreGroup Errand(string name) => PcPriorityLevels.Errands.FirstOrDefault(e => Same(Names.Plain(e.Name), name)) ?? throw new StepFailed("no errand type called " + name);

        private static int LevelNamed(string name)
        {
            for (int i = 0; i <= PcPriorityLevels.Highest; i++)
                if (Same(Names.Plain(JobsTableScreen.priorityInfo[i].name), name)) return i;
            throw new StepFailed("no priority called " + name + " (" + string.Join(", ", Enumerable.Range(0, PcPriorityLevels.Highest + 1).Select(i => Names.Plain(JobsTableScreen.priorityInfo[i].name)).ToArray()) + ")");
        }

        /// <summary>The window opens on the asteroid on screen: its level box, then the level in the list that opens.</summary>
        [When("the player sets {word} to {string} for the asteroid in the Priorities window")]
        public static IEnumerator SetsErrand(string errand, string level)
        {
            ScenarioContext.ReloadAfter("the asteroid's priorities were set");
            ChoreGroup group = Errand(errand);
            int wanted = LevelNamed(level);
            yield return Open("Priorities");
            Click(All(Window()).FirstOrDefault(t => t.name == "Errand " + group.Id)?.Find("Level"), errand + "'s level in the Priorities window");
            yield return Wait.Until(() => Window().Find("Popup") != null, 5f, "the list of priorities");
            Click(Window().Find("Popup/Level" + wanted), "\"" + level + "\" in the list of priorities");
            yield return Kit.Frames(5);
        }

        [Then("every Duplicant of the asteroid has {word} at {string}")]
        public static void EveryoneHas(string errand, string level)
        {
            ChoreGroup group = Errand(errand);
            int wanted = LevelNamed(level);
            List<MinionIdentity> able = Components.LiveMinionIdentities.Items.Where(m => m != null && m.GetMyWorldId() == ClusterManager.Instance.activeWorldId && PcPriorityLevels.Can(m, group)).ToList();
            Expect.That(able.Count > 0, "no Duplicant of the asteroid can do " + errand);
            List<string> others = able.Where(m => PcPriorityLevels.Level(m, group) != wanted).Select(m => m.GetProperName() + " " + PcPriorityLevels.Level(m, group)).ToList();
            Expect.That(others.Count == 0, "not at " + level + " (" + wanted + "): " + string.Join(", ", others.ToArray()));
        }

        /// <summary>As the Printing Pod delivers one.</summary>
        [When("a new Duplicant arrives on the asteroid")]
        public static IEnumerator Arrives()
        {
            Telepad pod = Components.Telepads.Items.First(t => t != null && t.GetMyWorldId() == ClusterManager.Instance.activeWorldId);
            var stats = new MinionStartingStats(GameTags.Minions.Models.Standard, is_starter_minion: false);
            GameObject go = stats.Deliver(Grid.CellToPosCBC(Grid.PosToCell(pod), Grid.SceneLayer.Move));
            yield return Kit.Frames(10);
            ScenarioContext.Note("arrived: " + go.GetProperName());
        }

        // ---------------------------------------------------------------- Consumables

        [When("the player switches {item} off for everyone in the Consumables window")]
        public static IEnumerator SwitchesOff(Tag item)
        {
            ScenarioContext.ReloadAfter("the colony's food rules were set");
            yield return Open("Consumables");
            Transform chip = All(Window()).FirstOrDefault(t => t.name == item.Name);
            Expect.That(PcFood.May(default(PcFoodScope), item.Name), item.ProperNameStripLink() + " is off already");
            Click(chip, item.ProperNameStripLink() + " in the Consumables window");
            yield return Kit.Frames(5);
        }

        [Then("no Duplicant may eat {item}")]
        public static void NobodyMayEat(Tag item)
        {
            List<string> may = Components.LiveMinionIdentities.Items.Where(m => m != null && m.TryGetComponent(out ConsumableConsumer c) && c.IsPermitted(item.Name)).Select(m => m.GetProperName()).ToList();
            Expect.That(may.Count == 0, "still allowed to eat " + item.ProperNameStripLink() + ": " + string.Join(", ", may.ToArray()));
        }

        // ---------------------------------------------------------------- Schedule

        private static ScheduleGroup Shift(string name) => Db.Get().ScheduleGroups.resources.FirstOrDefault(g => Same(Names.Plain(g.Name), name)) ?? throw new StepFailed("no shift called " + name);

        /// <summary>The shift picked at the top, then a click on the hour of the schedule's first day.</summary>
        [When("the player paints hour {int} of the first schedule with {word} in the Schedule window")]
        public static IEnumerator Paints(int hour, string shift)
        {
            Schedule schedule = ScheduleManager.Instance.schedules[0];
            ScheduleGroup group = Shift(shift);
            ScheduleGroup before = Db.Get().ScheduleGroups.Get(schedule.GetBlock(hour).GroupId);
            Expect.That(before != group, "hour " + hour + " is " + shift + " already");
            ScenarioContext.OnCleanup(() => ScheduleManager.Instance.schedules[0].SetBlockGroup(hour, before));
            yield return Open("Schedule");
            Click(All(Window()).FirstOrDefault(t => t.name == "Schedule " + schedule.name), "the schedule " + schedule.name);
            yield return Kit.Frames(5);
            Click(All(Window()).FirstOrDefault(t => t.name == "Shift " + group.Id), "the shift " + shift);
            yield return Kit.Frames(5);
            PcHours bar = Window().GetComponentsInChildren<PcHours>().FirstOrDefault(b => b.Schedule == schedule && b.Day == 0);
            Expect.That(bar != null, "the Schedule window shows no day of " + schedule.name);
            var corners = new Vector3[4];
            ((RectTransform)bar.transform).GetWorldCorners(corners);
            Vector2 at = new Vector2(Mathf.Lerp(corners[0].x, corners[2].x, (hour + 0.5f) / 24f), (corners[0].y + corners[2].y) / 2f);
            var e = new PointerEventData(UnityEngine.EventSystems.EventSystem.current) { button = PointerEventData.InputButton.Left, position = at, pressPosition = at };
            bar.OnPointerDown(e);
            bar.OnPointerUp(e);
            yield return Kit.Frames(5);
        }

        [Then("hour {int} of the first schedule is {word}")]
        public static void HourIs(int hour, string shift) =>
            Expect.Equal(Shift(shift).Id, ScheduleManager.Instance.schedules[0].GetBlock(hour).GroupId, "the shift at hour " + hour);

        // ---------------------------------------------------------------- Research

        private static Tech TechNamed(string name) => Db.Get().Techs.resources.FirstOrDefault(t => Same(Names.Plain(t.Name), name)) ?? throw new StepFailed("no technology called " + name);

        [When("the player clicks {string} in the Research window")]
        public static IEnumerator ClicksTech(string name)
        {
            Tech tech = TechNamed(name);
            Expect.That(!tech.IsComplete() && Research.Instance.GetActiveResearch() == null, name + " is done already, or a research is under way");
            ScenarioContext.OnCleanup(() => Research.Instance.SetActiveResearch(null, true));
            yield return Open("Research");
            Click(All(Window()).FirstOrDefault(t => t.name == "Tech " + tech.Id), name + " in the Research window");
            yield return Kit.Frames(5);
        }

        [Then("the colony researches {string}")]
        public static void Researches(string name)
        {
            TechInstance now = Research.Instance.GetActiveResearch();
            Expect.That(now != null && now.tech == TechNamed(name), "the colony researches " + (now == null ? "nothing" : Names.Plain(now.tech.Name)));
        }

        [Given("the colony researches {string} and is about to finish it")]
        public static IEnumerator AboutToFinish(string name)
        {
            ScenarioContext.SetupOnly("starting a research");
            ScenarioContext.ReloadAfter("a research was finished");
            Tech tech = TechNamed(name);
            if (tech.IsComplete()) throw new Exception(name + " is done already");
            Research.Instance.SetActiveResearch(tech, true);
            foreach (KeyValuePair<string, float> cost in tech.costsByResearchTypeID)
                Research.Instance.AddResearchPoints(cost.Key, cost.Value - 1f);
            yield return Kit.Frames(5);
            Expect.That(!tech.IsComplete(), name + " is done too early");
        }

        /// <summary>The last points, as a research station adds them.</summary>
        [When("the research is finished")]
        public static IEnumerator Finished()
        {
            yield return Up();
            TechInstance now = Expect.NotNull(Research.Instance.GetActiveResearch(), "a research under way");
            foreach (string type in now.tech.costsByResearchTypeID.Keys.ToList()) Research.Instance.AddResearchPoints(type, 1.01f);
            yield return Kit.Frames(5);
            Expect.That(now.tech.IsComplete(), Names.Plain(now.tech.Name) + " is not done");
        }

        [Then("the PC interface shows a notice that {string} is done")]
        public static IEnumerator NoticeDone(string name)
        {
            yield return Up();
            Transform part = Root().Find("PartResearchNotice");
            yield return Wait.Until(() => part != null && Same(TextOf(part.Find("Research")), name), 10f, "a notice that " + name + " is done");
        }

        // ---------------------------------------------------------------- the selection card

        private static Transform Card() => PcSelection.Card != null && PcSelection.Card.gameObject.activeInHierarchy ? PcSelection.Card : throw new StepFailed("the PC interface shows no card");

        private static GameObject The(BuildingDef def) => ScenarioContext.Get("the " + Names.Plain(def.Name));

        [Given("the {building} takes nothing yet")]
        public static void TakesNothing(BuildingDef def)
        {
            ScenarioContext.SetupOnly("emptying a filter");
            The(def).GetComponent<TreeFilterable>().UpdateFilters(new HashSet<Tag>());
        }

        [When("the player selects the {building} with the PC interface")]
        public static IEnumerator SelectsWith(BuildingDef def)
        {
            yield return Up();
            GameObject go = The(def);
            ScenarioContext.OnCleanup(Kit.Deselect);
            Kit.Focus(go);
            Kit.Select(go);
            yield return Wait.Until(() => PcSelection.Card != null && PcSelection.Card.gameObject.activeInHierarchy, 5f, "the PC interface's card");
            yield return Kit.Frames(10);
        }

        [Then("the PC interface's card is about the {building}")]
        public static void CardAbout(BuildingDef def) => Expect.Equal(Names.Plain(def.Name), TextOf(Card()), "the card's title");

        [Then("the PC interface's card shows {element} inside")]
        public static IEnumerator CardShowsInside(Element element)
        {
            yield return Wait.Until(() => All(Card()).Any(t => t.name == "Inside " + element.tag.Name), 5f, Names.Plain(element.name) + " inside on the card, which reads: " + ReadOf(Card()));
        }

        /// <summary>The numbers at the foot of the card.</summary>
        [When("the player clicks priority {int} on the PC interface's card")]
        public static IEnumerator ClicksPriority(int level)
        {
            Transform cell = All(Card()).Where(t => t.GetComponent<PcButton>() != null).LastOrDefault(t => t.GetComponentsInChildren<LocText>(false).Any(l => Names.Plain(l.text) == level.ToString()));
            Click(cell, "priority " + level + " on the card");
            yield return Kit.Frames(5);
        }

        [Then("the {building} has priority {int}")]
        public static void HasPriority(BuildingDef def, int level) =>
            Expect.Equal(level, The(def).GetComponent<Prioritizable>().GetMasterPriority().priority_value, "the priority of the " + Names.Plain(def.Name));

        private static Transform Row(string name) => All(Card()).FirstOrDefault(t => t.name == "Row" && t.GetComponent<PcButton>() != null && (TextOf(t) ?? string.Empty).StartsWith(name, StringComparison.OrdinalIgnoreCase));

        [When("the player ticks {string} under {string} on the PC interface's card")]
        public static IEnumerator TicksOnCard(string item, string category)
        {
            if (Row(item) == null)
            {
                Transform fold = Row(category);
                Expect.That(fold != null, "no \"" + category + "\" on the card, which reads: " + ReadOf(Card()));
                Click(fold, category + " on the card");
                yield return Kit.Frames(5);
            }
            Click(Row(item), item + " under " + category + " on the card");
            yield return Kit.Frames(5);
        }

        private static ComplexRecipe RecipeOf(GameObject go, string name) => go.GetComponent<ComplexFabricator>().GetRecipes()
            .FirstOrDefault(r => r.results.Any(p => Same(p.material.ProperNameStripLink(), name))) ?? throw new StepFailed("no recipe for " + name);

        [When("the player adds one {string} to the orders on the PC interface's card")]
        public static IEnumerator AddsOrder(string name)
        {
            Transform line = All(Card()).FirstOrDefault(t => t.name.StartsWith("Line ") && Same(TextOf(t), name));
            Expect.That(line != null, "no " + name + " on the card, which reads: " + ReadOf(Card()));
            Click(line.Find("Stepper/More"), "the + of " + name + " on the card");
            yield return Kit.Frames(5);
        }

        [Then("the {building} has {int} {string} to make")]
        public static void HasToMake(BuildingDef def, int count, string name) =>
            Expect.Equal(count, The(def).GetComponent<ComplexFabricator>().GetRecipeQueueCount(RecipeOf(The(def), name)), name + " ordered");

        // ---------------------------------------------------------------- the pop-ups

        private static Transform Popup(Component screen)
        {
            Transform holder = screen == null || !screen.gameObject.activeInHierarchy ? null : All(screen.transform.root).FirstOrDefault(t => t.name == "GravitasToolkitPopup" && t.Find("Window") != null);
            return holder != null ? holder.Find("Window") : null;
        }

        private static List<Transform> Offers()
        {
            Transform window = Popup(ImmigrantScreen.instance);
            return window == null ? new List<Transform>() : window.Cast<Transform>().Where(t => t.name == "Offer").ToList();
        }

        [Then("the PC interface's printing window shows every card of the offer")]
        public static IEnumerator ShowsOffer()
        {
            int cards = ImmigrantScreen.instance.containers.Count;
            yield return Wait.Until(() => Offers().Count == cards, 5f, cards + " cards in the PC interface's printing window (it shows " + Offers().Count + ")");
        }

        private const string Printed = "the Duplicant picked";

        [When("the player picks a Duplicant in the PC interface's printing window and prints it")]
        public static IEnumerator PicksAndPrints()
        {
            CharacterContainer who = ImmigrantScreen.instance.containers.OfType<CharacterContainer>().FirstOrDefault();
            Expect.That(who != null, "the offer has no Duplicant");
            string name = Names.Plain(who.stats.Name);
            var before = new HashSet<MinionIdentity>(Components.LiveMinionIdentities.Items);
            ScenarioContext.Values[Printed] = name;
            Click(Offers().FirstOrDefault(o => Kit.Texts(o.gameObject).Any(t => Same(Names.Plain(t), name))), name + "'s card in the printing window");
            yield return Kit.Frames(5);
            Expect.That(ImmigrantScreen.instance.IsSelected(who.stats), name + " is not picked after a click on the card");
            Transform print = Popup(ImmigrantScreen.instance).Cast<Transform>().LastOrDefault(t => t.name.StartsWith("Button ") && t.name.Contains(name));
            Click(print, "button to print " + name);
            yield return Wait.GameTime(10f, () => Components.LiveMinionIdentities.Items.Any(m => m != null && !before.Contains(m)), () => "nobody came out of the Printing Pod");
            ScenarioContext.Add("the printed Duplicant", Components.LiveMinionIdentities.Items.First(m => m != null && !before.Contains(m)).gameObject);
        }

        [Then("that Duplicant has joined the colony")]
        public static void HasJoined() =>
            Expect.Equal((string)ScenarioContext.Values[Printed], Names.Plain(ScenarioContext.Get("the printed Duplicant").GetProperName()), "who came out of the Printing Pod");

        [Then("the PC interface's pause menu is open")]
        public static IEnumerator PauseOpen()
        {
            yield return Wait.Until(() => Popup(PauseScreen.Instance) != null, 5f, "the PC interface's pause menu");
        }

        [When("the player clicks Resume in the PC interface's pause menu")]
        public static IEnumerator Resumes()
        {
            Click(Popup(PauseScreen.Instance).Cast<Transform>().FirstOrDefault(t => t.name.StartsWith("Row ") && Same(TextOf(t, "Text"), "Resume")), "Resume in the pause menu");
            yield return Kit.Frames(5);
        }
    }
}
