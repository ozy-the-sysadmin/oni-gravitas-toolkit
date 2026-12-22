// Steps for the settings of the building, storage and supply options (tools/acceptance/SteelLadder.feature,
// AutoEject.feature, StorageCapacity.feature, RefuelWhenDisabled.feature, WasteNot.feature, RandomLooks.feature,
// DrywallHidesPipes.feature): set as the options screen does, put back after the scenario.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GravitasToolkit.Core;
using OniTests.Acceptance;
using UnityEngine;
using Looks = GravitasToolkit.Features.RandomLooks;

namespace OniTests
{
    public static class BuildingSettingsSteps
    {
        private static GameObject The(BuildingDef def) => ScenarioContext.Get("the " + Names.Plain(def.Name));

        private static IEnumerator Set(string property, object value)
        {
            GermBalanceSteps.SetValueOption(property, value);
            yield return Kit.Frames(3);
        }

        // ---------------------------------------------------------------- SteelLadder

        [When("the player sets the Steel Ladder's climbing speed to {float}")]
        public static IEnumerator ClimbingSpeed(float times) => Set(nameof(Options.SteelLadderSpeed), times);

        // ---------------------------------------------------------------- AutoEject

        [Given("the Neural Vacillator is set not to finish by itself")]
        public static IEnumerator VacillatorNotByItself() => Set(nameof(Options.AutoEjectVacillator), false);

        [Given("the Teleporter is set not to send by itself")]
        public static IEnumerator TeleporterNotByItself() => Set(nameof(Options.AutoEjectTeleporter), false);

        [Then("the Neural Vacillator ends the treatment within {int} minute(s) and waits for its button")]
        public static IEnumerator VacillatorWaits(int minutes)
        {
            GeneShuffler vac = ScenarioContext.Get("the Neural Vacillator").GetComponent<GeneShuffler>();
            yield return Wait.GameTime(minutes * 60f, () => vac.WorkComplete || vac.IsConsumed,
                () => "the treatment did not end (the vacillator is in state " + vac.geneShufflerSMI.GetCurrentState().name + ")");
            yield return Wait.GameTime(5f);
            Expect.That(vac.WorkComplete && !vac.IsConsumed, "the vacillator finished without its button being pressed");
        }

        /// <summary>The Teleporter of the ruins is an entity, not a building: placed as the world's generation places it.</summary>
        [Given("a Teleporter in the lab")]
        public static IEnumerator ATeleporter()
        {
            ScenarioContext.SetupOnly("placing a Teleporter");
            GameObject go = TestLab.Spawn(WarpPortalConfig.ID, Lab.NextFloorCell(3), Grid.SceneLayer.Building);
            ScenarioContext.Add("the Teleporter", go);
            ScenarioContext.OnCleanup(() =>
            {
                if (go != null) go.GetComponent<WarpPortal>().CancelAssignment();
            });
            yield return Kit.Frames(5);
        }

        [When("the Duplicant is assigned to the Teleporter")]
        public static IEnumerator AssignToTeleporter()
        {
            MinionIdentity dupe = ScenarioContext.Get("the Duplicant").GetComponent<MinionIdentity>();
            ScenarioContext.Get("the Teleporter").GetComponent<WarpPortal>().assignable.Assign(dupe.assignableProxy.Get());
            yield return Kit.Frames(5);
        }

        [Then("the Duplicant stands on the Teleporter within {int} minute(s) and waits for its button")]
        public static IEnumerator TeleporterWaits(int minutes)
        {
            WarpPortal portal = ScenarioContext.Get("the Teleporter").GetComponent<WarpPortal>();
            yield return Wait.GameTime(minutes * 60f, () => portal.ReadyToWarp || portal.IsConsumed,
                () => "no Duplicant got on the Teleporter (it is in state " + portal.warpPortalSMI.GetCurrentState().name + ")");
            yield return Wait.GameTime(5f);
            Expect.That(portal.ReadyToWarp, "the Teleporter sent the Duplicant without its button being pressed");
        }

        // ---------------------------------------------------------------- StorageCapacity

        [When("the player sets the Conveyor Loader multiplier to {float}")]
        public static IEnumerator LoaderMultiplier(float times) => Set(nameof(Options.StorageCapacityConveyorLoader), times);

        // ---------------------------------------------------------------- RefuelWhenDisabled

        [When("the player turns the supply of switched-off fabricators off")]
        public static IEnumerator FabricatorSupplyOff() => Set(nameof(Options.RefuelWhenDisabledFabricators), false);

        [When("the player turns the supply of switched-off fabricators on")]
        public static IEnumerator FabricatorSupplyOn() => Set(nameof(Options.RefuelWhenDisabledFabricators), true);

        /// <summary>One order of the building's first recipe, as the + button of its side screen queues it.</summary>
        [When("the player queues a recipe at the {building}")]
        public static IEnumerator QueuesRecipe(BuildingDef def)
        {
            ComplexFabricator fabricator = Expect.NotNull(The(def).GetComponent<ComplexFabricator>(), "recipes at the " + Names.Plain(def.Name));
            Expect.That(fabricator.operational.IsOperational, "the " + Names.Plain(def.Name) + " is not running before it is switched off");
            fabricator.IncrementRecipeQueueCount(fabricator.GetRecipes()[0]);
            yield return Kit.Frames(3);
        }

        [Then("the switched-off {building} asks for its ingredients")]
        public static IEnumerator AsksForIngredients(BuildingDef def) => Asks(def, true);

        [Then("the switched-off {building} no longer asks for its ingredients")]
        public static IEnumerator AsksForNoIngredients(BuildingDef def) => Asks(def, false);

        private static IEnumerator Asks(BuildingDef def, bool want)
        {
            ComplexFabricator fabricator = The(def).GetComponent<ComplexFabricator>();
            // The queue is refreshed once a second.
            yield return Wait.GameTime(3f);
            Expect.That(!fabricator.operational.IsOperational, "the " + Names.Plain(def.Name) + " runs");
            Expect.That(fabricator.DebugFetchLists.Count > 0 == want,
                "the switched-off " + Names.Plain(def.Name) + " has " + fabricator.DebugFetchLists.Count + " open ingredient requests");
        }

        // ---------------------------------------------------------------- WasteNot

        [Given("new food storages start at {int} % minimum freshness")]
        public static IEnumerator NewStorageFreshness(int percent) => Set(nameof(Options.WasteNotFreshnessStart), percent);

        // ---------------------------------------------------------------- RandomLooks

        [Given("the Randomise Looks tool leaves out the default look")]
        public static IEnumerator WithoutDefaultLook() => Set(nameof(Options.RandomLooksDefaultLook), false);

        [Given("the Randomise Looks tool gives connected pieces their own looks")]
        public static IEnumerator OwnLooks() => Set(nameof(Options.RandomLooksConnected), false);

        private static string LookOf(GameObject go)
        {
            string look = go.GetComponent<BuildingFacade>().CurrentFacade;
            return string.IsNullOrEmpty(look) ? "DEFAULT_FACADE" : look;
        }

        /// <summary>With the tool already in hand: the same drag over the whole lab again.</summary>
        [Then("{int} more drags of the Randomise Looks tool never give the {building} the default look")]
        public static IEnumerator NeverDefaultLook(int drags, BuildingDef def)
        {
            GameObject go = The(def);
            Vector3 from = Grid.CellToPosCCC(Lab.Cell(1, 1), Grid.SceneLayer.Move);
            Vector3 to = Grid.CellToPosCCC(Lab.Cell(Lab.W - 2, Lab.H - 2), Grid.SceneLayer.Move);
            for (int i = 0; i < drags; i++)
            {
                string was = LookOf(go);
                DragTool tool = Expect.NotNull(PlayerController.Instance.ActiveTool as Looks.RandomLooksTool, "the Randomise Looks tool in hand");
                tool.OnLeftClickDown(from);
                yield return Kit.Frames(2);
                tool.OnMouseMove(to);
                yield return Kit.Frames(2);
                tool.OnLeftClickUp(to);
                yield return Wait.Until(() => LookOf(go) != was, 5f, "another look on the " + Names.Plain(def.Name) + " (it still has " + was + ")");
                Expect.That(LookOf(go) != "DEFAULT_FACADE", "drag " + (i + 1) + " gave the " + Names.Plain(def.Name) + " the default look");
            }
        }

        [Then("the lab's connected Drywall shows several looks")]
        public static IEnumerator DrywallShowsSeveralLooks()
        {
            var looks = new HashSet<string>();
            yield return Wait.Until(() =>
            {
                looks.Clear();
                for (int x = 1; x < Lab.W - 1; x++)
                {
                    GameObject wall = Grid.Objects[Lab.Cell(x, 1), (int)ObjectLayer.Backwall];
                    if (wall != null && wall.GetComponent<BuildingFacade>() != null) looks.Add(LookOf(wall));
                }
                return looks.Count > 1;
            }, 10f, "several looks along the lab's Drywall");
            ScenarioContext.Note("looks along the floor row: " + string.Join(", ", looks.ToArray()));
        }

        // ---------------------------------------------------------------- DrywallHidesPipes

        [When("the player has Drywall hide only pipes and rails")]
        public static IEnumerator HideOnlyPipes() => Set(nameof(Options.DrywallHidesPipesWhat), DrywallCover.PipesAndRails);

        /// <summary>Depth is the z of the position: the smaller, the nearer the camera (Grid.GetLayerZ).</summary>
        [Then("the {building} is drawn in front of the lab's Drywall")]
        public static void DrawnInFrontOfDrywall(BuildingDef def)
        {
            GameObject front = The(def);
            GameObject wall = Expect.NotNull(Grid.Objects[Grid.PosToCell(front), (int)ObjectLayer.Backwall], "Drywall behind the " + Names.Plain(def.Name));
            float zFront = front.transform.GetPosition().z, zWall = wall.transform.GetPosition().z;
            Expect.That(zFront < zWall, "the " + Names.Plain(def.Name) + " is drawn at depth " + zFront.ToString("0.###") + ", behind the Drywall at " + zWall.ToString("0.###"));
        }
    }
}
