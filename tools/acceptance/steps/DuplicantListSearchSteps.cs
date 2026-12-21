// Steps for DuplicantListSearch (tools/acceptance/DuplicantListSearch.feature): the search field above the lists of
// Duplicants in the door permission, building assignment and rocket crew screens. What a list shows is read from the
// screens' live rows (the row objects active or not), never from pixels.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GravitasToolkit.Features;
using OniTests.Acceptance;
using UnityEngine;


namespace OniTests
{
    public static class DuplicantListSearchSteps
    {
        private const string SearchKey = "dls.search";

        /// <summary>The search field shown on the open details: the crew list's first, as it sits above the others.</summary>
        private static DupeSearchField OpenField()
        {
            List<DupeSearchField> open = DuplicantListSearch.fields.Where(f => f != null && f.gameObject.activeInHierarchy).ToList();
            return open.FirstOrDefault(f => f.Screen is AssignmentGroupControllerSideScreen) ?? open.FirstOrDefault();
        }

        private static DupeSearchField Field()
        {
            DupeSearchField field = OpenField();
            Expect.That(field != null, "the open details show no search field; they show "
                + string.Join(", ", Kit.SideScreens().Select(s => s.GetType().Name).ToArray()));
            return field;
        }

        private static KInputTextField Input(DupeSearchField field) => Expect.NotNull(field.input, "the search field's text box");

        /// <summary>The names of the colony's living Duplicants, as the lists show them.</summary>
        private static List<string> ColonyNames() => Components.MinionAssignablesProxy.Items
            .Where(p => p != null && !p.HasTag(GameTags.Dead) && p.GetTargetGameObject() != null)
            .Select(p => p.GetProperName()).ToList();

        /// <summary>The Duplicants' names of the field's list, each with whether its row is shown.</summary>
        private static List<KeyValuePair<string, bool>> Rows(DupeSearchField field)
        {
            var rows = new List<KeyValuePair<string, bool>>();
            switch (field.Screen)
            {
                case AccessControlSideScreen access:
                    foreach (KeyValuePair<MinionAssignablesProxy, GameObject> row in access.minionIdentityRows)
                        rows.Add(new KeyValuePair<string, bool>(row.Key.GetProperName(), row.Value.activeSelf));
                    break;
                case AssignableSideScreen assignable:
                    foreach (KeyValuePair<IAssignableIdentity, AssignableSideScreenRow> row in assignable.identityRowMap)
                        if (row.Key is MinionAssignablesProxy proxy)
                            rows.Add(new KeyValuePair<string, bool>(proxy.GetProperName(), row.Value.gameObject.activeSelf));
                    break;
                case AssignmentGroupControllerSideScreen crew:
                    // Rows past the ones in use stay inactive with their last Duplicant; only shown rows are compared.
                    foreach (GameObject row in crew.identityRowMap)
                    {
                        IAssignableIdentity who = row.GetComponent<HierarchyReferences>().GetReference<CrewPortrait>("Portrait").identityObject;
                        if (who != null) rows.Add(new KeyValuePair<string, bool>(who.GetProperName(), row.activeSelf));
                    }
                    break;
                default:
                    throw new StepFailed("the search field sits on an unexpected screen: " + field.Screen?.GetType().Name);
            }
            return rows;
        }

        private static string Show(IEnumerable<string> names)
        {
            string all = string.Join(", ", names.ToArray());
            return all.Length == 0 ? "nobody" : all;
        }

        /// <summary>A few letters from one Duplicant's name that some, but not all, of the colony's names hold.</summary>
        private static string PartOfAName(List<string> names)
        {
            foreach (string name in names)
                for (int length = 3; length <= 4; length++)
                    for (int at = 0; at + length <= name.Length; at++)
                    {
                        string part = name.Substring(at, length);
                        if (part.Trim().Length < length) continue;
                        int holding = names.Count(n => DuplicantListSearch.Matches(n, part));
                        if (holding < names.Count) return part.ToLowerInvariant();
                    }
            throw new StepFailed("no few letters tell the colony's Duplicants apart: " + Show(names));
        }

        /// <summary>The habitat module of a rocket on a launch pad, built for the scenario as a player in sandbox does.</summary>
        [Given("a rocket with a habitat module on a launch pad")]
        public static IEnumerator RocketWithHabitat()
        {
            ScenarioContext.SetupOnly("building a rocket");
            if (!DlcManager.FeatureClusterSpaceEnabled()) throw new StepFailed("a rocket with a habitat module needs Spaced Out; this colony has none");
            // The module's interior world stays after its rocket is removed: the save is loaded again after the scenario.
            ScenarioContext.ReloadAfter("a rocket interior was made");
            WorldContainer home = ClusterManager.Instance.GetStartWorld();
            if (ClusterManager.Instance.activeWorldId != home.id) ClusterManager.Instance.SetActiveWorld(home.id);
            int surface = ClusterManager.Instance.GetRandomSurfaceCell(home.id, 9);
            if (surface < 0) throw new StepFailed("no 9-cell stretch of surface under open sky on " + home.GetProperName() + " for a Launch Pad");
            var log = new System.Text.StringBuilder();
            GameObject pad = TestLab.Build(LaunchPadConfig.ID, Grid.OffsetCell(surface, -4, 0), log, "the Launch Pad");
            if (pad == null) throw new StepFailed("could not place the Launch Pad: " + log.ToString().Trim());
            ScenarioContext.Add("the Launch Pad", pad);
            yield return Kit.Frames(5);
            bool instant = DebugHandler.InstantBuildMode;
            DebugHandler.InstantBuildMode = true;
            GameObject habitat;
            try
            {
                BuildingDef engineDef = Assets.GetBuildingDef("CO2Engine");
                GameObject engine = Expect.NotNull(pad.GetComponent<LaunchPad>().AddBaseModule(engineDef, engineDef.DefaultElements()), "the engine on the Launch Pad");
                BuildingDef habitatDef = Assets.GetBuildingDef("HabitatModuleSmall");
                habitat = Expect.NotNull(engine.GetComponent<ReorderableBuilding>().AddModule(habitatDef, habitatDef.DefaultElements()), "the habitat module on the engine");
            }
            finally
            {
                DebugHandler.InstantBuildMode = instant;
            }
            yield return Kit.Frames(30);
            ScenarioContext.Add("the habitat module", habitat);
        }

        [When("the player opens the rocket's crew list")]
        public static IEnumerator OpensCrewList()
        {
            GameObject habitat = ScenarioContext.Get("the habitat module");
            Kit.Focus(habitat);
            Kit.Select(habitat);
            ScenarioContext.OnCleanup(Kit.Deselect);
            yield return Kit.Frames(10);
            AssignPilotAndCrewSideScreen screen = Kit.SideScreen<AssignPilotAndCrewSideScreen>();
            Expect.That(screen != null, "the habitat module's details have no crew screen; they show "
                + string.Join(", ", Kit.SideScreens().Select(s => s.GetType().Name).ToArray()));
            // As the Change Crew button does.
            screen.OnChangeCrewButtonPressed();
            yield return Kit.Frames(10);
            Expect.That(screen.activeChangeCrewSideScreen != null && screen.activeChangeCrewSideScreen.gameObject.activeInHierarchy, "the crew list did not open");
        }

        /// <summary>Types the letters into the field as a keyboard does: the text changes, the field reports it.</summary>
        [When("the player types part of a Duplicant's name in the search field")]
        public static IEnumerator TypesPartOfAName()
        {
            DupeSearchField field = Field();
            string part = PartOfAName(ColonyNames());
            ScenarioContext.Values[SearchKey] = part;
            ScenarioContext.Note("searching for \"" + part + "\" among " + Show(ColonyNames()));
            Input(field).text = part;
            yield return Kit.Frames(3);
        }

        [When("the player clears the search field")]
        public static IEnumerator ClearsField()
        {
            DupeSearchField field = Field();
            KButton clear = Expect.NotNull(field.GetComponentInChildren<KButton>(true), "the search field's clear button");
            clear.SignalClick(KKeyCode.Mouse0);
            yield return Kit.Frames(3);
            Expect.Equal("", Input(field).text, "the search text after the clear button");
        }

        [Then("only the Duplicants whose name holds the search are listed")]
        public static void OnlyMatchingListed()
        {
            string part = ScenarioContext.Values.TryGetValue(SearchKey, out object v) ? (string)v : throw new Exception("nothing was searched");
            List<KeyValuePair<string, bool>> rows = Rows(Field());
            List<string> shown = rows.Where(r => r.Value).Select(r => r.Key).Distinct().OrderBy(n => n).ToList();
            List<string> want = ColonyNames().Where(n => DuplicantListSearch.Matches(n, part)).Distinct().OrderBy(n => n).ToList();
            Expect.That(want.Count > 0, "no Duplicant's name holds \"" + part + "\"");
            Expect.That(shown.SequenceEqual(want), "searching \"" + part + "\" lists " + Show(shown) + "; the names holding it are " + Show(want));
        }

        [Then("every Duplicant is listed")]
        public static void EveryoneListed()
        {
            List<string> shown = Rows(Field()).Where(r => r.Value).Select(r => r.Key).Distinct().OrderBy(n => n).ToList();
            List<string> want = ColonyNames().Distinct().OrderBy(n => n).ToList();
            Expect.That(shown.SequenceEqual(want), "the list shows " + Show(shown) + "; the colony has " + Show(want));
        }

        [Then("the door permission list still shows its section headers")]
        public static void HeadersShown()
        {
            AccessControlSideScreen screen = Expect.NotNull(Field().Screen as AccessControlSideScreen, "the door permission screen");
            var missing = new List<string>();
            if (!screen.standardMinionSectionHeader.activeSelf) missing.Add("Standard");
            if (Game.IsDlcActiveForCurrentSave(DlcManager.DLC3_ID) && !screen.bionicMinionSectionHeader.activeSelf) missing.Add("Bionic");
            if (!screen.robotSectionHeader.activeSelf) missing.Add("Robots");
            Expect.That(missing.Count == 0, "the section headers " + string.Join(", ", missing.ToArray()) + " are hidden");
        }

        /// <summary>The field gets focus as a click in it gives, then the tool's key goes through the game's input.</summary>
        [When("the player presses the Dig tool's key while typing in the search field")]
        public static IEnumerator DigKeyInField()
        {
            DupeSearchField field = Field();
            ScenarioContext.OnCleanup(() =>
            {
                if (UnityEngine.EventSystems.EventSystem.current != null) UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
                if (ToolMenu.Instance != null) { ToolMenu.Instance.ChooseCollection(null); ToolMenu.Instance.ChooseTool(null); }
                if (PlayerController.Instance != null && PlayerController.Instance.ActiveTool != SelectTool.Instance) SelectTool.Instance.Activate();
            });
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(Input(field).gameObject);
            yield return Kit.Frames(3);
            Expect.That(field.editing, "the search field did not take the focus");
            yield return TapDigKey();
        }

        /// <summary>
        /// The G key (Dig) through virtual input, with the virtual mouse held over the middle of the screen meanwhile: in
        /// a background game the harness gives the game focus only while input is simulated, and a lone key tap after
        /// an earlier one can land before that focus.
        /// </summary>
        internal static IEnumerator TapDigKey()
        {
            string centre = "move:" + (Screen.width / 2) + ":" + (Screen.height / 2);
            yield return OniProbe.VirtualInput.RunSequence(new[] { centre, "wait:3", "tap:G", "wait:3", "release" }, new System.Text.StringBuilder());
            yield return Kit.Frames(3);
        }

        [Then("the Dig tool is not picked")]
        public static void DigNotPicked()
        {
            InterfaceTool tool = PlayerController.Instance.ActiveTool;
            Expect.That(!(tool is DigTool), "the key typed in the search field picked the Dig tool");
        }

        [Then("the same key picks the Dig tool once the player leaves the field")]
        public static IEnumerator DigPickedOutside()
        {
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            yield return Kit.Frames(3);
            Expect.That(!OpenField().editing, "the search field still holds the focus");
            yield return TapDigKey();
            InterfaceTool tool = PlayerController.Instance.ActiveTool;
            Expect.That(tool is DigTool, "the key outside the field picked " + (tool == null ? "no tool" : tool.GetType().Name) + ", not the Dig tool");
        }

        [Then("the {building}'s details show no search field")]
        public static void NoField(BuildingDef def)
        {
            Expect.That(OpenField() == null, "the " + Names.Plain(def.Name) + "'s details show a search field with the option off");
        }
    }
}
