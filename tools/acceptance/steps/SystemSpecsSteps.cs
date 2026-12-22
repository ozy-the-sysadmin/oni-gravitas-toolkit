// Steps for the specs of rooms, rockets and Bionic options (tools/acceptance/<Option>.feature): BottleTransport,
// MoreRooms, GymSchedule, AchievementTracker, RenameAsteroids, ExtraDuplicants, HairstyleContent,
// BionicStressReactions, GermDifficulty, RemoteWork, RocketNotices, SpacePoiInfo.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GravitasToolkit.Core;
using GravitasToolkit.Features;
using Klei.AI;
using Klei.CustomSettings;
using OniTests.Acceptance;
using TUNING;
using UnityEngine;
using UnityEngine.EventSystems;

namespace OniTests
{
    public static class SystemSpecsSteps
    {
        private static string NameOf(BuildingDef def) => "the " + Names.Plain(def.Name);

        private static GameObject Dupe() => ScenarioContext.Get("the Duplicant");

        private static T Value<T>(string key, string missing) =>
            ScenarioContext.Values.TryGetValue(key, out object v) ? (T)v : throw new Exception(missing);

        /// <summary>A finished building at the cell, named in the scenario (deleted after it).</summary>
        private static GameObject Place(string prefabId, int cell, string name)
        {
            var log = new System.Text.StringBuilder();
            GameObject go = TestLab.Build(prefabId, cell, log, name);
            if (go == null) throw new Exception("could not place " + name + ": " + log.ToString().Trim());
            ScenarioContext.Add(name, go);
            return go;
        }

        /// <summary>The next spot on the lab's floor, as "a finished ... in the lab" places buildings.</summary>
        private static GameObject PlaceOnFloor(string prefabId, string name) =>
            Place(prefabId, Lab.NextFloorCell(Assets.GetBuildingDef(prefabId).WidthInCells), name);

        /// <summary>Polls a condition on unscaled time (the game may be paused): UI that refreshes itself.</summary>
        private static IEnumerator UiUntil(Func<bool> cond, float realSeconds)
        {
            float end = Time.realtimeSinceStartup + realSeconds;
            while (!cond() && Time.realtimeSinceStartup < end) yield return null;
        }

        private static void RequireSpacedOut(string what)
        {
            if (!DlcManager.FeatureClusterSpaceEnabled()) throw new StepFailed(what + " needs Spaced Out's starmap; this colony has none");
        }

        private static void RequireBionicColony()
        {
            if (!Game.IsDlcActiveForCurrentSave(DlcManager.DLC3_ID)) throw new Exception("this colony was not started with the Bionic Booster Pack");
        }

        private static string Hex(AxialI h) => "hex " + h.r + "," + h.q;

        /// <summary>Puts the starmap's fog back as it is now when the scenario ends (once per scenario).</summary>
        private static void KeepStarmapFog()
        {
            if (ScenarioContext.Values.ContainsKey("sss.fog")) return;
            var before = new Dictionary<AxialI, float>(ClusterGrid.Instance.GetFOWManager().m_revealPointsByCell);
            ScenarioContext.Values["sss.fog"] = before;
            ScenarioContext.OnCleanup(() =>
            {
                ClusterFogOfWarManager.Instance now = ClusterGrid.Instance?.GetFOWManager();
                if (now == null) return;
                now.m_revealPointsByCell.Clear();
                foreach (KeyValuePair<AxialI, float> kv in before) now.m_revealPointsByCell[kv.Key] = kv.Value;
            });
        }

        // ---------------------------------------------------------------- BottleTransport

        [Given("the Conveyor Loader is set to take {element}")]
        public static void LoaderTakes(Element element)
        {
            ScenarioContext.SetupOnly("setting a filter");
            TreeFilterable filter = Expect.NotNull(ScenarioContext.Get("the Conveyor Loader").GetComponent<TreeFilterable>(), "a filter on the Conveyor Loader");
            filter.AddTagToFilter(element.tag);
        }

        /// <summary>A bottle (a liquid's chunk) or canister (a gas's) stored in the loader, as a delivery leaves it.</summary>
        [Given("the Conveyor Loader holds a {float} kg bottle of {element}")]
        public static IEnumerator LoaderHoldsBottle(float kg, Element element)
        {
            ScenarioContext.SetupOnly("filling the loader");
            GameObject loader = ScenarioContext.Get("the Conveyor Loader");
            loader.GetComponent<TreeFilterable>().AddTagToFilter(element.tag);
            // The filter only lists discovered resources, and a loaded loader drops what its filter no longer offers
            // (TreeFilterable.RemoveIncorrectAcceptedTags on spawn): the player has seen this liquid to choose it.
            DiscoveredResources.Instance.Discover(element.tag, element.materialCategory);
            Storage storage = loader.GetComponent<Storage>();
            GameObject bottle = element.substance.SpawnResource(loader.transform.position, kg, 293.15f, byte.MaxValue, 0, prevent_merge: true);
            storage.Store(bottle, true);
            yield return Kit.Frames(3);
            Expect.That(storage.GetMassAvailable(element.tag) > 0f, "the Conveyor Loader did not keep the bottle of " + Names.Plain(element.name));
        }

        /// <summary>One segment on the building's output port: a Conveyor Loader with nothing there is not functional and asks for nothing.</summary>
        [Given("a single {building} on the {building}'s output")]
        public static IEnumerator SingleConduitOnOutput(BuildingDef conduit, BuildingDef building)
        {
            ScenarioContext.SetupOnly("laying a rail");
            int cell = ScenarioContext.Get(NameOf(building)).GetComponent<Building>().GetUtilityOutputCell();
            Place(conduit.PrefabID, cell, NameOf(conduit));
            yield return Kit.Frames(3);
            Game.Instance.solidConduitSystem.ForceRebuildNetworks();
            Game.Instance.liquidConduitSystem.ForceRebuildNetworks();
            Game.Instance.gasConduitSystem.ForceRebuildNetworks();
            yield return Wait.GameTime(1f);
        }

        /// <summary>
        /// Rail (or pipe) segments along the floor row from one building's output port to the other's input port, joined
        /// as a drag of the build tool joins them.
        /// </summary>
        [Given("a {building} runs from the {building}'s output to the {building}'s input")]
        public static IEnumerator ConduitRuns(BuildingDef conduit, BuildingDef from, BuildingDef to)
        {
            ScenarioContext.SetupOnly("laying a rail");
            int a = ScenarioContext.Get(NameOf(from)).GetComponent<Building>().GetUtilityOutputCell();
            int b = ScenarioContext.Get(NameOf(to)).GetComponent<Building>().GetUtilityInputCell();
            Grid.CellToXY(a, out int ax, out int ay);
            Grid.CellToXY(b, out int bx, out int by);
            if (ay != by) throw new Exception("the output of the " + Names.Plain(from.Name) + " and the input of the " + Names.Plain(to.Name) + " are not on one row");
            IUtilityNetworkMgr net;
            switch (conduit.ObjectLayer)
            {
                case ObjectLayer.SolidConduit: net = Game.Instance.solidConduitSystem; break;
                case ObjectLayer.LiquidConduit: net = Game.Instance.liquidConduitSystem; break;
                case ObjectLayer.GasConduit: net = Game.Instance.gasConduitSystem; break;
                default: throw new Exception("the " + Names.Plain(conduit.Name) + " is not a rail or a pipe");
            }
            int step = bx >= ax ? 1 : -1;
            var segments = new List<GameObject>();
            for (int x = ax; ; x += step)
            {
                segments.Add(Place(conduit.PrefabID, Grid.XYToCell(x, ay), NameOf(conduit) + " " + (segments.Count + 1)));
                if (x == bx) break;
            }
            yield return Kit.Frames(3);
            UtilityConnections back = step > 0 ? UtilityConnections.Left : UtilityConnections.Right;
            UtilityConnections ahead = step > 0 ? UtilityConnections.Right : UtilityConnections.Left;
            for (int i = 0; i < segments.Count; i++)
            {
                UtilityConnections c = 0;
                if (i > 0) c |= back;
                if (i < segments.Count - 1) c |= ahead;
                net.SetConnections(c, Grid.PosToCell(segments[i]), false);
                segments[i].GetComponent<KAnimGraphTileVisualizer>().UpdateConnections(c);
            }
            net.ForceRebuildNetworks();
            yield return Wait.GameTime(1f);
        }

        // ---------------------------------------------------------------- rooms (MoreRooms, GymSchedule)

        private static Room LabRoom() => Game.Instance.roomProber.GetCavityForCell(Lab.Cell(Lab.W / 2, Lab.H - 2))?.room;

        private static string RoomName(Room room) => room == null ? "no room" : "a " + Names.Plain(room.roomType.Name);

        private static bool LabIs(string type, out Room room)
        {
            room = LabRoom();
            return room != null && string.Equals(Names.Plain(room.roomType.Name), type, StringComparison.OrdinalIgnoreCase);
        }

        [Given("two Batteries in the lab")]
        public static IEnumerator TwoBatteries()
        {
            ScenarioContext.SetupOnly("placing batteries");
            PlaceOnFloor(BatteryConfig.ID, "the first Battery");
            PlaceOnFloor(BatteryConfig.ID, "the second Battery");
            yield return Kit.Frames(5);
        }

        /// <summary>
        /// Each generator on a wire of its own: a generator on no circuit is not operational, and is offered no work. The
        /// decoration is a Crown Moulding under the ceiling: an empty Flower Pot is no decor item (PlantablePlot takes the
        /// Decoration tag off it; only a healthy decor plant in it carries the tag).
        /// </summary>
        [Given("two wired Manual Generators and a Crown Moulding in the lab")]
        public static IEnumerator TwoGeneratorsAndMoulding()
        {
            ScenarioContext.SetupOnly("placing generators");
            var generators = new[] { PlaceOnFloor(ManualGeneratorConfig.ID, "the first Manual Generator"), PlaceOnFloor(ManualGeneratorConfig.ID, "the second Manual Generator") };
            Place(CrownMouldingConfig.ID, Lab.Cell(Lab.W / 2, Lab.H - 2), "the Crown Moulding");
            for (int i = 0; i < generators.Length; i++)
                Place(WireConfig.ID, generators[i].GetComponent<Building>().GetPowerOutputCell(), "the wire " + (i + 1));
            Game.Instance.electricalConduitSystem.ForceRebuildNetworks();
            yield return Wait.GameTime(2f);
            foreach (GameObject g in generators)
                Expect.That(g.GetComponent<Generator>().CircuitID != ushort.MaxValue, "a Manual Generator is on no circuit after its wire was laid");
        }

        [Given("the lab has become a {string}")]
        public static IEnumerator LabHasBecome(string type)
        {
            Room room = null;
            yield return Wait.GameTime(60f, () => LabIs(type, out room), () => "the lab is " + RoomName(room) + ", not a " + type);
        }

        [Then("the room overlay shows the lab as a {string} within {int} seconds")]
        public static IEnumerator OverlayShowsLabAs(string type, int seconds)
        {
            Room room = null;
            yield return Wait.GameTime(seconds, () => LabIs(type, out room), () => "the room overlay shows the lab as " + RoomName(room) + WhyNot(type, room));
        }

        /// <summary>For a failure: which of the wanted type's criteria the room misses, and what stands in it.</summary>
        private static string WhyNot(string type, Room room)
        {
            if (room == null) return "";
            RoomType wanted = Db.Get().RoomTypes.resources.FirstOrDefault(t => string.Equals(Names.Plain(t.Name), type, StringComparison.OrdinalIgnoreCase));
            if (wanted == null) return "; no room type is called " + type;
            var criteria = new List<RoomConstraints.Constraint>();
            if (wanted.primary_constraint != null) criteria.Add(wanted.primary_constraint);
            if (wanted.additional_constraints != null) criteria.AddRange(wanted.additional_constraints);
            string missed = string.Join(", ", criteria.Where(c => !c.isSatisfied(room)).Select(c => Names.Plain(c.name)).ToArray());
            string inside = string.Join(", ", room.buildings.Where(b => b != null).GroupBy(b => b.PrefabTag.Name).Select(g => g.Count() + " " + g.Key).ToArray());
            return "; " + room.cavity.NumCells + " cells; " + type + " criteria missed: " + (missed.Length == 0 ? "none" : missed) + "; buildings: " + (inside.Length == 0 ? "none" : inside);
        }

        [When("the player opens the room overlay")]
        public static IEnumerator OpensRoomOverlay()
        {
            InterfaceSpecsSteps.OpenOverlay(OverlayModes.Rooms.ID);
            yield return Kit.Frames(10);
        }

        /// <summary>The legend's rows; each starts with a room type and goes on with its effect ("Latrine - Morale bonus").</summary>
        private static List<string> RoomLegend() =>
            (Expect.NotNull(OverlayLegend.Instance, "the overlay legend").activeUnitObjs ?? new List<GameObject>())
                .Where(u => u != null && u.activeInHierarchy).Select(u => u.GetComponentInChildren<LocText>()).Where(l => l != null)
                .Select(l => Names.Plain(l.text)).ToList();

        private static bool LegendRowIs(string row, string type) =>
            row.StartsWith(type, StringComparison.OrdinalIgnoreCase) && (row.Length == type.Length || !char.IsLetterOrDigit(row[type.Length]));

        /// <summary>A room type of a pack is registered whenever the pack is installed, whatever the colony has.</summary>
        [Given("the game has the {string} room type")]
        public static void GameHasRoomType(string type) =>
            Expect.That(Db.Get().RoomTypes.resources.Any(t => string.Equals(Names.Plain(t.Name), type, StringComparison.OrdinalIgnoreCase)),
                "the game has no " + type + " room type (its pack is not installed, or its setting is off)");

        [Then("the room overlay's legend lists {string}")]
        public static void LegendLists(string type)
        {
            List<string> rows = RoomLegend();
            Expect.That(rows.Any(r => LegendRowIs(r, type)), "the room overlay's legend has no " + type + "; it lists " + string.Join(", ", rows.ToArray()));
        }

        [Then("the room overlay's legend does not list {string}")]
        public static void LegendLacks(string type)
        {
            List<string> rows = RoomLegend();
            Expect.That(rows.Count > 0, "the room overlay's legend is empty");
            Expect.That(!rows.Any(r => LegendRowIs(r, type)), "the room overlay's legend lists " + type + " among " + string.Join(", ", rows.ToArray()));
        }

        [Then("the Batteries in the lab lose half as much charge as other Batteries")]
        public static IEnumerator BatteriesLoseHalf()
        {
            float vanilla = Assets.GetPrefab(BatteryConfig.ID).GetComponent<Battery>().joulesLostPerSecond;
            Battery[] batteries = { ScenarioContext.Get("the first Battery").GetComponent<Battery>(), ScenarioContext.Get("the second Battery").GetComponent<Battery>() };
            yield return Wait.GameTime(30f, () => batteries.All(b => Mathf.Abs(b.joulesLostPerSecond - vanilla * 0.5f) < 0.01f),
                () => "the Batteries in the lab lose " + string.Join(" and ", batteries.Select(b => b.joulesLostPerSecond.ToString("0.###") + " J/s").ToArray())
                    + "; a Battery elsewhere loses " + vanilla.ToString("0.###") + " J/s (the lab is " + RoomName(LabRoom()) + ")");
        }

        [Then("the two Batteries are still there")]
        public static void BatteriesStillThere()
        {
            foreach (string name in new[] { "the first Battery", "the second Battery" })
                Expect.That(ScenarioContext.Objects.TryGetValue(name, out GameObject go) && go != null && go.GetComponent<BuildingComplete>() != null, name + " is gone");
        }

        // ---------------------------------------------------------------- GymSchedule

        private const string LabScheduleName = "Acceptance exercise";
        private const string ExerciseGroupId = "GravitasToolkit_ExerciseTime";
        private const string ExerciseChoreId = "GravitasToolkit_Exercise";

        private static Schedule LabSchedule() =>
            ScheduleManager.Instance.GetSchedules().FirstOrDefault(s => s.name == LabScheduleName) ?? throw new StepFailed("there is no schedule \"" + LabScheduleName + "\"");

        private static string Blocks(Schedule s) =>
            string.Join(",", s.GetBlocks().GroupBy(b => b.GroupId).Select(g => g.Count() + " " + g.Key).ToArray());

        /// <summary>A new schedule with the game's default shifts, the Duplicant moved onto it; deleted after.</summary>
        [Given("the Duplicant has a schedule of its own")]
        public static void ScheduleOfItsOwn()
        {
            ScenarioContext.SetupOnly("adding a schedule");
            Schedulable dupe = Dupe().GetComponent<Schedulable>();
            Schedule old = ScheduleManager.Instance.GetSchedule(dupe);
            Schedule mine = ScheduleManager.Instance.AddSchedule(Db.Get().ScheduleGroups.allGroups, LabScheduleName, false);
            ScenarioContext.OnCleanup(() =>
            {
                Schedule s = ScheduleManager.Instance == null ? null : ScheduleManager.Instance.GetSchedules().FirstOrDefault(x => x.name == LabScheduleName);
                if (s != null) ScheduleManager.Instance.DeleteSchedule(s);
            });
            if (old != null) old.Unassign(dupe);
            mine.Assign(dupe);
        }

        /// <summary>The Schedule screen: the Exercise paint button of the Duplicant's schedule, then every hour of it.</summary>
        [When("the player paints the Duplicant's whole schedule with Exercise")]
        public static IEnumerator PaintsExercise()
        {
            Schedule mine = LabSchedule();
            ScenarioContext.OnCleanup(() => { if (ManagementMenu.Instance != null) ManagementMenu.Instance.CloseAll(); });
            ManagementMenu.Instance.OpenSchedule();
            yield return Kit.Frames(10);
            ScheduleScreen screen = Expect.NotNull(ScheduleScreen.Instance, "the Schedule screen");
            ScheduleScreenEntry entry = screen.scheduleEntries.FirstOrDefault(e => e != null && e.schedule == mine);
            Expect.That(entry != null, "the Schedule screen has no row for the schedule \"" + LabScheduleName + "\"");
            Expect.That(entry.paintButtons.TryGetValue(ExerciseGroupId, out GameObject button) && button != null && button.activeInHierarchy,
                "the Schedule screen offers no Exercise shift; its paint buttons: "
                + string.Join(", ", entry.paintButtons.Where(kv => kv.Value != null && kv.Value.activeInHierarchy).Select(kv => kv.Key).ToArray()));
            button.GetComponent<MultiToggle>().onClick();
            yield return Kit.Frames(2);
            foreach (List<ScheduleBlockButton> row in entry.blockButtonsByTimetableRow.Values.ToList())
                foreach (ScheduleBlockButton block in row)
                    entry.PaintBlock(block);
            yield return Kit.Frames(3);
            Expect.That(mine.GetBlocks().All(b => b.GroupId == ExerciseGroupId), "after painting, the schedule's hours are " + Blocks(mine));
        }

        [Then("the Duplicant exercises on a Manual Generator within {int} minute(s)")]
        public static IEnumerator ExercisesWithin(int minutes)
        {
            GameObject dupe = Dupe();
            ChoreDriver driver = dupe.GetComponent<ChoreDriver>();
            Func<string> doing = () => driver.HasChore() ? driver.GetCurrentChore().choreType.Id : "nothing";
            yield return Wait.GameTime(minutes * 60f, () => doing() == ExerciseChoreId,
                () => dupe.GetProperName() + " does " + doing() + "; the lab is " + RoomName(LabRoom()));
        }

        [Then("the Duplicant's schedule is Exercise all day")]
        public static void ScheduleIsExercise()
        {
            Schedule mine = LabSchedule();
            Expect.That(mine.IsAssigned(Dupe().GetComponent<Schedulable>()), Dupe().GetProperName() + " is no longer on the schedule \"" + LabScheduleName + "\"");
            Expect.That(mine.GetBlocks().All(b => b.GroupId == ExerciseGroupId), "the schedule's hours are " + Blocks(mine));
        }

        // ---------------------------------------------------------------- AchievementTracker

        private const string TrophyButtonName = "GravitasToolkitAchievementTrackerButton";
        private const string AchievementWindowName = "GravitasToolkitAchievementTracker";

        private static GameObject AchievementWindow() =>
            UnityEngine.Object.FindObjectsOfType<KScreen>().Where(s => s != null && s.gameObject.activeInHierarchy && s.gameObject.name.StartsWith(AchievementWindowName))
                .Select(s => s.gameObject).FirstOrDefault();

        private static void CloseAchievements()
        {
            GameObject window = AchievementWindow();
            if (window != null) window.GetComponent<KScreen>().Deactivate();
        }

        private static string TextOf(GameObject row, string child)
        {
            Transform t = row.GetComponentsInChildren<Transform>(false).FirstOrDefault(x => x.name == child);
            LocText text = t == null ? null : t.GetComponentInChildren<LocText>();
            return text == null ? "" : OniProbe.Ui.StripTags(text.text).Trim();
        }

        private static List<GameObject> AchievementRows(GameObject window) =>
            window.GetComponentsInChildren<Transform>(false).Where(t => t.name == "Row").Select(t => t.gameObject).ToList();

        private static bool InProgress(GameObject row) => TextOf(row, "Value").EndsWith("%");

        private static IEnumerator OpenAchievements()
        {
            if (AchievementWindow() != null) yield break;
            TopLeftControlScreen top = Expect.NotNull(TopLeftControlScreen.Instance, "the panel under the colony name");
            Transform button = top.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == TrophyButtonName);
            Expect.That(button != null, "there is no Achievements button under the colony name");
            Expect.That(button.gameObject.activeInHierarchy, "the Achievements button under the colony name is hidden");
            ScenarioContext.OnCleanup(CloseAchievements);
            button.GetComponent<KButton>().SignalClick(KKeyCode.Mouse0);
            yield return UiUntil(() => AchievementWindow() != null, 5f);
            Expect.That(AchievementWindow() != null, "the Achievements window did not open");
        }

        [When("the player clicks the Achievements button under the colony name")]
        public static IEnumerator ClicksTrophy() => OpenAchievements();

        [Then("the Achievements window lists the colony's achievements with their progress")]
        public static IEnumerator WindowLists()
        {
            GameObject window = Expect.NotNull(AchievementWindow(), "the Achievements window");
            var names = new HashSet<string>(Db.Get().ColonyAchievements.resources.Select(a => Names.Plain(a.Name)), StringComparer.OrdinalIgnoreCase);
            Func<bool> listed = () => AchievementRows(window).Any(r => names.Contains(TextOf(r, "Name")) && InProgress(r));
            yield return UiUntil(listed, 10f);
            List<GameObject> rows = AchievementRows(window);
            Expect.That(listed(), "the window shows " + rows.Count + " row(s), none an achievement of the colony with a progress: "
                + string.Join(" | ", rows.Take(6).Select(r => TextOf(r, "Name") + " " + TextOf(r, "Value")).ToArray()));
        }

        /// <summary>One segment of the window's tab bar ("Seg0", "Seg1"...; their parent is "Segments").</summary>
        private static bool IsTab(Transform t) => t.name.Length > 3 && t.name.StartsWith("Seg", StringComparison.Ordinal) && char.IsDigit(t.name[3]);

        [When("the player opens the Achievements window's Not available tab")]
        public static IEnumerator OpensUnavailableTab()
        {
            yield return OpenAchievements();
            // The window keeps its tab for the next time it opens, as a player left it: back to the first tab after.
            ScenarioContext.OnCleanup(() => AchievementTrackerWindow.tab = AchievementTrackerWindow.Tab.InProgress);
            GameObject window = AchievementWindow();
            string label = Names.Plain(AchievementTrackerText.TabUnavailable);
            Func<Transform> tab = () => window.GetComponentsInChildren<Transform>(false)
                .FirstOrDefault(t => IsTab(t) && OniProbe.Ui.StripTags(t.GetComponentInChildren<LocText>()?.text ?? "").Trim().StartsWith(label, StringComparison.Ordinal));
            yield return UiUntil(() => tab() != null, 10f);
            Transform found = tab();
            Expect.That(found != null, "the Achievements window has no \"" + label + "\" tab; its tabs read: "
                + string.Join(" | ", window.GetComponentsInChildren<Transform>(false).Where(t => IsTab(t))
                    .Select(t => OniProbe.Ui.StripTags(t.GetComponentInChildren<LocText>()?.text ?? "").Trim()).ToArray()));
            ExecuteEvents.Execute(found.gameObject, new PointerEventData(UnityEngine.EventSystems.EventSystem.current) { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
            yield return Kit.Frames(5);
        }

        /// <summary>The game registers the achievements of every pack installed; a colony made without one cannot earn them.</summary>
        [Then("the Achievements window shows the achievements of a content pack this colony lacks as needing that pack")]
        public static IEnumerator ShowsPackAchievementsUnavailable()
        {
            GameObject window = Expect.NotNull(AchievementWindow(), "the Achievements window");
            Dictionary<string, string> needs = Db.Get().ColonyAchievements.resources
                .Where(a => DlcManager.IsDlcId(a.dlcIdFrom) && !Game.IsDlcActiveForCurrentSave(a.dlcIdFrom))
                .GroupBy(a => Names.Plain(a.Name), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => DlcManager.GetDlcTitleNoFormatting(g.First().dlcIdFrom), StringComparer.OrdinalIgnoreCase);
            Expect.That(needs.Count > 0, "the game has no achievement of a content pack this colony lacks (this colony has every pack installed)");
            Func<List<GameObject>> packRows = () => AchievementRows(window).Where(r => needs.ContainsKey(TextOf(r, "Name"))).ToList();
            yield return UiUntil(() => packRows().Count > 0, 10f);
            List<GameObject> rows = packRows();
            Expect.That(rows.Count > 0, "the window lists none of the " + needs.Count + " achievements of packs this colony lacks; it shows: "
                + string.Join(" | ", AchievementRows(window).Take(6).Select(r => TextOf(r, "Name") + " " + TextOf(r, "Value")).ToArray()));
            List<string> wrong = rows.Where(r => !TextOf(r, "Value").Contains(needs[TextOf(r, "Name")]))
                .Select(r => TextOf(r, "Name") + ": \"" + TextOf(r, "Value") + "\" (wants " + needs[TextOf(r, "Name")] + ")").ToList();
            Expect.That(wrong.Count == 0, "these rows do not name the pack they need: " + string.Join(" | ", wrong.Take(6).ToArray()));
            ScenarioContext.Note(rows.Count + " pack achievement(s) shown as needing their pack");
        }

        /// <summary>The pin appears when the pointer is over a row in progress; a click on it pins the achievement.</summary>
        [When("the player pins the first achievement in progress")]
        public static IEnumerator PinsFirst()
        {
            yield return OpenAchievements();
            GameObject window = AchievementWindow();
            yield return UiUntil(() => AchievementRows(window).Any(InProgress), 10f);
            GameObject row = AchievementRows(window).FirstOrDefault(InProgress);
            Expect.That(row != null, "the Achievements window lists no achievement in progress");
            string name = TextOf(row, "Name");
            Database.ColonyAchievement achievement = Db.Get().ColonyAchievements.resources.FirstOrDefault(a => string.Equals(Names.Plain(a.Name), name, StringComparison.OrdinalIgnoreCase));
            Expect.That(achievement != null, "the row \"" + name + "\" names no achievement of the game");
            ScenarioContext.Values["sss.pinned achievement"] = achievement.Id;
            ScenarioContext.OnCleanup(() => { if (AchievementTrackerData.Instance != null) AchievementTrackerData.Instance.SetPinned(achievement.Id, false); });
            ExecuteEvents.Execute(row, new PointerEventData(null), ExecuteEvents.pointerEnterHandler);
            yield return Kit.Frames(2);
            Transform pin = row.GetComponentsInChildren<Transform>(false).FirstOrDefault(t => t.name == "Pin");
            Expect.That(pin != null, "the row \"" + name + "\" shows no pin with the pointer over it");
            ExecuteEvents.Execute(pin.gameObject, new PointerEventData(null) { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
            yield return Kit.Frames(2);
            Expect.That(AchievementTrackerData.Instance != null && AchievementTrackerData.Instance.IsPinned(achievement.Id), "\"" + name + "\" is not pinned after a click on its pin");
        }

        [Then("that achievement is still pinned")]
        public static void StillPinned()
        {
            string id = Value<string>("sss.pinned achievement", "no achievement was pinned: \"When the player pins the first achievement in progress\" first");
            AchievementTrackerData data = Expect.NotNull(AchievementTrackerData.Instance, "the colony's achievement pins");
            Expect.That(data.IsPinned(id), id + " is not pinned; the pins are: " + (data.PinnedIds.Count == 0 ? "none" : string.Join(", ", data.PinnedIds.ToArray())));
        }

        // ---------------------------------------------------------------- RenameAsteroids

        private static WorldContainer HomeAsteroid()
        {
            GameObject pod = Kit.FindOne("Headquarters") ?? Kit.FindOne("HeadquartersComplete");
            int id = pod != null ? pod.GetMyWorldId() : ClusterManager.Instance.activeWorldId;
            return Expect.NotNull(ClusterManager.Instance.GetWorld(id), "the colony's asteroid");
        }

        private static void CloseStarmap()
        {
            if (ManagementMenu.Instance != null) ManagementMenu.Instance.CloseClusterMap();
            Kit.Deselect();
        }

        /// <summary>Opens the starmap and selects the entity on it, as a click there does.</summary>
        private static IEnumerator SelectOnStarmap(KSelectable selectable)
        {
            ScenarioContext.OnCleanup(CloseStarmap);
            ManagementMenu.Instance.OpenClusterMap();
            yield return Kit.Frames(10);
            ClusterMapSelectTool.Instance.Select(selectable, true);
            yield return Kit.Frames(10);
            Expect.That(DetailsScreen.Instance != null && DetailsScreen.Instance.target == selectable.gameObject,
                "the details show " + (DetailsScreen.Instance == null || DetailsScreen.Instance.target == null ? "nothing" : DetailsScreen.Instance.target.GetProperName())
                + ", not " + selectable.GetProperName());
        }

        private static void ResetAsteroidName(int worldId)
        {
            WorldContainer world = ClusterManager.Instance == null ? null : ClusterManager.Instance.GetWorld(worldId);
            AsteroidNameHolder holder = world == null ? null : world.GetComponent<AsteroidNameHolder>();
            if (holder != null) holder.SetCustomName("");
        }

        /// <summary>The pencil of the details' title bar, the name typed, Enter.</summary>
        [When("the player renames the colony's asteroid {string} on the starmap")]
        public static IEnumerator RenamesAsteroid(string name)
        {
            RequireSpacedOut("renaming an asteroid");
            WorldContainer world = HomeAsteroid();
            int id = world.id;
            ScenarioContext.Values["sss.asteroid"] = id;
            ScenarioContext.OnCleanup(() => ResetAsteroidName(id));
            yield return SelectOnStarmap(world.GetComponent<KSelectable>());
            EditableTitleBar title = DetailsScreen.Instance.TabTitle;
            Expect.That(title.editNameButton != null && title.editNameButton.gameObject.activeInHierarchy, "the asteroid's name has no pencil to rename it");
            title.editNameButton.SignalClick(KKeyCode.Mouse0);
            yield return Kit.Frames(3);
            title.inputField.text = name;
            title.inputField.onEndEdit.Invoke(name);
            yield return Kit.Frames(3);
        }

        [Then("the colony's asteroid is called {string}")]
        public static void AsteroidCalled(string name)
        {
            int id = Value<int>("sss.asteroid", "no asteroid was renamed");
            WorldContainer world = Expect.NotNull(ClusterManager.Instance.GetWorld(id), "the colony's asteroid");
            string listed = world.GetComponent<AsteroidGridEntity>().Name, shown = Names.Plain(world.GetProperName());
            Expect.That(listed == name && shown == name,
                "the asteroid is called \"" + listed + "\" in the asteroid list and \"" + shown + "\" on the starmap");
        }

        // ---------------------------------------------------------------- ExtraDuplicants

        private static string HairOf(GameObject dupe)
        {
            Accessory hair = dupe.GetComponent<Accessorizer>().GetAccessory(Db.Get().AccessorySlots.Hair);
            return hair == null ? "none" : hair.Id;
        }

        /// <summary>What the Printing Pod does for each Duplicant card it offers.</summary>
        [When("the player looks through {int} Duplicant offers at the Printing Pod")]
        public static void LooksThroughOffers(int n)
        {
            var offers = new List<Personality>();
            for (int i = 0; i < n; i++) offers.Add(new MinionStartingStats(GameTags.Minions.Models.Standard, false).personality);
            ScenarioContext.Values["sss.offers"] = offers;
        }

        [Then("some of the offers are the mod's new Duplicants")]
        public static void SomeOffersAreNew()
        {
            List<Personality> offers = Value<List<Personality>>("sss.offers", "no offers were looked at");
            List<Personality> ours = offers.Where(HairstyleContentLoader.IsBuiltIn).ToList();
            Expect.That(ours.Count > 0, "none of the " + offers.Count + " offers is one of the new Duplicants; they were "
                + string.Join(", ", offers.Select(p => Names.Plain(p.Name)).Distinct().ToArray()));
            ScenarioContext.Note(ours.Count + " of " + offers.Count + " offers were new Duplicants: " + string.Join(", ", ours.Select(p => Names.Plain(p.Name)).Distinct().ToArray()));
        }

        /// <summary>As LabDupes.New, with that personality: no trait of its own, fed and rested, named "the Duplicant".</summary>
        [Given("the new Duplicant {word} in the lab")]
        public static IEnumerator NewDuplicantNamed(string name) =>
            PrintInLab(p => HairstyleContentLoader.IsBuiltIn(p) && string.Equals(Names.Plain(p.Name), name, StringComparison.OrdinalIgnoreCase),
                "none of the mod's new Duplicants is called " + name);

        private static IEnumerator PrintInLab(Func<Personality, bool> which, string missing)
        {
            ScenarioContext.SetupOnly("printing a Duplicant");
            if (!Lab.Exists) throw new Exception("no lab: start the scenario with \"Given a lab\"");
            Personality personality = Db.Get().Personalities.resources.FirstOrDefault(which) ?? throw new Exception(missing);
            var stats = new MinionStartingStats(personality);
            stats.Traits.RemoveRange(1, stats.Traits.Count - 1);
            GameObject prefab = Assets.GetPrefab(BaseMinionConfig.GetMinionIDForModel(personality.model));
            GameObject go = Util.KInstantiate(prefab);
            go.name = prefab.name;
            Immigration.Instance.ApplyDefaultPersonalPriorities(go);
            go.transform.SetLocalPosition(Grid.CellToPosCBC(Lab.Cell(Lab.W - 2, 1), Grid.SceneLayer.Move));
            go.SetActive(true);
            stats.Apply(go);
            ScenarioContext.Add("the Duplicant", go);
            yield return Kit.Frames(5);
            TestLab.FillDupe(go.GetComponent<MinionIdentity>());
            ScenarioContext.Values["sss.hair"] = HairOf(go);
            ScenarioContext.Note("the Duplicant: " + go.GetProperName() + ", hair " + HairOf(go));
        }

        [Then("the Duplicant is still {word} with its new hairstyle")]
        public static void StillWithHair(string name)
        {
            GameObject go = Dupe();
            MinionIdentity identity = go.GetComponent<MinionIdentity>();
            Personality personality = Db.Get().Personalities.TryGet(identity.personalityResourceId);
            Expect.That(personality != null && HairstyleContentLoader.IsBuiltIn(personality) && string.Equals(Names.Plain(personality.Name), name, StringComparison.OrdinalIgnoreCase),
                go.GetProperName() + " has the personality " + (personality == null ? "none" : Names.Plain(personality.Name) + " (" + personality.Id + ")"));
            string hair = Value<string>("sss.hair", "the Duplicant's hairstyle was not noted");
            Expect.Equal(hair, HairOf(go), go.GetProperName() + "'s hairstyle");
        }

        // ---------------------------------------------------------------- HairstyleContent

        /// <summary>The hairstyle and the anim of the acceptance runs' content mod (tools/acceptance/mods/HairstyleTestPack).</summary>
        private const string TestPackHair = "hair_acceptance", TestPackAnim = "acceptance_hair";

        /// <summary>A Duplicant another mod's personalities.json adds (not one of this mod's own, Extra Duplicants).</summary>
        private static bool FromHairstyleMod(Personality p) =>
            p != null && HairstyleContentLoader.IsContentPersonality(p) && !HairstyleContentLoader.IsBuiltIn(p);

        private static string HairstyleOf(Personality p) =>
            Db.Get().AccessorySlots.Hair.Lookup(MinionStartingStats.CreateBodyData(p).hair)?.Id ?? "none";

        [Then("some of the offers are the hairstyle mod's Duplicants, wearing its hairstyle")]
        public static void SomeOffersFromHairstyleMod()
        {
            List<Personality> offers = Value<List<Personality>>("sss.offers", "no offers were looked at");
            List<Personality> theirs = offers.Where(FromHairstyleMod).ToList();
            Expect.That(theirs.Count > 0, "none of the " + offers.Count + " offers is a Duplicant of the hairstyle mod (loaded: "
                + string.Join(", ", HairstyleContentLoader.Packs.Select(p => "'" + p.Title + "' " + p.PersonalityCount + " Duplicant(s), " + p.HairstyleCount + " hairstyle(s)").ToArray()) + ")");
            foreach (Personality p in theirs.Distinct())
                Expect.Equal(TestPackHair, HairstyleOf(p), Names.Plain(p.Name) + "'s hairstyle");
            ScenarioContext.Note(theirs.Count + " of " + offers.Count + " offers were the hairstyle mod's Duplicant " + Names.Plain(theirs[0].Name));
        }

        /// <summary>As LabDupes.New, with that personality: no trait of its own, fed and rested, named "the Duplicant".</summary>
        [Given("the hairstyle mod's Duplicant {word} in the lab")]
        public static IEnumerator HairstyleModDuplicant(string name) =>
            PrintInLab(p => FromHairstyleMod(p) && string.Equals(Names.Plain(p.Name), name, StringComparison.OrdinalIgnoreCase),
                "none of the hairstyle mod's Duplicants is called " + name);

        /// <summary>The accessory the Duplicant wears, and the anim its hair is drawn from: of the overrides on its hair
        /// symbol, the one of highest priority (the first of equals), as SymbolOverrideController draws it.</summary>
        [Then("the Duplicant is drawn with the hairstyle mod's hairstyle")]
        public static void DrawnWithModHair()
        {
            GameObject go = Dupe();
            Expect.Equal(TestPackHair, HairOf(go), go.GetProperName() + "'s hairstyle");
            HashedString target = new HashedString(Db.Get().AccessorySlots.Hair.targetSymbolId.HashValue);
            SymbolOverrideController.SymbolEntry entry = go.GetComponent<SymbolOverrideController>().GetSymbolOverrides
                .Where(e => e.targetSymbol == target).OrderByDescending(e => e.priority).FirstOrDefault();
            string drawnFrom = entry.sourceSymbol?.build?.name ?? "nothing";
            Expect.That(drawnFrom == TestPackAnim, go.GetProperName() + "'s hair is drawn from " + drawnFrom + ", not from the hairstyle mod's anim " + TestPackAnim);
        }

        // ---------------------------------------------------------------- BionicStressReactions

        private static readonly string[] AddedBionicReactions = { "Aggressive", "StressVomiter" };
        private static readonly string[] AddedBionicJoys = { "SuperProductive", "SparkleStreaker" };

        [Given("only the Overjoyed responses of Bionics change")]
        public static void OnlyBionicJoyChanges() =>
            GermBalanceSteps.SetValueOption(nameof(Options.BionicStressReactionsWhich), BionicReactionChoice.OverjoyedOnly);

        [When("the player looks through {int} Bionic Duplicant offers at the Printing Pod")]
        public static void LooksThroughBionicOffers(int n)
        {
            RequireBionicColony();
            var reactions = new List<string>();
            var joys = new List<string>();
            for (int i = 0; i < n; i++)
            {
                MinionStartingStats stats = new MinionStartingStats(GameTags.Minions.Models.Bionic, false);
                reactions.Add(stats.stressTrait == null ? "none" : stats.stressTrait.Id);
                joys.Add(stats.joyTrait == null ? "none" : stats.joyTrait.Id);
            }
            ScenarioContext.Values["sss.bionic reactions"] = reactions;
            ScenarioContext.Values["sss.bionic joys"] = joys;
        }

        [Then("every one of the Bionic offers is a Stunner under stress")]
        public static void EveryBionicIsStunner()
        {
            List<string> reactions = Value<List<string>>("sss.bionic reactions", "no Bionic offers were looked at");
            Expect.That(reactions.All(r => r == "StressShocker"), "the Bionic offers react to stress with " + string.Join(", ", reactions.Distinct().ToArray()));
        }

        [Then("some of the Bionic offers are Super Productive or Sparkle Streakers when Overjoyed")]
        public static void SomeBionicsHaveAddedJoys()
        {
            List<string> joys = Value<List<string>>("sss.bionic joys", "no Bionic offers were looked at");
            Expect.That(joys.Any(j => AddedBionicJoys.Contains(j)), "the Bionic offers are, when Overjoyed, " + string.Join(", ", joys.Distinct().ToArray()));
        }

        [Then("some of the Bionic offers are Destructive or Vomiters under stress")]
        public static void SomeBionicsHaveAddedReactions()
        {
            List<string> reactions = Value<List<string>>("sss.bionic reactions", "no Bionic offers were looked at");
            int added = reactions.Count(r => AddedBionicReactions.Contains(r));
            Expect.That(added > 0, "every one of the " + reactions.Count + " Bionic offers reacts to stress with " + string.Join(", ", reactions.Distinct().ToArray()));
            ScenarioContext.Note(added + " of " + reactions.Count + " Bionic offers are Destructive or Vomiters");
        }

        [Given("the Duplicant's gunk tank holds {int} kg")]
        public static void GunkTankHolds(int kg)
        {
            ScenarioContext.SetupOnly("filling the gunk tank");
            GunkMonitor.Instance tank = Expect.NotNull(Dupe().GetSMI<GunkMonitor.Instance>(), "a gunk tank on " + Dupe().GetProperName());
            tank.SetGunkMassValue(kg);
        }

        /// <summary>The errand a Vomiter's stress reaction gives (TUNING.TRAITS, StressVomiter).</summary>
        [When("the Duplicant throws up")]
        public static IEnumerator ThrowsUp()
        {
            GameObject go = Dupe();
            GunkMonitor.Instance tank = Expect.NotNull(go.GetSMI<GunkMonitor.Instance>(), "a gunk tank on " + go.GetProperName());
            ScenarioContext.Values["sss.gunk before"] = tank.CurrentGunkMass;
            ScenarioContext.Values["sss.oil before"] = Db.Get().Amounts.BionicOil.Lookup(go).value;
            ScenarioContext.Values["sss.vomit"] = new VomitChore(Db.Get().ChoreTypes.StressVomit, go.GetComponent<ChoreProvider>(), Db.Get().DuplicantStatusItems.Vomiting, null);
            yield return Kit.Frames(3);
        }

        /// <summary>
        /// Burning oil fills the tank by the same mass (GunkMonitor.OnOilValueChanged), so what left the tank is what it
        /// held, plus the oil burned meanwhile, minus what it holds now.
        /// </summary>
        [Then("the Duplicant's gunk tank gives about {float} kg to its vomit within {int} minute(s)")]
        public static IEnumerator TankGivesToVomit(float kg, int minutes)
        {
            GameObject go = Dupe();
            Chore vomit = Value<Chore>("sss.vomit", "the Duplicant did not throw up: \"When the Duplicant throws up\" first");
            yield return Wait.GameTime(minutes * 60f, () => vomit.isComplete, "the Duplicant to finish throwing up");
            GunkMonitor.Instance tank = go.GetSMI<GunkMonitor.Instance>();
            float before = Value<float>("sss.gunk before", "no gunk noted"), oil = Value<float>("sss.oil before", "no oil noted");
            float burned = oil - Db.Get().Amounts.BionicOil.Lookup(go).value;
            float given = before + burned - tank.CurrentGunkMass;
            Expect.That(given > kg * 0.6f && given < kg * 1.4f, "the tank gave " + given.ToString("0.##") + " kg: it held " + before.ToString("0.##") + " kg, holds "
                + tank.CurrentGunkMass.ToString("0.##") + " kg, and " + burned.ToString("0.##") + " kg of oil were burned meanwhile");
        }

        // ---------------------------------------------------------------- GermDifficulty

        private static readonly string[] GermLevels = { "Default", "Hardy", "Virulent" };

        /// <summary>
        /// As if the colony had been created at that level (New colony): the setting changed, then the colony saved and
        /// loaded again, as the mod applies a colony's level (or the game's rules while the option is off) only when a
        /// colony loads. The loaded colony is not the launch's, so the runner loads the launch's save again after the
        /// scenario, which brings back its level and rules.
        /// </summary>
        [Given("the colony's Germs level is {word}")]
        public static IEnumerator GermsLevelIs(string level)
        {
            ScenarioContext.SetupOnly("setting the colony's Germs level");
            Expect.That(GermLevels.Contains(level), "the Germs levels are " + string.Join(", ", GermLevels) + ", not " + level);
            string id = GermDifficulty.SettingId;
            CustomGameSettings settings = CustomGameSettings.Instance;
            Expect.That(settings.QualitySettings.TryGetValue(id, out SettingConfig config),
                "the colony's game settings have no Germs setting (it is added at start-up while the option is on)");
            settings.SetQualitySetting(config, level, false);
            yield return CommonSteps.SaveAndLoad();
            ScenarioContext.Note("germ level in play after the load: " + GermDifficulty.Level);
        }

        private static long LabGerms(byte idx)
        {
            long n = 0;
            for (int y = 0; y < Lab.H; y++)
                for (int x = 0; x < Lab.W; x++)
                {
                    int cell = Lab.Cell(x, y);
                    if (Grid.DiseaseIdx[cell] == idx) n += Grid.DiseaseCount[cell];
                }
            return n;
        }

        private static byte LabGerm()
        {
            int cell = Lab.Cell(Lab.W / 2, Lab.H / 2);
            byte idx = Grid.DiseaseIdx[cell];
            if (idx == byte.MaxValue) throw new Exception("the lab's air carries no germs");
            return idx;
        }

        private const int GermsPerAirCell = 10000;

        private static IEnumerable<int> LabInterior()
        {
            for (int y = 1; y < Lab.H - 1; y++)
                for (int x = 1; x < Lab.W - 1; x++)
                    yield return Lab.Cell(x, y);
        }

        private static IEnumerable<int> LabWalls()
        {
            for (int y = 0; y < Lab.H; y++)
                for (int x = 0; x < Lab.W; x++)
                    if (x == 0 || y == 0 || x == Lab.W - 1 || y == Lab.H - 1) yield return Lab.Cell(x, y);
        }

        /// <summary>
        /// Neutronium instead of the lab's granite shell, 20,000 kg a cell, put back after. It conducts no heat, so the air
        /// keeps its temperature whatever the rock around the lab (a cold asteroid otherwise cools it below a germ's growth
        /// range, where the germ dies in seconds). And it stops all radiation, which kills germs too: a natural tile absorbs
        /// factor x (0.3 + 0.7 x mass / 2,000 kg), capped at 100 % (GameUtil.GetRadiationAbsorptionPercentage);
        /// Neutronium's factor is 0.9, so 20,000 kg absorbs everything (Lead at its 2,000 kg cap stops 85 %, Insulite 39 %
        /// at 1,000 kg).
        /// </summary>
        [Given("the lab's walls are Neutronium")]
        public static IEnumerator WallsAreNeutronium()
        {
            ScenarioContext.SetupOnly("shielding the lab");
            if (!Lab.Exists) throw new Exception("no lab: start the scenario with \"Given a lab\"");
            List<int> walls = LabWalls().ToList();
            ScenarioContext.OnCleanup(() =>
            {
                foreach (int c in walls)
                    if (Grid.IsValidCell(c) && Grid.Element[c].id == SimHashes.Unobtanium)
                        SimMessages.ReplaceAndDisplaceElement(c, SimHashes.Granite, CellEventLogger.Instance.SandBoxTool, 1000f, 293f);
            });
            foreach (int c in walls)
                SimMessages.ReplaceAndDisplaceElement(c, SimHashes.Unobtanium, CellEventLogger.Instance.SandBoxTool, 20000f, 293f);
            yield return Wait.Until(() => walls.All(c => Grid.Element[c].id == SimHashes.Unobtanium), 10f, "the lab's walls to turn to Neutronium");
        }

        /// <summary>
        /// As "the lab's air is {element} with {germ} germs" (10,000 germs in 1.2 kg per cell), at a chosen temperature: a
        /// germ also dies by its temperature rule below its growth range (Slimelung: below 20 degrees C, down to a half-life of 10 s at 10 degrees C).
        /// Blocks when radiation still reaches the lab after a few seconds: it kills germs too.
        /// </summary>
        [Given("the lab's air is {element} at {int} degrees Celsius carrying {germ} germs")]
        public static IEnumerator AirAtTemperature(Element element, int celsius, Disease germ)
        {
            ScenarioContext.SetupOnly("filling the lab with germs");
            if (!Lab.Exists) throw new Exception("no lab: start the scenario with \"Given a lab\"");
            if (!element.IsGas) throw new Exception(Names.Plain(element.name) + " is not a gas");
            byte idx = Db.Get().Diseases.GetIndex(germ.id);
            float kelvin = celsius + 273.15f;
            List<int> cells = LabInterior().Where(c => !Grid.Solid[c]).ToList();
            foreach (int c in cells)
                SimMessages.ReplaceElement(c, element.id, CellEventLogger.Instance.SandBoxTool, 1.2f, kelvin, idx, GermsPerAirCell);
            yield return Wait.Until(() => cells.All(c => Grid.Element[c].id == element.id && Grid.DiseaseIdx[c] == idx), 10f,
                "the lab filled with " + Names.Plain(element.name) + " carrying " + Names.Plain(germ.Name));
            // The sim recomputes radiation every tick: give it a moment after the walls changed.
            yield return Wait.GameTime(10f, () => cells.All(c => Grid.Radiation[c] <= 0f),
                () => "radiation still reaches the lab (" + cells.Max(c => Grid.Radiation[c]).ToString("0.#") + " rads at most), and it kills germs");
        }

        private static string LabAir()
        {
            List<int> cells = LabInterior().Where(c => Grid.IsValidCell(c) && !Grid.Solid[c] && Grid.Mass[c] > 0f).ToList();
            if (cells.Count == 0) return "no air in the lab";
            return "the air is at " + (cells.Average(c => Grid.Temperature[c]) - 273.15f).ToString("0.#") + " degrees C (coldest "
                + (cells.Min(c => Grid.Temperature[c]) - 273.15f).ToString("0.#") + " degrees C), " + cells.Average(c => Grid.Mass[c]).ToString("0.##")
                + " kg a cell, " + cells.Max(c => Grid.Radiation[c]).ToString("0.#") + " rads at most";
        }

        [Given("the germs in the lab's air are counted")]
        public static void GermsCounted()
        {
            byte idx = LabGerm();
            ScenarioContext.Values["sss.germ"] = idx;
            ScenarioContext.Values["sss.germs"] = LabGerms(idx);
            ScenarioContext.Note(LabGerms(idx) + " " + Names.Plain(Db.Get().Diseases[idx].Name) + " germs in the lab");
        }

        [Then("the lab's air keeps more than {int} % of its germs")]
        public static void KeepsGerms(int percent)
        {
            byte idx = Value<byte>("sss.germ", "the germs were not counted");
            long before = Value<long>("sss.germs", "the germs were not counted"), now = LabGerms(idx);
            Expect.That(before > 0, "the lab had no germs to start with");
            float kept = 100f * now / before;
            Expect.That(kept > percent, "the lab keeps " + kept.ToString("0.#") + " % of its " + Names.Plain(Db.Get().Diseases[idx].Name) + " (" + now + " of " + before + "); "
                + LabAir() + "; germ level in play: " + GermDifficulty.Level);
        }

        [Then("the colony plays at the {word} Germs level")]
        public static void PlaysAtLevel(string level)
        {
            string chosen = GermDifficulty.ChosenLevel().ToString(), applied = GermDifficulty.Level.ToString();
            Expect.That(chosen == level && applied == level, "the colony's Germs setting is " + chosen + "; the level in play is " + applied);
        }

        // ---------------------------------------------------------------- RemoteWork

        [Given("a Manual Generator {int} tiles right of the Remote Worker Dock")]
        public static IEnumerator GeneratorRightOfDock(int tiles)
        {
            ScenarioContext.SetupOnly("placing a generator");
            RequireBionicColony();
            int cell = Grid.OffsetCell(Grid.PosToCell(ScenarioContext.Get("the Remote Worker Dock")), tiles, 0);
            Place(ManualGeneratorConfig.ID, cell, "the Manual Generator");
            yield return Kit.Frames(5);
        }

        [Then("the Remote Worker Dock has the Manual Generator in reach")]
        public static IEnumerator DockReachesGenerator()
        {
            RemoteWorkerDock dock = ScenarioContext.Get("the Remote Worker Dock").GetComponent<RemoteWorkerDock>();
            ManualGenerator generator = ScenarioContext.Get("the Manual Generator").GetComponent<ManualGenerator>();
            Grid.CellToXY(Grid.PosToCell(dock), out int dx, out int _);
            Grid.CellToXY(Grid.PosToCell(generator), out int gx, out int _);
            yield return Wait.GameTime(10f, () => dock.providers.Contains(generator),
                () => "the dock has " + dock.providers.Count + " job(s) in reach, not the Manual Generator " + Math.Abs(gx - dx) + " tiles away");
        }

        private const string OtherDockName = "the Remote Worker Dock on the other asteroid";

        /// <summary>The first floor spot of that world where the building can stand, revealed ones first.</summary>
        private static int FreeSpotOn(WorldContainer world, BuildingDef def, bool revealedOnly)
        {
            Vector2I o = world.WorldOffset, size = world.WorldSize;
            for (int y = o.y + 2; y < o.y + size.y - 4; y++)
                for (int x = o.x + 2; x < o.x + size.x - 4; x++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (!Grid.IsValidCell(cell) || (revealedOnly && !Grid.IsVisible(cell)) || Grid.Solid[cell] || !Grid.Solid[Grid.CellBelow(cell)]) continue;
                    if (def.IsValidPlaceLocation(null, cell, Orientation.Neutral, out string _) && def.IsValidBuildLocation(null, cell, Orientation.Neutral, false, out string _))
                        return cell;
                }
            return Grid.InvalidCell;
        }

        /// <summary>
        /// A dock on an asteroid the colony has discovered, as a Duplicant who reached it would have built it. In a colony
        /// that has reached no other asteroid, the one nearest the colony's on the starmap counts as reached for the
        /// scenario (discovered, as a landing makes it) and goes back to undiscovered after.
        /// </summary>
        [Given("a finished Remote Worker Dock on another asteroid")]
        public static IEnumerator DockOnAnotherAsteroid()
        {
            ScenarioContext.SetupOnly("placing a dock on another asteroid");
            RequireBionicColony();
            RequireSpacedOut("a dock on another asteroid");
            BuildingDef def = Assets.GetBuildingDef(RemoteWorkerDockConfig.ID);
            int home = Lab.Exists ? Lab.World : ClusterManager.Instance.activeWorldId;
            AxialI homeHex = ClusterManager.Instance.GetWorld(home).GetMyWorldLocation();
            List<WorldContainer> others = ClusterManager.Instance.WorldContainers
                .Where(w => w != null && w.id != home && !w.IsModuleInterior)
                .OrderBy(w => w.IsDiscovered ? 0 : 1).ThenBy(w => AxialUtil.GetDistance(homeHex, w.GetMyWorldLocation())).ToList();
            foreach (WorldContainer world in others)
            {
                int cell = FreeSpotOn(world, def, true);
                if (cell == Grid.InvalidCell) cell = FreeSpotOn(world, def, false);
                if (cell == Grid.InvalidCell) continue;
                if (!world.IsDiscovered)
                {
                    KeepStarmapFog();
                    int id = world.id;
                    float stamp = world.discoveryTimestamp;
                    ScenarioContext.OnCleanup(() =>
                    {
                        WorldContainer w = ClusterManager.Instance?.GetWorld(id);
                        if (w == null) return;
                        w.isDiscovered = false;
                        w.discoveryTimestamp = stamp;
                        Game.Instance.Trigger((int)GameHashes.DiscoveredWorldsChanged, w);
                    });
                    world.SetDiscovered();
                    ScenarioContext.Note(world.GetProperName() + " discovered for the scenario");
                }
                Place(def.PrefabID, cell, OtherDockName);
                ScenarioContext.Note("dock on " + world.GetProperName());
                yield return Kit.Frames(5);
                yield break;
            }
            throw new Exception("no other asteroid has a floor for a dock");
        }

        private static List<GameObject> ControllerRows(RemoteWorkTerminalSidescreen screen)
        {
            var rows = new List<GameObject>();
            foreach (Transform child in screen.rowContainer)
                if (child.gameObject.activeSelf) rows.Add(child.gameObject);
            return rows;
        }

        private static string RowLabel(GameObject row)
        {
            HierarchyReferences refs = row.GetComponent<HierarchyReferences>();
            LocText label = refs == null ? null : refs.GetReference<LocText>("label");
            return label == null ? "" : Names.Plain(label.text);
        }

        /// <summary>The row of the Remote Controller's details that names the dock on the other asteroid.</summary>
        private static GameObject OtherDockRow()
        {
            RemoteWorkTerminalSidescreen screen = Kit.SideScreen<RemoteWorkTerminalSidescreen>();
            Expect.That(screen != null, "the Remote Controller's details have no dock list; they show "
                + string.Join(", ", Kit.SideScreens().Select(s => s.GetType().Name).ToArray()));
            GameObject dock = ScenarioContext.Get(OtherDockName);
            string dockName = Names.Plain(dock.GetProperName()), worldName = Names.Plain(dock.GetMyWorld().GetProperName());
            List<GameObject> rows = ControllerRows(screen);
            GameObject row = rows.FirstOrDefault(r => RowLabel(r).StartsWith(dockName) && RowLabel(r).Contains(worldName));
            Expect.That(row != null, "the dock list has no " + dockName + " on " + worldName + "; it lists " + string.Join(" | ", rows.Select(RowLabel).ToArray()));
            return row;
        }

        [Then("the Remote Controller offers the dock on the other asteroid")]
        public static void OffersOtherDock() => OtherDockRow();

        [When("the player links the Remote Controller to the dock on the other asteroid")]
        public static IEnumerator LinksOtherDock()
        {
            yield return PortRobotSteps.OpensDetails(Assets.GetBuildingDef(RemoteWorkTerminalConfig.ID));
            OtherDockRow().GetComponent<MultiToggle>().onClick();
            yield return Kit.Frames(3);
            RemoteWorkTerminal terminal = ScenarioContext.Get("the Remote Controller").GetComponent<RemoteWorkTerminal>();
            Expect.That(terminal.FutureDock != null && terminal.FutureDock.gameObject == ScenarioContext.Get(OtherDockName),
                "the Remote Controller is linked to " + (terminal.FutureDock == null ? "no dock" : terminal.FutureDock.GetProperName()));
        }

        [Then("the Remote Controller is still linked to the dock on the other asteroid")]
        public static IEnumerator StillLinked()
        {
            RemoteWorkTerminal terminal = ScenarioContext.Get("the Remote Controller").GetComponent<RemoteWorkTerminal>();
            GameObject dock = ScenarioContext.Get(OtherDockName);
            yield return Wait.GameTime(10f, () => terminal.CurrentDock != null && terminal.CurrentDock.gameObject == dock,
                () => "the Remote Controller is linked to " + (terminal.CurrentDock == null ? "no dock" : terminal.CurrentDock.GetProperName() + " on " + terminal.CurrentDock.GetMyWorld().GetProperName()));
        }

        // ---------------------------------------------------------------- RocketNotices

        /// <summary>
        /// A rocket of the colony in flight, or else one built for the scenario as a player in sandbox does: a Launch Pad
        /// on the surface, a CO2 engine, a Robo-Pilot and a nosecone placed with Instant Build, launched toward a hex two
        /// rings away (revealed for it). Without fuel it stops one hex out, short of that destination, so it has arrived
        /// nowhere yet. Removed after.
        /// </summary>
        [Given("a rocket in space")]
        public static IEnumerator RocketInSpace()
        {
            ScenarioContext.SetupOnly("picking a rocket");
            RequireSpacedOut("a rocket in space");
            Clustercraft craft = Components.Clustercrafts.Items.FirstOrDefault(c => c != null && c.Status == Clustercraft.CraftStatus.InFlight
                && c.GetComponent<RocketClusterDestinationSelector>() != null && c.ModuleInterface.ClusterModules.Any(m => m.Get() != null));
            if (craft == null)
            {
                Clustercraft[] built = new Clustercraft[1];
                yield return LaunchNewRocket(built);
                craft = built[0];
            }
            ScenarioContext.Values["sss.rocket"] = craft;
            ScenarioContext.Note("the rocket: " + craft.Name + " at " + Hex(craft.Location));
        }

        private static string LaunchState(Clustercraft craft)
        {
            foreach (Ref<RocketModuleCluster> part in craft.ModuleInterface.ClusterModules)
            {
                LaunchableRocketCluster launch = part.Get() == null ? null : part.Get().GetComponent<LaunchableRocketCluster>();
                if (launch == null || launch.smi == null) continue;
                return ", launch state " + launch.smi.GetCurrentState().name + ", " + launch.smi.DistanceAboveGround.ToString("0.0") + " of "
                    + launch.smi.sm.distanceToSpace.Get(launch.smi).ToString("0.0") + " cells up, game " + (SpeedControlScreen.Instance.IsPaused ? "paused" : "running");
            }
            return ", no launch state machine";
        }

        private static IEnumerator LaunchNewRocket(Clustercraft[] built)
        {
            WorldContainer home = ClusterManager.Instance.GetStartWorld();
            if (ClusterManager.Instance.activeWorldId != home.id) ClusterManager.Instance.SetActiveWorld(home.id);
            int surface = ClusterManager.Instance.GetRandomSurfaceCell(home.id, 9);
            if (surface < 0) throw new Exception("no 9-cell stretch of surface under open sky on " + home.GetProperName() + " for a Launch Pad");
            var made = new List<GameObject>();
            ScenarioContext.OnCleanup(() =>
            {
                for (int i = made.Count - 1; i >= 0; i--)
                    if (made[i] != null) Util.KDestroyGameObject(made[i]);
            });
            GameObject pad = Place(LaunchPadConfig.ID, Grid.OffsetCell(surface, -4, 0), "the Launch Pad");
            made.Add(pad);
            yield return Kit.Frames(5);
            bool instant = DebugHandler.InstantBuildMode;
            DebugHandler.InstantBuildMode = true;
            try
            {
                BuildingDef engineDef = Assets.GetBuildingDef("CO2Engine");
                GameObject top = pad.GetComponent<LaunchPad>().AddBaseModule(engineDef, engineDef.DefaultElements());
                if (top == null) throw new Exception("the Launch Pad took no engine");
                made.Add(top);
                yield return Kit.Frames(5);
                foreach (string id in new[] { RoboPilotModuleConfig.ID, "NoseconeBasic" })
                {
                    BuildingDef def = Assets.GetBuildingDef(id);
                    top = top.GetComponent<ReorderableBuilding>().AddModule(def, def.DefaultElements());
                    if (top == null) throw new Exception("the rocket took no " + Names.Plain(def.Name));
                    made.Add(top);
                    yield return Kit.Frames(5);
                }
            }
            finally
            {
                DebugHandler.InstantBuildMode = instant;
            }
            yield return Kit.Frames(20);
            Clustercraft craft = pad.GetComponent<LaunchPad>().LandedRocket?.CraftInterface.GetComponent<Clustercraft>();
            if (craft == null) throw new Exception("the Launch Pad holds no rocket after placing its modules");
            made.Insert(0, craft.gameObject);
            AxialI from = craft.Location;
            List<AxialI> ring2 = AxialUtil.GetRing(from, 2).Where(h => ClusterGrid.Instance.IsValidCell(h) && ClusterGrid.Instance.GetEntitiesOnCell(h).Count == 0).ToList();
            if (ring2.Count == 0) throw new Exception("no empty hex two rings from " + home.GetProperName());
            AxialI destination = ring2[0];
            KeepStarmapFog();
            ClusterGrid.Instance.GetFOWManager().RevealLocation(destination, 0, 0);
            ClusterDestinationSelector selector = craft.ModuleInterface.GetClusterDestinationSelector();
            selector.SetDestination(destination);
            yield return Kit.Frames(5);
            DebugHandler.InstantBuildMode = true;
            try
            {
                craft.Launch(false);
            }
            finally
            {
                DebugHandler.InstantBuildMode = instant;
            }
            yield return Wait.GameTime(120f, () => craft.Status == Clustercraft.CraftStatus.InFlight, () => "the new rocket is " + craft.Status + ", not in flight (at " + Hex(craft.Location) + ", destination " + Hex(selector.GetDestination())
                    + (craft.HasTag(GameTags.RocketNotOnGround) ? ", tagged not on ground" : "") + (selector.IsAtDestination() ? ", at its destination" : "") + LaunchState(craft) + ")");
            built[0] = craft;
        }

        /// <summary>
        /// The end of a one-way flight to a neighbouring empty hex: the destination set as the starmap sets it, then the
        /// rocket at it. Put back after: the rocket where it was, with its old destination and round-trip setting.
        /// </summary>
        [Given("the rocket has just reached an empty hex it was sent to")]
        public static IEnumerator RocketReachedEmptyHex()
        {
            ScenarioContext.SetupOnly("moving a rocket");
            Clustercraft craft = Value<Clustercraft>("sss.rocket", "no rocket: \"Given a rocket in space\" first");
            RocketClusterDestinationSelector selector = craft.GetComponent<RocketClusterDestinationSelector>();
            AxialI start = craft.Location, destination = selector.GetDestination();
            bool repeat = selector.Repeat;
            List<AxialI> empty = AxialUtil.GetRing(start, 1).Where(h => ClusterGrid.Instance.IsValidCell(h) && ClusterGrid.Instance.IsCellVisible(h)
                && (!ClusterGrid.Instance.cellContents.TryGetValue(h, out List<ClusterGridEntity> there) || there.Count == 0)).ToList();
            if (empty.Count == 0) throw new Exception("no empty revealed hex next to the rocket " + craft.Name);
            AxialI hex = empty[0];
            ScenarioContext.OnCleanup(() =>
            {
                if (craft == null) return;
                craft.Location = start;
                selector.SetDestination(destination);
                selector.Repeat = repeat;
            });
            selector.Repeat = false;
            selector.SetDestination(hex);
            craft.Location = hex;
            yield return Kit.Frames(3);
        }

        [Then("a notice says the rocket arrived")]
        public static IEnumerator NoticeSaysArrived()
        {
            Clustercraft craft = Value<Clustercraft>("sss.rocket", "no rocket: \"Given a rocket in space\" first");
            string name = Names.Plain(craft.Name);
            Func<List<string>> notices = () => NotificationScreen.Instance == null ? new List<string>()
                : NotificationScreen.Instance.entriesByMessage.Where(kv => kv.Value != null).Select(kv => Names.Plain(kv.Key)).ToList();
            yield return Wait.GameTime(10f, () => notices().Any(n => n.StartsWith(name) && n.Contains(" arrived at ")),
                () => "no arrival notice for " + name + "; the notices: " + string.Join(" | ", notices().ToArray()));
        }

        // ---------------------------------------------------------------- SpacePoiInfo

        /// <summary>
        /// A harvestable point of interest whose hex is revealed: one already revealed, or else the one nearest the
        /// colony's asteroid, revealed as a telescope reveals a hex. The starmap's fog is put back after.
        /// </summary>
        [Given("a revealed space POI with resources to harvest")]
        public static void RevealedPoi()
        {
            ScenarioContext.SetupOnly("picking a point of interest");
            RequireSpacedOut("a space point of interest");
            List<HarvestablePOIClusterGridEntity> pois = ClusterGrid.Instance.cellContents.Values.SelectMany(l => l)
                .Select(e => e == null ? null : e.GetComponent<HarvestablePOIClusterGridEntity>()).Where(p => p != null).Distinct().ToList();
            HarvestablePOIClusterGridEntity poi = pois.FirstOrDefault(p => ClusterGrid.Instance.GetCellRevealLevel(p.Location) == ClusterRevealLevel.Visible);
            if (poi == null)
            {
                AxialI home = ClusterManager.Instance.GetStartWorld().GetMyWorldLocation();
                poi = pois.OrderBy(p => AxialUtil.GetDistance(home, p.Location)).FirstOrDefault();
                if (poi == null) throw new Exception("this colony's starmap has no harvestable point of interest");
                KeepStarmapFog();
                ClusterGrid.Instance.GetFOWManager().EarnRevealPointsForLocation(poi.Location, ROCKETRY.CLUSTER_FOW.POINTS_TO_REVEAL);
                if (ClusterGrid.Instance.GetCellRevealLevel(poi.Location) != ClusterRevealLevel.Visible)
                    throw new Exception("the hex of " + poi.GetProperName() + " stayed hidden after revealing it");
            }
            ScenarioContext.Values["sss.poi"] = poi;
            ScenarioContext.Note("the point of interest: " + poi.GetProperName() + " at " + Hex(poi.Location));
        }

        [When("the player selects the space POI on the starmap")]
        public static IEnumerator SelectsPoi()
        {
            HarvestablePOIClusterGridEntity poi = Value<HarvestablePOIClusterGridEntity>("sss.poi", "no point of interest: \"Given a revealed space POI with resources to harvest\" first");
            yield return SelectOnStarmap(poi.GetComponent<KSelectable>());
        }

        /// <summary>The section's rows refresh on selection and every 4 s.</summary>
        [Then("the space POI's details show its maximum mass, refill rate and time until full")]
        public static IEnumerator PoiDetailsShow()
        {
            string[] wanted = { "Maximum Mass", "Refill Rate" };
            Func<List<string>> texts = () => Kit.Texts(DetailsScreen.Instance.gameObject);
            Func<bool> shown = () =>
            {
                List<string> t = texts();
                return wanted.All(w => t.Any(x => x.StartsWith(w))) && t.Any(x => x.StartsWith("Full In") || x.StartsWith("Empty In"));
            };
            yield return UiUntil(shown, 10f);
            Expect.That(shown(), "the details show: " + string.Join(" | ", texts().Take(40).ToArray()));
        }
    }

    /// <summary>Steps that also run without the mod loaded: they name none of its types.</summary>
    public static class SystemSpecsGameSteps
    {
        [Then("the colony has a Duplicant called {word}")]
        public static void HasDuplicantCalled(string name)
        {
            List<MinionIdentity> all = Components.LiveMinionIdentities.Items.Where(m => m != null).ToList();
            Expect.That(all.Any(m => string.Equals(STRINGS.UI.StripLinkFormatting(m.GetProperName()).Trim(), name, StringComparison.OrdinalIgnoreCase)),
                "no Duplicant called " + name + "; the colony has " + string.Join(", ", all.Select(m => m.GetProperName()).ToArray()));
        }
    }
}
