// Steps for the reworked Ore Scrubber, Incubator, Steam Engine and Radiation Lamp (tools/acceptance/BuildingReworks*.feature).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GravitasToolkit.Features.BuildingReworks;
using Klei.AI;
using OniTests.Acceptance;
using UnityEngine;

namespace OniTests
{
    public static class BuildingReworksRestSteps
    {
        private static GameObject Named(string name) => ScenarioContext.Get(name);

        private static T Value<T>(string key, string missing) =>
            ScenarioContext.Values.TryGetValue(key, out object v) ? (T)v : throw new Exception(missing);

        private static float Now() => GameClock.Instance.GetTime();

        // ---------------------------------------------------------------- Ore Scrubber

        private static GameObject Scrubber() => Named("the Ore Scrubber");

        [Given("the Ore Scrubber holds {float} kg of Chlorine")]
        public static IEnumerator ScrubberHolds(float kg)
        {
            ScenarioContext.SetupOnly("filling the Ore Scrubber");
            Scrubber().GetComponent<Storage>().AddGasChunk(SimHashes.ChlorineGas, kg, 293f, byte.MaxValue, 0, false);
            yield return Kit.Frames(5);
        }

        private static void Infect(GameObject go, int germs)
        {
            PrimaryElement pe = go.GetComponent<PrimaryElement>();
            pe.AddDisease(Db.Get().Diseases.GetIndex(Db.Get().Diseases.FoodGerms.IdHash), germs, "acceptance");
        }

        [Given("the {element} carries {int} Food Poisoning germs")]
        public static void ElementCarriesGerms(Element element, int germs)
        {
            ScenarioContext.SetupOnly("adding germs");
            Infect(Named("the " + Names.Plain(element.name)), germs);
        }

        [Given("the Duplicant has {int} Food Poisoning germs on its hands")]
        public static void DuplicantHasGerms(int germs)
        {
            ScenarioContext.SetupOnly("adding germs");
            Infect(Named("the Duplicant"), germs);
        }

        private static int Germs(GameObject go) => go.GetComponent<PrimaryElement>().DiseaseCount;

        private static int CarriedGerms(GameObject dupe) =>
            dupe.GetComponent<Storage>().items.Where(i => i != null).Sum(Germs);

        /// <summary>The Duplicant's next stay at the scrubber, with the moments it takes to get in and out (3 seconds more than the cleaning).</summary>
        [Then("the Duplicant scrubs itself and its load clean at the Ore Scrubber in a stay of at most {float} seconds")]
        public static IEnumerator ScrubsClean(float seconds) => Scrubs(seconds, body: true);

        [Then("the Duplicant scrubs only its load clean at the Ore Scrubber in a stay of at most {float} seconds")]
        public static IEnumerator ScrubsLoad(float seconds) => Scrubs(seconds, body: false);

        private static IEnumerator Scrubs(float seconds, bool body)
        {
            GameObject dupe = Named("the Duplicant");
            WorkerBase worker = dupe.GetComponent<WorkerBase>();
            OreScrubber.Work work = Scrubber().GetComponent<OreScrubber.Work>();
            Storage gas = Scrubber().GetComponent<Storage>();
            float before = gas.MassStored();
            yield return Wait.GameTime(120f, () => worker.GetWorkable() == work, () => "the Duplicant never used the Ore Scrubber; it carries " + CarriedGerms(dupe) + " germs", 1);
            float start = Now();
            int load = CarriedGerms(dupe), own = Germs(dupe);
            yield return Wait.GameTime(30f, () => worker.GetWorkable() != work, "the Duplicant is still at the Ore Scrubber", 1);
            float took = Now() - start, used = before - gas.MassStored();
            ScenarioContext.Values["scrub chlorine"] = used;
            ScenarioContext.Note("pass: " + took.ToString("0.00") + " s, chlorine " + (used * 1000f).ToString("0.0") + " g, load " + load + " -> " + CarriedGerms(dupe)
                + " germs, Duplicant " + own + " -> " + Germs(dupe));
            Expect.That(load > 0, "the Duplicant carried no germs to the Ore Scrubber");
            Expect.That(CarriedGerms(dupe) == 0, "the load still has " + CarriedGerms(dupe) + " germs");
            Expect.That(body ? Germs(dupe) == 0 : Germs(dupe) > own / 2, "the Duplicant went from " + own + " to " + Germs(dupe) + " germs");
            Expect.That(took <= seconds, "the pass took " + took.ToString("0.0") + " s");
        }

        [Then("that pass used at most {float} g of Chlorine")]
        public static void PassUsed(float grams)
        {
            float used = Value<float>("scrub chlorine", "no pass measured") * 1000f;
            Expect.That(used > 0f && used <= grams, "the pass used " + used.ToString("0.0") + " g of Chlorine");
        }

        [When("the player sends the Duplicant to the left end of the lab")]
        public static IEnumerator SendLeft()
        {
            Expect.NotNull(Named("the Duplicant").GetSMI<MoveToLocationMonitor.Instance>(), "a Move To order for the Duplicant").MoveToLocation(Lab.Cell(2, 1));
            yield return Kit.Frames(3);
        }

        [Then("the Duplicant gets there within {int} seconds without using the Ore Scrubber")]
        public static IEnumerator WalksPast(int seconds)
        {
            GameObject dupe = Named("the Duplicant");
            WorkerBase worker = dupe.GetComponent<WorkerBase>();
            OreScrubber.Work work = Scrubber().GetComponent<OreScrubber.Work>();
            bool used = false;
            yield return Wait.GameTime(seconds, () =>
            {
                used |= worker.GetWorkable() == work;
                return used || Grid.PosToCell(dupe) == Lab.Cell(2, 1);
            }, "the Duplicant did not reach the left end of the lab", 1);
            Expect.That(!used, "the Duplicant stopped at the Ore Scrubber with nothing germy in hand");
        }

        // ---------------------------------------------------------------- Incubator

        private static EggIncubator Incubator() => Named("the Incubator").GetComponent<EggIncubator>();

        private static GameObject Egg() => Named("the Hatch Egg");

        private static AmountInstance Incubation(GameObject egg) => Db.Get().Amounts.Incubation.Lookup(egg);

        private static IEnumerator RateIs(float times)
        {
            GameObject egg = Egg();
            AmountInstance incubation = Incubation(egg);
            float normal = egg.GetDef<IncubationMonitor.Def>().baseIncubationRate;
            yield return Wait.GameTime(3f);
            float from = incubation.value, start = Now();
            yield return Wait.GameTime(20f);
            float rate = (incubation.value - from) / (Now() - start) / normal;
            ScenarioContext.Note("incubation x" + rate.ToString("0.000") + " of normal; effects: "
                + string.Join(", ", egg.GetComponent<Effects>().effects.Select(e => e.effect.Id).ToArray()));
            Expect.That(Mathf.Abs(rate - times) < 0.05f * times, "the egg incubates at " + rate.ToString("0.00") + " times its normal speed");
        }

        [Then("the Hatch Egg incubates at {float} times its normal speed")]
        public static IEnumerator Incubates(float times) => RateIs(times);

        [When("the Duplicant sings to the Hatch Egg")]
        public static IEnumerator Sings()
        {
            Effects effects = Egg().GetComponent<Effects>();
            yield return Wait.GameTime(120f, () => effects.HasEffect("EggSong"), "no Duplicant sang to the egg");
        }

        private static float SongLeft()
        {
            EffectInstance song = Egg().GetComponent<Effects>().Get("EggSong");
            return song == null ? 0f : song.timeRemaining / 600f;
        }

        [Then("the lullaby lasts {float} more cycle(s)")]
        public static void SongLasts(float cycles)
        {
            float left = SongLeft();
            ScenarioContext.Note("lullaby left: " + left.ToString("0.000") + " cycles");
            Expect.That(left > cycles - 0.05f && left <= cycles + 0.001f, "the lullaby has " + left.ToString("0.00") + " cycles left");
        }

        /// <summary>The side screen's Remove button (ReceptacleSideScreen).</summary>
        [When("the player removes the egg from the Incubator")]
        public static IEnumerator RemovesEgg()
        {
            Incubator().OrderRemoveOccupant();
            yield return Kit.Frames(5);
        }

        [Given("the Hatch Egg is about to hatch")]
        public static void AboutToHatch()
        {
            ScenarioContext.SetupOnly("ageing an egg");
            AmountInstance incubation = Incubation(Egg());
            incubation.SetValue(incubation.GetMax() - 0.01f);
        }

        [When("the egg hatches in the Incubator")]
        public static IEnumerator Hatches()
        {
            EggIncubator incubator = Incubator();
            yield return Wait.GameTime(60f, () => incubator.Occupant != null && incubator.Occupant.HasTag(GameTags.Creature), "no critter hatched in the Incubator");
            ScenarioContext.Add("the hatched critter", incubator.Occupant);
        }

        [Then("the Incubator uses no power for {int} seconds while the critter waits inside")]
        public static IEnumerator UsesNoPower(int seconds)
        {
            EggIncubator incubator = Incubator();
            EnergyConsumer power = incubator.GetComponent<EnergyConsumer>();
            Operational operational = incubator.GetComponent<Operational>();
            GameObject critter = Named("the hatched critter");
            float most = 0f;
            bool ran = false;
            yield return Wait.GameTime(seconds, () =>
            {
                most = Mathf.Max(most, power.WattsUsed);
                ran |= operational.IsActive;
                return false;
            }, (string)null);
            Expect.That(incubator.Occupant == critter, "the critter did not stay in the Incubator");
            Expect.That(most == 0f && !ran, "the Incubator used up to " + most + " W" + (ran ? " and ran" : ""));
        }

        // ---------------------------------------------------------------- Steam Engine

        private const string PadName = "the Launch Pad", EngineName = "the Steam Engine", CraftKey = "brr.rocket";

        private static Clustercraft Rocket()
        {
            string name = Value<string>(CraftKey, "no rocket: \"Given a landed rocket with a Steam Engine\" first");
            return Expect.NotNull(Components.Clustercrafts.Items.FirstOrDefault(c => c != null && c.Name == name), "the rocket " + name);
        }

        private static GameObject SteamEngine(Clustercraft craft) => craft.ModuleInterface.ClusterModules.Select(m => m.Get())
            .First(m => m != null && m.PrefabID() == SteamEngineClusterConfig.ID).gameObject;

        private static void Remove(Clustercraft craft)
        {
            List<GameObject> parts = craft.ModuleInterface.ClusterModules.Select(m => m.Get()).Where(m => m != null).Select(m => m.gameObject).Reverse().ToList();
            parts.Add(craft.gameObject);
            foreach (GameObject part in parts) Util.KDestroyGameObject(part);
        }

        /// <summary>A rocket placed on the Launch Pad with Instant Build, as a player in sandbox does: engine first, nosecone last; its Robo-Pilot has Data Banks.</summary>
        private static IEnumerator BuildRocket(Clustercraft[] built, params string[] modules)
        {
            GameObject pad = Named(PadName);
            bool instant = DebugHandler.InstantBuildMode;
            DebugHandler.InstantBuildMode = true;
            try
            {
                GameObject top = null;
                foreach (string id in modules)
                {
                    BuildingDef def = Assets.GetBuildingDef(id);
                    top = top == null ? pad.GetComponent<LaunchPad>().AddBaseModule(def, def.DefaultElements())
                        : top.GetComponent<ReorderableBuilding>().AddModule(def, def.DefaultElements());
                    if (top == null) throw new Exception("the rocket took no " + Names.Plain(def.Name));
                    yield return Kit.Frames(5);
                }
            }
            finally
            {
                DebugHandler.InstantBuildMode = instant;
            }
            yield return Kit.Frames(20);
            Clustercraft craft = Expect.NotNull(pad.GetComponent<LaunchPad>().LandedRocket, "a rocket on the Launch Pad").CraftInterface.GetComponent<Clustercraft>();
            RoboPilotModule pilot = craft.ModuleInterface.GetRobotPilotModule();
            GameObject banks = TestLab.Spawn(DatabankHelper.TAG.Name, Grid.PosToCell(pad));
            banks.GetComponent<PrimaryElement>().Units = 20f;
            pilot.databankStorage.Store(banks, true);
            yield return Kit.Frames(5);
            built[0] = craft;
        }

        private static IEnumerator BuildPad()
        {
            if (!DlcManager.FeatureClusterSpaceEnabled()) throw new StepFailed("the Steam Engine of Spaced Out needs that DLC; this colony has none");
            WorldContainer home = ClusterManager.Instance.GetStartWorld();
            if (ClusterManager.Instance.activeWorldId != home.id) ClusterManager.Instance.SetActiveWorld(home.id);
            int surface = ClusterManager.Instance.GetRandomSurfaceCell(home.id, 9);
            if (surface < 0) throw new Exception("no 9-cell stretch of surface under open sky on " + home.GetProperName() + " for a Launch Pad");
            var log = new System.Text.StringBuilder();
            GameObject pad = TestLab.Build(LaunchPadConfig.ID, Grid.OffsetCell(surface, -4, 0), log, PadName);
            if (pad == null) throw new Exception("could not place the Launch Pad: " + log.ToString().Trim());
            ScenarioContext.ReloadAfter("a rocket was built");
            ScenarioContext.Add(PadName, pad);
            yield return Kit.Frames(5);
        }

        /// <summary>Measured on the same pad, with the tanks a Petroleum Engine needs, then taken down.</summary>
        [Given("the speed of a rocket with a Petroleum Engine, its two tanks, a Robo-Pilot and a nosecone")]
        public static IEnumerator PetroleumSpeed()
        {
            ScenarioContext.SetupOnly("building a rocket");
            yield return BuildPad();
            var built = new Clustercraft[1];
            yield return BuildRocket(built, KeroseneEngineClusterConfig.ID, LiquidFuelTankClusterConfig.ID, OxidizerTankClusterConfig.ID, RoboPilotModuleConfig.ID, "NoseconeBasic");
            ScenarioContext.Values["brr.petroleum"] = built[0].Speed;
            ScenarioContext.Note("Petroleum rocket: power " + built[0].EnginePower + ", burden " + built[0].TotalBurden + ", speed " + built[0].Speed.ToString("0.000"));
            Remove(built[0]);
            yield return Wait.GameTime(2f);
        }

        [Given("a landed rocket with a Steam Engine, a Robo-Pilot and a nosecone")]
        public static IEnumerator SteamRocket()
        {
            ScenarioContext.SetupOnly("building a rocket");
            if (!ScenarioContext.Objects.ContainsKey(PadName)) yield return BuildPad();
            var built = new Clustercraft[1];
            yield return BuildRocket(built, SteamEngineClusterConfig.ID, RoboPilotModuleConfig.ID, "NoseconeBasic");
            ScenarioContext.Values[CraftKey] = built[0].Name;
            // Resolved when the scenario ends: a load replaces the rocket.
            ScenarioContext.OnCleanup(() =>
            {
                Clustercraft craft = Components.Clustercrafts.Items.FirstOrDefault(c => c != null && c.Name == (string)ScenarioContext.Values[CraftKey]);
                if (craft != null) Remove(craft);
            });
        }

        [Given("its Steam Engine holds {float} kg of Steam at {float} °C")]
        public static IEnumerator EngineHolds(float kg, float celsius)
        {
            ScenarioContext.SetupOnly("filling a rocket");
            SteamEngine(Rocket()).GetComponent<FuelTank>().storage.AddGasChunk(SimHashes.Steam, kg, celsius + 273.15f, byte.MaxValue, 0, false);
            yield return Kit.Frames(5);
        }

        private static IEnumerator Fly()
        {
            Clustercraft craft = Rocket();
            List<AxialI> hexes = AxialUtil.GetRing(craft.Location, 1).Where(h => ClusterGrid.Instance.IsValidCell(h) && ClusterGrid.Instance.GetEntitiesOnCell(h).Count == 0).ToList();
            if (hexes.Count == 0) throw new Exception("no empty hex next to the asteroid");
            ClusterGrid.Instance.GetFOWManager().RevealLocation(hexes[0], 0, 0);
            craft.ModuleInterface.GetClusterDestinationSelector().SetDestination(hexes[0]);
            yield return Kit.Frames(5);
            bool instant = DebugHandler.InstantBuildMode;
            DebugHandler.InstantBuildMode = true;   // skips the launch checklist
            try
            {
                craft.Launch(false);
            }
            finally
            {
                DebugHandler.InstantBuildMode = instant;
            }
            yield return Wait.GameTime(120f, () => craft.Status == Clustercraft.CraftStatus.InFlight, () => "the rocket is " + craft.Status + ", not in flight");
        }

        [Given("the rocket has been launched")]
        public static IEnumerator Launched() => Fly();

        [Given("the Steam left aboard has cooled to {float} °C")]
        public static IEnumerator SteamCooled(float celsius)
        {
            ScenarioContext.SetupOnly("cooling steam");
            foreach (GameObject steam in SteamEngine(Rocket()).GetComponent<FuelTank>().storage.items)
                if (steam != null) steam.GetComponent<PrimaryElement>().Temperature = celsius + 273.15f;
            yield return Wait.GameTime(2f);
        }

        [When("the rocket flies back and lands")]
        public static IEnumerator Lands()
        {
            Clustercraft craft = Rocket();
            LaunchPad pad = Named(PadName).GetComponent<LaunchPad>();
            var selector = craft.GetComponent<RocketClusterDestinationSelector>();
            selector.SetDestination(pad.GetMyWorldLocation());
            selector.SetDestinationPad(pad);
            yield return Wait.GameTime(900f, () => craft.Status == Clustercraft.CraftStatus.Grounded, () => "the rocket is " + craft.Status + " at " + craft.Location);
            yield return Wait.GameTime(3f);
        }

        private static string Describe(Clustercraft craft) => "power " + craft.EnginePower.ToString("0.0") + ", burden " + craft.TotalBurden + ", speed "
            + craft.Speed.ToString("0.000") + ", " + craft.Status + ", steam " + SteamEngine(craft).GetComponent<FuelTank>().storage.MassStored().ToString("0.0") + " kg";

        [Then("the rocket's engine power is {float}")]
        public static void PowerIs(float power)
        {
            Clustercraft craft = Rocket();
            ScenarioContext.Note("the rocket: " + Describe(craft));
            Expect.That(Mathf.Abs(craft.EnginePower - power) < 0.05f, "the rocket's engine power is " + craft.EnginePower);
        }

        [Then("the rocket is slower than the one with the Petroleum Engine")]
        public static void SlowerThanPetroleum()
        {
            float petroleum = Value<float>("brr.petroleum", "no Petroleum Engine rocket measured"), steam = Rocket().Speed;
            Expect.That(steam > 0f && steam < petroleum, "Steam Engine rocket: speed " + steam.ToString("0.000") + ", Petroleum Engine rocket: " + petroleum.ToString("0.000"));
        }

        [Then("a rocket with a Steam Engine is in flight with an engine power of {float}")]
        public static void FlyingWithPower(float power)
        {
            Clustercraft craft = Expect.NotNull(Components.Clustercrafts.Items.FirstOrDefault(c => c != null && c.Status == Clustercraft.CraftStatus.InFlight
                && c.ModuleInterface.ClusterModules.Any(m => m.Get() != null && m.Get().PrefabID() == SteamEngineClusterConfig.ID)), "a rocket with a Steam Engine in flight");
            ScenarioContext.Note("the rocket: " + Describe(craft));
            Expect.That(Mathf.Abs(craft.EnginePower - power) < 0.05f, "its engine power is " + craft.EnginePower);
        }

        // ---------------------------------------------------------------- Radiation Lamp

        private static GameObject Lamp() => Named("the Radiation Lamp");

        [Given("the colony's Radiation Lamp")]
        public static void ColonyLamp() =>
            ScenarioContext.Objects["the Radiation Lamp"] = Expect.NotNull(Kit.FindOne(RadiationLightConfig.ID), "a Radiation Lamp in the colony");

        [Given("a finished Radiation Lamp on the lab's left wall")]
        public static IEnumerator LampOnWall()
        {
            ScenarioContext.SetupOnly("placing a finished building");
            var log = new System.Text.StringBuilder();
            GameObject go = TestLab.Build(RadiationLightConfig.ID, Lab.Cell(1, 2), log, "the lab's left wall");
            if (go == null) throw new Exception("could not place the Radiation Lamp: " + log.ToString().Trim());
            ScenarioContext.Add("the Radiation Lamp", go);
            yield return Kit.Frames(5);
        }

        [Given("the Radiation Lamp holds {float} kg of {element}")]
        public static IEnumerator LampHolds(float kg, Element element)
        {
            ScenarioContext.SetupOnly("filling the Radiation Lamp");
            GameObject lamp = Lamp();
            lamp.GetComponent<Storage>().Store(TestLab.SpawnKg(element.id, Grid.PosToCell(lamp), kg), true);
            yield return Kit.Frames(5);
        }

        /// <summary>A click on the row of the lamp's side screen (FewOptionSideScreen).</summary>
        [Given("the Radiation Lamp is set to burn {element}")]
        [When("the player picks {element} in the Radiation Lamp's side screen")]
        public static IEnumerator Picks(Element element)
        {
            GameObject lamp = Lamp();
            Kit.Focus(lamp);
            Kit.Select(lamp);
            ScenarioContext.OnCleanup(Kit.Deselect);
            yield return Kit.Frames(10);
            FewOptionSideScreen screen = Expect.NotNull(Kit.SideScreen<FewOptionSideScreen>(), "a fuel choice in the Radiation Lamp's side screen");
            Expect.NotNull(screen.rows.TryGetValue(element.tag, out GameObject row) ? row : null, "a row for " + Names.Plain(element.name)).GetComponent<MultiToggle>().onClick();
            yield return Kit.Frames(5);
        }

        [Then("the Radiation Lamp emits {float} rads")]
        public static IEnumerator Emits(float rads)
        {
            GameObject lamp = Lamp();
            RadiationEmitter emitter = lamp.GetComponent<RadiationEmitter>();
            Operational operational = lamp.GetComponent<Operational>();
            yield return Wait.GameTime(120f, () => operational.IsActive, "the Radiation Lamp never lit; status: " + string.Join(" | ", Kit.StatusItems(lamp).ToArray()));
            yield return Wait.GameTime(3f);
            int cell = Grid.OffsetCell(Grid.PosToCell(lamp), 2, 0);
            ScenarioContext.Note("emits " + emitter.emitRads + " rads; two tiles in front: " + Grid.Radiation[cell].ToString("0.0") + " rads/cycle");
            Expect.That(Mathf.Abs(emitter.emitRads - rads) < 0.5f && Grid.Radiation[cell] > 0f, "the Radiation Lamp emits " + emitter.emitRads + " rads, " + Grid.Radiation[cell].ToString("0.0") + " two tiles in front");
        }

        [Then("the {int} tiles in front of the Radiation Lamp get at least {int} lux")]
        public static void Lit(int tiles, int lux)
        {
            int origin = Grid.PosToCell(Lamp());
            int[] light = Enumerable.Range(1, tiles).Select(i => Grid.LightIntensity[Grid.OffsetCell(origin, i, 0)]).ToArray();
            string shown = string.Join(" ", light.Select(l => l.ToString()).ToArray());
            ScenarioContext.Note("lux in front of the lamp: " + shown);
            Expect.That(light.All(l => l >= lux), "lux in front of the lamp: " + shown);
        }

        [Then("the Radiation Lamp shines no light")]
        public static void Dark()
        {
            Light2D light = Lamp().GetComponent<Light2D>();
            Expect.That(light == null || !light.enabled, "the Radiation Lamp still shines light");
        }

        /// <summary>Per 600 s, measured over a minute.</summary>
        [Then("the Radiation Lamp turns {float} kg of {element} into {float} kg of Depleted Uranium per cycle")]
        public static IEnumerator Burns(float used, Element fuel, float waste)
        {
            Storage storage = Lamp().GetComponent<Storage>();
            Tag depleted = SimHashes.DepletedUranium.CreateTag();
            Func<float> depletedNow = () => storage.GetMassAvailable(depleted);
            yield return Wait.GameTime(2f);
            float fuelBefore = storage.GetMassAvailable(fuel.tag), wasteBefore = depletedNow(), start = Now();
            yield return Wait.GameTime(60f);
            float cycles = (Now() - start) / 600f;
            float usedNow = (fuelBefore - storage.GetMassAvailable(fuel.tag)) / cycles, wasteNow = (depletedNow() - wasteBefore) / cycles;
            ScenarioContext.Note("per cycle: " + usedNow.ToString("0.00") + " kg used, " + wasteNow.ToString("0.00") + " kg of Depleted Uranium made");
            Expect.That(Mathf.Abs(usedNow - used) < 0.05f * used && Mathf.Abs(wasteNow - waste) < 0.05f * waste,
                "per cycle the lamp uses " + usedNow.ToString("0.00") + " kg and makes " + wasteNow.ToString("0.00") + " kg");
        }

        /// <summary>All the element lying near the lamp, not stored.</summary>
        [Then("{float} kg of {element} lie by the Radiation Lamp")]
        public static IEnumerator LieByLamp(float kg, Element element)
        {
            Vector3 at = Lamp().transform.position;
            Func<float> loose = () => Components.Pickupables.Items.Where(p => p != null && p.storage == null && p.HasTag(element.tag)
                && (p.transform.position - at).sqrMagnitude < 36f).Sum(p => p.TotalAmount);
            yield return Wait.GameTime(5f, () => Mathf.Abs(loose() - kg) < 0.2f, () => loose().ToString("0.00") + " kg of " + Names.Plain(element.name) + " lie by the lamp");
        }
    }
}
