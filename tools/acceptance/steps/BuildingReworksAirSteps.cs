// Steps for the reworked Algae Terrarium, Algae Distiller and Sublimation Station
// (tools/acceptance/BuildingReworksTerrarium.feature, ...Distiller.feature, ...Sublimation.feature).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OniTests.Acceptance;
using UnityEngine;

namespace OniTests
{
    public static class BuildingReworksAirSteps
    {
        private const string DrainedKey = "rework steps: drained from pipes";

        private static GameObject The(BuildingDef def) => ScenarioContext.Get(PortRobotSteps.NameOf(def));

        private static string Name(Element e) => Names.Plain(e.name);

        private static void Fill(Storage storage, Element element, float kg)
        {
            if (element.IsLiquid) storage.AddLiquid(element.id, kg, 293.15f, byte.MaxValue, 0);
            else if (element.IsGas) storage.AddGasChunk(element.id, kg, 293.15f, byte.MaxValue, 0, false);
            else storage.Store(element.substance.SpawnResource(storage.transform.position, kg, 293.15f, byte.MaxValue, 0, prevent_merge: true), true);
        }

        // ---------------------------------------------------------------- setting the stage

        /// <summary>In a launch that loaded a save another scenario wrote: the first such building of the colony.</summary>
        [Given("the {building} of the loaded colony")]
        public static void OfTheColony(BuildingDef def)
        {
            BuildingComplete found = Components.BuildingCompletes.Items.FirstOrDefault(b => b != null && b.Def == def);
            Expect.That(found != null, "the loaded colony has no " + Names.Plain(def.Name));
            ScenarioContext.Objects[PortRobotSteps.NameOf(def)] = found.gameObject;
        }

        [Given("the {building} of the loaded colony, with a {building} on it")]
        public static void OfTheColony(BuildingDef def, BuildingDef pipe)
        {
            OfTheColony(def);
            GameObject found = PortRobotSteps.PipeOn(The(def).GetComponent<BuildingComplete>(), pipe);
            Expect.That(found != null, "the loaded " + Names.Plain(def.Name) + " has no " + Names.Plain(pipe.Name) + " on it");
            ScenarioContext.Objects[PortRobotSteps.NameOf(pipe)] = found;
        }

        [Given("the {building} has been given {float} kg of {element}")]
        public static IEnumerator HasBeenGiven(BuildingDef def, float kg, Element element)
        {
            ScenarioContext.SetupOnly("filling a building");
            Fill(The(def).GetComponent<Storage>(), element, kg);
            yield return Kit.Frames(3);
        }

        [Given("{float} kg of Polluted Water wait to be emptied from the Algae Terrarium")]
        public static IEnumerator WaitToBeEmptied(float kg)
        {
            ScenarioContext.SetupOnly("filling a building");
            Fill(Tank().pollutedWaterStorage, ElementLoader.FindElementByHash(SimHashes.DirtyWater), kg);
            yield return Kit.Frames(3);
        }

        [Given("the lab holds no air")]
        public static IEnumerator NoAir()
        {
            ScenarioContext.SetupOnly("pumping out the lab");
            var cells = new List<int>();
            for (int y = 1; y < Lab.H - 1; y++)
                for (int x = 1; x < Lab.W - 1; x++)
                {
                    cells.Add(Lab.Cell(x, y));
                    SimMessages.ReplaceElement(Lab.Cell(x, y), SimHashes.Vacuum, CellEventLogger.Instance.SandBoxTool, 0f, 0f);
                }
            yield return Wait.Until(() => cells.All(c => Grid.Element[c].id == SimHashes.Vacuum), 10f, "the lab to be empty of air");
        }

        [Given("{element} stands {int} cells deep in the lab")]
        public static IEnumerator StandsDeep(Element element, int rows)
        {
            ScenarioContext.SetupOnly("pouring " + element.name);
            var cells = new List<int>();
            for (int y = 1; y <= rows; y++)
                for (int x = 1; x < Lab.W - 1; x++)
                {
                    int cell = Lab.Cell(x, y);
                    cells.Add(cell);
                    SimMessages.ReplaceAndDisplaceElement(cell, element.id, CellEventLogger.Instance.SandBoxTool, element.defaultValues.mass, 293.15f);
                }
            yield return Wait.Until(() => cells.All(c => Grid.Element[c].id == element.id), 10f, "the lab's bottom rows to be " + Name(element));
        }

        /// <summary>A vent downstream, as far as the port can tell: the pipe on the liquid output is emptied at every pipe tick. What left counts as made.</summary>
        [Given("the pipe on the {building}'s output is drained")]
        public static void Drained(BuildingDef def)
        {
            ScenarioContext.SetupOnly("draining a pipe");
            ScenarioContext.Values[DrainedKey] = new Drain(PortRobotSteps.NameOf(def));
        }

        private sealed class Drain
        {
            public readonly Dictionary<SimHashes, float> Gone = new Dictionary<SimHashes, float>();
            private readonly string building;
            private ConduitFlow flow;

            public Drain(string building)
            {
                this.building = building;
                Attach();
                ScenarioContext.OnCleanup(() => flow.RemoveConduitUpdater(Empty));
            }

            /// <summary>A load makes new pipes: hooks onto those.</summary>
            public void Attach()
            {
                if (flow == Game.Instance.liquidConduitFlow) return;
                flow = Game.Instance.liquidConduitFlow;
                // After the building's own output: a pipe not empty at the next tick would stop it.
                flow.AddConduitUpdater(Empty, ConduitFlowPriority.LastPostUpdate);
            }

            private void Empty(float dt)
            {
                if (!ScenarioContext.Objects.TryGetValue(building, out GameObject go) || go == null) return;
                ConduitFlow.ConduitContents c = flow.RemoveElement(go.GetComponent<Building>().GetUtilityOutputCell(), 10f);
                if (c.mass > 0f) Gone[c.element] = (Gone.TryGetValue(c.element, out float kg) ? kg : 0f) + c.mass;
            }
        }

        // ---------------------------------------------------------------- what a building uses and makes

        /// <summary>The open cells of the room around the building.</summary>
        private static HashSet<int> Room(GameObject go)
        {
            var seen = new HashSet<int>();
            var open = new Queue<int>();
            open.Enqueue(Grid.PosToCell(go));
            while (open.Count > 0 && seen.Count < 1000)
            {
                int c = open.Dequeue();
                if (!Grid.IsValidCell(c) || Grid.Solid[c] || !seen.Add(c)) continue;
                open.Enqueue(Grid.CellLeft(c));
                open.Enqueue(Grid.CellRight(c));
                open.Enqueue(Grid.CellAbove(c));
                open.Enqueue(Grid.CellBelow(c));
            }
            return seen;
        }

        /// <summary>All of an element in the building, loose or free in its room, and drained from its pipes, in kg.</summary>
        private static float Total(GameObject go, HashSet<int> room, Element element)
        {
            float kg = go.GetComponents<Storage>().Sum(s => s.GetMassAvailable(element.id));
            foreach (int c in room)
                if (Grid.Element[c].id == element.id) kg += Grid.Mass[c];
            foreach (Pickupable p in Components.Pickupables.Items)
                if (p != null && p.storage == null && p.PrimaryElement.ElementID == element.id && room.Contains(Grid.PosToCell(p))) kg += p.PrimaryElement.Mass;
            if (ScenarioContext.Values.TryGetValue(DrainedKey, out object v) && ((Drain)v).Gone.TryGetValue(element.id, out float gone)) kg += gone;
            return kg;
        }

        /// <summary>
        /// Measured over 100 s once it works, by weighing the room before and after: grams per second, negative when used.
        /// Within 6 %, or 3 g/s for small amounts: the building works in one-second steps.
        /// </summary>
        [Then("the {building} makes and uses, in grams a second:")]
        public static IEnumerator MakesAndUses(BuildingDef def, DataTable table)
        {
            const float seconds = 100f;
            // A minimised window waits for the screen: 4 frames a second, and the clock runs too slowly for the wait's limit.
            int vsync = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0;
            ScenarioContext.OnCleanup(() => QualitySettings.vSyncCount = vsync);
            GameObject go = The(def);
            Operational op = go.GetComponent<Operational>();
            if (ScenarioContext.Values.TryGetValue(DrainedKey, out object drain)) ((Drain)drain).Attach();
            yield return Wait.GameTime(40f, () => { PortRobotSteps.KeepPowered(); return op.IsActive; },
                () => "the " + Names.Plain(def.Name) + " does not work; it shows: " + string.Join(" | ", Kit.StatusItems(go).ToArray()));
            yield return Wait.GameTime(5f);
            HashSet<int> room = Room(go);
            var rows = table.Rows.Select(r => new KeyValuePair<Element, float>(Names.Element(r[0]), float.Parse(r[1], CultureInfo.InvariantCulture))).ToList();
            List<float> before = rows.Select(r => Total(go, room, r.Key)).ToList();
            float t0 = GameClock.Instance.GetTime();
            yield return Wait.GameTime(seconds, () => { PortRobotSteps.KeepPowered(); return false; }, (Func<string>)null);
            float elapsed = GameClock.Instance.GetTime() - t0;
            var wrong = new List<string>();
            for (int i = 0; i < rows.Count; i++)
            {
                float rate = (Total(go, room, rows[i].Key) - before[i]) / elapsed * 1000f;
                string line = Name(rows[i].Key) + " " + rate.ToString("0.#", CultureInfo.InvariantCulture) + " g/s";
                ScenarioContext.Note(line + " (wanted " + rows[i].Value.ToString(CultureInfo.InvariantCulture) + ")");
                if (Math.Abs(rate - rows[i].Value) > Math.Max(3f, Math.Abs(rows[i].Value) * 0.06f)) wrong.Add(line + ", not " + rows[i].Value.ToString(CultureInfo.InvariantCulture));
            }
            Expect.That(wrong.Count == 0, "the " + Names.Plain(def.Name) + " made or used " + string.Join("; ", wrong.ToArray())
                + "; it shows: " + string.Join(" | ", Kit.StatusItems(go).ToArray()));
        }

        // ---------------------------------------------------------------- Algae Terrarium

        private static AlgaeHabitat Tank() => ScenarioContext.Get("the Algae Terrarium").GetComponent<AlgaeHabitat>();

        [Then("nothing waits to be emptied from the Algae Terrarium")]
        public static void NothingWaits()
        {
            float kg = Tank().pollutedWaterStorage.MassStored();
            Expect.That(kg <= 0f, kg.ToString("0.##", CultureInfo.InvariantCulture) + " kg wait to be emptied");
        }

        // ---------------------------------------------------------------- Sublimation Station

        [When("the player chooses {element} in the {building}'s side panel")]
        public static IEnumerator Chooses(Element element, BuildingDef def)
        {
            GameObject go = The(def);
            Kit.Focus(go);
            Kit.Select(go);
            ScenarioContext.OnCleanup(Kit.Deselect);
            yield return Kit.Frames(10);
            FewOptionSideScreen screen = Kit.SideScreen<FewOptionSideScreen>();
            Expect.That(screen != null, "the " + Names.Plain(def.Name) + "'s side panel offers no choice; it shows "
                + string.Join(", ", Kit.SideScreens().Select(s => s.GetType().Name).ToArray()));
            Expect.That(screen.rows.TryGetValue(element.tag, out GameObject row), "the side panel does not offer " + Name(element) + " but "
                + string.Join(" | ", Kit.Texts(screen.gameObject).ToArray()));
            row.GetComponent<MultiToggle>().onClick();
            yield return Kit.Frames(5);
        }

        [Then("{float} kg of {element} lie beside the {building}")]
        public static IEnumerator LieBeside(float kg, Element element, BuildingDef def)
        {
            GameObject go = The(def);
            HashSet<int> room = Room(go);
            Func<float> loose = () => Components.Pickupables.Items
                .Where(p => p != null && p.storage == null && p.PrimaryElement.ElementID == element.id && room.Contains(Grid.PosToCell(p))).Sum(p => p.PrimaryElement.Mass);
            yield return Wait.GameTime(5f, () => Mathf.Abs(loose() - kg) < 0.1f * kg,
                () => loose().ToString("0.##", CultureInfo.InvariantCulture) + " kg of " + Name(element) + " lie in the room");
        }

        [Then("the {building} asks for {element} and not for {element}")]
        public static void AsksFor(BuildingDef def, Element wanted, Element other)
        {
            List<Tag> asked = The(def).GetComponents<ManualDeliveryKG>().Where(d => !d.IsPaused).Select(d => d.RequestedItemTag).ToList();
            Expect.That(asked.Contains(wanted.tag) && !asked.Contains(other.tag),
                "the " + Names.Plain(def.Name) + " asks for " + string.Join(", ", asked.Select(t => t.ProperNameStripLink()).ToArray()));
        }
    }
}
