// Steps for the door specs (tools/acceptance/RocketHatchAccess.feature, InstantDoorControl.feature): a landed rocket
// with a crew module, its hatches' Boarding Permissions screen, and a door's or building's buttons clicked as the player.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using OniTests.Acceptance;
using UnityEngine;

namespace OniTests
{
    public static class DoorSpecsSteps
    {
        private const string Habitat = "the rocket's crew module";

        private static GameObject Named(string name) => ScenarioContext.Get(name);

        private static string NameOf(BuildingDef def) => "the " + Names.Plain(def.Name);

        private static MinionIdentity Dupe() => Named("the Duplicant").GetComponent<MinionIdentity>();

        private static GameObject Module() => Named(Habitat);

        private static int Inside() => Module().GetComponent<ClustercraftExteriorDoor>().TargetCell();

        private static int Outside() => Module().GetComponent<NavTeleporter>().GetCell();

        // ---------------------------------------------------------------- the rocket

        /// <summary>
        /// A Launch Pad on the surface with a CO2 engine and a Solo Spacefarer Nosecone, placed with Instant Build as a
        /// player in sandbox does, a ladder up to its hatch, and air in the crew module. Removed after (modules, rocket,
        /// pad, ladder), found again after a save and load.
        /// </summary>
        [Given("a landed rocket with a crew module")]
        public static IEnumerator LandedRocket()
        {
            ScenarioContext.SetupOnly("building a rocket");
            if (!DlcManager.FeatureClusterSpaceEnabled()) throw new StepFailed("a rocket with a crew module needs Spaced Out; this colony has none");
            WorldContainer home = ClusterManager.Instance.GetStartWorld();
            if (ClusterManager.Instance.activeWorldId != home.id) ClusterManager.Instance.SetActiveWorld(home.id);
            int surface = ClusterManager.Instance.GetRandomSurfaceCell(home.id, 9);
            if (surface < 0) throw new Exception("no 9-cell stretch of surface under open sky on " + home.GetProperName() + " for a Launch Pad");
            ScenarioContext.OnCleanup(RemoveRocket);
            var log = new System.Text.StringBuilder();
            bool instant = DebugHandler.InstantBuildMode;
            DebugHandler.InstantBuildMode = true;
            try
            {
                GameObject pad = TestLab.Build(LaunchPadConfig.ID, surface, log, "the Launch Pad");
                if (pad == null) throw new Exception("could not place the Launch Pad: " + log.ToString().Trim());
                ScenarioContext.Objects["the Launch Pad"] = pad;
                yield return Kit.Frames(5);
                BuildingDef engineDef = Assets.GetBuildingDef("CO2Engine");
                GameObject engine = Expect.NotNull(pad.GetComponent<LaunchPad>().AddBaseModule(engineDef, engineDef.DefaultElements()), "an engine on the Launch Pad");
                yield return Kit.Frames(5);
                BuildingDef habitatDef = Assets.GetBuildingDef("HabitatModuleSmall");
                GameObject habitat = Expect.NotNull(engine.GetComponent<ReorderableBuilding>().AddModule(habitatDef, habitatDef.DefaultElements()), "a crew module on the engine");
                ScenarioContext.Objects[Habitat] = habitat;
                yield return Kit.Frames(30);
                Expect.That(habitat.GetComponent<ClustercraftExteriorDoor>().HasTargetWorld(), "the crew module has no interior yet");
                Grid.CellToXY(Outside(), out int hx, out int hy);
                Grid.CellToXY(surface, out int px, out int py);
                for (int y = py + 1; y <= hy; y++)
                {
                    GameObject ladder = TestLab.Build("Ladder", Grid.XYToCell(hx - 2, y), log, "a ladder");
                    if (ladder != null) ScenarioContext.Objects["the ladder " + y] = ladder;
                }
                ScenarioContext.Values["dss.pad"] = Grid.XYToCell(px - 3, py + 1);
            }
            finally
            {
                DebugHandler.InstantBuildMode = instant;
            }
            WorldContainer interior = Module().GetComponent<ClustercraftExteriorDoor>().GetTargetWorld();
            for (int x = (int)interior.minimumBounds.x; x <= (int)interior.maximumBounds.x; x++)
                for (int y = (int)interior.minimumBounds.y; y <= (int)interior.maximumBounds.y; y++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (Grid.IsValidCell(cell) && !Grid.Solid[cell] && Grid.Element[cell].id == SimHashes.Vacuum)
                        SimMessages.ReplaceElement(cell, SimHashes.Oxygen, null, 1.5f, 295f, byte.MaxValue, 0);
                }
            yield return Kit.Frames(5);
            ScenarioContext.Note("the rocket: " + Module().GetComponent<RocketModuleCluster>().CraftInterface.GetComponent<Clustercraft>().Name);
        }

        /// <summary>The rocket's modules top down, the rocket, its pad and ladder (their loaded copies after a load).</summary>
        private static void RemoveRocket()
        {
            var doomed = new List<GameObject>();
            if (ScenarioContext.Objects.TryGetValue(Habitat, out GameObject habitat) && habitat != null)
            {
                Clustercraft craft = habitat.GetComponent<RocketModuleCluster>().CraftInterface.GetComponent<Clustercraft>();
                doomed.AddRange(craft.ModuleInterface.ClusterModules.Select(m => m.Get()).Where(m => m != null).Select(m => m.gameObject).Reverse());
                doomed.Add(craft.gameObject);
            }
            foreach (KeyValuePair<string, GameObject> kv in ScenarioContext.Objects.ToList())
                if ((kv.Key == "the Launch Pad" || kv.Key.StartsWith("the ladder ", StringComparison.Ordinal)) && kv.Value != null) doomed.Add(kv.Value);
            foreach (GameObject go in doomed)
                if (go != null) Util.KDestroyGameObject(go);
        }

        /// <summary>A new Duplicant (as "a Duplicant in the lab") moved onto the Launch Pad, at the ladder's foot.</summary>
        [Given("a Duplicant beside the rocket")]
        public static IEnumerator DuplicantBeside()
        {
            yield return LabDupes.New("the Duplicant", 1);
            int cell = ScenarioContext.Values.TryGetValue("dss.pad", out object c) ? (int)c : throw new Exception("no rocket: \"Given a landed rocket with a crew module\" first");
            Dupe().transform.SetPosition(Grid.CellToPosCBC(cell, Grid.SceneLayer.Move));
            yield return Wait.GameTime(2f);
        }

        /// <summary>A new Duplicant taken inside, as the hatch puts one in.</summary>
        [Given("a Duplicant inside the rocket")]
        public static IEnumerator DuplicantInside()
        {
            yield return LabDupes.New("the Duplicant", 1);
            Module().GetComponent<ClustercraftExteriorDoor>().FerryMinion(Dupe().gameObject);
            yield return Wait.GameTime(2f);
        }

        [Given("the Duplicant is the rocket's crew")]
        public static void IsCrew()
        {
            ScenarioContext.SetupOnly("assigning crew");
            AssignmentGroup group = Game.Instance.assignmentManager.assignment_groups[Module().GetComponent<AssignmentGroupController>().AssignmentGroupID];
            MinionAssignablesProxy proxy = Dupe().assignableProxy.Get();
            group.AddMember(proxy);
            ScenarioContext.OnCleanup(() => { if (proxy != null && group.HasMember(proxy)) group.RemoveMember(proxy); });
        }

        // ---------------------------------------------------------------- the Boarding Permissions screen

        /// <summary>Selects the hatch as a click does and returns its door permissions screen.</summary>
        private static IEnumerator OpenScreen(GameObject hatch, AccessControlSideScreen[] screen)
        {
            ClusterManager.Instance.SetActiveWorld(hatch.GetMyWorldId());
            Kit.Focus(hatch);
            Kit.Select(hatch);
            ScenarioContext.OnCleanup(Kit.Deselect);
            yield return Kit.Frames(10);
            screen[0] = Kit.SideScreen<AccessControlSideScreen>();
            Expect.That(screen[0] != null, "selecting " + hatch.GetProperName() + " shows no door permissions screen; its side screens: "
                + string.Join(", ", Kit.SideScreens().Select(s => s.GetType().Name).ToArray()));
        }

        private static HierarchyReferences Row(AccessControlSideScreen screen) =>
            Expect.NotNull(screen.minionIdentityRows.TryGetValue(Dupe().assignableProxy.Get(), out GameObject row) ? row : null,
                "the screen has no row for " + Dupe().GetProperName()).GetComponent<HierarchyReferences>();

        /// <summary>The row's own-rule button when it follows the default, then the arrow (right: board, left: leave).</summary>
        private static IEnumerator Forbid(GameObject hatch, string arrow)
        {
            var screen = new AccessControlSideScreen[1];
            yield return OpenScreen(hatch, screen);
            MultiToggle own = Row(screen[0]).GetReference<MultiToggle>("UseDefaultButton");
            if (own.CurrentState == 1)
            {
                own.onClick();
                yield return Kit.Frames(3);
            }
            Row(screen[0]).GetReference<MultiToggle>(arrow).onClick();
            yield return Kit.Frames(3);
            Expect.Equal(1, Row(screen[0]).GetReference<MultiToggle>(arrow).CurrentState, "the arrow's state after the click (1 = forbidden)");
        }

        private static GameObject InteriorHatch() => Module().GetComponent<ClustercraftExteriorDoor>().GetInteriorDoor().gameObject;

        [Given("the Duplicant may not board the rocket")]
        [When("the player forbids the Duplicant to board the rocket")]
        public static IEnumerator ForbidBoard() => Forbid(Module(), "ToggleRight");

        [When("the player forbids the Duplicant to leave the rocket")]
        public static IEnumerator ForbidLeave() => Forbid(Module(), "ToggleLeft");

        [When("the player forbids the Duplicant to board the rocket from its interior hatch")]
        public static IEnumerator ForbidBoardInside() => Forbid(InteriorHatch(), "ToggleRight");

        [Then("the crew module's screen shows the Duplicant may not board")]
        public static IEnumerator ModuleShowsForbidden()
        {
            var screen = new AccessControlSideScreen[1];
            yield return OpenScreen(Module(), screen);
            Expect.Equal(1, Row(screen[0]).GetReference<MultiToggle>("ToggleRight").CurrentState, "the crew module's boarding arrow for the Duplicant (1 = forbidden)");
        }

        /// <summary>The crew screen's Summon Crew button.</summary>
        [When("the player summons the rocket's crew")]
        public static IEnumerator SummonCrew()
        {
            PassengerRocketModule module = Module().GetComponent<PassengerRocketModule>();
            module.RequestCrewBoard(PassengerRocketModule.RequestCrewState.Request);
            ScenarioContext.OnCleanup(() => { if (module != null) module.RequestCrewBoard(PassengerRocketModule.RequestCrewState.Release); });
            yield return Kit.Frames(3);
        }

        // ---------------------------------------------------------------- paths

        /// <summary>Whether the game finds a path for the Duplicant to the cell now (a fresh search, not a cached probe).</summary>
        private static bool PathTo(int cell)
        {
            Navigator nav = Dupe().GetComponent<Navigator>();
            PathFinder.Path path = default(PathFinder.Path);
            path.nodes = new List<PathFinder.Path.Node>();
            PathFinder.UpdatePath(nav.NavGrid, nav.GetCurrentAbilities(), new PathFinder.PotentialPath(Grid.PosToCell(nav), nav.CurrentNavType, nav.flags),
                PathFinderQueries.cellQuery.Reset(cell), ref path);
            return path.IsValid();
        }

        private static string Where() => Dupe().GetProperName() + " is in world " + Dupe().GetMyWorldId() + " at cell " + Grid.PosToCell(Dupe())
            + " (the rocket's interior is world " + Grid.WorldIdx[Inside()] + ")";

        [Then("the Duplicant cannot get into the rocket")]
        public static IEnumerator CannotBoard()
        {
            yield return Wait.GameTime(2f);
            Expect.That(Dupe().GetMyWorldId() != Grid.WorldIdx[Inside()], "the Duplicant is inside: " + Where());
            Expect.That(!PathTo(Inside()), "the Duplicant still has a path into the rocket: " + Where());
        }

        [Then("the Duplicant can get into the rocket")]
        public static IEnumerator CanBoard()
        {
            yield return Wait.GameTime(2f);
            Expect.That(PathTo(Inside()), "the Duplicant has no path into the rocket: " + Where());
        }

        [Then("the Duplicant cannot get out of the rocket")]
        public static IEnumerator CannotLeave()
        {
            yield return Wait.GameTime(2f);
            Expect.That(Dupe().GetMyWorldId() == Grid.WorldIdx[Inside()], "the Duplicant is not inside: " + Where());
            Expect.That(!PathTo(Outside()), "the Duplicant still has a path out of the rocket: " + Where());
        }

        [Then("the Duplicant boards the rocket within {int} seconds")]
        public static IEnumerator Boards(int seconds)
        {
            yield return Wait.GameTime(seconds, () => Dupe().GetMyWorldId() == Grid.WorldIdx[Inside()], () => "the Duplicant did not board: " + Where());
        }

        // ---------------------------------------------------------------- Instant door control

        /// <summary>The door's setting button in its side screen (Door.QueueStateChange), with the game paused.</summary>
        [When("the player sets the {building} to {word} in its settings")]
        public static IEnumerator SetsDoor(BuildingDef def, string state)
        {
            Door door = Expect.NotNull(Named(NameOf(def)).GetComponent<Door>(), "a door in " + NameOf(def));
            Door.ControlState wanted = (Door.ControlState)Enum.Parse(typeof(Door.ControlState), state == "Open" ? "Opened" : state, true);
            Kit.Pause();
            door.QueueStateChange(wanted);
            ScenarioContext.Values["dss.door"] = wanted;
            yield return Kit.Frames(3);
        }

        [Then("the {building} is set to {word} at once, with no errand")]
        public static void DoorAtOnce(BuildingDef def, string state)
        {
            Door door = Named(NameOf(def)).GetComponent<Door>();
            Door.ControlState wanted = (Door.ControlState)ScenarioContext.Values["dss.door"];
            Expect.That(door.CurrentState == wanted, NameOf(def) + " is still set to " + door.CurrentState + " (asked: " + door.RequestedState
                + (door.changeStateChore != null ? ", an errand waits for a Duplicant" : "") + ")");
            Expect.That(door.changeStateChore == null, NameOf(def) + " has an errand waiting");
        }

        /// <summary>The building's Disable Building button in its menu, with the game paused.</summary>
        [When("the player disables the {building} with its button")]
        public static IEnumerator Disables(BuildingDef def)
        {
            BuildingEnabledButton button = Expect.NotNull(Named(NameOf(def)).GetComponent<BuildingEnabledButton>(), "an enable/disable button on " + NameOf(def));
            Kit.Pause();
            button.OnMenuToggle();
            yield return Kit.Frames(3);
        }

        [Then("the {building} is disabled at once")]
        public static void DisabledAtOnce(BuildingDef def)
        {
            GameObject go = Named(NameOf(def));
            BuildingEnabledButton button = go.GetComponent<BuildingEnabledButton>();
            Expect.That(!button.IsEnabled, NameOf(def) + " is still enabled" + (button.queuedToggle ? " (an errand waits for a Duplicant to disable it)" : ""));
        }
    }
}
