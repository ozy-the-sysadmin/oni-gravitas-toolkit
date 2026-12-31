// Steps for the settings players make and Duplicants follow (tools/acceptance/): SkillQueue, ResearchQueue,
// QueueForSinks, AutoSuitDelivery, FilterableCompost, GermSensorFilter, DispenserDropGuard, BottlerAutoDrop.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Database;
using GravitasToolkit.Core;
using GravitasToolkit.Features;
using Klei.AI;
using OniTests.Acceptance;
using UnityEngine;
using UnityEngine.EventSystems;

namespace OniTests
{
    public static class SettingsSpecsSteps
    {
        // ---------------------------------------------------------------- the lab

        private static bool InLab(int cell)
        {
            int x, y;
            Grid.CellToXY(cell, out x, out y);
            return x >= Lab.X0 && x < Lab.X0 + Lab.W && y >= Lab.Y0 && y < Lab.Y0 + Lab.H;
        }

        private static GameObject TheBuilding(BuildingDef def) => ScenarioContext.Get("the " + Names.Plain(def.Name));

        private static GameObject Named(string name) => ScenarioContext.Get(name);

        [Given("a finished {building} in the middle of the lab")]
        public static IEnumerator FinishedInTheMiddle(BuildingDef def)
        {
            ScenarioContext.SetupOnly("placing a finished building");
            var log = new System.Text.StringBuilder();
            GameObject go = TestLab.Build(def.PrefabID, Lab.Cell(Lab.W / 2, 1), log, "middle of the lab floor");
            if (go == null) throw new Exception("could not place " + Names.Plain(def.Name) + ": " + log.ToString().Trim());
            ScenarioContext.Add("the " + Names.Plain(def.Name), go);
            yield return Kit.Frames(5);
        }

        // ---------------------------------------------------------------- the user menu (buttons under a building's name)

        /// <summary>The buttons the user menu shows for the object, as UserMenu.AppendToScreen collects them.</summary>
        private static List<KIconButtonMenu.ButtonInfo> MenuButtons(GameObject go)
        {
            UserMenu menu = Game.Instance.userMenu;
            menu.buttons.Clear();
            menu.sliders.Clear();
            go.Trigger((int)GameHashes.RefreshUserMenu);
            List<KIconButtonMenu.ButtonInfo> list = menu.buttons.Select(kv => kv.Key).ToList();
            menu.buttons.Clear();
            menu.sliders.Clear();
            return list;
        }

        private static string Shown(List<KIconButtonMenu.ButtonInfo> buttons) =>
            buttons.Count == 0 ? "none" : string.Join(", ", buttons.Select(b => "\"" + Names.Plain(b.text) + "\"").ToArray());

        [When("the player presses {string} on the {building}")]
        public static IEnumerator PressMenuButton(string label, BuildingDef def)
        {
            GameObject go = TheBuilding(def);
            List<KIconButtonMenu.ButtonInfo> buttons = MenuButtons(go);
            KIconButtonMenu.ButtonInfo button = buttons.FirstOrDefault(b => string.Equals(Names.Plain(b.text), label, StringComparison.OrdinalIgnoreCase));
            Expect.That(button != null && button.onClick != null, "the " + Names.Plain(def.Name) + " has no \"" + label + "\" button; its buttons: " + Shown(buttons));
            Expect.That(button.isInteractable, "the \"" + label + "\" button of the " + Names.Plain(def.Name) + " cannot be pressed");
            button.onClick();
            yield return Kit.Frames(3);
        }

        [Then("the {building} offers {string}")]
        public static void Offers(BuildingDef def, string label)
        {
            List<KIconButtonMenu.ButtonInfo> buttons = MenuButtons(TheBuilding(def));
            Expect.That(buttons.Any(b => string.Equals(Names.Plain(b.text), label, StringComparison.OrdinalIgnoreCase)),
                "the " + Names.Plain(def.Name) + " has no \"" + label + "\" button; its buttons: " + Shown(buttons));
        }

        // ---------------------------------------------------------------- BottlerAutoDrop

        /// <summary>What the gas or liquid pipe does: the filler's storage takes the element up to its fill limit.</summary>
        [When("the {building} is filled with {element}")]
        public static IEnumerator FillerFilled(BuildingDef def, Element element)
        {
            Bottler bottler = Expect.NotNull(TheBuilding(def).GetComponent<Bottler>(), "a filler in the " + Names.Plain(def.Name));
            float kg = Mathf.Min(bottler.userMaxCapacity, bottler.storage.capacityKg);
            PrimaryElement stored = Expect.NotNull(bottler.storage.AddElement(element.id, kg, 293f, byte.MaxValue, 0), "the " + Names.Plain(element.name) + " in the " + Names.Plain(def.Name));
            GameObject canister = stored.gameObject;
            ScenarioContext.Add("the canister", canister);
            yield return Kit.Frames(3);
        }

        [Then("the {building} drops its full canister within {int} seconds")]
        public static IEnumerator DropsCanister(BuildingDef def, int seconds)
        {
            Bottler bottler = TheBuilding(def).GetComponent<Bottler>();
            GameObject canister = Named("the canister");
            Pickupable p = canister.GetComponent<Pickupable>();
            yield return Wait.GameTime(seconds, () => canister == null || p.storage == null,
                () => "the canister is still in the " + Names.Plain(def.Name) + " (" + bottler.storage.MassStored().ToString("0.#") + " kg stored, state " + bottler.smi.GetCurrentState().name + ")");
            Expect.That(bottler.storage.MassStored() < 0.01f, "the " + Names.Plain(def.Name) + " still holds " + bottler.storage.MassStored().ToString("0.#") + " kg");
        }

        // ---------------------------------------------------------------- DispenserDropGuard

        [Given("{float} kg of {element} lie where the Automatic Dispenser drops")]
        public static IEnumerator ItemsAtDropCell(float kg, Element element)
        {
            ScenarioContext.SetupOnly("placing items");
            ObjectDispenser dispenser = Expect.NotNull(Named("the Automatic Dispenser").GetComponent<ObjectDispenser>(), "an Automatic Dispenser");
            Rotatable rotatable = dispenser.GetComponent<Rotatable>();
            CellOffset offset = rotatable != null ? rotatable.GetRotatedCellOffset(dispenser.dropOffset) : dispenser.dropOffset;
            int cell = Grid.OffsetCell(Grid.PosToCell(dispenser), offset);
            GameObject go = element.substance.SpawnResource(Grid.CellToPosCCC(cell, Grid.SceneLayer.Ore), kg, 293f, byte.MaxValue, 0, prevent_merge: true);
            ScenarioContext.Add("the " + Names.Plain(element.name), go);
            yield return Kit.Frames(5);
        }

        [Given("the Storage Bin is set to store {element}")]
        public static void BinStores(Element element)
        {
            ScenarioContext.SetupOnly("setting a storage filter");
            TreeFilterable filter = Expect.NotNull(Named("the Storage Bin").GetComponent<TreeFilterable>(), "a filter on the Storage Bin");
            filter.AddTagToFilter(element.tag);
        }

        [Then("nobody stores the {element} for {int} seconds")]
        public static IEnumerator NobodyStores(Element element, int seconds)
        {
            Storage bin = Named("the Storage Bin").GetComponent<Storage>();
            Storage[] carried = Named("the Duplicant").GetComponents<Storage>();
            Tag tag = element.tag;
            Func<bool> taken = () => bin.Has(tag) || carried.Any(s => s != null && s.Has(tag));
            yield return Wait.GameTime(seconds, taken);
            Expect.That(!bin.Has(tag), "the Storage Bin took " + bin.GetMassAvailable(tag).ToString("0.#") + " kg of " + Names.Plain(element.name));
            Expect.That(!carried.Any(s => s != null && s.Has(tag)), "the Duplicant picked up the " + Names.Plain(element.name) + " to store it");
        }

        // ---------------------------------------------------------------- GermSensorFilter

        private static Disease Germ(string name)
        {
            Disease d = Db.Get().Diseases.resources.FirstOrDefault(x => string.Equals(Names.Plain(x.Name), name, StringComparison.OrdinalIgnoreCase)
                || string.Equals(x.Id, name, StringComparison.OrdinalIgnoreCase));
            if (d == null) throw new StepFailed("no germ type called \"" + name + "\"");
            return d;
        }

        [Given("the air at the Germ Sensor carries {int} {string} germs")]
        public static IEnumerator GermsAtSensor(int count, string germ)
        {
            ScenarioContext.SetupOnly("adding germs");
            Disease d = Germ(germ);
            int cell = Grid.PosToCell(Named("the Germ Sensor"));
            SimMessages.ModifyDiseaseOnCell(cell, Db.Get().Diseases.GetIndex(d.IdHash), count);
            yield return Kit.Frames(5);
        }

        /// <summary>A click on the germ type's row in the sensor's Germ Types list (GermSensorSideScreen.OnRowClicked).</summary>
        [When("the player unticks {string} in the Germ Sensor's germ types")]
        public static IEnumerator UntickGerm(string germ)
        {
            GameObject sensor = TheBuilding(Names.Building("Germ Sensor"));
            GermSensorExclusions list = sensor.GetComponent<GermSensorExclusions>();
            Expect.That(GermSensorFilter.IsActive && list != null, "the Germ Sensor has no Germ Types list");
            HashedString id = Germ(germ).IdHash;
            Expect.That(!list.Excludes(id), germ + " is already unticked");
            list.Set(id, true);
            yield return Kit.Frames(2);
        }

        [Then("the Germ Sensor reads no germs while {string} germs are at it")]
        public static IEnumerator ReadsNoGerms(string germ)
        {
            LogicDiseaseSensor sensor = TheBuilding(Names.Building("Germ Sensor")).GetComponent<LogicDiseaseSensor>();
            int cell = Grid.PosToCell(sensor);
            byte idx = Db.Get().Diseases.GetIndex(Germ(germ).IdHash);
            // Two full windows of eight 200 ms samples: every sample in the reading was taken after the untick.
            yield return Wait.GameTime(4f);
            Expect.That(Grid.DiseaseIdx[cell] == idx && Grid.DiseaseCount[cell] > 0,
                "the " + germ + " germs left the sensor's cell (it holds " + Grid.DiseaseCount[cell] + " germs of type " + Grid.DiseaseIdx[cell] + ")");
            Expect.That(sensor.CurrentValue == 0f, "the Germ Sensor reads " + sensor.CurrentValue.ToString("0") + " germs with " + Grid.DiseaseCount[cell] + " " + germ + " germs at it");
        }

        [Then("the Germ Sensor still has {string} unticked")]
        public static void StillUnticked(string germ)
        {
            GameObject sensor = TheBuilding(Names.Building("Germ Sensor"));
            GermSensorExclusions list = sensor.GetComponent<GermSensorExclusions>();
            Expect.That(GermSensorFilter.IsActive && list != null, "the Germ Sensor has no Germ Types list");
            Expect.That(list.Excludes(Germ(germ).IdHash), germ + " is ticked again on the Germ Sensor");
        }

        // ---------------------------------------------------------------- FilterableCompost

        private static Tag CompostTwin(Tag kind)
        {
            Compostable c = Assets.GetPrefab(kind).GetComponent<Compostable>();
            if (c == null || c.compostPrefab == null) throw new StepFailed(kind.ProperNameStripLink() + " cannot be composted");
            return c.compostPrefab.PrefabID();
        }

        private static List<Pickupable> LooseInLab(Tag prefab) =>
            Components.Pickupables.Items.Where(p => p != null && p.storage == null && p.KPrefabID != null && p.KPrefabID.PrefabTag == prefab && InLab(Grid.PosToCell(p))).ToList();

        [Given("a {item} lies on the lab floor")]
        public static IEnumerator ItemOnFloor(Tag item)
        {
            ScenarioContext.SetupOnly("placing an item");
            int cell = Lab.NextFloorCell(1);
            GameObject go = TestLab.Spawn(item.Name, cell);
            ScenarioContext.Add("the " + item.ProperNameStripLink(), go);
            Tag twin = CompostTwin(item);
            ScenarioContext.OnCleanup(() =>
            {
                foreach (Pickupable p in LooseInLab(item).Concat(LooseInLab(twin)).ToList()) Util.KDestroyGameObject(p.gameObject);
            });
            yield return Kit.Frames(5);
        }

        /// <summary>A click on the kind's row in the Compost's Auto-Compost list (FilterableCompostSideScreen.OnRowClicked).</summary>
        [When("the player ticks {string} in the Compost's Auto-Compost list")]
        public static IEnumerator TickCompost(string name)
        {
            GameObject compost = TheBuilding(Names.Building("Compost"));
            Expect.That(FilterableCompost.ShowsList(compost), "the Compost has no Auto-Compost list");
            Tag kind = Names.Item(name);
            Expect.That(!FilterableCompost.IsChosen(kind), name + " is already ticked");
            bool always = FilterableCompost.AlwaysComposted().Contains(kind);
            ScenarioContext.OnCleanup(() => { if (!always && FilterableCompostData.Instance != null) FilterableCompostData.Instance.Set(kind, false); });
            FilterableCompost.ToggleKind(kind);
            yield return Kit.Frames(3);
        }

        [When("the player unticks {string} in the Compost's Auto-Compost list")]
        public static IEnumerator UntickCompost(string name)
        {
            GameObject compost = TheBuilding(Names.Building("Compost"));
            Expect.That(FilterableCompost.ShowsList(compost), "the Compost has no Auto-Compost list");
            Tag kind = Names.Item(name);
            Expect.That(FilterableCompost.IsChosen(kind), name + " is already unticked");
            ScenarioContext.OnCleanup(() => { if (FilterableCompostData.Instance != null && !FilterableCompost.IsChosen(kind)) FilterableCompost.ToggleKind(kind); });
            FilterableCompost.ToggleKind(kind);
            yield return Kit.Frames(3);
        }

        [Then("the {item} on the lab floor is marked for compost within {int} seconds")]
        public static IEnumerator MarkedForCompost(Tag item, int seconds)
        {
            Tag twin = CompostTwin(item);
            yield return Wait.GameTime(seconds, () => LooseInLab(twin).Count > 0,
                () => "no " + item.ProperNameStripLink() + " marked for compost in the lab (" + LooseInLab(item).Count + " unmarked)");
        }

        [Then("the {item} on the lab floor is not marked for compost")]
        public static void NotMarkedForCompost(Tag item)
        {
            int marked = LooseInLab(CompostTwin(item)).Count, unmarked = LooseInLab(item).Count;
            Expect.That(marked == 0 && unmarked > 0, item.ProperNameStripLink() + " in the lab: " + marked + " marked for compost, " + unmarked + " unmarked");
        }

        [Then("the Compost's Auto-Compost list has {string} ticked")]
        public static void CompostTicked(string name)
        {
            GameObject compost = TheBuilding(Names.Building("Compost"));
            Expect.That(FilterableCompost.ShowsList(compost), "the Compost has no Auto-Compost list");
            Expect.That(FilterableCompost.IsChosen(Names.Item(name)), name + " is not ticked in the Compost's Auto-Compost list");
        }

        // ---------------------------------------------------------------- QueueForSinks

        [Given("the Wash Basin is full of water")]
        public static IEnumerator BasinFull()
        {
            ScenarioContext.SetupOnly("filling the Wash Basin");
            GameObject basin = Named("the Wash Basin");
            Storage storage = basin.GetComponent<Storage>();
            ManualDeliveryKG delivery = basin.GetComponent<ManualDeliveryKG>();
            storage.AddLiquid(SimHashes.Water, delivery != null ? delivery.capacity : 200f, 293f, byte.MaxValue, 0);
            HandSanitizer hs = basin.GetComponent<HandSanitizer>();
            yield return Wait.Until(() => hs.smi.IsInsideState(hs.smi.sm.ready), 10f, "the Wash Basin ready");
        }

        [Given("the two Duplicants have germs on their hands")]
        public static void GermyHands()
        {
            ScenarioContext.SetupOnly("adding germs");
            byte idx = Db.Get().Diseases.GetIndex(Db.Get().Diseases.FoodGerms.IdHash);
            foreach (string name in new[] { "the first Duplicant", "the second Duplicant" })
                Named(name).GetComponent<PrimaryElement>().AddDisease(idx, 100000, "acceptance");
        }

        [Given("new wash stations start with their queue {word}")]
        public static void NewStationQueue(string onOff)
        {
            ScenarioContext.SetupOnly("setting an option");
            Expect.That(onOff == "on" || onOff == "off", "say on or off, not " + onOff);
            bool before = Options.Instance.QueueForSinksNewStations;
            ScenarioContext.OnCleanup(() => Options.Instance.QueueForSinksNewStations = before);
            Options.Instance.QueueForSinksNewStations = onOff == "on";
        }

        /// <summary>The Move To tool on a cell at the lab's left end, for each of the two Duplicants.</summary>
        [When("the player sends the two Duplicants to the left end of the lab")]
        public static IEnumerator SendLeft()
        {
            foreach (string name in new[] { "the first Duplicant", "the second Duplicant" })
            {
                MoveToLocationMonitor.Instance move = Expect.NotNull(Named(name).GetSMI<MoveToLocationMonitor.Instance>(), "a Move To order for " + name);
                move.MoveToLocation(Lab.Cell(2, 1));
            }
            yield return Kit.Frames(3);
        }

        [Then("the second Duplicant washes at the Wash Basin within {int} seconds")]
        public static IEnumerator SecondWashes(int seconds)
        {
            Workable work = Named("the Wash Basin").GetComponent<HandSanitizer.Work>();
            GameObject dupe = Named("the second Duplicant");
            WorkerBase worker = dupe.GetComponent<WorkerBase>();
            yield return Wait.GameTime(seconds, () => worker.GetWorkable() == work, () =>
            {
                int x, y;
                Grid.CellToXY(Grid.PosToCell(dupe), out x, out y);
                Chore chore = dupe.GetComponent<ChoreDriver>().GetCurrentChore();
                return "the second Duplicant did not wash; it is at lab x " + (x - Lab.X0) + ", doing " + (chore == null ? "nothing" : chore.choreType.Id)
                    + ", germs on it: " + dupe.GetComponent<PrimaryElement>().DiseaseCount;
            });
        }

        // ---------------------------------------------------------------- AutoSuitDelivery

        [Given("empty suit docks wait {float} cycle(s) before asking for a suit")]
        public static void DockWait(float cycles)
        {
            ScenarioContext.SetupOnly("setting an option");
            float before = Options.Instance.AutoSuitDeliveryDelay;
            ScenarioContext.OnCleanup(() => Options.Instance.AutoSuitDeliveryDelay = before);
            Options.Instance.AutoSuitDeliveryDelay = cycles;
        }

        [Given("two finished Atmo Suit Docks in the lab")]
        public static IEnumerator TwoDocks()
        {
            ScenarioContext.SetupOnly("placing finished buildings");
            BuildingDef def = Names.Building("SuitLocker");
            foreach (string name in new[] { "the first Atmo Suit Dock", "the second Atmo Suit Dock" })
            {
                var log = new System.Text.StringBuilder();
                GameObject go = TestLab.Build(def.PrefabID, Lab.NextFloorCell(def.WidthInCells), log, "lab floor");
                if (go == null) throw new Exception("could not place an Atmo Suit Dock: " + log.ToString().Trim());
                ScenarioContext.Add(name, go);
            }
            yield return Kit.Frames(5);
        }

        /// <summary>
        /// The dock the player once set to Deliver Suit, whose suit came and was taken: configured, no longer waiting,
        /// empty. The game keeps it in this state until a Duplicant returns a suit.
        /// </summary>
        [Given("the Atmo Suit Dock's suit has been taken")]
        public static void SuitTaken()
        {
            ScenarioContext.SetupOnly("setting up a dock");
            SuitLocker locker = Named("the Atmo Suit Dock").GetComponent<SuitLocker>();
            locker.smi.sm.isConfigured.Set(true, locker.smi);
            locker.smi.sm.isWaitingForSuit.Set(false, locker.smi);
            AutoSuitDock dock = locker.GetComponent<AutoSuitDock>();
            if (dock != null)
            {
                dock.SetChoice(true);
                dock.StopAutoRequest();
            }
        }

        /// <summary>The Leave Empty button of the dock's side screen (SuitLockerSideScreen).</summary>
        [When("the player sets the {word} Atmo Suit Dock to Leave Empty")]
        public static IEnumerator LeaveEmpty(string which)
        {
            Named("the " + which + " Atmo Suit Dock").GetComponent<SuitLocker>().ConfigNoSuit();
            yield return Kit.Frames(2);
        }

        private static readonly string AwaitingName = Names.Plain(STRINGS.BUILDING.STATUSITEMS.SUIT_LOCKER.SUIT_REQUESTED.NAME);

        private static bool Awaiting(GameObject dock) => Kit.StatusItems(dock).Any(s => s.EndsWith(": " + AwaitingName));

        private static string Statuses(GameObject dock)
        {
            List<string> s = Kit.StatusItems(dock);
            return s.Count == 0 ? "none" : string.Join("; ", s.ToArray());
        }

        [When("the Atmo Suit Dock stays empty for {int} seconds")]
        public static IEnumerator StaysEmpty(int seconds)
        {
            GameObject dock = Named("the Atmo Suit Dock");
            float t0 = GameClock.Instance.GetTime();
            float asked = -1f;
            yield return Wait.GameTime(seconds, () =>
            {
                if (asked < 0f && Awaiting(dock)) asked = GameClock.Instance.GetTime() - t0;
                return asked >= 0f;
            });
            ScenarioContext.Values["the dock asked after"] = asked;
            ScenarioContext.Note(asked < 0f ? "the dock did not ask within " + seconds + " s" : "the dock asked after " + asked.ToString("0") + " s");
        }

        [Then("the Atmo Suit Dock asked for a suit after {int} to {int} seconds")]
        public static void AskedAfter(int min, int max)
        {
            object v;
            float asked = ScenarioContext.Values.TryGetValue("the dock asked after", out v) ? (float)v
                : throw new StepFailed("no wait was watched: \"When the Atmo Suit Dock stays empty for <n> seconds\" first");
            Expect.That(asked >= 0f, "the Atmo Suit Dock never asked for a suit; its status: " + Statuses(Named("the Atmo Suit Dock")));
            Expect.That(asked >= min && asked <= max, "the Atmo Suit Dock asked for a suit after " + asked.ToString("0") + " s");
        }

        [Then("the Atmo Suit Dock awaits a suit delivery within {int} seconds")]
        public static IEnumerator AwaitsWithin(int seconds)
        {
            GameObject dock = TheBuilding(Names.Building("SuitLocker"));
            yield return Wait.GameTime(seconds, () => Awaiting(dock), () => "the Atmo Suit Dock does not ask for a suit; its status: " + Statuses(dock));
        }

        [Then("the {word} Atmo Suit Dock awaits a suit delivery")]
        public static void Awaits(string which)
        {
            GameObject dock = Named("the " + which + " Atmo Suit Dock");
            Expect.That(Awaiting(dock), "the " + which + " Atmo Suit Dock does not ask for a suit; its status: " + Statuses(dock));
        }

        [Then("the {word} Atmo Suit Dock does not await a suit delivery")]
        public static void DoesNotAwait(string which)
        {
            GameObject dock = Named("the " + which + " Atmo Suit Dock");
            Expect.That(!Awaiting(dock), "the " + which + " Atmo Suit Dock asks for a suit; its status: " + Statuses(dock));
        }

        // ---------------------------------------------------------------- SkillQueue

        private static MinionIdentity TheDuplicant() => ScenarioContext.Get("the Duplicant").GetComponent<MinionIdentity>();

        private static Skill SkillNamed(string name)
        {
            Skill s = Db.Get().Skills.resources.FirstOrDefault(x => !x.deprecated && string.Equals(Names.Plain(x.Name), name, StringComparison.OrdinalIgnoreCase))
                ?? Db.Get().Skills.TryGet(name);
            if (s == null) throw new StepFailed("no skill called \"" + name + "\"");
            return s;
        }

        [Given("the Duplicant's morale is {word}")]
        public static void Morale(string level)
        {
            ScenarioContext.SetupOnly("changing morale");
            Expect.That(level == "high" || level == "low", "say high or low, not " + level);
            AttributeInstance morale = Db.Get().Attributes.QualityOfLife.Lookup(Named("the Duplicant"));
            var mod = new AttributeModifier(Db.Get().Attributes.QualityOfLife.Id, level == "high" ? 30f : -30f, "Acceptance");
            morale.Add(mod);
            ScenarioContext.OnCleanup(() => { if (morale != null) morale.Remove(mod); });
        }

        /// <summary>
        /// A new Duplicant may come with a trait that bars a skill group (no digging, for one): such a Duplicant can neither
        /// learn nor queue those skills. The trait is taken away, as the Duplicant is deleted after the scenario anyway.
        /// </summary>
        [Given("no trait keeps the Duplicant from learning {string}")]
        public static void NoBarringTrait(string skillName)
        {
            ScenarioContext.SetupOnly("removing a trait");
            Skill skill = SkillNamed(skillName);
            string group = Db.Get().SkillGroups.Get(skill.skillGroup).choreGroupID;
            if (string.IsNullOrEmpty(group)) return;
            Traits traits = Named("the Duplicant").GetComponent<Traits>();
            foreach (Trait t in traits.TraitList.Where(t => t.disabledChoreGroups != null && t.disabledChoreGroups.Any(g => g.Id == group)).ToList())
            {
                ScenarioContext.Note("removed the trait " + t.Id + ", which bars " + group);
                traits.Remove(t);
            }
            Expect.That(Named("the Duplicant").GetComponent<MinionResume>().IsAbleToLearnSkill(skill.Id), "the Duplicant still cannot learn " + skillName);
        }

        [Given("the skill queue waits for morale")]
        public static void WaitsForMorale()
        {
            ScenarioContext.SetupOnly("setting an option");
            bool before = Options.Instance.SkillQueueWaitForMorale;
            ScenarioContext.OnCleanup(() => Options.Instance.SkillQueueWaitForMorale = before);
            Options.Instance.SkillQueueWaitForMorale = true;
        }

        [Given("the skill queue keeps {int} spare morale")]
        public static void KeepsSpareMorale(int spare) => GermBalanceSteps.SetValueOption(nameof(Options.SkillQueueSpareMorale), spare);

        [When("the player sets the skill queue to keep {int} spare morale")]
        public static IEnumerator PlayerSetsSpareMorale(int spare)
        {
            GermBalanceSteps.SetValueOption(nameof(Options.SkillQueueSpareMorale), spare);
            yield return Kit.Frames(3);
        }

        [Given("the Duplicant's morale is {int} above its need")]
        public static void MoraleAboveNeed(int above)
        {
            ScenarioContext.SetupOnly("changing morale");
            Klei.AI.Attribute need = Db.Get().Attributes.QualityOfLifeExpectation;
            AttributeInstance morale = Db.Get().Attributes.QualityOfLife.Lookup(Named("the Duplicant"));
            float add = need.Lookup(Named("the Duplicant")).GetTotalValue() + above - morale.GetTotalValue();
            var mod = new AttributeModifier(Db.Get().Attributes.QualityOfLife.Id, add, "Acceptance");
            morale.Add(mod);
            ScenarioContext.OnCleanup(() => { if (morale != null) morale.Remove(mod); });
        }

        /// <summary>The Skills screen opened on the Duplicant, then a left click on the skill's widget.</summary>
        [When("the player clicks {string} in the Duplicant's Skills screen")]
        public static IEnumerator ClickSkill(string name)
        {
            MinionIdentity m = TheDuplicant();
            Skill skill = SkillNamed(name);
            ScenarioContext.OnCleanup(() => { if (ManagementMenu.Instance != null) ManagementMenu.Instance.CloseAll(); });
            ManagementMenu.Instance.OpenSkills(m);
            yield return Kit.Frames(10);
            SkillsScreen screen = ManagementMenu.Instance.skillsScreen;
            Expect.That(ManagementMenu.Instance.IsScreenOpen(screen), "the Skills screen did not open");
            GameObject widget;
            Expect.That(screen.skillWidgets.TryGetValue(skill.Id, out widget) && widget != null, "the Skills screen shows no " + name);
            widget.GetComponent<SkillWidget>().OnPointerClick(new PointerEventData(null) { button = PointerEventData.InputButton.Left });
            yield return Kit.Frames(3);
        }

        /// <summary>Experience up to the next skill point, as work gives it.</summary>
        [When("the Duplicant earns a skill point")]
        public static IEnumerator EarnsPoint()
        {
            MinionResume resume = TheDuplicant().GetComponent<MinionResume>();
            float next = MinionResume.CalculateNextExperienceBar(resume.TotalSkillPointsGained);
            resume.AddExperience(next - resume.TotalExperienceGained + 1f);
            yield return Kit.Frames(3);
        }

        [Then("the Duplicant's skill queue is {string}")]
        public static void QueueIs(string expected)
        {
            MinionIdentity m = TheDuplicant();
            SkillQueueList list = m.GetComponent<SkillQueueList>();
            Expect.That(list != null, m.GetProperName() + " has no skill queue");
            string shown = string.Join(", ", list.SkillIds.Select(id => Names.Plain(Db.Get().Skills.Get(id).Name)).ToArray());
            Expect.Equal(expected, shown, m.GetProperName() + "'s skill queue");
        }

        [Then("the Duplicant has learned {string}")]
        public static void Learned(string name)
        {
            MinionIdentity m = TheDuplicant();
            MinionResume resume = m.GetComponent<MinionResume>();
            Skill skill = SkillNamed(name);
            if (resume.HasMasteredSkill(skill.Id)) return;
            SkillQueueList list = m.GetComponent<SkillQueueList>();
            throw new StepFailed(m.GetProperName() + " has not learned " + name + " (" + resume.AvailableSkillpoints + " skill point(s) free; queue: "
                + (list == null ? "none" : string.Join(", ", list.SkillIds.ToArray())) + "; conditions: "
                + string.Join(", ", resume.GetSkillMasteryConditions(skill.Id).Select(c => c.ToString()).ToArray()) + ")");
        }

        [Then("the Duplicant has not learned {string}")]
        public static void NotLearned(string name)
        {
            MinionIdentity m = TheDuplicant();
            Expect.That(!m.GetComponent<MinionResume>().HasMasteredSkill(SkillNamed(name).Id), m.GetProperName() + " has learned " + name);
        }

        // ---------------------------------------------------------------- ResearchQueue

        private static Tech TechNamed(string name)
        {
            Tech t = Db.Get().Techs.resources.FirstOrDefault(x => string.Equals(Names.Plain(x.Name), name, StringComparison.OrdinalIgnoreCase))
                ?? Db.Get().Techs.TryGet(name);
            if (t == null) throw new StepFailed("no technology called \"" + name + "\"");
            return t;
        }

        private static string TechName(string id)
        {
            Tech t = Db.Get().Techs.TryGet(id);
            return t == null ? id : Names.Plain(t.Name);
        }

        /// <summary>
        /// The research target, as a click on an idle tree sets it. Afterwards: nothing researched, nothing queued, and
        /// what the scenario finished is unresearched again (the runner compares research before and after).
        /// </summary>
        [Given("the colony is researching {string}")]
        public static void Researching(string name)
        {
            ScenarioContext.SetupOnly("setting the research target");
            Research research = Research.Instance;
            Tech tech = TechNamed(name);
            Expect.That(!tech.IsComplete(), name + " is already researched in this colony");
            // Expect.That builds its message before the check: the target's name only when there is one.
            TechInstance already = research.GetTargetResearch();
            if (already != null) throw new StepFailed("the colony is already researching " + Names.Plain(already.tech.Name));
            HashSet<string> done = new HashSet<string>(Db.Get().Techs.resources.Where(t => t.IsComplete()).Select(t => t.Id));
            ScenarioContext.OnCleanup(() =>
            {
                Research r = Research.Instance;
                if (r == null) return;
                if (ResearchQueueData.Instance != null) ResearchQueueData.Instance.TargetIds.Clear();
                r.SetActiveResearch(null, clearQueue: true);
                foreach (Tech t in Db.Get().Techs.resources)
                {
                    TechInstance ti = r.Get(t);
                    if (ti == null) continue;
                    if (ti.IsComplete() && !done.Contains(t.Id)) ti.complete = false;
                    if (!ti.IsComplete()) ti.progressInventory = new ResearchPointInventory();
                }
            });
            research.SetActiveResearch(tech, clearQueue: true);
        }

        private static ResearchScreen OpenResearch()
        {
            ScenarioContext.OnCleanup(() => { if (ManagementMenu.Instance != null) ManagementMenu.Instance.CloseAll(); });
            ManagementMenu.Instance.OpenResearch();
            return ManagementMenu.Instance.researchScreen;
        }

        private static readonly FieldInfo ToggleClick = typeof(KToggle).GetField("onClick", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        /// <summary>The Research screen opened, then a click on the technology's entry: whatever the entry's toggle does now.</summary>
        [When("the player clicks {string} in the Research screen")]
        public static IEnumerator ClickTech(string name)
        {
            Tech tech = TechNamed(name);
            ResearchScreen screen = OpenResearch();
            yield return Kit.Frames(10);
            Expect.That(ManagementMenu.Instance.IsScreenOpen(screen), "the Research screen did not open");
            ResearchEntry entry;
            Expect.That(screen.entryMap.TryGetValue(tech, out entry) && entry != null, "the Research screen shows no " + name);
            System.Action click = ToggleClick == null ? null : ToggleClick.GetValue(entry.toggle) as System.Action;
            Expect.That(click != null, "the entry of " + name + " does nothing when clicked");
            click();
            yield return Kit.Frames(5);
        }

        [When("the player presses Cancel all in the Research screen's queue")]
        public static IEnumerator CancelAllQueue()
        {
            ResearchScreen screen = OpenResearch();
            yield return Kit.Frames(5);
            OniKit.Ui.UiButton cancel = screen.GetComponentsInChildren<OniKit.Ui.UiButton>(false)
                .FirstOrDefault(b => b.name == "CancelAll" && b.transform.parent != null && b.transform.parent.name == "GravitasToolkitResearchQueuePanel");
            Expect.That(cancel != null, "the Research screen's queue has no Cancel all button");
            cancel.OnPointerClick(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { button = UnityEngine.EventSystems.PointerEventData.InputButton.Left });
            yield return Kit.Frames(5);
        }

        /// <summary>The research stations deliver the points the target and its missing prerequisites cost.</summary>
        [When("the colony finishes researching {string}")]
        public static IEnumerator FinishResearch(string name)
        {
            Research research = Research.Instance;
            Tech tech = TechNamed(name);
            TechInstance target = research.GetTargetResearch();
            Expect.That(target != null && target.tech == tech, "the colony is not researching " + name + "; its target is " + (target == null ? "nothing" : Names.Plain(target.tech.Name)));
            TechInstance ti = research.GetOrAdd(tech);
            for (int guard = 0; !ti.IsComplete() && guard < 50; guard++)
            {
                TechInstance active = Expect.NotNull(research.GetActiveResearch(), "research under way toward " + name);
                ResearchPointInventory inv = research.UseGlobalPointInventory ? research.globalPointInventory : active.progressInventory;
                foreach (KeyValuePair<string, float> cost in active.tech.costsByResearchTypeID.ToList())
                {
                    if (research.GetActiveResearch() != active) break;
                    float have;
                    inv.PointsByTypeID.TryGetValue(cost.Key, out have);
                    if (cost.Value - have > 0f) research.AddResearchPoints(cost.Key, cost.Value - have);
                }
            }
            Expect.That(ti.IsComplete(), name + " could not be finished");
            yield return Kit.Frames(5);
        }

        [Then("the current research target is {string}")]
        public static void CurrentTarget(string name)
        {
            TechInstance target = Research.Instance.GetTargetResearch();
            Expect.That(target != null && target.tech == TechNamed(name), "the research target is " + (target == null ? "nothing" : Names.Plain(target.tech.Name)));
        }

        [Then("{string} is queued after {string}")]
        public static void QueuedAfter(string later, string first)
        {
            ResearchQueueData data = ResearchQueueData.Instance;
            Expect.That(data != null, "the colony has no research queue");
            List<string> ids = data.TargetIds;
            int a = ids.IndexOf(TechNamed(first).Id), b = ids.IndexOf(TechNamed(later).Id);
            Expect.That(a >= 0 && b > a, "the research queue is " + (ids.Count == 0 ? "empty" : string.Join(", ", ids.Select(TechName).ToArray())));
        }

        [Then("nothing is being researched or queued")]
        public static void NothingResearched()
        {
            TechInstance target = Research.Instance.GetTargetResearch();
            Expect.That(target == null, "the research target is " + (target == null ? "nothing" : Names.Plain(target.tech.Name)));
            ResearchQueueData data = ResearchQueueData.Instance;
            Expect.That(data == null || data.TargetIds.Count == 0, "the research queue still holds " + (data == null ? "" : string.Join(", ", data.TargetIds.Select(TechName).ToArray())));
        }
    }
}
