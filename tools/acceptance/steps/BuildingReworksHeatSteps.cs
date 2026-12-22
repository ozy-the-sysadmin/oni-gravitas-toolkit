// Steps for the Ice-E Fan and Hydrofan specs of BuildingReworks: stored ice, piped liquid of a given temperature, and
// the air a building stands in.
using System;
using System.Collections;
using System.Linq;
using OniTests.Acceptance;
using UnityEngine;

namespace OniTests
{
    public static class BuildingReworksHeatSteps
    {
        private const float Zero = 273.15f;

        private static string NameOf(BuildingDef def) => "the " + Names.Plain(def.Name);

        /// <summary>That building of the scenario; in a launch that loaded another scenario's save, one in the colony.</summary>
        private static GameObject TheBuilding(BuildingDef def)
        {
            string name = NameOf(def);
            if (!ScenarioContext.Objects.ContainsKey(name))
            {
                BuildingComplete found = Components.BuildingCompletes.Items.FirstOrDefault(b => b != null && b.Def == def);
                ScenarioContext.Objects[name] = Expect.NotNull(found, "a " + Names.Plain(def.Name) + " in the colony").gameObject;
            }
            return ScenarioContext.Get(name);
        }

        private static float Held(GameObject go, Element element) => go.GetComponents<Storage>().Sum(s => s.GetMassAvailable(element.tag));

        /// <summary>The mean temperature, in °C, of the gas touching the building: its own cells and one more to each side and above.</summary>
        private static float AirAround(GameObject go)
        {
            Building b = go.GetComponent<Building>();
            Extents e = b.GetExtents();
            float mass = 0f, sum = 0f;
            for (int y = e.y; y <= e.y + e.height; y++)
                for (int x = e.x - 1; x <= e.x + e.width; x++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (!Grid.Element[cell].IsGas) continue;
                    mass += Grid.Mass[cell];
                    sum += Grid.Mass[cell] * Grid.Temperature[cell];
                }
            Expect.That(mass > 0f, "there is no air around the " + Names.Plain(b.Def.Name));
            return sum / mass - Zero;
        }

        private static string Degrees(float celsius) => celsius.ToString("0.0") + " °C";

        /// <summary>
        /// Walls that pass no heat and no backwalls: a plain lab's stone walls and drywall hold far more heat than its air
        /// and lead it to the asteroid, which may be freezing.
        /// </summary>
        [Given("the lab is insulated")]
        public static IEnumerator Insulated()
        {
            ScenarioContext.SetupOnly("insulating a lab");
            for (int y = 0; y < Lab.H; y++)
                for (int x = 0; x < Lab.W; x++)
                {
                    int cell = Lab.Cell(x, y);
                    if (x == 0 || y == 0 || x == Lab.W - 1 || y == Lab.H - 1)
                        SimMessages.ReplaceElement(cell, SimHashes.Unobtanium, CellEventLogger.Instance.SandBoxTool, 1000f, 20f + Zero);
                    else if (Grid.Objects[cell, (int)ObjectLayer.Backwall] != null)
                        Util.KDestroyGameObject(Grid.Objects[cell, (int)ObjectLayer.Backwall]);
                }
            yield return TestLab.RunFor(1f);
            for (int y = 1; y < Lab.H - 1; y++)
                for (int x = 1; x < Lab.W - 1; x++)
                    SimMessages.ReplaceElement(Lab.Cell(x, y), SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1.2f, 20f + Zero);
            yield return TestLab.RunFor(1f);
        }

        [Given("{float} kg of {element} at {int} °C on the lab floor")]
        public static IEnumerator ColdOnFloor(float kg, Element element, int celsius)
        {
            ScenarioContext.SetupOnly("spawning " + element.name);
            Vector3 at = Grid.CellToPosCCC(Lab.NextFloorCell(1), Grid.SceneLayer.Ore);
            ScenarioContext.Add("the " + Names.Plain(element.name), element.substance.SpawnResource(at, kg, celsius + Zero, byte.MaxValue, 0, prevent_merge: true));
            yield return Kit.Frames(3);
        }

        [Given("the {building} holds {float} kg of {element}")]
        public static void Holds(BuildingDef def, float kg, Element element)
        {
            ScenarioContext.SetupOnly("filling a building");
            GameObject go = TheBuilding(def);
            Storage storage = go.GetComponents<ManualDeliveryKG>().First(d => element.HasTag(d.RequestedItemTag) || element.tag == d.RequestedItemTag).DebugStorage;
            float t = element.IsSolid ? Mathf.Min(293.15f, element.highTemp - 20f) : 293.15f;
            storage.Store(element.substance.SpawnResource(go.transform.position, kg, t, byte.MaxValue, 0, prevent_merge: true), hide_popups: true);
        }

        /// <summary>A finished insulated pipe on each port: one always full of that liquid, the other always emptied.</summary>
        [Given("{element} at {int} °C flows through the {building}")]
        public static IEnumerator FlowsThrough(Element element, int celsius, BuildingDef def)
        {
            ScenarioContext.SetupOnly("feeding a building with liquid");
            Building b = TheBuilding(def).GetComponent<Building>();
            int input = b.GetUtilityInputCell(), output = b.GetUtilityOutputCell();
            foreach (int cell in new[] { input, output })
            {
                GameObject pipe = Expect.NotNull(TestLab.Build("InsulatedLiquidConduit", cell, null, "a port"), "a pipe on the port");
                ScenarioContext.Add(cell == input ? "the input pipe" : "the output pipe", pipe);
            }
            ConduitFlow flow = Game.Instance.liquidConduitFlow;
            Action<float> feed = dt =>
            {
                flow.RemoveElement(output, 10f);
                flow.AddElement(input, element.id, 10f, celsius + Zero, byte.MaxValue, 0);
            };
            flow.AddConduitUpdater(feed, ConduitFlowPriority.First);
            ScenarioContext.OnCleanup(() => flow.RemoveConduitUpdater(feed));
            yield return Kit.Frames(5);
        }

        [When("the player sets the {building} to {int} °C")]
        public static IEnumerator SetsTemperature(BuildingDef def, int celsius)
        {
            GameObject go = TheBuilding(def);
            Kit.Select(go);
            yield return Kit.Frames(10);
            Expect.That(Kit.SideScreens().Any(s => s is SingleSliderSideScreen), "the " + Names.Plain(def.Name) + "'s side screen shows no slider");
            go.GetComponent<ISingleSliderControl>().SetSliderValue(celsius, 0);
            Kit.Select(null);
        }

        [Then("the {building} is set to {int} °C")]
        public static void IsSetTo(BuildingDef def, int celsius)
        {
            ISingleSliderControl slider = Expect.NotNull(TheBuilding(def).GetComponent<ISingleSliderControl>(), "a temperature setting on the " + Names.Plain(def.Name));
            Expect.Equal((float)celsius, slider.GetSliderValue(0), "the set temperature");
        }

        [Then("the air around the {building} cools below {int} °C within {int} seconds")]
        public static IEnumerator Cools(BuildingDef def, int celsius, int seconds) => Reaches(def, celsius, seconds, below: true);

        [Then("the air around the {building} warms above {int} °C within {int} seconds")]
        public static IEnumerator Warms(BuildingDef def, int celsius, int seconds) => Reaches(def, celsius, seconds, below: false);

        private static IEnumerator Reaches(BuildingDef def, int celsius, int seconds, bool below)
        {
            GameObject go = TheBuilding(def);
            float start = AirAround(go);
            Expect.That(below ? start > celsius : start < celsius, "the air around the " + Names.Plain(def.Name) + " starts at " + Degrees(start));
            yield return Wait.GameTime(seconds, () =>
            {
                PortRobotSteps.KeepPowered();
                return below ? AirAround(go) < celsius : AirAround(go) > celsius;
            }, () => "the air around the " + Names.Plain(def.Name) + " went from " + Degrees(start) + " to " + Degrees(AirAround(go))
                + " (" + string.Join(", ", Kit.StatusItems(go).ToArray()) + ")");
            ScenarioContext.Note("air: " + Degrees(start) + " to " + Degrees(AirAround(go)));
        }

        [Then("the air around the {building} stays below {int} °C for {int} seconds")]
        public static IEnumerator StaysBelow(BuildingDef def, int celsius, int seconds)
        {
            GameObject go = TheBuilding(def);
            float end = GameClock.Instance.GetTime() + seconds, highest = float.MinValue;
            yield return Wait.GameTime(seconds + 5, () =>
            {
                PortRobotSteps.KeepPowered();
                highest = Mathf.Max(highest, AirAround(go));
                return GameClock.Instance.GetTime() >= end;
            }, "game time to pass");
            Expect.That(highest < celsius, "the air around the " + Names.Plain(def.Name) + " reached " + Degrees(highest));
        }

        [Then("{element} from the {building} lies in the lab within {int} seconds")]
        public static IEnumerator LiesInLab(Element element, BuildingDef def, int seconds)
        {
            GameObject go = TheBuilding(def);
            Func<float> spilled = () =>
            {
                float kg = 0f;
                for (int y = 1; y < Lab.H - 1; y++)
                    for (int x = 1; x < Lab.W - 1; x++)
                        if (Grid.Element[Lab.Cell(x, y)].id == element.id) kg += Grid.Mass[Lab.Cell(x, y)];
                return kg;
            };
            yield return Wait.GameTime(seconds, () => spilled() > 1f,
                () => spilled().ToString("0.0") + " kg of " + Names.Plain(element.name) + " in the lab; " + Held(go, element).ToString("0.0") + " kg still in the " + Names.Plain(def.Name));
        }

        [Then("Duplicants bring the {building} more than {int} kg of {element} within {int} seconds")]
        public static IEnumerator BringMoreThan(BuildingDef def, int kg, Element element, int seconds)
        {
            GameObject go = TheBuilding(def);
            yield return Wait.GameTime(seconds, () => Held(go, element) > kg,
                () => "the " + Names.Plain(def.Name) + " holds " + Held(go, element).ToString("0") + " kg of " + Names.Plain(element.name));
        }

        [Then("the {building} still holds more than {int} kg of {element}")]
        public static void StillHolds(BuildingDef def, int kg, Element element)
        {
            float held = Held(TheBuilding(def), element);
            Expect.That(held > kg, "the " + Names.Plain(def.Name) + " holds " + held.ToString("0") + " kg of " + Names.Plain(element.name));
        }
    }
}
