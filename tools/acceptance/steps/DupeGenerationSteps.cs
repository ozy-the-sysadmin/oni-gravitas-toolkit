// DupeGeneration ("Duplicant editing and Printing Pod"): the Customize window on the Printing Pod's Duplicant cards, the
// pod's numbers of choices, its rerolls and the care package chooser; and the colony start's Duplicant selection, reached
// from the main menu with New Game (New colony's window, then Start), which leaves the run's colony: the runner loads it
// again after those scenarios.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GravitasToolkit.Core;
using GravitasToolkit.Features.DupeGeneration;
using GravitasToolkit.Features.DupeGeneration.Ui;
using Klei.AI;
using Klei.CustomSettings;
using OniTests.Acceptance;
using UnityEngine;

namespace OniTests
{
    public static class DupeGenerationSteps
    {
        private const string NewCrewEffect = "NewCrewArrival";

        private static T Value<T>(string key, string missing) =>
            ScenarioContext.Values.TryGetValue(key, out object v) ? (T)v : throw new Exception(missing);

        private static ImmigrantScreen Screen => Expect.NotNull(ImmigrantScreen.instance, "the Printing Pod screen");

        /// <summary>The colony start's Duplicant selection while it is up (a new colony being made), else the Printing Pod's screen.</summary>
        private static CharacterSelectionController Selection => ColonyStartScreen() ?? (CharacterSelectionController)Screen;

        private static MinionSelectScreen ColonyStartScreen()
        {
            MinionSelectScreen s = UnityEngine.Object.FindObjectOfType<MinionSelectScreen>();
            return s != null && s.isActiveAndEnabled ? s : null;
        }

        private static List<CharacterContainer> DuplicantCards() =>
            (Selection.containers ?? new List<ITelepadDeliverableContainer>()).OfType<CharacterContainer>().Where(c => c != null).ToList();

        private static List<CarePackageContainer> PackageCards() =>
            (Selection.containers ?? new List<ITelepadDeliverableContainer>()).OfType<CarePackageContainer>().Where(c => c != null).ToList();

        private static string CardName(CharacterContainer card) => card.stats == null ? "(no Duplicant yet)" : Names.Plain(card.stats.Name);

        private static bool HasGear(CharacterContainer card) =>
            card.TryGetComponent(out DupeCardDecor decor) && decor.Gear != null && decor.Gear.gameObject.activeSelf;

        private static DupeEditor Editor() => Expect.NotNull(DupeEditor.Current, "an open Customize window");

        private static DupeCatalog Catalog => Editor().Session.Catalog;

        private static string AttributeName(int a) => Names.Plain(Catalog.Attributes[a].Name);

        private static int CardLevel(CharacterContainer card, int a) =>
            card.stats.StartingLevels.TryGetValue(DupeCatalog.Current.Attributes[a].Id, out int v) ? v : 0;

        /// <summary>What makes the card's Duplicant: name, traits, reactions, interests and starting levels.</summary>
        private static string Describe(MinionStartingStats s) =>
            Names.Plain(s.Name) + "; traits " + string.Join(",", s.Traits.Select(t => t.Id).ToArray())
            + "; stress " + s.stressTrait?.Id + "; joy " + s.joyTrait?.Id
            + "; interests " + string.Join(",", s.skillAptitudes.Where(p => p.Value > 0f).Select(p => p.Key.Id).OrderBy(i => i, StringComparer.Ordinal).ToArray())
            + "; levels " + string.Join(",", s.StartingLevels.Where(p => p.Value != 0).OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + p.Value).ToArray());

        /// <summary>As the options screen sets them; put back after the scenario.</summary>
        private static void SetOption(Action<Options> set, Action<Options> restore)
        {
            set(Options.Instance);
            FeatureRegistry.ApplyOptions();
            ScenarioContext.OnCleanup(() =>
            {
                restore(Options.Instance);
                FeatureRegistry.ApplyOptions();
            });
        }

        // ---------------------------------------------------------------- options

        [Given("Duplicant editing is set to {string}")]
        public static void EditingSetTo(string mode)
        {
            ScenarioContext.SetupOnly("setting an option");
            string want = mode.Trim();
            DupeEditingMode value;
            if (want.Equals("Never", StringComparison.OrdinalIgnoreCase)) value = DupeEditingMode.Never;
            else if (want.Equals("At colony start only", StringComparison.OrdinalIgnoreCase)) value = DupeEditingMode.ColonyStart;
            else if (want.Equals("At colony start and the Printing Pod", StringComparison.OrdinalIgnoreCase)) value = DupeEditingMode.ColonyStartAndPod;
            else throw new Exception("no Duplicant editing setting \"" + mode + "\": Never, At colony start only, At colony start and the Printing Pod");
            DupeEditingMode before = Options.Instance.DupeGeneration;
            SetOption(o => o.DupeGeneration = value, o => o.DupeGeneration = before);
        }

        [Given("the Printing Pod is set to offer {int} Duplicants and {int} care package(s)")]
        public static void PodChoicesSetTo(int duplicants, int packages)
        {
            ScenarioContext.SetupOnly("setting an option");
            string packagesSetting = CustomGameSettings.Instance.GetCurrentQualitySetting(CustomGameSettingConfigs.CarePackages).id;
            if (packages > 0 && packagesSetting != "Enabled")
                throw new Exception("the colony's settings turn care packages off (" + packagesSetting + "): the pod offers none");
            int d = Options.Instance.DupeGenerationPodDuplicants, p = Options.Instance.DupeGenerationPodCarePackages;
            SetOption(o => { o.DupeGenerationPodDuplicants = duplicants; o.DupeGenerationPodCarePackages = packages; },
                o => { o.DupeGenerationPodDuplicants = d; o.DupeGenerationPodCarePackages = p; });
        }

        [Given("starting Duplicants are worth {int} points with at most {int} traits")]
        public static void StartPointsAndTraits(int points, int traits)
        {
            ScenarioContext.SetupOnly("setting an option");
            int p = Options.Instance.DupeGenerationStartPoints, t = Options.Instance.DupeGenerationStartTraits;
            SetOption(o => { o.DupeGenerationStartPoints = points; o.DupeGenerationStartTraits = traits; },
                o => { o.DupeGenerationStartPoints = p; o.DupeGenerationStartTraits = t; });
        }

        // ---------------------------------------------------------------- the Printing Pod's offer

        /// <summary>
        /// Printables waiting, and no offer drawn yet (an offer stays on its cards until printed or rejected, so an earlier
        /// opening's would be shown again). Put back after: the pod's timer, the screen closed and the offer cleared, the
        /// windows of this feature closed, and the welcome effect a print gives every Duplicant removed.
        /// </summary>
        [Given("the Printing Pod has a new offer waiting")]
        public static IEnumerator NewOfferWaiting()
        {
            ScenarioContext.SetupOnly("readying the Printing Pod");
            Immigration im = Immigration.Instance;
            Expect.That(Components.Telepads.Count > 0, "the colony has no Printing Pod");
            float time = im.timeBeforeSpawn;
            int idx = im.spawnIdx;
            bool available = im.bImmigrantAvailable;
            var welcomed = new HashSet<string>(Components.LiveMinionIdentities.Items.Where(m => m != null && m.GetComponent<Effects>().HasEffect(NewCrewEffect)).Select(m => m.GetProperName()));
            ScenarioContext.OnCleanup(() =>
            {
                DupeEditor.Current?.Close();
                DupeCarePackageWindow.Current?.Close();
                ClearOffer();
                Immigration.Instance.timeBeforeSpawn = time;
                Immigration.Instance.spawnIdx = idx;
                Immigration.Instance.bImmigrantAvailable = available;
                foreach (MinionIdentity m in Components.LiveMinionIdentities.Items.Where(m => m != null && !welcomed.Contains(m.GetProperName())))
                {
                    Effects effects = m.GetComponent<Effects>();
                    if (effects.HasEffect(NewCrewEffect)) effects.Remove(NewCrewEffect);
                }
            });
            ClearOffer();
            im.timeBeforeSpawn = 0f;
            im.bImmigrantAvailable = true;
            ScenarioContext.Note("Printing Pod: " + time.ToString("0") + " s left of print " + idx + " before the scenario");
            yield return Kit.Frames(3);
        }

        /// <summary>As Reject All leaves the screen: hidden, without cards.</summary>
        private static void ClearOffer()
        {
            ImmigrantScreen screen = ImmigrantScreen.instance;
            if (screen == null) return;
            if (screen.rejectConfirmationScreen != null) screen.rejectConfirmationScreen.SetActive(false);
            // Shown with Show(), never Activate(): IsActive() stays false while the screen is up, holding the input and a pause.
            if (screen.gameObject.activeSelf) screen.Show(false);
            if (screen.containers == null) return;
            foreach (ITelepadDeliverableContainer c in screen.containers)
            {
                GameObject go = c?.GetGameObject();
                if (go != null) UnityEngine.Object.Destroy(go);
            }
            screen.containers.Clear();
        }

        /// <summary>The pod's side screen button: the Printables screen, once every card has drawn its offer.</summary>
        [When("the player opens the Printing Pod's offer")]
        public static IEnumerator OpensOffer()
        {
            Telepad pod = Components.Telepads.Items.FirstOrDefault(t => t != null && t.GetMyWorldId() == ClusterManager.Instance.activeWorldId)
                ?? Components.Telepads.Items.First(t => t != null);
            ImmigrantScreen.InitializeImmigrantScreen(pod);
            yield return Wait.Until(() => Screen.containers != null && Screen.containers.Count > 0
                && DuplicantCards().All(c => c.stats != null) && PackageCards().All(c => c.info != null), 10f, "the Printing Pod's cards to be drawn");
            yield return Kit.Frames(5);
            ScenarioContext.Note("the offer: " + string.Join(", ", DuplicantCards().Select(CardName).ToArray()) + "; "
                + PackageCards().Count + " care package(s)");
        }

        [Then("the offer has {int} Duplicant cards and {int} care package card(s)")]
        public static void OfferHas(int duplicants, int packages)
        {
            int d = DuplicantCards().Count, p = PackageCards().Count;
            Expect.That(d == duplicants && p == packages, "the offer has " + d + " Duplicant card(s) and " + p + " care package card(s)");
        }

        [Then("every Duplicant card of the offer has a Customize button")]
        public static IEnumerator EveryCardHasCustomize()
        {
            List<CharacterContainer> cards = DuplicantCards();
            Expect.That(cards.Count > 0, "the offer has no Duplicant card");
            yield return Wait.Until(() => cards.All(HasGear), 5f, "a Customize button on every card; none on "
                + string.Join(", ", cards.Where(c => !HasGear(c)).Select(CardName).ToArray()));
        }

        [Then("no Duplicant card of the offer has a Customize button")]
        public static IEnumerator NoCardHasCustomize()
        {
            List<CharacterContainer> cards = DuplicantCards();
            Expect.That(cards.Count > 0, "the offer has no Duplicant card");
            yield return Kit.Frames(10);
            List<CharacterContainer> with = cards.Where(HasGear).ToList();
            Expect.That(with.Count == 0, "a Customize button shows on " + string.Join(", ", with.Select(CardName).ToArray()));
        }

        // ---------------------------------------------------------------- the colony start

        /// <summary>New Game, Start in the New colony window, and world generation: the colony start's Duplicant selection.</summary>
        [When("the player starts a new colony from the main menu")]
        public static IEnumerator StartsNewColony()
        {
            yield return NewColonySteps.OpenWindowBody();
            yield return NewColonySteps.StartToDuplicantSelection();
            MinionSelectScreen select = Expect.NotNull(ColonyStartScreen(), "the colony start's Duplicant selection");
            yield return Wait.Until(() => DuplicantCards().Count > 0 && DuplicantCards().All(c => c.stats != null), 20f, "the colony start's Duplicant cards to be drawn");
            yield return Kit.Frames(5);
            ScenarioContext.Note("the colony start offers " + string.Join(", ", DuplicantCards().Select(CardName).ToArray()) + (select.IsStarterMinion ? "" : " (not marked as the colony start)"));
        }

        [Then("every Duplicant card of the colony start has a Customize button")]
        public static IEnumerator EveryStartCardHasCustomize()
        {
            Expect.NotNull(ColonyStartScreen(), "the colony start's Duplicant selection");
            return EveryCardHasCustomize();
        }

        [Then("no Duplicant card of the colony start has a Customize button")]
        public static IEnumerator NoStartCardHasCustomize()
        {
            Expect.NotNull(ColonyStartScreen(), "the colony start's Duplicant selection");
            return NoCardHasCustomize();
        }

        /// <summary>A Duplicant's locked traits (its personality's own) count, and can be more than the setting.</summary>
        [Then("every Duplicant card of the colony start has at most {int} traits")]
        public static void StartCardsHaveAtMostTraits(int most)
        {
            Expect.NotNull(ColonyStartScreen(), "the colony start's Duplicant selection");
            List<CharacterContainer> cards = StandardCards();
            Expect.That(cards.Count > 0, "the colony start shows no Duplicant that is not a Bionic");
            foreach (CharacterContainer card in cards)
            {
                DupeState s = DupeGame.Read(card.stats, DupeCatalog.Current, false);
                string traits = CardName(card) + ": " + string.Join(", ", s.Traits.Select(t => t.Name).ToArray());
                Expect.That(s.Traits.Count <= Math.Max(most, s.Locked.Count), traits);
                ScenarioContext.Note(traits);
            }
        }

        [When("the player embarks with the Duplicants")]
        public static IEnumerator Embarks() => NewColonySteps.Embark();

        // ---------------------------------------------------------------- the Customize window

        private static IEnumerator OpenCustomize(CharacterContainer card)
        {
            Expect.That(HasGear(card), CardName(card) + "'s card has no Customize button");
            ScenarioContext.Values["dg.card"] = card;
            ScenarioContext.Values["dg.rolled"] = Describe(card.stats);
            card.GetComponent<DupeCardDecor>().Gear.SignalClick(KKeyCode.Mouse0);
            yield return Kit.Frames(3);
            DupeEditor editor = Expect.NotNull(DupeEditor.Current, "the Customize window after a click on " + CardName(card) + "'s Customize button");
            Expect.That(editor.Session.Card == card, "the Customize window opened on another card than " + CardName(card));
            ScenarioContext.Note("customizing " + CardName(card));
        }

        private static List<CharacterContainer> StandardCards() =>
            DuplicantCards().Where(c => c.stats != null && c.stats.personality.model != GameTags.Minions.Models.Bionic).ToList();

        /// <summary>The first card of a Duplicant (a Bionic's points do not apply).</summary>
        [When("the player customizes a Duplicant card")]
        public static IEnumerator CustomizesCard()
        {
            CharacterContainer card = StandardCards().FirstOrDefault();
            Expect.That(card != null, "the offer has no Duplicant card that is not a Bionic: " + string.Join(", ", DuplicantCards().Select(CardName).ToArray()));
            yield return OpenCustomize(card);
        }

        /// <summary>
        /// A point the editor lets the player move: from an attribute above its interests' base (its − is offered) to
        /// another attribute of an interest below the cap. The editor offers − and + only on the attributes the
        /// Duplicant's interests raise (DupeRules.StepUp / StepDown: NotOffered elsewhere), so a Duplicant with one
        /// interest attribute has nowhere to move a point.
        /// </summary>
        private static bool FindTrade(DupeSession s, out int from, out int to)
        {
            from = to = -1;
            for (int a = 0; a < s.Catalog.Attributes.Count && from < 0; a++)
                if (s.PreviewStep(a, -1).Allowed) from = a;
            for (int a = 0; a < s.Catalog.Attributes.Count && to < 0 && from >= 0; a++)
                if (a != from && DupeRules.HasAttribute(s.State, a) && s.Level(a) < s.Cap) to = a;
            return from >= 0 && to >= 0;
        }

        private static bool CanTrade(CharacterContainer card)
        {
            DupeSession s = DupeCustomiser.Open(card);
            return s != null && FindTrade(s, out _, out _);
        }

        /// <summary>
        /// Offers are random and most Duplicants with a point above base have a single interest attribute (the roll's
        /// extra points all land on it): draws offers, as Reject All and the next Printables would, until one has a
        /// Duplicant whose point can move to another interest. The screen is closed again, its offer kept.
        /// </summary>
        [Given("the Printing Pod's offer has a Duplicant with a point to move between two interests")]
        public static IEnumerator OfferHasTradeableDuplicant()
        {
            ScenarioContext.SetupOnly("drawing a Printing Pod offer");
            Telepad pod = Components.Telepads.Items.FirstOrDefault(t => t != null && t.GetMyWorldId() == ClusterManager.Instance.activeWorldId)
                ?? Components.Telepads.Items.First(t => t != null);
            var seen = new List<string>();
            for (int tries = 0; tries < 25; tries++)
            {
                ClearOffer();
                yield return Kit.Frames(2);
                ImmigrantScreen.InitializeImmigrantScreen(pod);
                yield return Wait.Until(() => Screen.containers != null && Screen.containers.Count > 0
                    && DuplicantCards().All(c => c.stats != null) && PackageCards().All(c => c.info != null), 10f, "the Printing Pod's cards to be drawn");
                yield return Kit.Frames(2);
                if (StandardCards().Any(CanTrade))
                {
                    Screen.Show(false);
                    yield return Kit.Frames(2);
                    yield break;
                }
                seen.AddRange(DuplicantCards().Select(CardName));
            }
            throw new Exception("no Duplicant of 25 offers has a point to move between two interests: " + string.Join(", ", seen.ToArray()));
        }

        /// <summary>The first Duplicant whose point the editor lets the player move to another interest.</summary>
        [When("the player customizes a Duplicant card with a point to trade")]
        public static IEnumerator CustomizesCardWithPoint()
        {
            CharacterContainer card = StandardCards().FirstOrDefault(CanTrade);
            Expect.That(card != null, "no Duplicant card of the offer has a point to move between two interests: "
                + string.Join(" | ", DuplicantCards().Select(c => Describe(c.stats)).ToArray()));
            yield return OpenCustomize(card);
        }

        [Then("the Customize window shows {int} point(s) left")]
        public static void ShowsPointsLeft(int left)
        {
            DupeSession s = Editor().Session;
            Expect.That(s.Left == left, "the Customize window shows " + s.Left + " points left of " + s.Budget);
        }

        [Then("the Customize window refuses to raise an attribute")]
        public static void RefusesRaise()
        {
            DupeEditor editor = Editor();
            DupeSession s = editor.Session;
            var raised = new List<string>();
            for (int a = 0; a < s.Catalog.Attributes.Count; a++)
            {
                if (!DupeRules.HasAttribute(s.State, a)) continue;
                int before = s.Level(a);
                if (editor.Step(a, 1)) { raised.Add(AttributeName(a) + " " + before + " to " + s.Level(a)); editor.Undo(); }
            }
            Expect.That(raised.Count == 0, "with " + s.Left + " points left the + raised " + string.Join(", ", raised.ToArray()));
        }

        [When("the player moves a point from one attribute to another in the Customize window")]
        public static void MovesPoint()
        {
            DupeEditor editor = Editor();
            DupeSession s = editor.Session;
            Expect.That(FindTrade(s, out int from, out int to), s.Name + " has no point the editor lets move to another interest");
            int fromLevel = s.Level(from), toLevel = s.Level(to);
            Expect.That(editor.Step(from, -1), "the − of " + AttributeName(from) + " (" + fromLevel + ") did nothing");
            bool raised = editor.Step(to, 1);
            Expect.That(raised, "the + of " + AttributeName(to) + " (" + toLevel + ") did nothing with " + s.Left + " point(s) left: "
                + s.PreviewStep(to, 1).Reason.Code);
            ScenarioContext.Values["dg.from"] = from;
            ScenarioContext.Values["dg.to"] = to;
            ScenarioContext.Values["dg.from level"] = fromLevel - 1;
            ScenarioContext.Values["dg.to level"] = toLevel + 1;
            ScenarioContext.Note(AttributeName(from) + " " + fromLevel + " to " + (fromLevel - 1) + ", " + AttributeName(to) + " " + toLevel + " to " + (toLevel + 1));
        }

        [When("the player renames the Duplicant {word} in the Customize window")]
        public static void RenamesInWindow(string name)
        {
            Expect.That(Editor().Rename(name), "the Customize window refused the name " + name);
            ScenarioContext.Values["dg.name"] = name;
        }

        [When("the player presses OK in the Customize window")]
        public static IEnumerator PressesOk()
        {
            Editor().Ok();
            yield return Kit.Frames(5);
            Expect.That(DupeEditor.Current == null, "the Customize window is still open after OK");
        }

        private static CharacterContainer CustomizedCard() =>
            Value<CharacterContainer>("dg.card", "no card was customized: \"When the player customizes a Duplicant card\" first");

        [Then("the Duplicant card still shows the Duplicant the game rolled")]
        public static void CardIsTheRoll()
        {
            CharacterContainer card = CustomizedCard();
            string rolled = Value<string>("dg.rolled", "the roll was not noted");
            string now = Describe(card.stats);
            Expect.That(now == rolled, "the card changed: it was " + rolled + "; it is " + now);
            Expect.That(!DupeCustomiser.IsEdited(card.stats), CardName(card) + " counts as edited after an OK without a change");
        }

        [Then("the Duplicant card shows the traded levels on the points of its roll")]
        public static void CardShowsTrade()
        {
            CharacterContainer card = CustomizedCard();
            int from = Value<int>("dg.from", "no point was moved"), to = Value<int>("dg.to", "no point was moved");
            int wantFrom = Value<int>("dg.from level", "no point was moved"), wantTo = Value<int>("dg.to level", "no point was moved");
            int gotFrom = CardLevel(card, from), gotTo = CardLevel(card, to);
            Expect.That(gotFrom == wantFrom && gotTo == wantTo, CardName(card) + "'s card shows " + DupeCatalog.Current.Attributes[from].Id + " " + gotFrom
                + " and " + DupeCatalog.Current.Attributes[to].Id + " " + gotTo + "; want " + wantFrom + " and " + wantTo);
            bool changed = DupeCustomiser.PointsChanged(card.stats, out int budget, out int rolled);
            Expect.That(!changed, CardName(card) + " is worth " + budget + " points after the trade; its roll was worth " + rolled);
        }

        // ---------------------------------------------------------------- change points

        /// <summary>What the points total's field does with the number typed (it is offered only with change points).</summary>
        [When("the player types {int} as the Customize window's points")]
        public static void TypesPoints(int value)
        {
            DupeEditor editor = Editor();
            Expect.That(editor.Session.PointsAdjustable, "the Customize window's points total cannot be typed in (" + editor.Session.Budget + " points)");
            editor.TypePoints(value);
        }

        [Then("the Customize window's points are {int}")]
        public static void PointsAre(int value)
        {
            DupeSession s = Editor().Session;
            Expect.That(s.Budget == value, "the Customize window's points are " + s.Budget + " (the roll's " + s.RolledBudget + ")");
        }

        [When("the player types {int} as the level of one of the Duplicant's interests")]
        public static void TypesLevel(int value)
        {
            DupeEditor editor = Editor();
            DupeSession s = editor.Session;
            int a = Enumerable.Range(0, s.Catalog.Attributes.Count).FirstOrDefault(i => DupeRules.HasAttribute(s.State, i));
            Expect.That(DupeRules.HasAttribute(s.State, a), s.Name + " has no interest");
            ScenarioContext.Values["dg.attribute"] = a;
            ScenarioContext.Note(AttributeName(a) + " was " + s.Level(a) + ", " + s.Left + " point(s) left");
            editor.TypeLevel(a, value);
        }

        [Then("that attribute's level is {int} in the Customize window")]
        public static void LevelInWindow(int value)
        {
            DupeSession s = Editor().Session;
            int a = Value<int>("dg.attribute", "no level was typed");
            Expect.That(s.Level(a) == value, AttributeName(a) + " is " + s.Level(a) + " (cap " + s.Cap + ", " + s.Left + " point(s) left of " + s.Budget + ")");
        }

        [Then("the Duplicant card shows that attribute at {int}")]
        public static void CardShowsAttribute(int value)
        {
            CharacterContainer card = CustomizedCard();
            int a = Value<int>("dg.attribute", "no level was typed");
            int got = CardLevel(card, a);
            Expect.That(got == value, CardName(card) + "'s card shows " + DupeCatalog.Current.Attributes[a].Id + " " + got);
        }

        // ---------------------------------------------------------------- printing

        /// <summary>The card's select button (its click handler: a KToggle's own click needs the window focused), then Print.</summary>
        [When("the player picks that Duplicant and prints it")]
        public static IEnumerator PicksAndPrints()
        {
            CharacterContainer card = CustomizedCard();
            MinionStartingStats stats = card.stats;
            var levels = new Dictionary<string, int>(stats.StartingLevels);
            string name = Names.Plain(stats.Name);
            var before = new HashSet<MinionIdentity>(Components.LiveMinionIdentities.Items.Where(m => m != null));
            card.SelectDeliverable();
            yield return Kit.Frames(2);
            Expect.That(Screen.IsSelected(stats), CardName(card) + " is not selected after a click on its card");
            Expect.That(Screen.proceedButton.isInteractable, "the Print button stays disabled with " + CardName(card) + " selected");
            Screen.proceedButton.SignalClick(KKeyCode.Mouse0);
            MinionIdentity printed = null;
            yield return Wait.Until(() => (printed = Components.LiveMinionIdentities.Items.FirstOrDefault(m => m != null && !before.Contains(m))) != null,
                10f, "a new Duplicant out of the Printing Pod");
            ScenarioContext.Add("the printed Duplicant", printed.gameObject);
            ScenarioContext.Values["dg.printed levels"] = levels;
            ScenarioContext.Values["dg.printed name"] = name;
            ScenarioContext.Note("printed " + printed.GetProperName());
        }

        private static void CheckPrinted(string name)
        {
            var levels = Value<Dictionary<string, int>>("dg.printed levels", "nothing was printed");
            MinionIdentity m = Expect.NotNull(ScenarioContext.Get("the printed Duplicant").GetComponent<MinionIdentity>(), "the printed Duplicant");
            string got = Names.Plain(m.GetProperName());
            Expect.That(string.Equals(got, name, StringComparison.OrdinalIgnoreCase), "the printed Duplicant is called " + got);
            AttributeLevels attributes = m.GetComponent<AttributeLevels>();
            var wrong = new List<string>();
            foreach (KeyValuePair<string, int> kv in levels)
            {
                AttributeLevel level = attributes.GetAttributeLevel(kv.Key);
                int have = level == null ? 0 : level.GetLevel();
                if (have != kv.Value) wrong.Add(kv.Key + " " + have + " (card " + kv.Value + ")");
            }
            Expect.That(wrong.Count == 0, got + "'s levels differ from the card: " + string.Join(", ", wrong.ToArray()));
        }

        [Then("the Printing Pod prints {word} as customized")]
        public static void PrintedAsCustomized(string name) => CheckPrinted(name);

        [Then("the printed Duplicant {word} is still as customized")]
        public static void StillAsCustomized(string name) => CheckPrinted(name);

        // ---------------------------------------------------------------- rerolls

        [When("the player rerolls a Duplicant card of the offer")]
        public static IEnumerator RerollsDuplicantCard()
        {
            CharacterContainer card = DuplicantCards().FirstOrDefault();
            Expect.That(card != null, "the offer has no Duplicant card");
            Expect.That(card.reshuffleButton != null && card.reshuffleButton.gameObject.activeInHierarchy, CardName(card) + "'s card has no reroll button");
            ScenarioContext.Values["dg.reroll card"] = card;
            ScenarioContext.Values["dg.reroll before"] = card.stats;
            ScenarioContext.Values["dg.reroll name"] = CardName(card);
            card.reshuffleButton.SignalClick(KKeyCode.Mouse0);
            yield return Kit.Frames(5);
        }

        [Then("that card shows a new Duplicant")]
        public static void CardShowsNewDuplicant()
        {
            CharacterContainer card = Value<CharacterContainer>("dg.reroll card", "no Duplicant card was rerolled");
            var before = Value<MinionStartingStats>("dg.reroll before", "no Duplicant card was rerolled");
            Expect.That(card != null && card.stats != null && card.stats != before, "the card still shows the roll it had, "
                + Value<string>("dg.reroll name", ""));
            Expect.That(!Screen.IsStarterMinion, "the Printing Pod screen counts as the colony start screen");
            ScenarioContext.Note(Value<string>("dg.reroll name", "") + " rerolled as " + CardName(card));
        }

        [When("the player rerolls a care package card of the offer")]
        public static IEnumerator RerollsPackageCard()
        {
            CarePackageContainer card = PackageCards().FirstOrDefault();
            Expect.That(card != null, "the offer has no care package card (the colony's settings may turn care packages off)");
            Expect.That(card.reshuffleButton != null && card.reshuffleButton.gameObject.activeInHierarchy, "the care package card (" + card.info.id + ") has no reroll button");
            ScenarioContext.Values["dg.package card"] = card;
            ScenarioContext.Values["dg.package before"] = card.carePackageInstanceData;
            ScenarioContext.Values["dg.package name"] = card.info.id;
            card.reshuffleButton.SignalClick(KKeyCode.Mouse0);
            yield return Kit.Frames(5);
        }

        [Then("that card shows a new care package")]
        public static void CardShowsNewPackage()
        {
            CarePackageContainer card = Value<CarePackageContainer>("dg.package card", "no care package card was rerolled");
            object before = Value<object>("dg.package before", "no care package card was rerolled");
            Expect.That(card != null && card.carePackageInstanceData != null && !ReferenceEquals(card.carePackageInstanceData, before),
                "the care package card still holds the package it had, " + Value<string>("dg.package name", ""));
            ScenarioContext.Note(Value<string>("dg.package name", "") + " rerolled as " + card.info.id);
        }

        // ---------------------------------------------------------------- choosing a care package

        /// <summary>The card's ▾ opens the chooser; the player picks the first package that is not the card's.</summary>
        [When("the player chooses another care package on a care package card")]
        public static IEnumerator ChoosesPackage()
        {
            CarePackageContainer card = PackageCards().FirstOrDefault();
            Expect.That(card != null, "the offer has no care package card (the colony's settings may turn care packages off)");
            yield return Kit.Frames(2);
            Expect.That(card.TryGetComponent(out DupeCarePackageDecor decor) && decor.Button != null && decor.Button.gameObject.activeSelf,
                "the care package card (" + card.info.id + ") has no chooser button");
            DupeClickArea area = Expect.NotNull(decor.Button.GetComponent<DupeClickArea>(), "the chooser button's click area");
            area.Press();
            yield return Kit.Frames(3);
            DupeCarePackageWindow window = Expect.NotNull(DupeCarePackageWindow.Current, "the care package chooser after a click on the card's button");
            DupePackageRow row = window.Rows.FirstOrDefault(r => r != null && r.Package != null && r.Package.Info != card.info);
            Expect.That(row != null, "the chooser lists no package other than the card's " + card.info.id + " (" + window.Rows.Count + " rows)");
            ScenarioContext.Values["dg.chosen card"] = card;
            ScenarioContext.Values["dg.chosen"] = row.Package.Info;
            ScenarioContext.Note("chose " + row.Package.Info.id + " x " + row.Package.Info.quantity + " in place of " + card.info.id);
            row.Press();
            yield return Kit.Frames(3);
        }

        [Then("that card holds the chosen care package")]
        public static void CardHoldsChosen()
        {
            CarePackageContainer card = Value<CarePackageContainer>("dg.chosen card", "no care package was chosen");
            CarePackageInfo chosen = Value<CarePackageInfo>("dg.chosen", "no care package was chosen");
            Expect.That(DupeCarePackageWindow.Current == null, "the chooser is still open");
            Expect.That(card.info == chosen && card.carePackageInstanceData != null && card.carePackageInstanceData.info == chosen,
                "the card holds " + card.info.id + " x " + card.info.quantity + "; chosen was " + chosen.id + " x " + chosen.quantity);
        }

        /// <summary>Every roll the cards show along the way, as "name (personality, model)".</summary>
        [When("the player rerolls every Duplicant card of the offer {int} times")]
        public static IEnumerator RerollsEveryCard(int times)
        {
            List<CharacterContainer> cards = DuplicantCards();
            Expect.That(cards.Count > 0, "the offer has no Duplicant card");
            var seen = new List<MinionStartingStats>(cards.Select(c => c.stats));
            for (int i = 0; i < times; i++)
            {
                foreach (CharacterContainer card in cards)
                {
                    Expect.That(card.reshuffleButton != null && card.reshuffleButton.gameObject.activeInHierarchy, CardName(card) + "'s card has no reroll button");
                    card.reshuffleButton.SignalClick(KKeyCode.Mouse0);
                    yield return Kit.Frames(3);
                    seen.Add(card.stats);
                }
            }
            ScenarioContext.Values["dg.rolls seen"] = seen;
        }

        [Then("none of the Duplicants the cards showed needs a content pack this colony lacks")]
        public static void NoRollNeedsMissingPack()
        {
            var seen = Value<List<MinionStartingStats>>("dg.rolls seen", "no card was rerolled");
            List<string> wrong = seen.Where(s => s != null && !Game.IsDlcActiveForCurrentSave(s.personality.requiredDlcId))
                .Select(s => Names.Plain(s.Name) + " (" + s.personality.Id + ", needs " + s.personality.requiredDlcId + ")").Distinct().ToList();
            Expect.That(wrong.Count == 0, "the cards showed Duplicants of a pack this colony lacks: " + string.Join(", ", wrong.ToArray()));
            ScenarioContext.Note(seen.Count + " roll(s) seen, " + seen.Where(s => s != null).Select(s => s.personality.Id).Distinct().Count() + " personalities");
        }
    }
}
