// Steps for the specs of the tool and building options (tools/acceptance/): SandboxTools, SweepByType,
// InstantSwitchToggle, MaterialFinder, BatchStyles, PlanWithoutMaterials, SafeRowDeconstruct, SandboxDebug, AllSkins,
// RotateBuildings, ReplacePowerBridges, TubeCrossings, BetterAirFilters, AutosaveDragFix, RealTimeClock, VsyncSetting,
// LoadingScreen. They drive the game's own tools and screens (the build menu, the build tool, the sweep, dig and
// sandbox tools, the details panel, the overlays) as a click on them does.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Database;
using GravitasToolkit.Core;
using OniTests.Acceptance;
using PeterHan.PLib.Options;
using UnityEngine;
using F = GravitasToolkit.Features;

namespace OniTests
{
    public static class ToolSpecsSteps
    {
        private static string Plain(BuildingDef def) => Names.Plain(def.Name);

        private static string Plain(Element element) => Names.Plain(element.name);

        private static GameObject TheBuilding(BuildingDef def) => ScenarioContext.Get("the " + Plain(def));

        /// <summary>Centres the camera on a cell of the lab's world at a fixed zoom, so world clicks land on screen.</summary>
        private static void LookAt(int cell)
        {
            CameraController cc = CameraController.Instance;
            Vector3 p = Grid.CellToPosCCC(cell, Grid.SceneLayer.Move);
            cc.SnapTo(new Vector3(p.x, p.y, cc.transform.position.z), 12f);
        }

        private static void SelectToolBack()
        {
            if (PlayerController.Instance != null && SelectTool.Instance != null) PlayerController.Instance.ActivateTool(SelectTool.Instance);
        }

        // ---------------------------------------------------------------- the build menu and the build tool

        /// <summary>
        /// Opens the building's build menu category and clicks its button, as the player does (PlanScreen.OnSelectBuilding):
        /// the build card opens and, when the building can be placed, the build tool takes it. Closed again after the
        /// scenario, with the colony's remembered material choices for the building put back.
        /// </summary>
        private static IEnumerator PickInBuildMenu(BuildingDef def)
        {
            PlanScreen plan = Expect.NotNull(PlanScreen.Instance, "the build menu");
            PlanScreen.PlanInfo info = TUNING.BUILDINGS.PLANORDER.FirstOrDefault(p => p.buildingAndSubcategoryData != null
                && p.buildingAndSubcategoryData.Any(kv => kv.Key == def.PrefabID));
            Expect.That(info.buildingAndSubcategoryData != null, "no build menu lists the " + Plain(def));
            if (!ScenarioContext.Values.ContainsKey("tool specs: build menu"))
            {
                ScenarioContext.Values["tool specs: build menu"] = true;
                ScenarioContext.OnCleanup(() =>
                {
                    if (PlanScreen.Instance != null)
                    {
                        PlanScreen.Instance.CloseRecipe(false);
                        PlanScreen.Instance.CloseCategoryPanel(false);
                    }
                    SelectToolBack();
                });
            }
            KeepMaterialChoices(def);
            plan.CloseRecipe(false);
            // The buildable states are refreshed ten defs a frame; a sandbox switched on just now must show at once.
            plan.RefreshBuildableStates(true);
            plan.OpenCategoryByName(HashCache.Get().Get(info.category));
            yield return Kit.Frames(5);
            PlanBuildingToggle toggle;
            Expect.That(plan.activeCategoryBuildingToggles.TryGetValue(def, out toggle) && toggle != null,
                "the " + HashCache.Get().Get(info.category) + " build menu does not show the " + Plain(def));
            plan.OnSelectBuilding(toggle.gameObject, def);
            yield return Kit.Frames(5);
        }

        /// <summary>The colony remembers the last material picked per building and world: put back what it was.</summary>
        private static void KeepMaterialChoices(BuildingDef def)
        {
            Recipe recipe = def.CraftRecipe;
            MaterialSelectorSerializer serializer = SaveGame.Instance != null ? SaveGame.Instance.materialSelectorSerializer : null;
            if (recipe == null || recipe.Ingredients == null || serializer == null) return;
            int world = ClusterManager.Instance.activeWorldId;
            var before = new List<Tag>();
            for (int i = 0; i < recipe.Ingredients.Count; i++) before.Add(serializer.GetPreviousElement(world, i, recipe.Result));
            ScenarioContext.OnCleanup(() =>
            {
                for (int i = 0; i < before.Count; i++)
                {
                    if (before[i].IsValid) serializer.SetSelectedElement(world, i, recipe.Result, before[i]);
                    else
                    {
                        List<Dictionary<Tag, Tag>> list = serializer.previouslySelectedElementsPerWorld[world];
                        if (list != null && list.Count > i) list[i].Remove(recipe.Result);
                    }
                }
            });
        }

        /// <summary>The build tool, holding <paramref name="def"/>: what the build card hands out when the building can be placed.</summary>
        private static BuildTool BuildToolFor(BuildingDef def)
        {
            BuildTool tool = BuildTool.Instance;
            InterfaceTool active = PlayerController.Instance.ActiveTool;
            Expect.That(active == tool && tool.def == def, "the build menu gave no build tool for the " + Plain(def) + " (active tool: "
                + (active == null ? "none" : active.GetType().Name) + (active == tool && tool.def != null ? " holding " + Plain(tool.def) : "") + ")");
            return tool;
        }

        /// <summary>
        /// A left click of the virtual mouse on the cell with the build tool held, the lab in view: the hover moves the
        /// tool's preview there (BuildTool.OnMouseMove; the game checks the place with the preview's own position), the
        /// click builds (DragTool.OnLeftClickDown -> OnDragTool -> BuildTool.TryBuild).
        /// </summary>
        private static IEnumerator ClickBuildTool(BuildTool tool, int cell)
        {
            LookAt(cell);
            yield return Kit.Frames(3);
            tool.lastDragCell = -1;
            ScenarioContext.OnCleanup(OniProbe.VirtualInput.ReleaseAll);
            yield return Kit.ClickWorld(Grid.CellToPosCCC(cell, Grid.SceneLayer.Move));
        }

        /// <summary>Why the game refuses the building at the cell with the tool's orientation, or "" when it accepts it.</summary>
        private static string Refusal(BuildTool tool, BuildingDef def, int cell)
        {
            Vector3 pos = Grid.CellToPosCBC(cell, Grid.SceneLayer.Building);
            string reason;
            if (!def.IsValidBuildLocation(tool.visualizer, pos, tool.buildingOrientation, out reason)) return reason;
            if (!def.IsValidPlaceLocation(tool.visualizer, pos, tool.buildingOrientation, out reason)) return reason;
            return "";
        }

        /// <summary>The rotate key while the build tool is held (BuildTool.TryRotate), <paramref name="times"/> times.</summary>
        private static void Rotate(BuildTool tool, int times)
        {
            for (int i = 0; i < times; i++) tool.TryRotate();
        }

        private static GameObject BuildingAt(int cell, BuildingDef def)
        {
            GameObject go = Grid.Objects[cell, (int)def.ObjectLayer];
            return go != null && go.GetComponent<Building>() != null && go.GetComponent<Building>().Def == def ? go : null;
        }

        // ---------------------------------------------------------------- the Rotate buildings and Deodorizer specs

        [When("the player places a {building} on the lab floor, rotated {int} time(s)")]
        public static IEnumerator PlacesRotatedOnFloor(BuildingDef def, int times) => PlaceRotated(def, times, Lab.NextFloorCell(def.WidthInCells));

        [When("the player places a {building} against the lab ceiling, rotated {int} time(s)")]
        public static IEnumerator PlacesRotatedOnCeiling(BuildingDef def, int times)
        {
            int cell = Lab.Cell(Lab.W / 2, Lab.H - 2);
            ScenarioContext.Values["the ceiling spot"] = cell;
            return PlaceRotated(def, times, cell);
        }

        /// <summary>Picks the building in its build menu, presses the rotate key, and clicks the cell (sandbox Instant Build finishes it at once).</summary>
        private static IEnumerator PlaceRotated(BuildingDef def, int times, int cell)
        {
            Expect.That(Game.Instance.SandboxModeActive && SandboxToolParameterMenu.instance.settings.InstantBuild,
                "sandbox mode with Instant Build is off: a player builds at once only there");
            yield return PickInBuildMenu(def);
            BuildTool tool = BuildToolFor(def);
            Rotate(tool, times);
            ScenarioContext.Note("build tool orientation after " + times + " turn(s): " + tool.buildingOrientation);
            yield return ClickBuildTool(tool, cell);
            yield return Kit.Frames(5);
            GameObject go = BuildingAt(cell, def);
            Expect.That(go != null, "no " + Plain(def) + " was built (build tool orientation " + tool.buildingOrientation + "; the cell holds "
                + (Grid.Objects[cell, (int)def.ObjectLayer] == null ? "nothing" : Grid.Objects[cell, (int)def.ObjectLayer].GetProperName())
                + "; the game says: \"" + Names.Plain(Refusal(tool, def, cell)) + "\")");
            ScenarioContext.Add("the " + Plain(def), go);
        }

        private static Orientation OrientationOf(GameObject go)
        {
            Rotatable r = go.GetComponent<Rotatable>();
            return r == null ? Orientation.Neutral : r.GetOrientation();
        }

        [Then("the {building} stands mirrored")]
        public static void StandsMirrored(BuildingDef def)
        {
            GameObject go = TheBuilding(def);
            Expect.That(OrientationOf(go) == Orientation.FlipH, "the " + Plain(def) + " stands " + OrientationOf(go) + ", not mirrored (FlipH)");
        }

        [Then("the {building} hangs from the lab ceiling")]
        public static void HangsFromCeiling(BuildingDef def)
        {
            GameObject go = TheBuilding(def);
            int cell = ScenarioContext.Values.TryGetValue("the ceiling spot", out object c) ? (int)c : throw new Exception("no ceiling spot");
            Expect.That(Grid.PosToCell(go) == cell, "the " + Plain(def) + " is not at the ceiling spot");
            Expect.That(OrientationOf(go) == Orientation.R180, "the " + Plain(def) + " is turned " + OrientationOf(go) + ", not upside down (R180)");
            Expect.That(Grid.Solid[Grid.CellAbove(cell)], "the cell above the " + Plain(def) + " is not solid ceiling");
        }

        // ---------------------------------------------------------------- Replace power bridges

        [When("the player places a {building} over the {building}")]
        public static IEnumerator PlacesOver(BuildingDef def, BuildingDef old)
        {
            Expect.That(Game.Instance.SandboxModeActive && SandboxToolParameterMenu.instance.settings.InstantBuild,
                "sandbox mode with Instant Build is off: a player builds at once only there");
            int cell = Grid.PosToCell(TheBuilding(old));
            ScenarioContext.Values["the replaced spot"] = cell;
            yield return PickInBuildMenu(def);
            BuildTool tool = BuildToolFor(def);
            yield return ClickBuildTool(tool, cell);
            yield return Kit.Frames(10);
            BuildingComplete built = Components.BuildingCompletes.Items.FirstOrDefault(b => b != null && b.Def == def && Grid.PosToCell(b) == cell);
            if (built != null) ScenarioContext.Add("the " + Plain(def), built.gameObject);
        }

        [Then("a {building} stands where the {building} was")]
        public static void StandsWhereWas(BuildingDef def, BuildingDef old)
        {
            int cell = (int)ScenarioContext.Values["the replaced spot"];
            GameObject oldGo;
            bool oldGone = !ScenarioContext.Objects.TryGetValue("the " + Plain(old), out oldGo) || oldGo == null;
            GameObject built;
            bool there = ScenarioContext.Objects.TryGetValue("the " + Plain(def), out built) && built != null;
            Expect.That(there, "no " + Plain(def) + " was built over the " + Plain(old) + (oldGone ? " (and the " + Plain(old) + " is gone)" : "; the " + Plain(old) + " is still there"));
            Expect.That(oldGone, "the " + Plain(old) + " is still there beside the new " + Plain(def));
            Expect.That(Grid.PosToCell(built) == cell, "the " + Plain(def) + " stands elsewhere");
        }

        // ---------------------------------------------------------------- Transit tubes cross ladders

        /// <summary>The utility build tool dragged through five cells of the building's row, centred on it (Kit.DragUtility: virtual mouse, instant build).</summary>
        [When("the player drags a {building} across the {building}")]
        public static IEnumerator DragsAcross(BuildingDef utility, BuildingDef crossed)
        {
            GameObject target = TheBuilding(crossed);
            int centre = Grid.PosToCell(target);
            var cells = new List<int>();
            for (int dx = -2; dx <= 2; dx++) cells.Add(Grid.OffsetCell(centre, dx, 0));
            Kit.Focus(target);
            yield return Kit.Frames(5);
            yield return Kit.DragUtility(utility.PrefabID, cells);
            yield return Kit.Frames(5);
            SelectToolBack();
            int n = 0;
            foreach (int c in cells)
            {
                GameObject piece = Grid.Objects[c, (int)utility.TileLayer];
                if (piece != null) ScenarioContext.Add("the " + Plain(utility) + " piece " + (++n), piece);
            }
            ScenarioContext.Note(n + " " + Plain(utility) + " piece(s) built");
        }

        [Then("a {building} runs through the {building}")]
        public static void RunsThrough(BuildingDef utility, BuildingDef crossed)
        {
            GameObject target = TheBuilding(crossed);
            int cell = Grid.PosToCell(target);
            GameObject piece = Grid.Objects[cell, (int)utility.TileLayer];
            Expect.That(piece != null && piece.GetComponent<BuildingComplete>() != null && piece.GetComponent<Building>().Def == utility,
                "no finished " + Plain(utility) + " in the " + Plain(crossed) + "'s cell (it holds " + (piece == null ? "nothing" : piece.GetProperName()) + " on that layer)");
            Expect.That(Grid.Objects[cell, (int)ObjectLayer.Building] == target, "the " + Plain(crossed) + " is no longer the building in its cell");
        }

        // ---------------------------------------------------------------- Plan without materials

        /// <summary>
        /// The first of the building's materials, in the game's order, that the colony has none of on the active world (and
        /// the worlds it reaches), made discovered for the scenario when it is not (the build card shows discovered
        /// materials only); its discovery is taken back after. Does not depend on the colony's stock beyond "none".
        /// Blocks when sandbox or debug Instant Build is on (the feature, like the game, leaves those alone).
        /// </summary>
        [Given("a material for the {building} that the colony has discovered and has none of")]
        public static void MissingMaterial(BuildingDef def)
        {
            ScenarioContext.SetupOnly("discovering a material");
            if (Game.Instance.SandboxModeActive || DebugHandler.InstantBuildMode) throw new Exception("sandbox mode or debug Instant Build is on");
            WorldInventory inventory = ClusterManager.Instance.activeWorld.worldInventory;
            List<Tag> valid = MaterialSelector.GetValidMaterials(def.MaterialCategory[0], true);
            Tag pick = valid.FirstOrDefault(t => Assets.TryGetPrefab(t) != null && inventory.GetAmount(t, true) <= 0f);
            if (!pick.IsValid) throw new Exception("the colony has some of every material the " + Plain(def) + " can be built of");
            bool known = DiscoveredResources.Instance.IsDiscovered(pick);
            DiscoverForScenario(pick);
            ScenarioContext.Values["the short material"] = pick;
            ScenarioContext.Note("missing material: " + pick.ProperNameStripLink() + (known ? " (discovered by the colony)" : " (discovered for the scenario)"));
        }

        /// <summary>Discovers the item or element as the game does when one is first seen, and takes that back after the scenario.</summary>
        private static void DiscoverForScenario(Tag tag)
        {
            DiscoveredResources found = DiscoveredResources.Instance;
            if (found.IsDiscovered(tag)) return;
            var categoriesBefore = new HashSet<Tag>(found.DiscoveredCategories.Keys);
            found.Discover(tag);
            ScenarioContext.OnCleanup(() =>
            {
                found.Discovered.Remove(tag);
                found.newDiscoveries.Remove(tag);
                foreach (Tag category in found.DiscoveredCategories.Keys.ToList())
                {
                    found.DiscoveredCategories[category].Remove(tag);
                    if (found.DiscoveredCategories[category].Count == 0 && !categoriesBefore.Contains(category)) found.DiscoveredCategories.Remove(category);
                }
            });
        }

        private static Tag ShortMaterialTag() =>
            ScenarioContext.Values.TryGetValue("the short material", out object t) ? (Tag)t : throw new Exception("no material: \"Given a material for the ... that the colony has discovered and has none of\" first");

        /// <summary>
        /// Picks the building in its build menu, clicks the material's button on the build card (KToggle.Click, as the
        /// mouse does) and clicks a lab floor cell with the build tool. Named "the &lt;building&gt; order".
        /// </summary>
        [When("the player orders a {building} in that material from the build menu")]
        public static IEnumerator OrdersInShortMaterial(BuildingDef def)
        {
            Tag material = ShortMaterialTag();
            yield return PickInBuildMenu(def);
            ProductInfoScreen card = PlanScreen.Instance.ProductInfoScreen;
            MaterialSelector selector = card.materialSelectionPanel.materialSelectors[0];
            KToggle button;
            Expect.That(selector.ElementToggles.TryGetValue(material, out button) && button != null && button.gameObject.activeInHierarchy,
                "the build card shows no " + material.ProperNameStripLink() + " button");
            OniProbe.VirtualInput.WithFocus(() => { button.Click(); return true; });
            yield return Kit.Frames(5);
            Expect.That(selector.CurrentSelectedElement == material, "the build card keeps "
                + (selector.CurrentSelectedElement == null ? "nothing" : selector.CurrentSelectedElement.ProperNameStripLink()) + " selected after a click on "
                + material.ProperNameStripLink());
            BuildTool tool = BuildToolFor(def);
            Expect.That(tool.selectedElements != null && tool.selectedElements.Count > 0 && tool.selectedElements[0] == material,
                "the build tool builds in " + (tool.selectedElements == null || tool.selectedElements.Count == 0 ? "nothing" : tool.selectedElements[0].ProperNameStripLink()));
            int cell = Lab.NextFloorCell(def.WidthInCells);
            ScenarioContext.Values["the order spot"] = cell;
            yield return ClickBuildTool(tool, cell);
            yield return Kit.Frames(5);
            GameObject order = Grid.Objects[cell, (int)def.ObjectLayer];
            Expect.That(order != null && order.GetComponent<Constructable>() != null, "no " + Plain(def) + " order was placed (the cell holds "
                + (order == null ? "nothing" : order.GetProperName()) + ")");
            ScenarioContext.Add("the " + Plain(def) + " order", order);
        }

        [Then("a {building} order in that material waits in the lab")]
        public static IEnumerator OrderWaits(BuildingDef def)
        {
            Tag material = ShortMaterialTag();
            Constructable order = ScenarioContext.Get("the " + Plain(def) + " order").GetComponent<Constructable>();
            IList<Tag> mats = order.SelectedElementsTags;
            Expect.That(mats != null && mats.Count > 0 && mats[0] == material, "the order is in " + (mats == null || mats.Count == 0 ? "nothing" : mats[0].ProperNameStripLink())
                + ", not " + material.ProperNameStripLink());
            yield return Wait.GameTime(10f);
            int cell = (int)ScenarioContext.Values["the order spot"];
            GameObject now = Grid.Objects[cell, (int)def.ObjectLayer];
            Expect.That(now != null && now.GetComponent<Constructable>() != null, "the order did not wait: the cell holds " + (now == null ? "nothing" : now.GetProperName()));
        }

        // ---------------------------------------------------------------- All skins

        private static bool BaseGame(PermitResource permit, BuildingDef def) =>
            DlcManager.IsVanillaId(permit.GetDlcIdFrom()) && DlcManager.IsVanillaId(DlcManager.GetMostSignificantDlc(def));

        /// <summary>A blueprint of the building from the base game that the account does not own (the game's own test, PermitItems).</summary>
        [Given("a base-game blueprint of the {building} that the account does not own")]
        public static void UnownedBlueprint(BuildingDef def)
        {
            PermitResource permit = def.AvailableFacades.Select(id => Db.Get().Permits.TryGet(id))
                .FirstOrDefault(p => p != null && p.Rarity != PermitRarity.Universal && p.Rarity != PermitRarity.UniversalLocked
                    && BaseGame(p, def) && !PermitItems.IsPermitUnlocked(p));
            if (permit == null) throw new Exception("the account owns every base-game blueprint of the " + Plain(def));
            ScenarioContext.Values["that blueprint"] = permit.Id;
            ScenarioContext.Note("unowned blueprint: " + permit.Id + " (" + Names.Plain(permit.Name) + ")");
        }

        [When("the player picks the {building} in its build menu")]
        public static IEnumerator PicksInBuildMenu(BuildingDef def) => PickInBuildMenu(def);

        [Then("the {building}'s blueprint choices include that blueprint")]
        public static void ChoicesInclude(BuildingDef def)
        {
            string id = (string)ScenarioContext.Values["that blueprint"];
            FacadeSelectionPanel panel = PlanScreen.Instance.ProductInfoScreen.FacadeSelectionPanel;
            Expect.That(panel.SelectedBuildingDefID == def.PrefabID, "the build card shows the blueprints of " + panel.SelectedBuildingDefID);
            Expect.That(panel.activeFacadeToggles.ContainsKey(id), "the build card does not offer " + id + "; it offers "
                + string.Join(", ", panel.activeFacadeToggles.Keys.ToArray()));
        }

        // ---------------------------------------------------------------- Apply blueprints in bulk

        [Given("another {building} in the lab with a different blueprint")]
        public static IEnumerator AnotherWithBlueprint(BuildingDef def)
        {
            ScenarioContext.SetupOnly("placing a building with a blueprint");
            string mine = TheBuilding(def).GetComponent<BuildingFacade>().CurrentFacade;
            BuildingFacadeResource other = def.AvailableFacades.Where(id => id != mine).Select(id => Db.GetBuildingFacades().TryGet(id)).FirstOrDefault(f => f != null);
            if (other == null) throw new Exception("the " + Plain(def) + " has no other blueprint");
            var log = new System.Text.StringBuilder();
            GameObject go = TestLab.Build(def.PrefabID, Lab.NextFloorCell(def.WidthInCells), log, "lab floor");
            if (go == null) throw new Exception("could not place a second " + Plain(def) + ": " + log.ToString().Trim());
            ScenarioContext.Add("the other " + Plain(def), go);
            yield return Kit.Frames(5);
            go.GetComponent<BuildingFacade>().ApplyBuildingFacade(other);
            yield return Kit.Frames(2);
        }

        private static string Facade(GameObject go)
        {
            string f = go.GetComponent<BuildingFacade>().CurrentFacade;
            return string.IsNullOrEmpty(f) ? "DEFAULT_FACADE" : f;
        }

        /// <summary>
        /// Selects the building, opens its Blueprint tab and clicks the "Apply to All" button under Copy Blueprint. Every
        /// building of the type outside the lab gets its blueprint back after the scenario.
        /// </summary>
        [When("the player presses Apply to All in the {building}'s Blueprint tab")]
        public static IEnumerator ApplyToAll(BuildingDef def)
        {
            GameObject go = TheBuilding(def);
            var before = Components.BuildingCompletes.Items.Where(b => b != null && b.Def == def && !Lab.InAnyLab(Grid.PosToCell(b)))
                .Select(b => b.GetComponent<BuildingFacade>()).Where(f => f != null).ToDictionary(f => f, f => Facade(f.gameObject));
            ScenarioContext.OnCleanup(() =>
            {
                foreach (KeyValuePair<BuildingFacade, string> kv in before)
                {
                    if (kv.Key == null || Facade(kv.Key.gameObject) == kv.Value) continue;
                    BuildingFacadeResource r = kv.Value == "DEFAULT_FACADE" ? null : Db.GetBuildingFacades().TryGet(kv.Value);
                    if (r == null) kv.Key.ApplyDefaultFacade();
                    else kv.Key.ApplyBuildingFacade(r);
                }
                Kit.Deselect();
            });
            Kit.Select(go);
            yield return Kit.Frames(3);
            DetailsScreen.Instance.SelectSideScreenTab(DetailsScreen.SidescreenTabTypes.Blueprints);
            yield return Kit.Frames(5);
            Transform row = DetailsScreen.Instance.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "GravitasToolkitBatchStyles" && t.gameObject.activeInHierarchy);
            Expect.That(row != null, "the " + Plain(def) + "'s Blueprint tab has no Apply to All button");
            KButton all = row.GetComponentsInChildren<KButton>(true).FirstOrDefault();
            Expect.That(all != null && all.isInteractable, "the Apply to All button cannot be pressed");
            ScenarioContext.Note("pressed \"" + Names.Plain(all.GetComponentInChildren<LocText>(true)?.text) + "\"");
            all.SignalClick(KKeyCode.Mouse0);
            yield return Kit.Frames(10);
        }

        [Then("the other {building} has the {building}'s blueprint")]
        public static IEnumerator OtherHasBlueprint(BuildingDef def, BuildingDef same)
        {
            Expect.That(def == same, "two different buildings: " + Plain(def) + " and " + Plain(same));
            GameObject source = TheBuilding(def), other = ScenarioContext.Get("the other " + Plain(def));
            yield return Wait.Until(() => Facade(other) == Facade(source), 5f, "the other " + Plain(def) + " to take the blueprint " + Facade(source)
                + " (it has " + Facade(other) + ")");
        }

        // ---------------------------------------------------------------- Sandbox tool additions

        [Given("{float} kg of {element} lying at the {building}")]
        public static IEnumerator LyingAt(float kg, Element element, BuildingDef def)
        {
            ScenarioContext.SetupOnly("spawning " + element.name);
            int cell = Grid.PosToCell(TheBuilding(def));
            GameObject go = element.substance.SpawnResource(Grid.CellToPosCCC(cell, Grid.SceneLayer.Ore), kg, 293f, byte.MaxValue, 0, prevent_merge: true);
            ScenarioContext.Add("the " + Plain(element), go);
            yield return Kit.Frames(3);
        }

        /// <summary>
        /// Activates the sandbox Destroy tool, picks the choice in its "Destroy" settings row (the row's own
        /// onValueChanged, as a click on the choice does) and paints the building's cell with it (the brush's per-cell
        /// paint, SandboxDestroyerTool.OnPaintCell). The choice is put back after.
        /// </summary>
        [When("the player paints the sandbox Destroy tool, set to destroy only {string}, over the {building}")]
        public static IEnumerator PaintsDestroy(string choice, BuildingDef def)
        {
            Expect.That(Game.Instance.SandboxModeActive, "sandbox mode is off");
            int cell = Grid.PosToCell(TheBuilding(def));
            SandboxDestroyerTool tool = Expect.NotNull(SandboxDestroyerTool.instance, "the sandbox Destroy tool");
            ScenarioContext.OnCleanup(SelectToolBack);
            tool.Activate();
            yield return Kit.Frames(5);
            F.SandboxTools feature = Expect.NotNull(F.SandboxTools.instance, "the Sandbox tool additions feature");
            SandboxToolParameterMenu.SelectorValue row = feature.filterRow;
            Expect.That(row != null && row.row != null && row.row.activeInHierarchy, "the sandbox settings show no \"Destroy\" row");
            object option = row.options.FirstOrDefault(o => string.Equals(row.getOptionName(o), choice, StringComparison.OrdinalIgnoreCase));
            Expect.That(option != null, "the \"Destroy\" row has no \"" + choice + "\"; it has " + string.Join(", ", row.options.Select(o => row.getOptionName(o)).ToArray()));
            object was = row.options.FirstOrDefault(o => (int)o == (int)feature.filter);
            ScenarioContext.OnCleanup(() => { if (was != null) row.onValueChanged(was); });
            row.onValueChanged(option);
            yield return Kit.Frames(2);
            tool.OnPaintCell(cell, 0);
            // The game destroys at the end of the frame.
            yield return Kit.Frames(5);
        }

        [Then("the {building} has been destroyed")]
        public static void Destroyed(BuildingDef def)
        {
            GameObject go;
            Expect.That(!ScenarioContext.Objects.TryGetValue("the " + Plain(def), out go) || go == null, "the " + Plain(def) + " is still there");
        }

        [Then("the {element} is left where it lay")]
        public static void LeftWhereItLay(Element element)
        {
            GameObject go;
            Expect.That(ScenarioContext.Objects.TryGetValue("the " + Plain(element), out go) && go != null, "the " + Plain(element) + " was destroyed too");
        }

        // ---------------------------------------------------------------- Sweep by type

        /// <summary>The colony knows both elements (the Sweep tool's filter lists discovered kinds only); taken back after when it did not.</summary>
        [Given("the colony has discovered the elements {element} and {element}")]
        public static void DiscoveredElements(Element first, Element second)
        {
            ScenarioContext.SetupOnly("discovering elements");
            DiscoverForScenario(first.tag);
            DiscoverForScenario(second.tag);
        }

        /// <summary>
        /// Activates the Sweep tool, unticks the element in the filter panel beside it (the checkbox's own click handler)
        /// and drags the tool over the lab floor (ClearTool.OnDragTool on each floor cell). The filter goes back to every
        /// kind after the scenario.
        /// </summary>
        [When("the player sweeps the lab floor with {element} unticked in the Sweep tool's filter")]
        public static IEnumerator SweepsWithUnticked(Element element)
        {
            ScenarioContext.OnCleanup(() =>
            {
                F.SweepByType.sweepAll = true;
                F.SweepByType.accepted.Clear();
                F.SweepByType.known.Clear();
                F.SweepByType.recheckAll = false;
                F.SweepByType.titleDirty = true;
                SelectToolBack();
            });
            ClearTool.Instance.Activate();
            yield return Kit.Frames(10);
            TreeFilterableSideScreen screen = F.SweepByType.screen;
            Expect.That(screen != null && F.SweepByType.panel != null && F.SweepByType.panel.activeInHierarchy, "the Sweep tool shows no filter panel");
            TreeFilterableSideScreenElement box = null;
            yield return Wait.Until(() =>
            {
                box = screen.tagRowMap.Values.Where(r => r != null).SelectMany(r => r.rowElements)
                    .FirstOrDefault(e => e != null && e.GetElementTag() == element.tag);
                return box != null;
            }, 5f, "a " + Plain(element) + " row in the Sweep tool's filter");
            Expect.That(screen.IsTagAllowed(element.tag), Plain(element) + " is already unticked");
            box.CheckBoxClicked();
            yield return Kit.Frames(2);
            Expect.That(!screen.IsTagAllowed(element.tag), "the click left " + Plain(element) + " ticked");
            for (int x = 1; x <= Lab.W - 2; x++) ClearTool.Instance.OnDragTool(Lab.Cell(x, 1), 0);
            yield return Kit.Frames(3);
        }

        private static bool MarkedForSweep(Element element)
        {
            Pickupable item = ScenarioContext.Get("the " + Plain(element)).GetComponent<Pickupable>();
            return item.Clearable != null && item.Clearable.isMarkedForClear;
        }

        [Then("the {element} is marked for sweeping")]
        public static void MarkedForSweeping(Element element) =>
            Expect.That(MarkedForSweep(element), "the " + Plain(element) + " is not marked for sweeping");

        [Then("the {element} is not marked for sweeping")]
        public static void NotMarkedForSweeping(Element element) =>
            Expect.That(!MarkedForSweep(element), "the " + Plain(element) + " is marked for sweeping");

        // ---------------------------------------------------------------- Instant switch toggle

        /// <summary>Shift + left click on the building through the harness's virtual mouse, with the select tool active.</summary>
        [When("the player Shift-clicks the {building}")]
        public static IEnumerator ShiftClicks(BuildingDef def)
        {
            GameObject go = TheBuilding(def);
            Switch sw = Expect.NotNull(go.GetComponent<Switch>(), "a switch in the " + Plain(def));
            ScenarioContext.Values["the switch was on"] = sw.IsSwitchedOn;
            ScenarioContext.OnCleanup(Kit.Deselect);
            SelectToolBack();
            Kit.Deselect();
            Kit.Focus(go);
            yield return Kit.Frames(5);
            yield return Kit.ClickWorld(Grid.CellToPosCCC(Grid.PosToCell(go), Grid.SceneLayer.Move), "Mouse0", "LeftShift");
            yield return Kit.Frames(3);
        }

        /// <summary>Lets game time run (a click while paused is applied when the game runs on).</summary>
        [Then("the {building} has flipped within {int} seconds")]
        public static IEnumerator HasFlipped(BuildingDef def, int seconds)
        {
            Switch sw = TheBuilding(def).GetComponent<Switch>();
            bool was = (bool)ScenarioContext.Values["the switch was on"];
            yield return Wait.GameTime(seconds, () => sw.IsSwitchedOn != was, () => "the " + Plain(def) + " is still " + (was ? "on" : "off"));
        }

        [Then("the {building} is not selected")]
        public static void NotSelected(BuildingDef def) =>
            Expect.That(Kit.Selected != TheBuilding(def), "the " + Plain(def) + " is selected");

        // ---------------------------------------------------------------- Material finder

        [Given("a finished {building} of {element} in the lab")]
        public static IEnumerator FinishedOf(BuildingDef def, Element element)
        {
            ScenarioContext.SetupOnly("placing a finished building");
            List<Tag> valid = MaterialSelector.GetValidMaterials(def.MaterialCategory[0]);
            if (!valid.Contains(element.tag)) throw new Exception("the " + Plain(def) + " cannot be built of " + Plain(element));
            IList<Tag> mats = def.DefaultElements();
            mats[0] = element.tag;
            int cell = Lab.NextFloorCell(def.WidthInCells);
            GameObject go = def.Build(cell, Orientation.Neutral, null, mats, 293.15f, playsound: false, timeBuilt: GameClock.Instance.GetTime());
            if (go == null) throw new Exception("could not place the " + Plain(def));
            ScenarioContext.Add("the " + Plain(def), go);
            yield return Kit.Frames(5);
        }

        /// <summary>
        /// Opens the Materials overlay with the lab in view and clicks the material's button in the overlay's "Find a
        /// material" panel. The pick and the overlay are undone after.
        /// </summary>
        [When("the player picks {element} in the Materials overlay")]
        public static IEnumerator PicksInMaterialsOverlay(Element element)
        {
            ScenarioContext.OnCleanup(() =>
            {
                F.MaterialFinder.Pick(Tag.Invalid);
                if (OverlayScreen.Instance != null && OverlayScreen.Instance.GetMode() == OverlayModes.TileMode.ID)
                    OverlayScreen.Instance.ToggleOverlay(OverlayModes.None.ID, false);
            });
            LookAt(Lab.Cell(Lab.W / 2, 2));
            if (OverlayScreen.Instance.GetMode() != OverlayModes.TileMode.ID) OverlayScreen.Instance.ToggleOverlay(OverlayModes.TileMode.ID, false);
            yield return Kit.Frames(10);
            string name = Plain(element);
            GameObject button = null;
            yield return Wait.Until(() =>
            {
                button = F.MaterialFinder.gridButtons.Where(kv => kv.Value != null && string.Equals(Names.Plain(kv.Key), name, StringComparison.OrdinalIgnoreCase))
                    .Select(kv => kv.Value).FirstOrDefault();
                return button != null;
            }, 5f, "a " + name + " button in the Materials overlay's \"Find a material\" panel (panel shown: "
                + (F.MaterialFinder.panel != null && F.MaterialFinder.panel.activeInHierarchy) + ")");
            KButton k = Expect.NotNull(button.GetComponent<KButton>(), "a button for " + name);
            k.SignalClick(KKeyCode.Mouse0);
            yield return Kit.Frames(10);
        }

        /// <summary>What the overlay draws for the building: its highlight rule (OverlayModes.TileMode) holds, or not.</summary>
        private static bool Highlighted(GameObject go)
        {
            var mode = OverlayScreen.Instance.modeInfos[OverlayModes.TileMode.ID].mode as OverlayModes.TileMode;
            PrimaryElement pe = go.GetComponent<PrimaryElement>();
            return mode != null && mode.highlightConditions.Any(c => c.highlight_condition(pe));
        }

        [Then("the Materials overlay marks the {building}")]
        public static IEnumerator OverlayMarks(BuildingDef def)
        {
            GameObject go = TheBuilding(def);
            yield return Wait.Until(() => Highlighted(go), 5f, "the Materials overlay to mark the " + Plain(def));
        }

        /// <summary>The colour the overlay gives the block's cell, against the empty cell above it.</summary>
        [Then("the Materials overlay lights up the block")]
        public static IEnumerator OverlayLightsBlock()
        {
            int cell = (int)ScenarioContext.Values["the block"];
            Func<int, Color> colour = c => SimDebugView.GetTileColour(SimDebugView.Instance, c);
            yield return Wait.Until(() => colour(cell) == F.MaterialFinder.cellPulse && colour(Grid.CellAbove(cell)) != F.MaterialFinder.cellPulse, 5f,
                "the block in the colour of a match (it is " + colour(cell) + ")");
        }

        [Then("the Materials overlay dims the {building}")]
        public static IEnumerator OverlayDims(BuildingDef def)
        {
            GameObject go = TheBuilding(def);
            yield return Kit.Frames(5);
            Expect.That(!Highlighted(go), "the Materials overlay shows the " + Plain(def) + " as it shows a match");
        }

        // ---------------------------------------------------------------- Deconstruct rows from the far end

        /// <summary>
        /// A solid ledge of Sandstone, 3 cells wide and 3 high, against the lab's left wall, and a row of finished tiles
        /// running out from its top over the open lab floor: the row is held at the ledge only. The tiles are named
        /// "the &lt;building&gt; 1" (by the ledge) to "the &lt;building&gt; n".
        /// </summary>
        [Given("a row of {int} {word} reaching out from a ledge over a drop")]
        public static IEnumerator RowFromLedge(int count, string plural)
        {
            ScenarioContext.SetupOnly("building a ledge");
            BuildingDef def = Names.Building(plural.EndsWith("s") ? plural.Substring(0, plural.Length - 1) : plural);
            if (4 + count > Lab.W - 3) throw new Exception("the lab is too narrow for a ledge and " + count + " " + plural + " with a drop beyond");
            if (Lab.H < 8) throw new Exception("the lab is too low: make it at least 8 cells high");
            var ledge = new List<int>();
            for (int y = 1; y <= 3; y++)
                for (int x = 1; x <= 3; x++)
                {
                    int c = Lab.Cell(x, y);
                    ledge.Add(c);
                    SimMessages.ReplaceAndDisplaceElement(c, SimHashes.SandStone, CellEventLogger.Instance.SandBoxTool, 1000f, 293f);
                }
            yield return Wait.Until(() => ledge.All(c => Grid.Solid[c]), 10f, "the ledge to become solid");
            var cells = new List<int>();
            var log = new System.Text.StringBuilder();
            for (int i = 0; i < count; i++)
            {
                int c = Lab.Cell(4 + i, 3);
                GameObject go = TestLab.Build(def.PrefabID, c, log, "row " + (i + 1));
                if (go == null) throw new Exception("could not place " + Plain(def) + " " + (i + 1) + ": " + log.ToString().Trim());
                ScenarioContext.Add("the " + Plain(def) + " " + (i + 1), go);
                cells.Add(c);
            }
            ScenarioContext.Values["the row"] = cells;
            ScenarioContext.Values["the row's building"] = def;
            yield return Wait.Until(() => cells.All(c => Grid.Solid[c]), 10f, "the row to become solid");
            yield return Kit.Frames(10);
        }

        [Given("a Duplicant standing on the ledge")]
        public static IEnumerator DuplicantOnLedge()
        {
            yield return LabDupes.New("the Duplicant", 2);
            GameObject dupe = ScenarioContext.Get("the Duplicant");
            dupe.transform.SetPosition(Grid.CellToPosCBC(Lab.Cell(2, 4), Grid.SceneLayer.Move));
            yield return Kit.Frames(5);
        }

        private static List<int> RowCells() =>
            ScenarioContext.Values.TryGetValue("the row", out object v) ? (List<int>)v : throw new Exception("no row: \"Given a row of ... reaching out from a ledge over a drop\" first");

        /// <summary>
        /// What the Deconstruct tool does to each piece of a drag from the ledge outward (DeconstructTool.DeconstructCell:
        /// the MarkForDeconstruct event and the priority picked), on the tiles only: the lab's backwalls behind them stay.
        /// </summary>
        [When("the player marks the row of {word} for deconstruction")]
        public static IEnumerator MarksRow(string plural)
        {
            BuildingDef def = (BuildingDef)ScenarioContext.Values["the row's building"];
            PrioritySetting priority = ToolMenu.Instance.PriorityScreen.GetLastSelectedPriority();
            foreach (int c in RowCells())
            {
                GameObject go = Grid.Objects[c, (int)def.ObjectLayer];
                Expect.That(go != null, "a piece of the row is missing");
                go.Trigger((int)GameHashes.MarkForDeconstruct);
                Prioritizable p = go.GetComponent<Prioritizable>();
                if (p != null) p.SetMasterPriority(priority);
            }
            yield return Kit.Frames(3);
        }

        [Then("the {word} are taken down from the far end within {int} minute(s)")]
        public static IEnumerator TakenDownFromFarEnd(string plural, int minutes)
        {
            BuildingDef def = (BuildingDef)ScenarioContext.Values["the row's building"];
            List<int> cells = RowCells();
            var order = new List<int>();
            Func<bool> done = () =>
            {
                for (int i = 0; i < cells.Count; i++)
                    if (!order.Contains(i + 1) && Grid.Objects[cells[i], (int)def.ObjectLayer] == null) order.Add(i + 1);
                return order.Count == cells.Count;
            };
            yield return Wait.GameTime(minutes * 60f, done, () => "only " + order.Count + " of " + cells.Count + " pieces are down (in this order, 1 = by the ledge: "
                + string.Join(", ", order.Select(i => i.ToString()).ToArray()) + ")");
            var want = Enumerable.Range(1, cells.Count).Reverse().ToList();
            Expect.That(order.SequenceEqual(want), "the pieces came down in this order (1 = by the ledge): " + string.Join(", ", order.Select(i => i.ToString()).ToArray()));
        }

        // ---------------------------------------------------------------- Debug button in sandbox

        [Given("the colony has sandbox unlocked")]
        public static void SandboxUnlocked()
        {
            ScenarioContext.SetupOnly("unlocking sandbox");
            bool was = SaveGame.Instance.sandboxEnabled;
            ScenarioContext.OnCleanup(() =>
            {
                SaveGame.Instance.sandboxEnabled = was;
                if (TopLeftControlScreen.Instance != null) TopLeftControlScreen.Instance.UpdateSandboxToggleState();
            });
            SaveGame.Instance.sandboxEnabled = true;
            TopLeftControlScreen.Instance.UpdateSandboxToggleState();
        }

        [Given("debug mode is off")]
        public static void DebugModeOff()
        {
            if (DebugHandler.enabled) throw new Exception("the game runs in debug mode already (debug_enable.txt or the cheat code)");
        }

        [When("the player clicks the DEBUG button beside SANDBOX")]
        public static IEnumerator ClicksDebugButton()
        {
            ScenarioContext.OnCleanup(() => { if (F.SandboxDebug.ours) F.SandboxDebug.SetDebug(false); });
            yield return Kit.Frames(2);
            MultiToggle button = TopLeftControlScreen.Instance.GetComponentsInChildren<MultiToggle>(true)
                .FirstOrDefault(t => t.name == "GravitasToolkitDebugButton" && t.gameObject.activeInHierarchy);
            Expect.That(button != null && button.onClick != null, "there is no DEBUG button beside SANDBOX");
            button.onClick();
            yield return Kit.Frames(2);
        }

        [Then("debug mode is on")]
        public static void DebugModeOn() => Expect.That(DebugHandler.enabled, "debug mode is off");

        // ---------------------------------------------------------------- Autosave waits for drags

        private const string AutosaveName = "AcceptanceDragAutosave.sav";

        private static long Len(string p)
        {
            try { return File.Exists(p) ? new FileInfo(p).Length : 0; } catch (Exception) { return 0; }
        }

        private static int TheBlock() =>
            ScenarioContext.Values.TryGetValue("the block", out object c) ? (int)c : throw new Exception("no block: \"Given a block of <element> in the lab\" first");

        /// <summary>
        /// With the Dig tool active and the virtual mouse on the block, the game's autosave call is made
        /// (Game.StartDelayedSave, as GameClock does at the autosave time, to a file of the test saves): the game first
        /// plays the save indicator's opening animation and starts the save when it ends. The left button goes down, and
        /// the animation is ended in the very frame the game takes the press (PlayerController.dragAction set, while it
        /// does not count it as a drag yet: that needs 0.3 s held or 6 pixels moved): a press made just before the
        /// indicator finishes, the case the game misses. The button stays down until the save is written or 3 seconds
        /// pass, then goes up. Whether the save was written while the button was down is noted for the Then steps. The
        /// file and the dig order go after.
        /// </summary>
        [When("an autosave comes due while the player holds the Dig tool down on the block")]
        public static IEnumerator AutosaveDuringDig()
        {
            int cell = TheBlock();
            string path = Path.Combine(Kit.SaveDir, AutosaveName);
            foreach (string f in new[] { path, Path.ChangeExtension(path, ".png") }) if (File.Exists(f)) File.Delete(f);
            ScenarioContext.Values["the autosave"] = path;
            ScenarioContext.OnCleanup(() =>
            {
                OniProbe.VirtualInput.ReleaseAll();
                SelectToolBack();
                GameObject placer = Grid.Objects[cell, (int)ObjectLayer.DigPlacer];
                if (placer != null) placer.Trigger((int)GameHashes.Cancel);
                foreach (string f in new[] { path, Path.ChangeExtension(path, ".png") })
                    try { if (File.Exists(f)) File.Delete(f); } catch (Exception) { }
            });
            PlayerController.Instance.ActivateTool(DigTool.Instance);
            LookAt(cell);
            yield return Kit.Frames(5);
            var log = new System.Text.StringBuilder();
            yield return OniProbe.VirtualInput.RunSequence(new[] { "cell:" + cell, "wait:3" }, log);
            PlayerController controller = PlayerController.Instance;
            Expect.That(controller.dragAction == global::Action.Invalid, "a mouse button is already down before the press");
            // The autosave call: the game plays the save indicator's opening animation (SaveActive) and starts the save
            // (Game.DelayedSave) when it ends. The step ends that animation itself, in the frame the press lands.
            SaveActive indicator = UnityEngine.Object.FindObjectOfType<SaveActive>();
            Game.Instance.StartDelayedSave(path, false, false);
            // The animation's end calls a stand-in that does nothing; the game's own continuation is called by the step.
            Game.CansaveCB startSave = indicator != null ? indicator.readyForSaveCallback : null;
            bool held = startSave != null;
            bool started = false;
            if (held)
            {
                indicator.readyForSaveCallback = () => { };
                ScenarioContext.OnCleanup(() => { if (!started && indicator != null) indicator.controller.Play("working_pst"); });
            }
            ScenarioContext.Note(held ? "the save indicator's opening animation was held until the press" : "no save indicator: the save started at the call");
            OniProbe.VirtualInput.KeyDown(KeyCode.Mouse0);
            for (int i = 0; i < 30 && controller.dragAction == global::Action.Invalid; i++) yield return null;
            Expect.That(controller.dragAction != global::Action.Invalid, "the game did not take the press of the left button");
            Expect.That(!controller.dragging, "the game counted the press as a drag in its first frame");
            if (held) { started = true; startSave(); }
            float until = Time.realtimeSinceStartup + 3f;
            while (Len(path) == 0 && Time.realtimeSinceStartup < until) yield return null;
            ScenarioContext.Values["saved during the drag"] = Len(path) > 0;
            OniProbe.VirtualInput.KeyUp(KeyCode.Mouse0);
            yield return OniProbe.VirtualInput.RunSequence(new[] { "wait:3", "release" }, log);
            yield return Kit.Frames(5);
        }

        [Then("the block is marked for digging")]
        public static void BlockMarkedForDigging()
        {
            int cell = TheBlock();
            Expect.That(Grid.Objects[cell, (int)ObjectLayer.DigPlacer] != null, "the block is not marked for digging: the dig was lost");
        }

        [Then("the autosave is written after the drag")]
        public static IEnumerator AutosaveAfterDrag()
        {
            string path = (string)ScenarioContext.Values["the autosave"];
            Expect.That(!(bool)ScenarioContext.Values["saved during the drag"], "the autosave was written while the mouse button was still down");
            yield return Wait.Until(() => Len(path) > 0, 60f, "the autosave to be written after the drag");
            yield return Wait.Stable(() => Len(path) + "/" + Len(Path.ChangeExtension(path, ".png")), 30, 60f, "the autosave on disk");
        }

        // ---------------------------------------------------------------- Real-time clock

        [Then("the colony meters end with the computer's time")]
        public static void MetersShowTime()
        {
            F.ClockMeter clock = F.ClockMeter.Current;
            Expect.That(clock != null && clock.gameObject.activeInHierarchy, "the colony meters show no clock");
            ClockFormat format = Options.Instance.RealTimeClockFormat;
            System.DateTime now = System.DateTime.Now;
            var accepted = new[] { now.AddMinutes(-1), now, now.AddMinutes(1) }.Select(t => F.ClockMeter.TimeText(t, format)).ToList();
            Expect.That(accepted.Contains(clock.Text), "the clock shows \"" + clock.Text + "\" at " + accepted[1]);
            F.PerfMonitor.PerfMeter fps = F.PerfMonitor.PerfMeter.Current;
            if (fps != null && fps.gameObject.activeInHierarchy && fps.transform.parent == clock.transform.parent)
                Expect.That(clock.transform.GetSiblingIndex() > fps.transform.GetSiblingIndex(), "the clock stands before the frame rate");
            else
                ScenarioContext.Note("no frame rate meter beside the clock: its order is not checked");
        }

        // ---------------------------------------------------------------- Vertical sync setting

        /// <summary>
        /// Opens the Graphics options screen (as the Options menu's Graphics button does) and clicks its Vertical Sync row.
        /// The screen is closed after, deactivated as a modal screen (its Done button only destroys it, which keeps the pause
        /// it took: in the game it opens over the pause menu, which holds one anyway); vertical sync and the choice go back.
        /// </summary>
        [When("the player clicks Vertical Sync in the Graphics options")]
        public static IEnumerator ClicksVsync()
        {
            int vsync = QualitySettings.vSyncCount;
            bool? chosen = Options.Instance.VsyncSettingOn;
            int gameVsync = F.VsyncSetting.gameVsync;
            ScenarioContext.Values["vertical sync before"] = vsync;
            GraphicsOptionsScreen screen = null;
            ScenarioContext.OnCleanup(() =>
            {
                if (screen != null) screen.Deactivate();
                Options.Instance.VsyncSettingOn = chosen;
                POptions.WriteSettings(Options.Instance);
                QualitySettings.vSyncCount = vsync;
                F.VsyncSetting.gameVsync = gameVsync;
            });
            OptionsMenuScreen options = Expect.NotNull(ScreenPrefabs.Instance.OptionsScreen, "the Options menu");
            screen = Util.KInstantiateUI<GraphicsOptionsScreen>(options.graphicsOptionsScreenPrefab.gameObject, GameScreenManager.Instance.ssOverlayCanvas, true);
            yield return Kit.Frames(5);
            MultiToggle toggle = screen.GetComponentsInChildren<MultiToggle>(true).FirstOrDefault(t => t.name == "VsyncToggle" && t.gameObject.activeInHierarchy);
            Expect.That(toggle != null && toggle.onClick != null, "the Graphics options have no Vertical Sync row");
            toggle.onClick();
            yield return Kit.Frames(2);
        }

        [Then("vertical sync has switched without pressing Apply")]
        public static void VsyncSwitched()
        {
            int before = (int)ScenarioContext.Values["vertical sync before"];
            int now = QualitySettings.vSyncCount;
            Expect.That(before > 0 != now > 0, "vertical sync is still " + (now > 0 ? "on" : "off") + " (vSyncCount " + before + " -> " + now + ")");
        }

        // ---------------------------------------------------------------- Loading screen messages

        private static void SeeLoadingScreen(List<string> seen)
        {
            LoadingOverlay overlay = LoadingOverlay.instance;
            if (overlay != null)
            {
                LocText text = overlay.GetComponentInChildren<LocText>(true);
                if (text != null && !string.IsNullOrEmpty(text.text) && !seen.Contains(text.text)) seen.Add(text.text);
            }
            F.LoadingScreen feature = F.LoadingScreen.instance;
            if (feature != null && feature.scene != null && feature.scene.Lines != null)
                foreach (string line in feature.scene.Lines) if (!seen.Contains(line)) seen.Add(line);
        }

        /// <summary>
        /// Saves the colony (AcceptanceLoading.sav in the test saves) and loads it as the Load screen's Load button does
        /// (LoadingOverlay.Load, which shows the loading screen, then LoadScreen.DoLoad), reading the loading screen's
        /// text, and the lines the feature's own window shows when it has one, in the frames before the load starts.
        /// Nothing the scenario named is carried over.
        /// </summary>
        [When("the player loads the colony again")]
        public static IEnumerator LoadsColonyAgain()
        {
            Kit.Pause();
            yield return Kit.Frames(10);
            string saved = SaveLoader.Instance.Save(Path.Combine(Kit.SaveDir, "AcceptanceLoading.sav"), false, false);
            yield return Wait.Stable(() => Len(saved) + "/" + Len(Path.ChangeExtension(saved, ".png")), 30, 60f, "the save on disk");
            Expect.That(Len(saved) > 0, "the colony was not saved (" + saved + " is missing or empty)");
            var seen = new List<string>();
            Game old = Game.Instance;
            LoadingOverlay.Load(() => LoadScreen.DoLoad(saved));
            SeeLoadingScreen(seen);
            for (int i = 0; i < 120 && ReferenceEquals(Game.Instance, old) && old != null; i++)
            {
                yield return null;
                SeeLoadingScreen(seen);
            }
            ScenarioContext.Values["the loading screen"] = seen;
            yield return Wait.Until(() => Game.Instance != null && Game.Instance != old && !Game.Instance.IsLoading()
                && SpeedControlScreen.Instance != null && GameClock.Instance != null && Kit.Dupes().Count > 0, 240f, "the colony to load again");
            yield return Kit.Frames(30);
            OniProbe.Ui.CloseDialogs();
            Kit.Pause();
            Runner.CompactMemory();
            ScenarioContext.Objects.Clear();
            ScenarioContext.Note("the loading screen showed: " + string.Join(" | ", seen.ToArray()));
        }

        [Then("the loading screen showed a line about one of the colony's Duplicants")]
        public static void LoadingLineAboutDuplicant()
        {
            var seen = (List<string>)ScenarioContext.Values["the loading screen"];
            List<string> names = Kit.Dupes().Select(d => d.GetProperName()).ToList();
            Expect.That(seen.Any(line => names.Any(n => line.Contains(n))), "no line names a Duplicant of the colony; the loading screen showed: "
                + (seen.Count == 0 ? "nothing" : string.Join(" | ", seen.ToArray())));
        }
    }
}
