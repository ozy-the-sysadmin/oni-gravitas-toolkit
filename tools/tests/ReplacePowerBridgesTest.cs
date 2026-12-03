// ReplacePowerBridges: building a power bridge or joint plate over another replaces it, through the build tool's own
// code (BuildTool.TryBuild) and the order's own completion (Constructable.OnCompleteWork, materials put in its storage).
// Steps (OniTests.ReplacePowerBridgesTest.Run "<step>"), in this order, one launch:
//   setup     carves a sealed lab (no Duplicant), builds finished: Wire Bridge, Conductive Wire Bridge, Insulated
//             Conductive Wire Bridge (row y 3), Heavi-Watt Joint Plate, Heavi-Watt Conductive Joint Plate, a joint plate
//             for a tile, a Tile for a joint plate, two plates for the orientation and tool checks (row y 6); orders over
//             each with the build tool: Conductive over Wire Bridge, Insulated over Conductive, Wire Bridge turned half a
//             turn over Insulated, Conductive plate over plate, plate over Conductive plate, Tile over plate, plate over
//             Tile (the base game's). Checks each order sits in the middle cell only and the old one keeps its connectors.
//             Refused: a plate and a wire bridge turned a quarter turn. Deconstruct and Cancel with the Power overlay: a
//             joint plate's connector cell does nothing, its own cell marks / unmarks it. Puts the materials in each order
//             and saves as RPB.sav: orders over bridges are left out, their materials saved loose; still there after.
//   complete  finishes every order; checks the new building, the old one gone, connectors and the power link.
//   load      loads RPB.sav;  after  (once loaded) orders over bridges gone, the old bridges intact, the materials loose;
//             the Tile-over-plate and plate-over-Tile orders kept.
// Lab position in rpb.txt (state folder). ReplacePowerBridgesNoMod.cs checks RPB.sav without the mod.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OniTests
{
    public static class ReplacePowerBridgesTest
    {
        private const int W = 32, H = 10;
        private const int BridgeY = 3, PlateY = 6;
        private static string StateFile => Path.Combine(Kit.StateDir, "rpb.txt");

        /// <summary>One case: what is built, what is ordered over it, where, the order's orientation.</summary>
        private sealed class Case
        {
            public string Old, New;
            public int X, Y;
            public Orientation Turn;
            public bool OverBridge;
            public Case(string old, string neu, int x, int y, Orientation turn, bool overBridge)
            {
                Old = old; New = neu; X = x; Y = y; Turn = turn; OverBridge = overBridge;
            }
        }

        private static readonly Case[] Cases =
        {
            new Case("WireBridge", "WireRefinedBridge", 3, BridgeY, Orientation.Neutral, true),
            new Case("WireRefinedBridge", "WireRubberBridge", 8, BridgeY, Orientation.Neutral, true),
            new Case("WireRubberBridge", "WireBridge", 13, BridgeY, Orientation.R180, true),
            new Case("WireBridgeHighWattage", "WireRefinedBridgeHighWattage", 3, PlateY, Orientation.Neutral, true),
            new Case("WireRefinedBridgeHighWattage", "WireBridgeHighWattage", 8, PlateY, Orientation.Neutral, true),
            new Case("WireBridgeHighWattage", "Tile", 13, PlateY, Orientation.Neutral, false),
            new Case("Tile", "WireBridgeHighWattage", 18, PlateY, Orientation.Neutral, false),
        };
        private const int TurnedPlateX = 23, ToolPlateX = 28, TurnedBridgeX = 20;

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("ReplacePowerBridges " + arg, output);
            IEnumerator body = arg == "setup" ? Setup(r) : arg == "complete" ? Complete(r) : arg == "after" ? After(r) : null;
            if (body == null)
            {
                r.Check(false, "unknown step " + arg);
            }
            else
            {
                while (body.MoveNext())
                {
                    yield return body.Current;
                }
            }
            r.Summary();
        }

        public static string Load(string arg)
        {
            Kit.Pause();
            return TestLab.Load("RPB");
        }

        // ---------------------------------------------------------------- setup

        private static IEnumerator Setup(Report r)
        {
            r.Check(Kit.Feature("ReplacePowerBridges").Active, "feature active");
            Kit.Pause();
            if (!r.Require(FindLab(out int x0, out int y0), "found a place for the lab")) yield break;
            File.WriteAllText(StateFile, x0 + "," + y0);
            r.Info("lab at " + x0 + "," + y0);
            yield return TestLab.Carve(x0, y0, W, H, new[] { new[] { 1, 1, W - 2, H - 2 } }, new int[1]);
            Kit.Pause();
            Func<int, int, int> at = (x, y) => Grid.XYToCell(x0 + x, y0 + y);

            foreach (Case c in Cases)
            {
                r.Check(TestLab.Build(c.Old, at(c.X, c.Y), null, c.Old) != null, "built " + c.Old + " at x " + c.X);
            }
            GameObject turnedPlate = TestLab.Build("WireBridgeHighWattage", at(TurnedPlateX, PlateY), null, "turned");
            GameObject toolPlate = TestLab.Build("WireBridgeHighWattage", at(ToolPlateX, PlateY), null, "tool");
            GameObject turnedBridge = TestLab.Build("WireBridge", at(TurnedBridgeX, BridgeY), null, "turned bridge");
            r.Check(turnedPlate != null && toolPlate != null && turnedBridge != null, "built the plates and bridge for the refusals and tools");
            yield return Kit.Frames(5);

            bool instantWas = DebugHandler.InstantBuildMode;
            DebugHandler.InstantBuildMode = false;
            try
            {
                foreach (Case c in Cases)
                {
                    int cell = at(c.X, c.Y);
                    GameObject old = Building(cell, c.Old);
                    yield return Open(c.New);
                    TryBuild(c.New, cell, c.Turn, r);
                    Constructable order = Order(c.New, cell);
                    string what = c.New + " over " + c.Old + ": ";
                    r.Check(order != null, what + "order placed", Describe(cell));
                    r.Check(old != null && Building(cell, c.Old) == old, what + "old one still there");
                    if (c.OverBridge && old != null)
                    {
                        old.GetComponent<UtilityNetworkLink>().GetCells(out int e1, out int e2);
                        r.Check(Grid.Objects[e1, (int)ObjectLayer.WireConnectors] == old && Grid.Objects[e2, (int)ObjectLayer.WireConnectors] == old,
                            what + "old one keeps its connector cells");
                        r.Check(!old.HasTag(GameTags.HasInvalidPorts), what + "old one's ports not flagged");
                    }
                    if (order != null)
                    {
                        Fill(order);
                    }
                }

                // Refusals: a quarter turn.
                BuildingDef plate = Assets.GetBuildingDef("WireBridgeHighWattage");
                int turnedCell = at(TurnedPlateX, PlateY);
                bool ok = plate.IsValidPlaceLocation(null, turnedCell, Orientation.R90, true, out string why);
                r.Check(!ok, "plate turned a quarter: refused", why);
                yield return Open("WireBridgeHighWattage");
                TryBuild("WireBridgeHighWattage", turnedCell, Orientation.R90, r);
                r.Check(Order("WireBridgeHighWattage", turnedCell) == null, "plate turned a quarter: no order", Describe(turnedCell));
                r.Check(Building(turnedCell, "WireBridgeHighWattage") == turnedPlate, "plate turned a quarter: old plate stays");
                r.Check(plate.IsValidPlaceLocation(null, turnedCell, Orientation.R180, true, out why), "plate turned half a turn: accepted", why);
                BuildingDef bridge = Assets.GetBuildingDef("WireRefinedBridge");
                int turnedBridgeCell = at(TurnedBridgeX, BridgeY);
                r.Check(!bridge.IsValidPlaceLocation(null, turnedBridgeCell, Orientation.R90, true, out why), "bridge turned a quarter: refused", why);
                r.Check(bridge.IsValidPlaceLocation(null, turnedBridgeCell, Orientation.Neutral, true, out why), "bridge facing the same way: accepted", why);
            }
            finally
            {
                DebugHandler.InstantBuildMode = instantWas;
                if (PlanScreen.Instance.ProductInfoScreen.currentDef != null) PlanScreen.Instance.ProductInfoScreen.Close();
                PlayerController.Instance.ActivateTool(SelectTool.Instance);
            }
            yield return Kit.Frames(5);

            // Deconstruct and Cancel under the Power overlay.
            int plateCell = at(ToolPlateX, PlateY), portCell = at(ToolPlateX + 1, PlateY);
            Deconstructable decon = toolPlate.GetComponent<Deconstructable>();
            try
            {
                PlayerController.Instance.ActivateTool(DeconstructTool.Instance);
                OverlayScreen.Instance.ToggleOverlay(OverlayModes.Power.ID);
                yield return Kit.Frames(5);
                DeconstructTool.Instance.DeconstructCell(portCell);
                r.Check(!decon.IsMarkedForDeconstruction(), "Deconstruct on a connector cell: plate not marked");
                DeconstructTool.Instance.DeconstructCell(plateCell);
                r.Check(decon.IsMarkedForDeconstruction(), "Deconstruct on the plate's cell (Power overlay): marked");
                PlayerController.Instance.ActivateTool(CancelTool.Instance);
                yield return Kit.Frames(5);
                CancelTool.Instance.OnDragTool(portCell, 0);
                r.Check(decon.IsMarkedForDeconstruction(), "Cancel on a connector cell: still marked");
                CancelTool.Instance.OnDragTool(plateCell, 0);
                r.Check(!decon.IsMarkedForDeconstruction(), "Cancel on the plate's cell (Power overlay): unmarked");
            }
            finally
            {
                OverlayScreen.Instance.ToggleOverlay(OverlayModes.None.ID);
                PlayerController.Instance.ActivateTool(SelectTool.Instance);
            }

            // Save with the orders pending.
            yield return Kit.Frames(10);
            var orders = Cases.Select(c => Order(c.New, at(c.X, c.Y))).ToList();
            SaveLoader.Instance.Save(Kit.SaveDir + "RPB.sav", false, false);
            yield return Kit.Frames(2);
            SaveManager saves = SaveLoader.Instance.saveManager;
            for (int i = 0; i < Cases.Length; i++)
            {
                SaveLoadRoot root = orders[i] != null ? orders[i].GetComponent<SaveLoadRoot>() : null;
                List<SaveLoadRoot> list = root != null ? saves.GetSaveLoadRootList(root) : null;
                r.Check(list != null && list.Contains(root), Cases[i].New + " over " + Cases[i].Old + ": order registered again after saving");
                Storage storage = orders[i] != null ? orders[i].GetComponent<Storage>() : null;
                r.Check(storage != null && storage.items.Count > 0 && storage.items.All(it => it.GetComponent<SaveLoadRoot>().registered == false),
                    Cases[i].New + " over " + Cases[i].Old + ": its materials stored again after saving");
            }
            r.Check(File.Exists(Kit.SaveDir + "RPB.sav"), "saved RPB.sav");
        }

        // ---------------------------------------------------------------- complete

        private static IEnumerator Complete(Report r)
        {
            if (!ReadState(r, out int x0, out int y0)) yield break;
            Func<int, int, int> at = (x, y) => Grid.XYToCell(x0 + x, y0 + y);
            Kit.Pause();
            foreach (Case c in Cases)
            {
                Constructable order = Order(c.New, at(c.X, c.Y));
                if (!r.Check(order != null, c.New + " over " + c.Old + ": order there")) continue;
                order.OnCompleteWork(null);
            }
            yield return TestLab.RunFor(3f);
            Dictionary<int, int> links = Game.Instance.electricalConduitSystem.links;
            foreach (Case c in Cases)
            {
                int cell = at(c.X, c.Y);
                string what = c.New + " over " + c.Old + ": ";
                GameObject built = Building(cell, c.New);
                r.Check(built != null, what + "built", Describe(cell));
                r.Check(Building(cell, c.Old) == null || c.Old == c.New, what + "old one gone");
                r.Check(Order(c.New, cell) == null, what + "order gone");
                if (built != null && built.TryGetComponent(out UtilityNetworkLink link))
                {
                    link.GetCells(out int e1, out int e2);
                    r.Check(Grid.Objects[e1, (int)ObjectLayer.WireConnectors] == built && Grid.Objects[e2, (int)ObjectLayer.WireConnectors] == built,
                        what + "connector cells are the new one's");
                    r.Check(links.TryGetValue(e1, out int other) && other == e2, what + "power link between its connectors");
                    r.Check(built.GetComponent<Rotatable>() == null || built.GetComponent<Rotatable>().GetOrientation() == c.Turn, what + "orientation kept");
                }
            }
        }

        // ---------------------------------------------------------------- after loading RPB.sav

        private static IEnumerator After(Report r)
        {
            if (!ReadState(r, out int x0, out int y0)) yield break;
            Func<int, int, int> at = (x, y) => Grid.XYToCell(x0 + x, y0 + y);
            Kit.Pause();
            yield return Kit.Frames(5);
            foreach (Case c in Cases)
            {
                int cell = at(c.X, c.Y);
                string what = c.New + " over " + c.Old + ": ";
                GameObject old = Building(cell, c.Old);
                r.Check(old != null, what + "old one there", Describe(cell));
                Constructable order = Order(c.New, cell);
                if (c.OverBridge)
                {
                    r.Check(order == null, what + "order not loaded");
                    r.Check(LooseNear(cell) > 0f, what + "its materials lie loose nearby", LooseNear(cell).ToString("F1") + " kg");
                    if (old != null)
                    {
                        old.GetComponent<UtilityNetworkLink>().GetCells(out int e1, out int e2);
                        r.Check(Grid.Objects[e1, (int)ObjectLayer.WireConnectors] == old && Grid.Objects[e2, (int)ObjectLayer.WireConnectors] == old,
                            what + "old one has its connector cells");
                    }
                }
                else
                {
                    r.Check(order != null, what + "order kept (the base game can finish it)");
                }
            }
        }

        // ---------------------------------------------------------------- helpers

        internal static GameObject Building(int cell, string defId)
        {
            foreach (ObjectLayer l in new[] { ObjectLayer.Building, ObjectLayer.FoundationTile })
            {
                GameObject go = Grid.Objects[cell, (int)l];
                if (go != null && go.GetComponent<BuildingComplete>() != null && go.GetComponent<Building>().Def.PrefabID == defId) return go;
            }
            // A wire bridge is in Grid.Objects only at its ends.
            foreach (int end in new[] { Grid.CellLeft(cell), Grid.CellRight(cell), Grid.CellAbove(cell), Grid.CellBelow(cell) })
            {
                GameObject go = Grid.Objects[end, (int)ObjectLayer.WireConnectors];
                if (go != null && go.GetComponent<BuildingComplete>() != null && go.GetComponent<Building>().Def.PrefabID == defId && Grid.PosToCell(go) == cell) return go;
            }
            return null;
        }

        private static Constructable Order(string defId, int cell)
        {
            BuildingDef def = Assets.GetBuildingDef(defId);
            if (def.ReplacementLayer == ObjectLayer.NumLayers) return null;
            GameObject go = Grid.Objects[cell, (int)def.ReplacementLayer];
            Constructable c = go != null ? go.GetComponent<Constructable>() : null;
            return c != null && c.IsReplacementTile && go.GetComponent<Building>().Def == def ? c : null;
        }

        /// <summary>Opens the building's card as a player does (the tool reads its priority).</summary>
        private static IEnumerator Open(string defId)
        {
            ProductInfoScreen card = PlanScreen.Instance.ProductInfoScreen;
            if (card.currentDef != null)
            {
                card.Close();
                PlayerController.Instance.ActivateTool(SelectTool.Instance);
                yield return Kit.Frames(3);
            }
            PlanScreen.Instance.CopyBuildingOrder(Assets.GetBuildingDef(defId), "DEFAULT_FACADE");
            yield return Kit.Frames(5);
        }

        /// <summary>The mouse over the cell (the preview follows it), then one click of the build tool.</summary>
        private static void TryBuild(string defId, int cell, Orientation turn, Report r)
        {
            BuildingDef def = Assets.GetBuildingDef(defId);
            BuildTool tool = BuildTool.Instance;
            if (PlayerController.Instance.ActiveTool != tool || tool.def != def)
            {
                tool.Activate(def, def.DefaultElements().ToArray());
            }
            if (tool.selectedElements == null || tool.selectedElements.Count == 0)
            {
                tool.selectedElements = def.DefaultElements();
            }
            tool.buildingOrientation = turn;
            Rotatable rot = tool.visualizer != null ? tool.visualizer.GetComponent<Rotatable>() : null;
            if (rot != null) rot.SetOrientation(turn);
            tool.UpdateVis(Grid.CellToPosCCC(cell, Grid.SceneLayer.Building));
            tool.lastDragCell = -1;
            try
            {
                tool.TryBuild(cell);
            }
            catch (Exception e)
            {
                r.Info("TryBuild " + defId + ": " + e.GetType().Name + " (after placing, harness artefact when the tool is not opened from the menu)");
            }
        }

        /// <summary>Puts what the order needs in its storage, as deliveries would.</summary>
        private static void Fill(Constructable order)
        {
            Storage storage = order.GetComponent<Storage>();
            foreach (Recipe.Ingredient ing in order.Recipe.GetAllIngredients(order.SelectedElementsTags))
            {
                Element el = ElementLoader.GetElement(ing.tag);
                if (el == null) continue;
                GameObject chunk = el.substance.SpawnResource(order.transform.GetPosition(), ing.amount, 293.15f, byte.MaxValue, 0, prevent_merge: true);
                storage.Store(chunk, true);
            }
        }

        private static float LooseNear(int cell)
        {
            Vector2I c = Grid.CellToXY(cell);
            float kg = 0f;
            foreach (Pickupable p in Components.Pickupables.Items)
            {
                if (p == null || p.storage != null) continue;
                Vector2I pc = Grid.CellToXY(Grid.PosToCell(p));
                if (Math.Abs(pc.x - c.x) <= 2 && Math.Abs(pc.y - c.y) <= 2) kg += p.GetComponent<PrimaryElement>().Mass;
            }
            return kg;
        }

        private static string Describe(int cell)
        {
            var parts = new List<string> { Grid.CellToXY(cell).ToString() };
            foreach (ObjectLayer l in new[] { ObjectLayer.Building, ObjectLayer.FoundationTile, ObjectLayer.ReplacementTile, ObjectLayer.Canvases, ObjectLayer.WireConnectors })
            {
                GameObject go = Grid.Objects[cell, (int)l];
                if (go != null) parts.Add(l + "=" + go.name + (go.GetComponent<BuildingComplete>() != null ? "" : "(site)"));
            }
            return string.Join(" ", parts.ToArray());
        }

        private static bool ReadState(Report r, out int x0, out int y0)
        {
            x0 = y0 = 0;
            if (!r.Require(File.Exists(StateFile), "lab state file")) return false;
            string[] p = File.ReadAllText(StateFile).Split(',');
            x0 = int.Parse(p[0]);
            y0 = int.Parse(p[1]);
            return true;
        }

        /// <summary>A W x H place on the active world with nothing built in or near it, away from Duplicants.</summary>
        private static bool FindLab(out int x0, out int y0)
        {
            WorldContainer world = ClusterManager.Instance.activeWorld;
            Vector2I min = world.WorldOffset, size = world.WorldSize;
            Vector2I from = Grid.CellToXY(Kit.CameraCell());
            var dupes = Kit.Dupes().Select(d => Grid.CellToXY(Grid.PosToCell(d))).ToList();
            var spots = new List<Vector2I>();
            for (int y = min.y + 6; y + H + 6 < min.y + size.y; y += 2)
                for (int x = min.x + 6; x + W + 6 < min.x + size.x; x += 2)
                    spots.Add(new Vector2I(x, y));
            foreach (Vector2I s in spots.OrderBy(s => Math.Abs(s.x - from.x) + Math.Abs(s.y - from.y)))
            {
                if (dupes.Any(d => d.x >= s.x - 6 && d.x <= s.x + W + 6 && d.y >= s.y - 6 && d.y <= s.y + H + 6)) continue;
                if (Clear(s.x - 2, s.y - 2, W + 4, H + 4, world.id))
                {
                    x0 = s.x;
                    y0 = s.y;
                    return true;
                }
            }
            x0 = y0 = 0;
            return false;
        }

        private static readonly ObjectLayer[] Busy =
        {
            ObjectLayer.Building, ObjectLayer.FoundationTile, ObjectLayer.LadderTile, ObjectLayer.Backwall, ObjectLayer.Wire, ObjectLayer.WireConnectors,
            ObjectLayer.GasConduit, ObjectLayer.LiquidConduit, ObjectLayer.SolidConduit, ObjectLayer.LogicWire, ObjectLayer.Plants,
        };

        private static bool Clear(int x0, int y0, int w, int h, int world)
        {
            for (int y = y0; y < y0 + h; y++)
                for (int x = x0; x < x0 + w; x++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (!Grid.IsValidCell(cell) || Grid.WorldIdx[cell] != world || Grid.Element[cell].id == SimHashes.Unobtanium
                        || World.Instance.zoneRenderData.GetSubWorldZoneType(cell) == ProcGen.SubWorld.ZoneType.Space
                        || Grid.Temperature[cell] > 330f)
                        return false;
                    foreach (ObjectLayer l in Busy)
                        if (Grid.Objects[cell, (int)l] != null) return false;
                }
            return true;
        }
    }
}
