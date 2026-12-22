// Steps for the germ and balance options' specs (tools/acceptance/GermsAbsorbed.feature, PollenMood.feature,
// PrintRefund.feature, AthleticGenerator.feature, StorageCapacity.feature, FoodStorageDefaults.feature).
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
    public static class GermBalanceSteps
    {
        // Germs in each cell of a germy lab (1.2 kg of gas): about 8,300/kg, above what Germs Absorbed ignores (Slimelung at
        // Default: 5,000/kg) and the game's 2 a breath for Floral Scent, low enough that a Duplicant keeps absorbing for
        // about a minute before Default's limit of a cycle (17,500 Slimelung) stops it, and its status line with it.
        private const int GermsPerCell = 10000;

        static GermBalanceSteps()
        {
            // {germ}: a germ by the name the game shows ("Slimelung", "Floral Scent") or its id ("SlimeLung").
            StepRegistry.AddParameterType("germ", ".+?", Germ);
        }

        private static object Germ(string name)
        {
            foreach (Disease d in Db.Get().Diseases.resources)
                if (string.Equals(Names.Plain(d.Name), name, StringComparison.OrdinalIgnoreCase) || string.Equals(d.Id, name, StringComparison.OrdinalIgnoreCase))
                    return d;
            throw new StepFailed("no germ called \"" + name + "\"");
        }

        private static string GermName(Disease d) => Names.Plain(d.Name);

        // ---------------------------------------------------------------- the Duplicant

        /// <summary>The scenario's Duplicant (the loaded copy after a save and load).</summary>
        private static GameObject Duplicant() => ScenarioContext.Get("the Duplicant");

        private static AttributeInstance Morale(GameObject go) => Db.Get().Attributes.QualityOfLife.Lookup(go);

        private static void RemoveTrait(GameObject go, string id)
        {
            Traits traits = go.GetComponent<Traits>();
            Trait trait = traits.TraitList.FirstOrDefault(t => t.Id == id);
            if (trait != null) traits.Remove(trait);
        }

        [Given("the Duplicant has no allergies")]
        public static void NoAllergies()
        {
            ScenarioContext.SetupOnly("removing a trait");
            RemoveTrait(ScenarioContext.Get("the Duplicant"), "Allergies");
        }

        // Traits that change Germ Resistance (TUNING.TRAITS: WeakImmuneSystem, StrongImmuneSystem, and any other trait
        // with a Germ Resistance modifier) change how much a Duplicant absorbs.
        [Given("the Duplicant has an ordinary immune system")]
        public static void OrdinaryImmuneSystem()
        {
            ScenarioContext.SetupOnly("removing traits");
            GameObject go = ScenarioContext.Get("the Duplicant");
            string resistance = Db.Get().Attributes.GermResistance.Id;
            Traits traits = go.GetComponent<Traits>();
            foreach (Trait t in traits.TraitList.Where(t => t.Id == "WeakImmuneSystem" || t.Id == "StrongImmuneSystem"
                         || t.SelfModifiers.Any(m => m.AttributeId == resistance)).ToList())
                traits.Remove(t);
            AttributeInstance r = Db.Get().Attributes.GermResistance.Lookup(go);
            ScenarioContext.Note(go.GetProperName() + ": Germ Resistance " + r.GetTotalValue().ToString("0.##"));
        }

        [Given("the Duplicant is a little tired")]
        public static void ALittleTired()
        {
            ScenarioContext.SetupOnly("tiring a Duplicant");
            AmountInstance stamina = Db.Get().Amounts.Stamina.Lookup(ScenarioContext.Get("the Duplicant"));
            stamina.SetValue(stamina.GetMax() * 0.9f);
        }

        [Given("the Duplicant has the effect {string}")]
        public static void HasEffect(string effect)
        {
            ScenarioContext.SetupOnly("giving an effect");
            ScenarioContext.Get("the Duplicant").GetComponent<Effects>().Add(EffectNamed(effect).Id, true);
        }

        private static Effect EffectNamed(string name)
        {
            Effect e = Db.Get().effects.resources.FirstOrDefault(x => string.Equals(Names.Plain(x.Name), name, StringComparison.OrdinalIgnoreCase))
                ?? Db.Get().effects.TryGet(name);
            if (e == null) throw new StepFailed("no effect called \"" + name + "\"");
            return e;
        }

        [Given("the Duplicant's morale is written down")]
        public static void MoraleNoted()
        {
            ScenarioContext.Values["gb.morale"] = Morale(ScenarioContext.Get("the Duplicant")).GetTotalValue();
        }

        /// <summary>As the options screen does; the run puts the scenario's @option: options back after it.</summary>
        [When("the player turns the option {word} off")]
        public static IEnumerator PlayerTurnsOptionOff(string id)
        {
            AcceptanceMod mod = ScenarioContext.Mod ?? throw new Exception("the mod has no AcceptanceMod class");
            bool was = mod.GetOption(id);
            ScenarioContext.OnCleanup(() => mod.SetOption(id, was));
            mod.SetOption(id, false);
            yield return Kit.Frames(3);
        }

        [Then("the Duplicant gets {int} morale from the effect {string}")]
        public static void MoraleFromEffect(int morale, string effect)
        {
            GameObject go = Duplicant();
            Effect e = EffectNamed(effect);
            Expect.That(go.GetComponent<Effects>().HasEffect(e.Id), go.GetProperName() + " does not have the effect " + Names.Plain(e.Name));
            AttributeInstance attr = Morale(go);
            float from = 0f;
            for (int i = 0; i < attr.Modifiers.Count; i++)
                if (Names.Plain(attr.Modifiers[i].GetDescription()) == Names.Plain(e.Name)) from += attr.Modifiers[i].Value;
            Expect.That(Mathf.Abs(from - morale) < 0.01f, go.GetProperName() + " gets " + from.ToString("0.##") + " morale from " + Names.Plain(e.Name)
                + " (morale " + attr.GetTotalValue().ToString("0.##") + ")");
        }

        [Then("the Duplicant's morale has dropped by {int}")]
        public static void MoraleDropped(int by)
        {
            float before = ScenarioContext.Values.TryGetValue("gb.morale", out object v) ? (float)v
                : throw new Exception("no morale noted: \"Given the Duplicant's morale is written down\" first");
            float now = Morale(Duplicant()).GetTotalValue();
            Expect.That(Mathf.Abs(before - now - by) < 0.01f, "morale went from " + before.ToString("0.##") + " to " + now.ToString("0.##"));
        }

        // ---------------------------------------------------------------- germs

        [Given("the lab's air is {element} with {germ} germs")]
        public static IEnumerator LabAirWithGerms(Element element, Disease germ)
        {
            ScenarioContext.SetupOnly("filling the lab with germs");
            if (!Lab.Exists) throw new Exception("no lab: start the scenario with \"Given a lab\"");
            if (!element.IsGas) throw new Exception(Names.Plain(element.name) + " is not a gas");
            byte idx = Db.Get().Diseases.GetIndex(germ.id);
            var cells = new List<int>();
            for (int y = 1; y < Lab.H - 1; y++)
                for (int x = 1; x < Lab.W - 1; x++)
                {
                    int cell = Lab.Cell(x, y);
                    if (Grid.Solid[cell]) continue;
                    SimMessages.ReplaceElement(cell, element.id, CellEventLogger.Instance.SandBoxTool, 1.2f, 293f, idx, GermsPerCell);
                    cells.Add(cell);
                }
            yield return Wait.Until(() => cells.All(c => Grid.Element[c].id == element.id && Grid.DiseaseIdx[c] == idx), 10f,
                "the lab filled with " + Names.Plain(element.name) + " carrying " + GermName(germ));
        }

        private static AbsorbedGerm Tracked(Disease germ) =>
            Expect.NotNull(AbsorbedGermRules.ForIndex(Db.Get().Diseases.GetIndex(germ.id)), GermName(germ) + " tracked by Germs Absorbed");

        private static AbsorbedGerms Absorbed(GameObject go) =>
            Expect.NotNull(go.GetComponent<AbsorbedGerms>(), "absorbed germs on " + go.GetProperName());

        [Given("the Duplicant has absorbed {germ} to {int} % of its threshold")]
        public static void AbsorbedTo(Disease germ, int percent)
        {
            ScenarioContext.SetupOnly("setting absorbed germs");
            GameObject go = ScenarioContext.Get("the Duplicant");
            AbsorbedGerm g = Tracked(germ);
            // On every Duplicant while the option is on; added here so the control run starts from the same amount.
            AbsorbedGerms a = go.AddOrGet<AbsorbedGerms>();
            float amount = a.Threshold(g) * percent / 100f;
            a.SetAmount(g, amount);
            ScenarioContext.Values["gb.absorbed"] = amount;
            ScenarioContext.Note(go.GetProperName() + ": " + amount.ToString("0") + " " + GermName(germ) + " absorbed of a threshold of " + a.Threshold(g).ToString("0"));
        }

        private static string AbsorbedStatus(GameObject go, Disease germ) =>
            Kit.StatusItems(go).FirstOrDefault(s => s.StartsWith("GravitasToolkitGermsAbsorbed") && s.Contains(GermName(germ)));

        [Then("the Duplicant's status shows absorbed {germ}")]
        public static void StatusShowsAbsorbed(Disease germ)
        {
            GameObject go = Duplicant();
            AbsorbedGerms a = Absorbed(go);
            float amount = a.Amount(Tracked(germ));
            Expect.That(amount >= 1f, go.GetProperName() + " has absorbed no " + GermName(germ));
            Expect.That(AbsorbedStatus(go, germ) != null, go.GetProperName() + " has absorbed " + amount.ToString("0") + " " + GermName(germ)
                + " but its status does not show it; it shows: " + string.Join(" | ", Kit.StatusItems(go).ToArray()));
        }

        [Then("the Duplicant's absorbed {germ} has gone down")]
        public static void AbsorbedWentDown(Disease germ)
        {
            GameObject go = Duplicant();
            float before = (float)ScenarioContext.Values["gb.absorbed"];
            float now = Absorbed(go).Amount(Tracked(germ));
            Expect.That(now < before * 0.999f, go.GetProperName() + "'s absorbed " + GermName(germ) + " went from " + before.ToString("0") + " to " + now.ToString("0"));
        }

        [Then("the Duplicant still has absorbed {germ} to {int} % of its threshold")]
        public static IEnumerator StillAbsorbed(Disease germ, int percent)
        {
            GameObject go = Duplicant();
            AbsorbedGerms a = Absorbed(go);
            AbsorbedGerm g = Tracked(germ);
            float noted = (float)ScenarioContext.Values["gb.absorbed"];
            float amount = a.Amount(g);
            Expect.That(Mathf.Abs(amount - noted) <= noted * 0.02f, go.GetProperName() + " has absorbed " + amount.ToString("0") + " " + GermName(germ)
                + " (" + (amount / a.Threshold(g) * 100f).ToString("0") + " % of its threshold); it had " + noted.ToString("0") + " before the save");
            // The status line follows the amount every second of game time.
            yield return Wait.GameTime(10f, () => AbsorbedStatus(go, germ) != null,
                () => go.GetProperName() + "'s status does not show its absorbed " + GermName(germ) + "; it shows: " + string.Join(" | ", Kit.StatusItems(go).ToArray()));
        }

        [Then("the Duplicant is sick from {germ}")]
        public static void SickFrom(Disease germ)
        {
            GameObject go = Duplicant();
            Sickness sickness = Expect.NotNull(Tracked(germ).Sickness, "an illness for " + GermName(germ));
            Sicknesses sick = go.GetSicknesses();
            Expect.That(sick.Has(sickness), go.GetProperName() + " is not sick with " + Names.Plain(sickness.Name)
                + (sick.IsInfected() ? "; it is sick with " + string.Join(", ", sick.ModifierList.Select(s => Names.Plain(s.Sickness.Name)).ToArray()) : "")
                + "; absorbed " + GermName(germ) + ": " + (go.GetComponent<AbsorbedGerms>() is AbsorbedGerms a ? a.Amount(Tracked(germ)).ToString("0") : "none"));
        }

        // ---------------------------------------------------------------- sleep

        /// <summary>
        /// What a player does to send one Duplicant to bed and get it up: a schedule of its own, all Sleep, then all Work
        /// once it sleeps. The schedule goes after the scenario.
        /// </summary>
        [When("the Duplicant sleeps and wakes up again")]
        public static IEnumerator SleepsAndWakes()
        {
            GameObject go = Duplicant();
            Schedulable sch = go.GetComponent<Schedulable>();
            Schedule s = ScheduleManager.Instance.AddSchedule(Db.Get().ScheduleGroups.allGroups, "Acceptance sleep and wake");
            ScenarioContext.OnCleanup(() => { if (ScheduleManager.Instance.GetSchedules().Contains(s)) ScheduleManager.Instance.DeleteSchedule(s); });
            AllDay(s, Db.Get().ScheduleGroups.Sleep);
            Schedule old = ScheduleManager.Instance.GetSchedule(sch);
            old?.Unassign(sch);
            s.Assign(sch);
            yield return Wait.GameTime(240f, () => go.HasTag(GameTags.Asleep), () => go.GetProperName() + " asleep (stamina "
                + Db.Get().Amounts.Stamina.Lookup(go).value.ToString("0") + ")");
            AllDay(s, Db.Get().ScheduleGroups.Worktime);
            yield return Wait.GameTime(240f, () => !go.HasTag(GameTags.Asleep), () => go.GetProperName() + " awake again (stamina "
                + Db.Get().Amounts.Stamina.Lookup(go).value.ToString("0") + ")");
        }

        private static void AllDay(Schedule s, ScheduleGroup group)
        {
            for (int i = 0; i < s.GetBlocks().Count; i++) s.SetBlockGroup(i, group);
        }

        // ---------------------------------------------------------------- options with a value

        /// <summary>Sets a value option as the options screen does; the first change notes the old value, put back after.</summary>
        internal static void SetValueOption(string property, object value)
        {
            Options o = Options.Instance;
            System.Reflection.PropertyInfo p = typeof(Options).GetProperty(property);
            string key = "gb.option " + property;
            if (!ScenarioContext.Values.ContainsKey(key))
            {
                object old = p.GetValue(o);
                ScenarioContext.Values[key] = old;
                ScenarioContext.OnCleanup(() =>
                {
                    p.SetValue(Options.Instance, old);
                    FeatureRegistry.ApplyOptions();
                });
            }
            p.SetValue(o, Convert.ChangeType(value, p.PropertyType));
            FeatureRegistry.ApplyOptions();
            ScenarioContext.Note(property + " = " + p.GetValue(o));
        }

        [Given("the Printing Pod refund is {int} %")]
        public static void RefundIs(int percent) => SetValueOption(nameof(Options.PrintRefundPercent), percent);

        [Given("the Athletics bonus of a Manual Generator is capped at {int} %")]
        public static void AthleticsCap(int percent) => SetValueOption(nameof(Options.AthleticGeneratorCap), percent);

        [Given("the solid storage multiplier is {float}")]
        public static void SolidMultiplier(float m) => SetValueOption(nameof(Options.StorageCapacitySolid), m);

        /// <summary>The player changes the option in the options screen; the capacities before are noted.</summary>
        [When("the player sets the solid storage multiplier to {float}")]
        public static IEnumerator PlayerSetsSolidMultiplier(float m)
        {
            var before = new Dictionary<string, float>();
            foreach (KeyValuePair<string, GameObject> kv in ScenarioContext.Objects)
                if (kv.Value != null && kv.Value.GetComponent<Storage>() != null) before[kv.Key] = Capacity(kv.Value);
            ScenarioContext.Values["gb.capacity before"] = before;
            SetValueOption(nameof(Options.StorageCapacitySolid), m);
            yield return Kit.Frames(3);
        }

        // ---------------------------------------------------------------- storage

        /// <summary>The capacity the building's side screen shows: its slider's maximum, else its storage's capacity.</summary>
        private static float Capacity(GameObject go)
        {
            IUserControlledCapacity c = go.GetComponent<IUserControlledCapacity>();
            return c != null ? c.MaxCapacity : go.GetComponent<Storage>().capacityKg;
        }

        [Then("the {building} can hold {float} kg")]
        public static void CanHold(BuildingDef def, float kg)
        {
            float cap = Capacity(ScenarioContext.Get("the " + Names.Plain(def.Name)));
            Expect.That(Mathf.Abs(cap - kg) < 0.5f, "the " + Names.Plain(def.Name) + " can hold " + cap.ToString("0.#") + " kg");
        }

        [Then("the {building} can hold {float} kg again")]
        public static void CanHoldAgain(BuildingDef def, float kg)
        {
            string name = "the " + Names.Plain(def.Name);
            var before = ScenarioContext.Values.TryGetValue("gb.capacity before", out object v) ? (Dictionary<string, float>)v
                : throw new Exception("no capacity noted: \"When the player sets the solid storage multiplier to <n>\" first");
            float was = before.TryGetValue(name, out float b) ? b : throw new Exception(name + "'s capacity was not noted");
            float cap = Capacity(ScenarioContext.Get(name));
            Expect.That(Mathf.Abs(cap - kg) < 0.5f && Mathf.Abs(was - kg) >= 0.5f, name + " could hold " + was.ToString("0.#") + " kg and now " + cap.ToString("0.#") + " kg");
        }

        // ---------------------------------------------------------------- the Printing Pod

        [Given("the Printing Pod has Printables waiting")]
        public static IEnumerator PrintablesWaiting()
        {
            ScenarioContext.SetupOnly("readying the Printing Pod");
            Immigration im = Immigration.Instance;
            Expect.That(Components.Telepads.Count > 0, "the colony has no Printing Pod");
            float time = im.timeBeforeSpawn;
            int idx = im.spawnIdx;
            bool available = im.bImmigrantAvailable;
            ScenarioContext.OnCleanup(() =>
            {
                ImmigrantScreen screen = ImmigrantScreen.instance;
                if (screen != null && screen.gameObject.activeSelf)
                {
                    screen.rejectConfirmationScreen.SetActive(false);
                    screen.Show(false);
                }
                Immigration.Instance.timeBeforeSpawn = time;
                Immigration.Instance.spawnIdx = idx;
                Immigration.Instance.bImmigrantAvailable = available;
            });
            im.timeBeforeSpawn = 0f;
            im.bImmigrantAvailable = true;
            ScenarioContext.Note("Printing Pod: " + time.ToString("0") + " s left of print " + idx + " before the scenario");
            yield return Kit.Frames(3);
        }

        /// <summary>The pod's side screen button opens the Printables; Reject All, then the confirmation's button.</summary>
        [When("the player rejects all the Printables")]
        public static IEnumerator RejectAll()
        {
            Telepad pod = Components.Telepads.Items.FirstOrDefault(t => t != null && t.GetMyWorldId() == ClusterManager.Instance.activeWorldId)
                ?? Components.Telepads.Items.First(t => t != null);
            ImmigrantScreen.InitializeImmigrantScreen(pod);
            yield return Kit.Frames(10);
            ImmigrantScreen screen = ImmigrantScreen.instance;
            screen.rejectButton.SignalClick(KKeyCode.Mouse0);
            yield return Kit.Frames(5);
            Expect.That(screen.rejectConfirmationScreen.activeSelf, "Reject All did not ask for a confirmation");
            screen.confirmRejectionBtn.SignalClick(KKeyCode.Mouse0);
            yield return Kit.Frames(5);
        }

        [Then("the next Printables come {int} % sooner")]
        public static void PrintablesSooner(int percent)
        {
            Immigration im = Immigration.Instance;
            Expect.That(!im.ImmigrantsAvailable, "the Printables are still waiting");
            float total = im.GetTotalWaitTime();
            float left = im.GetTimeRemaining();
            Expect.That(Mathf.Abs(left - total * (1f - percent / 100f)) < 5f, "the next Printables come in " + left.ToString("0") + " s of a "
                + total.ToString("0") + " s wait (" + ((1f - left / total) * 100f).ToString("0") + " % sooner)");
        }

        // ---------------------------------------------------------------- power

        private static int PowerCell(GameObject go)
        {
            Building b = go.GetComponent<Building>();
            return b.Def.RequiresPowerOutput ? b.GetPowerOutputCell() : b.GetPowerInputCell();
        }

        /// <summary>A wire along the floor row between the two buildings' power ports, joined as a drag of the wire tool joins it.</summary>
        [Given("the {building} is wired to the {building}")]
        public static IEnumerator WiredTo(BuildingDef from, BuildingDef to)
        {
            ScenarioContext.SetupOnly("laying a wire");
            int a = PowerCell(ScenarioContext.Get("the " + Names.Plain(from.Name)));
            int b = PowerCell(ScenarioContext.Get("the " + Names.Plain(to.Name)));
            Grid.CellToXY(a, out int ax, out int ay);
            Grid.CellToXY(b, out int bx, out int by);
            if (ay != by) throw new Exception("the two power ports are not on one row");
            int x0 = Math.Min(ax, bx), x1 = Math.Max(ax, bx);
            var log = new System.Text.StringBuilder();
            var wires = new List<GameObject>();
            for (int x = x0; x <= x1; x++)
            {
                GameObject w = TestLab.Build(WireConfig.ID, Grid.XYToCell(x, ay), log, "lab floor");
                if (w == null) throw new Exception("could not lay the wire: " + log.ToString().Trim());
                wires.Add(w);
                ScenarioContext.Add("the wire " + wires.Count, w);
            }
            yield return Kit.Frames(3);
            // As the wire tool does: the path's connections first, then each finished segment takes them.
            IUtilityNetworkMgr net = Game.Instance.electricalConduitSystem;
            for (int i = 0; i < wires.Count; i++)
            {
                UtilityConnections c = 0;
                if (i > 0) c |= UtilityConnections.Left;
                if (i < wires.Count - 1) c |= UtilityConnections.Right;
                net.SetConnections(c, Grid.PosToCell(wires[i]), false);
                wires[i].GetComponent<KAnimGraphTileVisualizer>().UpdateConnections(c);
            }
            net.ForceRebuildNetworks();
            yield return Wait.GameTime(2f);
            ushort ca = Game.Instance.circuitManager.GetCircuitID(a), cb = Game.Instance.circuitManager.GetCircuitID(b);
            if (ca == ushort.MaxValue || ca != cb)
                throw new Exception("the wire does not join the " + Names.Plain(from.Name) + " (circuit " + ca + ") to the " + Names.Plain(to.Name) + " (circuit " + cb + ")");
        }

        [Given("the Duplicant has {int} Athletics")]
        public static void HasAthletics(int value)
        {
            ScenarioContext.SetupOnly("setting an attribute");
            GameObject go = ScenarioContext.Get("the Duplicant");
            AttributeLevels levels = go.GetComponent<AttributeLevels>();
            AttributeInstance athletics = Db.Get().Attributes.Athletics.Lookup(go);
            int level = levels.GetLevel(Db.Get().Attributes.Athletics);
            levels.SetLevel(Db.Get().Attributes.Athletics.Id, level + value - Mathf.RoundToInt(athletics.GetTotalValue()));
            levels.SetExperience(Db.Get().Attributes.Athletics.Id, 0f);
            // Running a generator is Operating: a trait or the colony's priorities must not keep it from the job.
            ChoreGroup operating = Db.Get().ChoreGroups.MachineOperating;
            Traits traits = go.GetComponent<Traits>();
            foreach (Trait t in traits.TraitList.Where(t => t.disabledChoreGroups != null && t.disabledChoreGroups.Contains(operating)).ToList())
                traits.Remove(t);
            ChoreConsumer consumer = go.GetComponent<ChoreConsumer>();
            consumer.SetPermittedByUser(operating, true);
            if (consumer.GetPersonalPriority(operating) == 0) consumer.SetPersonalPriority(operating, 3);
            Expect.Equal(value, Mathf.RoundToInt(athletics.GetTotalValue()), go.GetProperName() + "'s Athletics");
        }

        [When("the Duplicant starts running the {building}")]
        public static IEnumerator StartsRunning(BuildingDef def)
        {
            GameObject dupe = Duplicant();
            // A building has several Workables (Deconstructable, Repairable...): the job is the one the Duplicant works on it.
            GameObject building = ScenarioContext.Get("the " + Names.Plain(def.Name));
            WorkerBase worker = dupe.GetComponent<WorkerBase>();
            Func<bool> running = () => { Workable w = worker.GetWorkable(); return w != null && w.gameObject == building && !(w is Deconstructable) && !(w is Repairable); };
            yield return Wait.GameTime(240f, running,
                () => dupe.GetProperName() + " running the " + Names.Plain(def.Name) + "; " + WorkState(building, dupe));
        }

        /// <summary>What decides whether a Duplicant takes the job, for a failure message.</summary>
        private static string WorkState(GameObject work, GameObject dupe)
        {
            var o = new System.Text.StringBuilder();
            Operational op = work.GetComponent<Operational>();
            o.Append("operational ").Append(op != null && op.IsOperational).Append(", active ").Append(op != null && op.IsActive);
            Generator gen = work.GetComponent<Generator>();
            if (gen != null)
            {
                ushort id = gen.CircuitID;
                CircuitManager cm = Game.Instance.circuitManager;
                o.Append(", circuit ").Append(id);
                if (id != ushort.MaxValue)
                    o.Append(" (batteries ").Append(cm.HasBatteries(id)).Append(", lowest battery ").Append(cm.GetMinBatteryPercentFullOnCircuit(id).ToString("0.##"))
                        .Append(", consumers ").Append(cm.HasConsumers(id)).Append(')');
            }
            ManualGenerator manual = work.GetComponent<ManualGenerator>();
            if (manual != null)
                o.Append(manual.worker != null ? ", run by " + manual.worker.GetProperName() : ", not run").Append(", state ").Append(manual.smi != null ? manual.smi.GetCurrentState().name : "none").Append(", errand ").Append(manual.chore != null);
            ChoreDriver driver = dupe.GetComponent<ChoreDriver>();
            o.Append("; the Duplicant does ").Append(driver.HasChore() ? driver.GetCurrentChore().choreType.Id : "nothing");
            return o.ToString();
        }

        [Then("the {building} makes {int} W")]
        public static IEnumerator Makes(BuildingDef def, int watts)
        {
            Generator gen = ScenarioContext.Get("the " + Names.Plain(def.Name)).GetComponent<Generator>();
            // The bonus follows the runner's Athletics on each work tick.
            yield return Wait.GameTime(3f, () => Mathf.Abs(gen.WattageRating - watts) < 0.5f,
                () => "the " + Names.Plain(def.Name) + " makes " + gen.WattageRating.ToString("0.#") + " W");
        }
    }
}
