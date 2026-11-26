// PlanWithoutMaterials. Option set at run time (Options.Instance + FeatureRegistry.ApplyOptions, never written to the file);
// left off at the end, as by default.
// Steps (one run, arg ignored):
//  on:  Tile opened through the plan menu auto-selects a material in stock; a discovered material short of the Tile's
//       mass shows its amount in red, its button can be clicked and selected, the build tool is handed out with it,
//       and a click on the map places an order with it. Wire dragged with a short metal: every segment is an order.
//       A building with no material of its kind in stock (plan menu state Materials, if the colony has one) gets the
//       build tool once a short material is picked; the header still says "insufficient".
//       The short material is spawned next to a Duplicant; the Tile order is built from it (game unpaused, speed 3).
//       Copy building on that Tile selects its (short again) material.
//  live off: with the copied card still open, turning the option off drops the short selection.
//  off: Tile and the short-only building as in the base game: short material not selectable, no build tool with it.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class PlanWithoutMaterialsTest
    {
        private static readonly string[] TileCandidates =
            { "Obsidian", "Katairite", "MaficRock", "Granite", "IgneousRock", "Shale", "Fossil", "SedimentaryRock", "Sandstone" };

        private static readonly string[] WireCandidates =
            { "Wolframite", "GoldAmalgam", "AluminumOre", "Cobaltite", "Cuprite", "IronOre", "Electrum" };

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("PlanWithoutMaterials", output);
            var feature = Kit.Feature("PlanWithoutMaterials");
            if (!r.Require(feature != null && !feature.Broken && feature.Installed, "feature registered and patched",
                feature == null ? "missing" : "broken=" + feature.Broken + " installed=" + feature.Installed))
            {
                r.Summary();
                yield break;
            }
            bool wasOn = GravitasToolkit.Core.Options.Instance.PlanWithoutMaterials;
            try
            {
                IEnumerator body = Body(r);
                while (body.MoveNext())
                {
                    yield return body.Current;
                }
            }
            finally
            {
                SetOption(wasOn);
                if (PlanScreen.Instance != null && PlanScreen.Instance.ProductInfoScreen != null)
                {
                    PlanScreen.Instance.ProductInfoScreen.Close();
                }
                SelectTool.Instance.Activate();
                Kit.Pause();
            }
            r.Summary();
        }

        private static IEnumerator Body(Report r)
        {
            WorldInventory inv = ClusterManager.Instance.activeWorld.worldInventory;
            MinionIdentity dupe = Kit.Dupes().Where(d => d.GetMyWorldId() == Kit.ActiveWorld)
                .OrderBy(d => d.GetComponent<Navigator>().CurrentNavType == NavType.Floor ? 0 : 1).FirstOrDefault();
            if (!r.Require(dupe != null, "a Duplicant on the active world")) yield break;
            int dupeCell = Grid.PosToCell(dupe);
            Kit.Pause();
            Kit.Focus(dupe.gameObject, 8f);
            yield return Kit.Frames(5);

            BuildingDef tileDef = Assets.GetBuildingDef("Tile");
            BuildingDef wireDef = Assets.GetBuildingDef("Wire");
            Tag tileShort = PickShort(tileDef, TileCandidates, inv);
            Tag wireShort = PickShort(wireDef, WireCandidates, inv);
            r.Info("tile: " + tileShort + " " + inv.GetAmount(tileShort, true) + " kg of " + tileDef.Mass[0]
                + "; wire: " + wireShort + " " + inv.GetAmount(wireShort, true) + " kg of " + wireDef.Mass[0]);
            if (!r.Require(tileShort.IsValid && wireShort.IsValid, "short materials found")) yield break;

            // ---------- on ----------
            SetOption(true);
            r.Check(Kit.Feature("PlanWithoutMaterials").Active, "on: feature active");

            yield return Open(tileDef);
            MaterialSelector sel = Selector(0);
            Tag auto = sel.CurrentSelectedElement;
            bool anyInStock = MaterialSelector.GetValidMaterials(tileDef.CraftRecipe.Ingredients[0].tag)
                .Any(t => DiscoveredResources.Instance.IsDiscovered(t) && inv.GetAmount(t, true) >= tileDef.Mass[0]);
            if (anyInStock)
            {
                r.Check(auto.IsValid && inv.GetAmount(auto, true) >= tileDef.Mass[0], "on: Tile auto-selects a material in stock",
                    auto + " " + (auto.IsValid ? inv.GetAmount(auto, true).ToString("F0") : "-") + " kg");
            }
            r.Check(sel.ElementToggles.ContainsKey(tileShort) && sel.ElementToggles[tileShort].gameObject.activeSelf, "on: short material shown");
            MaterialSelector.ToggleRefs refs = sel.toggleRefs[sel.ElementToggles[tileShort]];
            r.Check(refs.heldText.color == Constants.NEGATIVE_COLOR, "on: short amount stays red", refs.heldText.color.ToString());
            r.Check(refs.enoughMass && refs.clickHandlersSetForEnoughMass, "on: short material button clickable");
            r.Check(refs.imageToggleState.currentState != ImageToggleState.State.Disabled, "on: button not drawn disabled",
                refs.imageToggleState.currentState.ToString());
            CountUndiscoveredShown(r, sel, "on");

            sel.TrySelectMaterial(tileShort, tileDef.CraftRecipe);
            yield return Kit.Frames(3);
            r.Equal(tileShort, sel.CurrentSelectedElement, "on: short material selected");
            r.Check(PlayerController.Instance.ActiveTool == BuildTool.Instance && BuildTool.Instance.def == tileDef
                && BuildTool.Instance.selectedElements != null && BuildTool.Instance.selectedElements[0] == tileShort,
                "on: build tool active with the short material", ToolName());
            yield return Kit.Frames(10);
            r.Equal(tileShort, sel.CurrentSelectedElement, "on: selection kept over frames (no auto swap)");

            int tileCell = TileCellNear(tileDef, dupeCell, dupe.GetComponent<Navigator>());
            if (!r.Require(tileCell != Grid.InvalidCell, "a cell for the Tile near the Duplicant",
                "dupe at " + Grid.CellToXY(dupeCell) + " " + dupe.GetProperName())) yield break;
            r.Info("tile cell " + Grid.CellToXY(tileCell) + ", dupe " + Grid.CellToXY(dupeCell));
            yield return Kit.ClickWorld(Grid.CellToPosCCC(tileCell, Grid.SceneLayer.Move));
            yield return Kit.Frames(5);
            Constructable tileOrder = OrderAt(tileCell, tileDef);
            r.Check(tileOrder != null, "on: Tile order placed");
            if (tileOrder != null)
            {
                r.Equal(tileShort, tileOrder.SelectedElementsTags[0], "on: order uses the short material");
            }

            // Wire drag with a short metal.
            yield return Open(wireDef);
            MaterialSelector wsel = Selector(0);
            wsel.TrySelectMaterial(wireShort, wireDef.CraftRecipe);
            yield return Kit.Frames(3);
            r.Check(PlayerController.Instance.ActiveTool == WireBuildTool.Instance && WireBuildTool.Instance.selectedElements != null
                && WireBuildTool.Instance.selectedElements[0] == wireShort, "on: wire tool active with the short metal", ToolName());
            List<int> wireCells = new List<int>();
            int wy = Grid.CellToXY(dupeCell).y + 2, wx = Grid.CellToXY(dupeCell).x - 1;
            for (int i = 0; i < 3; i++) wireCells.Add(Grid.XYToCell(wx + i, wy));
            bool wireFree = wireCells.All(c => Grid.IsValidCell(c) && Grid.Objects[c, (int)ObjectLayer.Wire] == null
                && Grid.Objects[c, (int)ObjectLayer.WireTile] == null);
            if (wireFree)
            {
                yield return Drag(wireCells);
                int placed = wireCells.Count(c => OrderAt(c, wireDef) is Constructable k && k.SelectedElementsTags[0] == wireShort);
                r.Equal(3, placed, "on: dragged wire orders with the short metal");
                foreach (int c in wireCells)
                {
                    Constructable k = OrderAt(c, wireDef);
                    if (k != null) k.gameObject.Trigger((int)GameHashes.Cancel);
                }
            }
            else
            {
                r.Info("wire cells taken, wire drag skipped");
            }

            // A building with nothing of its material in stock.
            BuildingDef starved = Assets.BuildingDefs.FirstOrDefault(d => d.ShowInBuildMenu && !d.Deprecated && !d.DebugOnly && d.IsAvailable()
                && d.CraftRecipe != null && d.CraftRecipe.Ingredients.Count == 1
                && PlanScreen.Instance.tagCategoryMap.ContainsKey(d.Tag)
                && PlanScreen.Instance.GetBuildableState(d) == PlanScreen.RequirementsState.Materials
                && PlanScreen.Instance.activeCategoryBuildingToggles != null
                && MaterialSelector.GetValidMaterials(d.CraftRecipe.Ingredients[0].tag).Any(t => DiscoveredResources.Instance.IsDiscovered(t)));
            Tag starvedMat = Tag.Invalid;
            if (starved != null)
            {
                starvedMat = MaterialSelector.GetValidMaterials(starved.CraftRecipe.Ingredients[0].tag).First(t => DiscoveredResources.Instance.IsDiscovered(t));
                r.Info("no-stock building: " + starved.PrefabID + " with " + starvedMat);
                yield return Open(starved);
                MaterialSelector ssel = Selector(0);
                r.Check(!ssel.CurrentSelectedElement.IsValid, "on: nothing auto-selected when nothing is in stock", ssel.CurrentSelectedElement.ToString());
                r.Check(ssel.BadBG.activeSelf, "on: header still says insufficient");
                ssel.TrySelectMaterial(starvedMat, starved.CraftRecipe);
                yield return Kit.Frames(3);
                r.Check(IsBuildToolFor(starved, starvedMat), "on: build tool handed out with no stock at all", ToolName());
            }
            else
            {
                r.Info("no building with plan state Materials in this colony; that case not run");
            }

            // Spawn the Tile's material and let the Duplicants build the order.
            if (tileOrder != null)
            {
                tileOrder.GetComponent<Prioritizable>().SetMasterPriority(new PrioritySetting(PriorityScreen.PriorityClass.topPriority, 1));
                Element el = ElementLoader.GetElement(tileShort);
                el.substance.SpawnResource(Grid.CellToPosCCC(dupeCell, Grid.SceneLayer.Ore), tileDef.Mass[0], 293.15f, byte.MaxValue, 0);
                PlanScreen.Instance.ProductInfoScreen.Close();
                SelectTool.Instance.Activate();
                Kit.Unpause();
                SpeedControlScreen.Instance.SetSpeed(2);
                bool[] built = new bool[1];
                yield return Kit.Until(() => BuiltAt(tileCell, tileDef) != null, 150f, built);
                Kit.Pause();
                GameObject done = BuiltAt(tileCell, tileDef);
                r.Check(built[0], "on: order built once the material exists",
                    built[0] ? null : (tileOrder != null ? string.Join(" | ", Kit.StatusItems(tileOrder.gameObject).ToArray()) : "order gone"));
                if (done != null)
                {
                    r.Equal(tileShort, done.GetComponent<PrimaryElement>().Element.tag, "on: built of the short material");
                    yield return Kit.Frames(5);
                    float left = inv.GetAmount(tileShort, true);
                    r.Info(tileShort + " left: " + left.ToString("F1") + " kg");

                    // Copy building selects the (again short) material.
                    PlanScreen.Instance.CopyBuildingOrder(done.GetComponent<Building>());
                    yield return Kit.Frames(5);
                    MaterialSelector csel = Selector(0);
                    if (left < tileDef.Mass[0])
                    {
                        r.Equal(tileShort, csel.CurrentSelectedElement, "on: copy building keeps the short material");
                        r.Check(IsBuildToolFor(tileDef, tileShort), "on: copy building hands out the tool", ToolName());

                        // Live off with the card open.
                        SetOption(false);
                        yield return Kit.Frames(5);
                        Tag now = Selector(0).CurrentSelectedElement;
                        r.Check(now != tileShort, "live off: short selection dropped", now.ToString());
                        r.Check(!IsBuildToolFor(tileDef, tileShort), "live off: no tool with the short material", ToolName());

                        // Off: copy building falls back as in the base game.
                        PlanScreen.Instance.ProductInfoScreen.Close();
                        SelectTool.Instance.Activate();
                        yield return Kit.Frames(3);
                        PlanScreen.Instance.CopyBuildingOrder(done.GetComponent<Building>());
                        yield return Kit.Frames(5);
                        r.Check(Selector(0).CurrentSelectedElement != tileShort, "off: copy building cannot pick the short material",
                            Selector(0).CurrentSelectedElement.ToString());
                    }
                    else
                    {
                        r.Info("material still in stock after building; copy checks skipped");
                    }
                }
            }

            // Auto-selection prefers stock: the last Tile material (short) loses to one in stock.
            SetOption(true);
            Tag stocked = new Tag("Sandstone");
            if (stocked == tileShort) stocked = new Tag("Granite");
            if (PlanScreen.Instance.ProductInfoScreen.currentDef != null) PlanScreen.Instance.ProductInfoScreen.Close();
            SelectTool.Instance.Activate();
            ElementLoader.GetElement(stocked).substance.SpawnResource(Grid.CellToPosCCC(dupeCell, Grid.SceneLayer.Ore),
                tileDef.Mass[0] * 2f, 293.15f, byte.MaxValue, 0);
            Kit.Unpause();
            bool[] counted = new bool[1];
            yield return Kit.Until(() => inv.GetAmount(stocked, true) >= tileDef.Mass[0], 30f, counted);
            Kit.Pause();
            Tag previous = SaveGame.Instance.materialSelectorSerializer.GetPreviousElement(ClusterManager.Instance.activeWorldId, 0,
                tileDef.CraftRecipe.Result);
            r.Info("previous Tile material " + previous + "; " + stocked + " in stock " + inv.GetAmount(stocked, true).ToString("F0") + " kg");
            if (r.Check(counted[0], "on: spawned " + stocked + " counted in stock"))
            {
                yield return Open(tileDef);
                Tag picked = Selector(0).CurrentSelectedElement;
                r.Check(picked.IsValid && inv.GetAmount(picked, true) >= tileDef.Mass[0], "on: Tile auto-selects a material in stock",
                    picked + " (" + (picked.IsValid ? inv.GetAmount(picked, true).ToString("F0") : "-") + " kg)");
            }

            // ---------- off ----------
            SetOption(false);
            r.Check(!Kit.Feature("PlanWithoutMaterials").Active, "off: feature inactive");
            yield return Open(tileDef);
            sel = Selector(0);
            if (inv.GetAmount(tileShort, true) < tileDef.Mass[0])
            {
                refs = sel.toggleRefs[sel.ElementToggles[tileShort]];
                r.Check(!refs.enoughMass, "off: short material not clickable");
                r.Check(!sel.IsEnoughMass(tileShort), "off: IsEnoughMass false as in the base game");
                Tag before = sel.CurrentSelectedElement;
                sel.TrySelectMaterial(tileShort, tileDef.CraftRecipe);
                yield return Kit.Frames(3);
                r.Equal(before, sel.CurrentSelectedElement, "off: selection unchanged");
                r.Check(!IsBuildToolFor(tileDef, tileShort), "off: no build tool with the short material", ToolName());
            }
            if (starved != null && PlanScreen.Instance.GetBuildableState(starved) == PlanScreen.RequirementsState.Materials)
            {
                yield return Open(starved);
                MaterialSelector ssel = Selector(0);
                ssel.TrySelectMaterial(starvedMat, starved.CraftRecipe);
                yield return Kit.Frames(3);
                r.Check(!ssel.CurrentSelectedElement.IsValid, "off: no-stock building: nothing selectable");
                r.Check(PlayerController.Instance.ActiveTool is PrebuildTool, "off: no-stock building gets only the preview tool", ToolName());
                r.Equal(MaterialSelectionPanel.BuildableState.Forbidden_InsufficientResources,
                    PlanScreen.Instance.IsDefBuildableForMaterialSelectionPanel(starved), "off: panel state as in the base game");
            }
            CountUndiscoveredShown(r, Selector(0), "off");
            if (tileOrder != null && BuiltAt(tileCell, tileDef) == null && OrderAt(tileCell, tileDef) is Constructable left2)
            {
                left2.gameObject.Trigger((int)GameHashes.Cancel);
            }
        }

        private static void SetOption(bool on)
        {
            GravitasToolkit.Core.Options.Instance.PlanWithoutMaterials = on;
            GravitasToolkit.Core.FeatureRegistry.ApplyOptions();
        }

        private static Tag PickShort(BuildingDef def, string[] candidates, WorldInventory inv)
        {
            List<Tag> valid = MaterialSelector.GetValidMaterials(def.CraftRecipe.Ingredients[0].tag);
            foreach (bool needDiscovered in new[] { true, false })
            {
                foreach (string id in candidates)
                {
                    Tag t = new Tag(id);
                    if (!valid.Contains(t) || ElementLoader.GetElement(t) == null || inv.GetAmount(t, true) >= def.Mass[0])
                    {
                        continue;
                    }
                    if (needDiscovered && !DiscoveredResources.Instance.IsDiscovered(t))
                    {
                        continue;
                    }
                    if (!DiscoveredResources.Instance.IsDiscovered(t))
                    {
                        DiscoveredResources.Instance.Discover(t);
                    }
                    return t;
                }
            }
            return Tag.Invalid;
        }

        private static IEnumerator Open(BuildingDef def)
        {
            ProductInfoScreen card = PlanScreen.Instance.ProductInfoScreen;
            if (card.currentDef != null)
            {
                card.Close();
                SelectTool.Instance.Activate();
                yield return Kit.Frames(3);
            }
            PlanScreen.Instance.CopyBuildingOrder(def, "DEFAULT_FACADE");
            yield return Kit.Frames(5);
        }

        private static MaterialSelector Selector(int i) => PlanScreen.Instance.ProductInfoScreen.materialSelectionPanel.materialSelectors[i];

        private static bool IsBuildToolFor(BuildingDef def, Tag mat) =>
            PlayerController.Instance.ActiveTool == BuildTool.Instance && BuildTool.Instance.def == def
            && BuildTool.Instance.selectedElements != null && BuildTool.Instance.selectedElements.Count > 0
            && BuildTool.Instance.selectedElements[0] == mat;

        private static string ToolName()
        {
            InterfaceTool t = PlayerController.Instance.ActiveTool;
            return t == null ? "no tool" : t.GetType().Name;
        }

        private static void CountUndiscoveredShown(Report r, MaterialSelector sel, string phase)
        {
            int shown = sel.ElementToggles.Count(p => p.Value.gameObject.activeSelf && !DiscoveredResources.Instance.IsDiscovered(p.Key));
            r.Equal(0, shown, phase + ": undiscovered materials stay hidden");
        }

        // A cell next to the Duplicant (not where it stands), on the floor it walks on, where a Tile can go.
        private static int TileCellNear(BuildingDef def, int dupeCell, Navigator nav)
        {
            Vector2I d = Grid.CellToXY(dupeCell);
            for (int dist = 2; dist <= 12; dist++)
            {
                foreach (int[] o in new[] { new[] { dist, 0 }, new[] { -dist, 0 }, new[] { dist, 1 }, new[] { -dist, 1 }, new[] { dist, -1 }, new[] { -dist, -1 } })
                {
                    int c = Grid.XYToCell(d.x + o[0], d.y + o[1]);
                    if (Grid.IsValidCell(c) && Grid.IsVisible(c) && !Grid.Solid[c] && Grid.Objects[c, (int)ObjectLayer.Building] == null
                        && nav.CanReach(c)
                        && def.IsValidPlaceLocation(null, c, Orientation.Neutral, out _)
                        && def.IsValidBuildLocation(null, c, Orientation.Neutral, false, out _))
                    {
                        return c;
                    }
                }
            }
            return Grid.InvalidCell;
        }

        private static Constructable OrderAt(int cell, BuildingDef def)
        {
            for (int layer = 0; layer < (int)ObjectLayer.NumLayers; layer++)
            {
                GameObject go = Grid.Objects[cell, layer];
                Constructable k = go == null ? null : go.GetComponent<Constructable>();
                if (k != null && k.GetComponent<Building>().Def == def)
                {
                    return k;
                }
            }
            return null;
        }

        private static GameObject BuiltAt(int cell, BuildingDef def)
        {
            GameObject go = Grid.Objects[cell, (int)def.ObjectLayer];
            return go != null && go.GetComponent<BuildingComplete>() != null && go.GetComponent<Building>().Def == def ? go : null;
        }

        private static IEnumerator Drag(IList<int> cells)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var steps = new List<string>();
            Vector2 p0 = ToolkitProbe.Coords.ToTopLeft(ToolkitProbe.Coords.CellToScreen(cells[0]));
            steps.Add("move:" + p0.x.ToString("F1", inv) + ":" + p0.y.ToString("F1", inv));
            steps.Add("wait:3");
            steps.Add("down:Mouse0");
            steps.Add("wait:3");
            for (int i = 1; i < cells.Count; i++)
            {
                Vector2 p = ToolkitProbe.Coords.ToTopLeft(ToolkitProbe.Coords.CellToScreen(cells[i]));
                steps.Add("move:" + p.x.ToString("F1", inv) + ":" + p.y.ToString("F1", inv));
                steps.Add("wait:3");
            }
            steps.Add("up:Mouse0");
            steps.Add("wait:3");
            steps.Add("release");
            yield return ToolkitProbe.VirtualInput.RunSequence(steps.ToArray(), new StringBuilder());
            yield return Kit.Frames(5);
        }
    }
}
