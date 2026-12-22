// Steps for the port and robot options: PipedSuperComputer, PipedSodaFountain, SweepyDockPorts, NoManualDelivery,
// RobotBoosters, RoverRecharge (tools/acceptance/<Option>.feature).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GravitasToolkit.Core;
using GravitasToolkit.Features;
using Klei.AI;
using OniTests.Acceptance;
using UnityEngine;

namespace OniTests
{
    public static class PortRobotSteps
    {
        // ---------------------------------------------------------------- objects

        internal static string NameOf(BuildingDef def) => "the " + Names.Plain(def.Name);

        private static string Show(Tag item) => item.ProperNameStripLink();

        private static GameObject TheBuilding(BuildingDef def) => ScenarioContext.Get(NameOf(def));

        // ---------------------------------------------------------------- power without wires

        private const string PoweredKey = "port robot steps: powered";

        /// <summary>Off every circuit and marked powered, as a building on a powered wire would be (the lab has no wires).</summary>
        private static void Power(GameObject go)
        {
            if (go != null && go.TryGetComponent(out EnergyConsumer ec) && !ec.IsPowered)
            {
                Game.Instance.circuitManager.Disconnect(ec, false);
                Game.Instance.energySim.RemoveEnergyConsumer(ec);
                ec.SetConnectionStatus(CircuitManager.ConnectionStatus.Powered);
            }
        }

        /// <summary>Powers again what a Given powered: a load, or a circuit rebuilt, takes it away.</summary>
        internal static void KeepPowered()
        {
            if (!ScenarioContext.Values.TryGetValue(PoweredKey, out object v)) return;
            foreach (string name in (List<string>)v)
                if (ScenarioContext.Objects.TryGetValue(name, out GameObject go) && go != null) Power(go);
        }

        [Given("the {building} has power")]
        public static void HasPower(BuildingDef def)
        {
            ScenarioContext.SetupOnly("powering a building without wires");
            GameObject go = ScenarioContext.Get(NameOf(def));
            Expect.That(go.GetComponent<EnergyConsumer>() != null, "the " + Names.Plain(def.Name) + " uses no power");
            if (!ScenarioContext.Values.TryGetValue(PoweredKey, out object v)) ScenarioContext.Values[PoweredKey] = v = new List<string>();
            ((List<string>)v).Add(NameOf(def));
            Power(go);
        }

        // ---------------------------------------------------------------- pipes and rails on ports

        internal static ConduitType TypeOf(BuildingDef conduit)
        {
            switch (conduit.ObjectLayer)
            {
                case ObjectLayer.LiquidConduit: return ConduitType.Liquid;
                case ObjectLayer.GasConduit: return ConduitType.Gas;
                case ObjectLayer.SolidConduit: return ConduitType.Solid;
                default: throw new StepFailed("the " + Names.Plain(conduit.Name) + " is not a pipe or a rail");
            }
        }

        /// <summary>The building's port of that type (its own, or a second port as the Soda Fountain's gas input), or InvalidCell.</summary>
        private static int PortCell(GameObject go, ConduitType type, bool input)
        {
            Building b = go.GetComponent<Building>();
            if (input && b.Def.InputConduitType == type) return b.GetUtilityInputCell();
            if (!input && b.Def.OutputConduitType == type) return b.GetUtilityOutputCell();
            int origin = Grid.PosToCell(go);
            if (input)
            {
                foreach (ISecondaryInput port in go.GetComponents<ISecondaryInput>())
                    if (port.HasSecondaryConduitType(type)) return Grid.OffsetCell(origin, b.GetRotatedOffset(port.GetSecondaryConduitOffset(type)));
            }
            else
            {
                foreach (ISecondaryOutput port in go.GetComponents<ISecondaryOutput>())
                    if (port.HasSecondaryConduitType(type)) return Grid.OffsetCell(origin, b.GetRotatedOffset(port.GetSecondaryConduitOffset(type)));
            }
            return Grid.InvalidCell;
        }

        /// <summary>One finished segment on the port: it ends there, joined to nothing else.</summary>
        private static IEnumerator OnPort(BuildingDef conduit, BuildingDef building, bool input)
        {
            GameObject target = ScenarioContext.Get(NameOf(building));
            ConduitType type = TypeOf(conduit);
            int cell = PortCell(target, type, input);
            Expect.That(cell != Grid.InvalidCell, "the " + Names.Plain(building.Name) + " has no " + type.ToString().ToLowerInvariant() + " " + (input ? "input" : "output"));
            var log = new System.Text.StringBuilder();
            GameObject go = TestLab.Build(conduit.PrefabID, cell, log, "the " + Names.Plain(building.Name) + "'s port");
            Expect.That(go != null, "could not build the " + Names.Plain(conduit.Name) + ": " + log.ToString().Trim());
            ScenarioContext.Add(NameOf(conduit), go);
            yield return Kit.Frames(5);
        }

        [Given("a {building} ends at the {building}'s input")]
        public static IEnumerator EndsAtInput(BuildingDef conduit, BuildingDef building)
        {
            ScenarioContext.SetupOnly("placing a finished pipe");
            return OnPort(conduit, building, true);
        }

        [Given("a {building} ends at the {building}'s output")]
        public static IEnumerator EndsAtOutput(BuildingDef conduit, BuildingDef building)
        {
            ScenarioContext.SetupOnly("placing a finished pipe");
            return OnPort(conduit, building, false);
        }

        private static void ExpectInstantBuild() =>
            Expect.That(Game.Instance.SandboxModeActive && SandboxToolParameterMenu.instance != null && SandboxToolParameterMenu.instance.settings.InstantBuild,
                "sandbox mode with Instant Build is off: a player builds at once only there");

        /// <summary>What the player's build tool does with sandbox Instant Build: one segment on the port, finished at once.</summary>
        [When("the player builds a {building} to the {building}'s input")]
        public static IEnumerator BuildsToInput(BuildingDef conduit, BuildingDef building)
        {
            ExpectInstantBuild();
            return OnPort(conduit, building, true);
        }

        [When("the player builds a {building} to the {building}'s output")]
        public static IEnumerator BuildsToOutput(BuildingDef conduit, BuildingDef building)
        {
            ExpectInstantBuild();
            return OnPort(conduit, building, false);
        }

        /// <summary>A pump upstream, as far as the port can tell: the pipe is topped up at every pipe tick.</summary>
        [Given("{element} flows in the {building}")]
        public static void FlowsIn(Element element, BuildingDef conduit)
        {
            ScenarioContext.SetupOnly("filling a pipe");
            GameObject pipe = ScenarioContext.Get(NameOf(conduit));
            ConduitType type = TypeOf(conduit);
            Expect.That(type != ConduitType.Solid, "a rail carries items, not " + Names.Plain(element.name));
            ConduitFlow flow = type == ConduitType.Liquid ? Game.Instance.liquidConduitFlow : Game.Instance.gasConduitFlow;
            int cell = Grid.PosToCell(pipe);
            string[] error = new string[1];
            Action<float> feed = dt =>
            {
                try { flow.AddElement(cell, element.id, 10f, 293.15f, byte.MaxValue, 0); }
                catch (Exception e) { error[0] = e.Message; }
            };
            flow.AddConduitUpdater(feed, ConduitFlowPriority.Dispense);
            ScenarioContext.OnCleanup(() =>
            {
                flow.RemoveConduitUpdater(feed);
                if (error[0] != null) ScenarioContext.Note("filling the " + Names.Plain(conduit.Name) + " failed: " + error[0]);
            });
        }

        [Then("the {building} carries {element} within {int} seconds")]
        public static IEnumerator Carries(BuildingDef conduit, Element element, int seconds)
        {
            GameObject pipe = ScenarioContext.Get(NameOf(conduit));
            int cell = Grid.PosToCell(pipe);
            ConduitType type = TypeOf(conduit);
            Func<string> carried = () =>
            {
                if (type == ConduitType.Solid)
                {
                    SolidConduitFlow rail = Game.Instance.solidConduitFlow;
                    HandleVector<int>.Handle h = rail.GetContents(cell).pickupableHandle;
                    Pickupable p = h.IsValid() ? rail.GetPickupable(h) : null;
                    PrimaryElement pe = p != null ? p.GetComponent<PrimaryElement>() : null;
                    return pe == null ? "nothing" : pe.Element.id == element.id ? null : Names.Plain(pe.Element.name);
                }
                ConduitFlow flow = type == ConduitType.Liquid ? Game.Instance.liquidConduitFlow : Game.Instance.gasConduitFlow;
                ConduitFlow.ConduitContents c = flow.GetContents(cell);
                return c.mass <= 0f ? "nothing" : c.element == element.id ? null : Names.Plain(ElementLoader.FindElementByHash(c.element).name);
            };
            yield return Wait.GameTime(seconds, () => { KeepPowered(); return carried() == null; },
                () => "the " + Names.Plain(conduit.Name) + " carries " + carried() + ", no " + Names.Plain(element.name));
        }

        internal static GameObject PipeOn(BuildingComplete b, BuildingDef conduit)
        {
            Tag conduitTag = new Tag(conduit.PrefabID);
            foreach (int cell in b.PlacementCells)
            {
                GameObject pipe = Grid.Objects[cell, (int)conduit.ObjectLayer];
                if (pipe != null && pipe.PrefabID() == conduitTag) return pipe;
            }
            return null;
        }

        /// <summary>
        /// The scenario's building with that pipe or rail on one of its cells, after a load in the same scenario; in a
        /// launch that loaded a save written by another one, any such building in the colony (named, not deleted after).
        /// </summary>
        [Then("the {building} and the {building} on it are still there")]
        public static void StillThere(BuildingDef building, BuildingDef conduit)
        {
            string name = NameOf(building), pipeName = NameOf(conduit);
            bool ours = ScenarioContext.Objects.ContainsKey(name);
            if (ours)
            {
                BuildingComplete b = Expect.NotNull(ScenarioContext.Get(name).GetComponent<BuildingComplete>(), "the finished " + Names.Plain(building.Name));
                Expect.That(ScenarioContext.Objects.TryGetValue(pipeName, out GameObject named) && named != null,
                    "the " + Names.Plain(conduit.Name) + " is gone");
                Expect.That(PipeOn(b, conduit) == named, "the " + Names.Plain(conduit.Name) + " is no longer on the " + Names.Plain(building.Name));
            }
            else
            {
                List<BuildingComplete> all = Components.BuildingCompletes.Items.Where(b => b != null && b.Def == building).ToList();
                BuildingComplete found = all.FirstOrDefault(b => PipeOn(b, conduit) != null);
                Expect.That(found != null, all.Count + " " + Names.Plain(building.Name) + "(s) in the colony, none with a " + Names.Plain(conduit.Name) + " on it");
                ScenarioContext.Objects[name] = found.gameObject;
                ScenarioContext.Objects[pipeName] = PipeOn(found, conduit);
            }
            KeepPowered();
        }

        // ---------------------------------------------------------------- hand deliveries

        internal static ManualDeliveryKG Delivery(BuildingDef def, Element element)
        {
            GameObject go = TheBuilding(def);
            ManualDeliveryKG d = go.GetComponents<ManualDeliveryKG>().FirstOrDefault(m => m.RequestedItemTag == element.tag);
            return Expect.NotNull(d, "a hand delivery of " + Names.Plain(element.name) + " on the " + Names.Plain(def.Name));
        }

        [Then("Duplicants stop carrying {element} to the {building} within {int} seconds")]
        public static IEnumerator StopCarrying(Element element, BuildingDef def, int seconds)
        {
            ManualDeliveryKG d = Delivery(def, element);
            yield return Wait.GameTime(seconds, () => d.IsPaused,
                () => "Duplicants may still carry " + Names.Plain(element.name) + " to the " + Names.Plain(def.Name) + ": its hand delivery is not stopped");
        }

        [Then("Duplicants carry {element} to the {building} by hand again")]
        public static void CarryAgain(Element element, BuildingDef def)
        {
            ManualDeliveryKG d = Delivery(def, element);
            Expect.That(!d.IsPaused, "the " + Names.Plain(def.Name) + "'s hand delivery of " + Names.Plain(element.name) + " is still stopped");
        }

        private static float Held(GameObject go, Tag tag) => go.GetComponents<Storage>().Sum(s => s.GetMassAvailable(tag));

        [Then("the {building} fills with {element} within {int} seconds")]
        public static IEnumerator FillsWith(BuildingDef def, Element element, int seconds)
        {
            GameObject go = TheBuilding(def);
            Operational op = go.GetComponent<Operational>();
            yield return Wait.GameTime(seconds, () => { KeepPowered(); return Held(go, element.tag) > 0f; },
                () => "the " + Names.Plain(def.Name) + " holds no " + Names.Plain(element.name) + " (" + (op != null && op.IsOperational ? "it is working" : "it is not working") + ")");
        }

        // ---------------------------------------------------------------- loose things

        [Given("{float} kg of loose {element} in the lab")]
        public static IEnumerator LooseElement(float kg, Element element)
        {
            ScenarioContext.SetupOnly("dropping " + element.name);
            GameObject go = element.substance.SpawnResource(Grid.CellToPosCCC(Lab.NextFloorCell(1), Grid.SceneLayer.Ore), kg, 293.15f, byte.MaxValue, 0, prevent_merge: true);
            ScenarioContext.Add("the " + Names.Plain(element.name), go);
            yield return Kit.Frames(3);
        }

        [Given("a loose {item} in the lab")]
        public static IEnumerator LooseItem(Tag item)
        {
            ScenarioContext.SetupOnly("dropping " + item.Name);
            GameObject go = TestLab.Spawn(item.Name, Lab.NextFloorCell(1));
            ScenarioContext.Add("the " + Show(item), go);
            yield return Kit.Frames(3);
        }

        // ---------------------------------------------------------------- Sweepy's Dock

        [Given("Sweepy has unloaded {float} kg of {element} into its dock")]
        public static IEnumerator SweepyUnloaded(float kg, Element element)
        {
            ScenarioContext.SetupOnly("filling the dock");
            SweepBotStation dock = Expect.NotNull(ScenarioContext.Get("the Sweepy's Dock").GetComponent<SweepBotStation>(), "a Sweepy's Dock");
            Storage storage = dock.sweepStorage;
            // As Sweepy unloads: a mopped liquid as a liquid chunk, a swept item as the item.
            if (element.IsLiquid) storage.AddLiquid(element.id, kg, 293.15f, byte.MaxValue, 0);
            else storage.Store(element.substance.SpawnResource(dock.transform.position, kg, 293.15f, byte.MaxValue, 0, prevent_merge: true), true);
            yield return Kit.Frames(3);
            Expect.That(Held(dock.gameObject, element.tag) > 0f, "the dock holds no " + Names.Plain(element.name));
        }

        // ---------------------------------------------------------------- Allow Manual Deliveries

        private static AutomatableSideScreen DeliveriesScreen(BuildingDef def)
        {
            AutomatableSideScreen screen = Kit.SideScreen<AutomatableSideScreen>();
            Expect.That(screen != null, "the " + Names.Plain(def.Name) + "'s details have no Allow Manual Deliveries box; they show "
                + string.Join(", ", Kit.SideScreens().Select(s => s.GetType().Name).ToArray()));
            return screen;
        }

        [When("the player opens the details of the {building}")]
        public static IEnumerator OpensDetails(BuildingDef def)
        {
            GameObject go = TheBuilding(def);
            Kit.Focus(go);
            Kit.Select(go);
            ScenarioContext.OnCleanup(Kit.Deselect);
            yield return Kit.Frames(10);
        }

        [Then("the {building} offers an Allow Manual Deliveries box")]
        public static void OffersBox(BuildingDef def)
        {
            AutomatableSideScreen screen = DeliveriesScreen(def);
            List<string> texts = Kit.Texts(screen.gameObject);
            Expect.That(texts.Any(t => t.IndexOf("Allow Manual Deliveries", StringComparison.OrdinalIgnoreCase) >= 0),
                "the box is there but reads: " + string.Join(" | ", texts.ToArray()));
            Expect.That(screen.allowManualToggle.isOn, "the box is offered unticked: Duplicants would stop delivering at once");
        }

        /// <summary>As the box's click does (KToggle.Click needs the game window focused, which a background run has not).</summary>
        [When("the player unticks Allow Manual Deliveries on the {building}")]
        public static IEnumerator Unticks(BuildingDef def)
        {
            yield return OpensDetails(def);
            AutomatableSideScreen screen = DeliveriesScreen(def);
            Expect.That(screen.allowManualToggle.isOn, "the box is already unticked");
            screen.allowManualToggle.isOn = false;
            yield return Kit.Frames(3);
            Expect.That(TheBuilding(def).GetComponent<Automatable>().GetAutomationOnly(), "the box was unticked but the " + Names.Plain(def.Name) + " still takes hand deliveries");
        }

        [Given("the {building}'s Allow Manual Deliveries box is unticked")]
        public static void Unticked(BuildingDef def)
        {
            ScenarioContext.SetupOnly("unticking a box");
            Automatable a = Expect.NotNull(ScenarioContext.Get(NameOf(def)).GetComponent<Automatable>(), "an Allow Manual Deliveries box on the " + Names.Plain(def.Name));
            a.SetAutomationOnly(true);
        }

        [Then("the {building}'s Allow Manual Deliveries box is still unticked")]
        public static IEnumerator StillUnticked(BuildingDef def)
        {
            GameObject go = TheBuilding(def);
            Automatable a = go.GetComponent<Automatable>();
            Expect.That(a != null, "the " + Names.Plain(def.Name) + " has no Allow Manual Deliveries box");
            // The game settles its components over a few frames after a load.
            yield return Wait.GameTime(2f);
            Expect.That(a.GetAutomationOnly(), "the box is ticked again: Duplicants deliver to the " + Names.Plain(def.Name) + " by hand");
        }

        [Then("no Duplicant brings {element} to the {building} within {int} seconds")]
        public static IEnumerator NoneBrought(Element element, BuildingDef def, int seconds)
        {
            GameObject go = TheBuilding(def);
            yield return Wait.GameTime(seconds, () => Held(go, element.tag) > 0f);
            float kg = Held(go, element.tag);
            Expect.That(kg <= 0f, "a Duplicant brought " + kg.ToString("0.#") + " kg of " + Names.Plain(element.name) + " to the " + Names.Plain(def.Name));
        }

        // ---------------------------------------------------------------- Rovers

        private const string RoverName = "the Rover";
        private const string RoverBaseKey = "port robot steps: rover attributes";

        private static GameObject Rover() => ScenarioContext.Get(RoverName);

        private static AmountInstance Battery(GameObject rover)
        {
            RobotBatteryMonitor.Instance smi = rover.GetSMI<RobotBatteryMonitor.Instance>();
            return Expect.NotNull(smi != null ? smi.amountInstance : null, "a battery on the Rover");
        }

        private static string Percent(AmountInstance a) => (a.value / a.GetMax() * 100f).ToString("0") + "%";

        /// <summary>A new Rover on the lab floor, as its rocket module lets one out: full battery.</summary>
        [Given("a working Rover in the lab")]
        public static IEnumerator WorkingRover()
        {
            ScenarioContext.SetupOnly("bringing a Rover");
            GameObject prefab = Assets.TryGetPrefab(new Tag(ScoutRoverConfig.ID));
            Expect.That(prefab != null, "this game has no Rover (Spaced Out)");
            GameObject go = GameUtil.KInstantiate(prefab, Grid.CellToPosCBC(Lab.NextFloorCell(1), Grid.SceneLayer.Creatures), Grid.SceneLayer.Creatures);
            go.SetActive(true);
            ScenarioContext.Add(RoverName, go);
            yield return Kit.Frames(5);
            ScenarioContext.Values[RoverBaseKey] = go.GetAttributes().AttributeTable.ToDictionary(a => a.Id, a => a.GetTotalValue());
        }

        private static void SetBattery(int percent)
        {
            AmountInstance battery = Battery(Rover());
            battery.SetValue(battery.GetMax() * percent / 100f);
        }

        [Given("the Rover's battery is at {int}%")]
        public static void BatteryAt(int percent)
        {
            ScenarioContext.SetupOnly("setting a battery");
            SetBattery(percent);
        }

        [Given("Rovers ask for a Power Bank at {int}% battery")]
        public static void RoversAskAt(int percent) => GermBalanceSteps.SetValueOption(nameof(Options.RoverRechargeLevel), percent);

        /// <summary>Hours of work in a moment: the battery is set where the Rover's work would bring it.</summary>
        [When("the Rover's battery runs down to {int}%")]
        public static void BatteryRunsDown(int percent) => SetBattery(percent);

        [Then("the Rover asks for a Power Bank within {int} seconds")]
        public static IEnumerator AsksForBank(int seconds)
        {
            GameObject rover = Rover();
            Func<bool> asks = () => Kit.StatusItems(rover).Any(s => s.StartsWith("GravitasToolkit_RoverAwaitingPowerBank"));
            yield return Wait.GameTime(seconds, asks,
                () => "the Rover asks for nothing (battery " + Percent(Battery(rover)) + "); it shows: " + string.Join(" | ", Kit.StatusItems(rover).ToArray()));
        }

        [Then("the Rover's battery is recharged within {int} minute(s)")]
        public static IEnumerator Recharged(int minutes)
        {
            GameObject rover = Rover();
            AmountInstance battery = Battery(rover);
            yield return Wait.GameTime(minutes * 60f, () => battery.value > battery.GetMax() * 0.5f,
                () => "the Rover's battery is at " + Percent(battery) + "; it shows: " + string.Join(" | ", Kit.StatusItems(rover).ToArray()));
        }

        /// <summary>The moment a delivery ends: the bank is in the Rover, not used yet (the game is paused).</summary>
        [Given("an {item} has just been delivered to the Rover")]
        public static void BankDelivered(Tag item)
        {
            ScenarioContext.SetupOnly("delivering a Power Bank");
            GameObject rover = Rover();
            Storage storage = rover.GetComponents<Storage>().FirstOrDefault(s => s.storageID == RoverRecharge.BankStorageId);
            Expect.That(storage != null, "the Rover has no place for a Power Bank (the option was off at start-up)");
            GameObject bank = TestLab.Spawn(item.Name, Grid.PosToCell(rover));
            storage.Store(bank, true);
            ScenarioContext.Add("the " + Show(item), bank);
        }

        // ---------------------------------------------------------------- robot boosters

        private static RobotBoosterSlot Slot(GameObject robot) =>
            Expect.NotNull(robot.GetComponent<RobotBoosterSlot>(), "a booster slot on the Rover (the option was off at start-up)");

        [When("the player chooses the {item} for the Rover")]
        public static IEnumerator ChoosesBooster(Tag booster)
        {
            GameObject rover = Rover();
            Kit.Focus(rover);
            Kit.Select(rover);
            ScenarioContext.OnCleanup(Kit.Deselect);
            yield return Kit.Frames(10);
            RobotBoosterSideScreen screen = Kit.SideScreen<RobotBoosterSideScreen>();
            Expect.That(screen != null, "the Rover's details have no Booster list; they show "
                + string.Join(", ", Kit.SideScreens().Select(s => s.GetType().Name).ToArray()));
            KeyValuePair<Tag, GameObject> row = screen.rows.FirstOrDefault(r => r.Key == booster);
            Expect.That(row.Value != null, "the Booster list has no " + Show(booster) + "; it lists "
                + string.Join(", ", screen.rows.Select(r => Show(r.Key)).ToArray()));
            row.Value.GetComponent<HierarchyReferences>().GetReference<MultiToggle>("Toggle").onClick();
            yield return Kit.Frames(3);
            Expect.Equal(booster, Slot(rover).chosen, "the Rover's chosen booster");
        }

        /// <summary>As a delivery ends: the booster in the Rover's slot, taken as installed on the next game tick.</summary>
        [Given("the Rover has a {item} installed")]
        public static IEnumerator BoosterInstalled(Tag booster)
        {
            ScenarioContext.SetupOnly("installing a booster");
            GameObject rover = Rover();
            RobotBoosterSlot slot = Slot(rover);
            slot.chosen = booster;
            GameObject item = TestLab.Spawn(booster.Name, Grid.PosToCell(rover));
            slot.boosterStorage.Store(item, true);
            ScenarioContext.Add("the " + Show(booster), item);
            yield return Wait.GameTime(5f, () => slot.Installed == item, "the " + Show(booster) + " taken in by the Rover");
        }

        /// <summary>The first bonus the booster gives a robot, on top of what the Rover had when it came in.</summary>
        private static string Bonus(GameObject rover, Tag booster)
        {
            BoosterEffect effect = Expect.NotNull(RobotBoosters.GetEffect(booster), "the " + Show(booster) + " in this game");
            AttributeModifier mod = effect.Modifiers[0];
            var before = (Dictionary<string, float>)ScenarioContext.Values[RoverBaseKey];
            AttributeInstance now = rover.GetAttributes().Get(mod.AttributeId);
            if (now == null) return "the Rover has no " + mod.AttributeId;
            float gained = now.GetTotalValue() - (before.TryGetValue(mod.AttributeId, out float b) ? b : 0f);
            return gained >= mod.Value - 0.01f ? null : now.Name + " +" + gained.ToString("0.##") + ", not +" + mod.Value.ToString("0.##");
        }

        [Then("the Rover gains the {item}'s bonus within {int} minute(s)")]
        public static IEnumerator GainsBonus(Tag booster, int minutes)
        {
            GameObject rover = Rover();
            RobotBoosterSlot slot = Slot(rover);
            yield return Wait.GameTime(minutes * 60f, () => slot.Installed != null && Bonus(rover, booster) == null,
                () => (slot.Installed == null ? "no booster installed" + (slot.Requesting ? " (a delivery is asked for)" : " (none asked for)") : Show(slot.Installed.PrefabID()) + " installed")
                    + "; " + (Bonus(rover, booster) ?? "bonus given"));
        }

        [Then("the Rover still has its {item} and its bonus")]
        public static IEnumerator StillHasBooster(Tag booster)
        {
            GameObject rover = Rover();
            RobotBoosterSlot slot = Slot(rover);
            yield return Wait.GameTime(5f);
            Expect.That(slot.Installed != null && slot.Installed.PrefabID() == booster,
                "the Rover has " + (slot.Installed == null ? "no booster" : Show(slot.Installed.PrefabID())) + " installed");
            string bonus = Bonus(rover, booster);
            Expect.That(bonus == null, "the " + Show(booster) + " is installed but gives " + bonus);
        }
    }
}
