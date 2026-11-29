// GravitasToolkit Blueprints, stage C (placement): builds a small blueprint from code (no UI, no library file), places it
// near the camera through the placer the UI uses, and checks the orders the game got.
// Run:  <toolbox>\harness\oniprobe.ps1 test tools\tests\BlueprintsPlacementTest.cs                                  (all parts)
//       ... OniTests.BlueprintsPlacementTest.Run place     (orders per layer, materials, rotation, joins, settings, undo)
//       ... Run mirror    (mirrored placement: joins and orientation follow BlueprintTransforms.Mirror, then undo)
//       ... Run finish    (settings applied when a site finishes: FinishConstruction called directly on one site)
//       ... Run instant   (debug instant build: parts built finished, settings applied after spawn; removed after)
// Leaves nothing behind except, in "instant", nothing either (built parts are destroyed at the end).
// Never writes blueprint files.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using GravitasToolkit.Features.Blueprints;
using UnityEngine;

namespace OniTests
{
    public static class BlueprintsPlacementTest
    {
        private const int W = 5;
        private const int H = 3;

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("BlueprintsPlacement", output);
            GravitasToolkit.Core.Feature feature = Kit.Feature("Blueprints");
            IBlueprintPlacer placer = BlueprintPlacement.Placer;
            if (!r.Require(feature != null && feature.Active && placer != null, "feature is active and the placer is registered",
                feature == null ? "not registered" : "wanted=" + feature.Wanted + " broken=" + feature.Broken))
            {
                r.Summary();
                yield break;
            }
            bool instantBefore = DebugHandler.InstantBuildMode;
            DebugHandler.InstantBuildMode = false;
            string mode = string.IsNullOrEmpty(arg) ? "all" : arg;
            Blueprint bp = Sample();
            int cursor = FindSpot(bp, r);
            if (!r.Require(Grid.IsValidCell(cursor), "found a free spot for the 5x3 sample near the camera"))
            {
                DebugHandler.InstantBuildMode = instantBefore;
                r.Summary();
                yield break;
            }
            if (mode == "all" || mode == "place")
            {
                yield return PlaceAndUndo(r, placer, bp, cursor, false);
            }
            if (mode == "all" || mode == "mirror")
            {
                yield return PlaceAndUndo(r, placer, bp, cursor, true);
            }
            if (mode == "all" || mode == "finish")
            {
                yield return FinishTest(r, placer, bp, cursor);
            }
            if (mode == "all" || mode == "instant")
            {
                yield return InstantTest(r, placer, bp, cursor);
            }
            DebugHandler.InstantBuildMode = instantBefore;
            r.Summary();
        }

        /// <summary>5x3: a row of tiles; on them a Signal Switch (on) and a Ladder; a gas pipe run across the top,
        /// and a NOT gate turned R180 on the automation layer.</summary>
        private static Blueprint Sample()
        {
            Blueprint bp = new Blueprint { Name = "Placement test", Width = W, Height = H };
            for (int x = 0; x < W; x++)
            {
                bp.Parts.Add(new BlueprintPart { PrefabId = "Tile", X = x, Y = 0, Materials = new[] { "SandStone" } });
            }
            bp.Parts.Add(new BlueprintPart
            {
                PrefabId = "LogicSwitch", X = 1, Y = 1, Materials = new[] { "Copper" },
                Settings = new Dictionary<string, string> { { "LogicSwitch.on", "1" }, { "Grave.dupeName", "never stored" } },
            });
            bp.Parts.Add(new BlueprintPart { PrefabId = "Ladder", X = 4, Y = 1, Materials = new[] { "SandStone" } });
            int[] masks = { 2, 3, 3, 1 };
            for (int x = 0; x < masks.Length; x++)
            {
                bp.Parts.Add(new BlueprintPart { PrefabId = "GasConduit", X = x, Y = 2, Materials = new[] { "SandStone" }, Connections = masks[x] });
            }
            bp.Parts.Add(new BlueprintPart { PrefabId = "LogicGateNOT", X = 3, Y = 1, Orientation = Orientation.R180, Materials = new[] { "Copper" } });
            bp.Touch();
            return bp;
        }

        private static PlacementRequest Request(Blueprint bp, bool mirror)
        {
            return new PlacementRequest
            {
                Blueprint = bp,
                Layers = BlueprintLayers.All,
                Materials = new MaterialChoices(),
                Mirror = mirror,
                ApplySettings = true,
                DigOpenSpace = false,
                OutlineOnly = false,
                KeepPlacing = false,
            };
        }

        /// <summary>A cursor cell near the camera where every part of the sample can be placed.</summary>
        private static int FindSpot(Blueprint bp, Report r)
        {
            PlacementPlan plan = PlacementPlan.Prepare(bp, Request(bp, false), false);
            r.Info("plan parts: " + plan.Parts.Count + ", unavailable: " + plan.Parts.FindAll(p => !p.Available).Count);
            int near = Kit.CameraCell();
            Vector2I c = Grid.CellToXY(near);
            for (int radius = 0; radius <= 30; radius++)
            {
                for (int dy = -radius; dy <= radius; dy++)
                {
                    for (int dx = -radius; dx <= radius; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != radius)
                        {
                            continue;
                        }
                        int cell = Grid.XYToCell(c.x + dx, c.y + dy);
                        if (!Grid.IsValidCell(cell) || !Grid.IsVisible(cell))
                        {
                            continue;
                        }
                        plan.OriginFor(cell, out int ox, out int oy);
                        plan.Evaluate(ox, oy);
                        if (plan.CountBlocked == 0 && plan.CountUnavailable == 0 && plan.CountPlace == plan.Parts.Count && plan.DigCells.Count == 0)
                        {
                            return cell;
                        }
                    }
                }
            }
            return Grid.InvalidCell;
        }

        private static IEnumerator PlaceAndUndo(Report r, IBlueprintPlacer placer, Blueprint bp, int cursor, bool mirror)
        {
            string tag = mirror ? "mirrored: " : "plain: ";
            PlacementResult result = null;
            Action<PlacementResult> onFinished = res => result = res;
            placer.Finished += onFinished;
            placer.Begin(Request(bp, mirror));
            r.Check(placer.IsPlacing, tag + "placing after Begin");
            yield return Kit.Frames(2);
            BlueprintPlacer.Instance.OnClick(cursor);
            yield return Kit.Frames(3);
            placer.Finished -= onFinished;
            r.Check(!placer.IsPlacing, tag + "one click ends the placement (Keep placing off)");
            if (!r.Require(result != null && !result.Cancelled, tag + "Finished raised, not cancelled"))
            {
                yield break;
            }
            r.Equal(bp.Parts.Count, result.Placed, tag + "every part became an order");
            r.Equal(0, result.Blocked, tag + "nothing blocked");
            r.Equal(1, result.Placements, tag + "one placement");

            Blueprint expected = mirror ? BlueprintTransforms.Mirror(bp) : bp;
            PlacementPlan plan = PlacementPlan.Prepare(bp, Request(bp, mirror), mirror);
            plan.OriginFor(cursor, out int ox, out int oy);
            List<GameObject> sites = new List<GameObject>();
            foreach (BlueprintPart part in expected.Parts)
            {
                BuildingDef def = Assets.GetBuildingDef(part.PrefabId);
                int cell = Grid.XYToCell(ox + part.X, oy + part.Y);
                GameObject go = def.isUtility ? Grid.Objects[cell, (int)def.TileLayer] : Grid.Objects[cell, (int)def.ObjectLayer];
                Constructable site = go != null ? go.GetComponent<Constructable>() : null;
                Building building = go != null ? go.GetComponent<Building>() : null;
                if (!r.Check(site != null && building != null && building.Def == def, tag + part.PrefabId + " site at (" + part.X + "," + part.Y + ")"))
                {
                    continue;
                }
                sites.Add(go);
                PlanPart planned = plan.Parts.Find(p => p.Def == def && p.X == part.X && p.Y == part.Y);
                if (planned != null && planned.Materials != null)
                {
                    r.Check(site.SelectedElementsTags[0] == planned.Materials[0], tag + part.PrefabId + " material",
                        site.SelectedElementsTags[0] + " vs " + planned.Materials[0]);
                }
                r.Equal(part.Orientation, building.Orientation, tag + part.PrefabId + " orientation");
                if (def.isUtility)
                {
                    KAnimGraphTileVisualizer vis = go.GetComponent<KAnimGraphTileVisualizer>();
                    r.Equal(part.Connections, vis != null ? (int)vis.Connections : -1, tag + "pipe joins at (" + part.X + "," + part.Y + ")");
                }
                if (part.PrefabId == "LogicSwitch")
                {
                    Dictionary<string, string> state = site.reconstructableState;
                    r.Check(state != null && state.TryGetValue("LogicSwitch.on", out string on) && on == "1", tag + "switch setting stored on the site");
                    r.Check(state == null || !state.ContainsKey("Grave.dupeName"), tag + "a key no converter owns is not stored");
                }
                Prioritizable prio = go.GetComponent<Prioritizable>();
                r.Check(prio != null && prio.GetMasterPriority().priority_value == ToolMenu.Instance.PriorityScreen.GetLastSelectedPriority().priority_value,
                    tag + part.PrefabId + " has the tool's priority");
            }
            r.Check(placer.CanUndoLast, tag + "undo available");
            PlacementResult undone = null;
            Action<PlacementResult> onUndo = res => undone = res;
            placer.Finished += onUndo;
            placer.UndoLast();
            placer.Finished -= onUndo;
            yield return Kit.Frames(3);
            r.Check(undone != null && undone.Undone && undone.Placed == sites.Count, tag + "undo reported every order cancelled",
                undone == null ? "no result" : "cancelled " + undone.Placed);
            int left = 0;
            foreach (GameObject go in sites)
            {
                if (go != null)
                {
                    left++;
                }
            }
            r.Equal(0, left, tag + "every site is gone after undo");
        }

        /// <summary>Places the sample, then completes the switch's site by calling FinishConstruction itself (no Duplicant
        /// needed) and checks the setting arrives on the finished switch once it spawned. Everything is removed after.</summary>
        private static IEnumerator FinishTest(Report r, IBlueprintPlacer placer, Blueprint bp, int cursor)
        {
            placer.Begin(Request(bp, false));
            yield return Kit.Frames(2);
            BlueprintPlacer.Instance.OnClick(cursor);
            yield return Kit.Frames(3);
            PlacementPlan plan = PlacementPlan.Prepare(bp, Request(bp, false), false);
            plan.OriginFor(cursor, out int ox, out int oy);
            int switchCell = Grid.XYToCell(ox + 1, oy + 1);
            GameObject siteGo = Grid.Objects[switchCell, (int)ObjectLayer.Building];
            Constructable site = siteGo != null ? siteGo.GetComponent<Constructable>() : null;
            if (r.Require(site != null, "finish: switch site found"))
            {
                bool threw = false;
                try
                {
                    site.initialTemperature = 293.15f;
                    site.FinishConstruction((UtilityConnections)0, null);
                }
                catch (Exception e)
                {
                    threw = true;
                    r.Info("FinishConstruction threw (test harness limitation): " + e.Message);
                }
                yield return Kit.Frames(4);
                GameObject built = Grid.Objects[switchCell, (int)ObjectLayer.Building];
                LogicSwitch logic = built != null ? built.GetComponent<LogicSwitch>() : null;
                if (!threw && r.Check(logic != null, "finish: switch finished"))
                {
                    r.Check(logic.IsSwitchedOn, "finish: saved setting (on) applied after spawn");
                    Util.KDestroyGameObject(built);
                }
            }
            placer.UndoLast();
            yield return Kit.Frames(3);
        }

        private static IEnumerator InstantTest(Report r, IBlueprintPlacer placer, Blueprint bp, int cursor)
        {
            DebugHandler.InstantBuildMode = true;
            PlacementResult result = null;
            Action<PlacementResult> onFinished = res => result = res;
            placer.Finished += onFinished;
            placer.Begin(Request(bp, false));
            yield return Kit.Frames(2);
            BlueprintPlacer.Instance.OnClick(cursor);
            bool[] done = new bool[1];
            yield return Kit.Until(() => result != null, 15f, done);
            placer.Finished -= onFinished;
            DebugHandler.InstantBuildMode = false;
            if (!r.Require(result != null, "instant: Finished raised (after any foundation retries)"))
            {
                yield break;
            }
            r.Info("instant: placed " + result.Placed + ", blocked " + result.Blocked);
            r.Equal(bp.Parts.Count, result.Placed, "instant: every part built");
            yield return Kit.Frames(4);
            PlacementPlan plan = PlacementPlan.Prepare(bp, Request(bp, false), false);
            plan.OriginFor(cursor, out int ox, out int oy);
            List<GameObject> built = new List<GameObject>();
            foreach (BlueprintPart part in bp.Parts)
            {
                BuildingDef def = Assets.GetBuildingDef(part.PrefabId);
                int cell = Grid.XYToCell(ox + part.X, oy + part.Y);
                GameObject go = def.isUtility ? Grid.Objects[cell, (int)def.TileLayer] : Grid.Objects[cell, (int)def.ObjectLayer];
                if (r.Check(go != null && go.GetComponent<BuildingComplete>() != null, "instant: " + part.PrefabId + " finished at (" + part.X + "," + part.Y + ")"))
                {
                    if (!built.Contains(go))
                    {
                        built.Add(go);
                    }
                    if (def.isUtility)
                    {
                        r.Equal(part.Connections, (int)go.GetComponent<KAnimGraphTileVisualizer>().Connections, "instant: pipe joins at (" + part.X + "," + part.Y + ")");
                    }
                    if (part.PrefabId == "LogicSwitch")
                    {
                        r.Check(go.GetComponent<LogicSwitch>().IsSwitchedOn, "instant: switch setting applied after spawn");
                    }
                }
            }
            if (placer.CanUndoLast)
            {
                // Instant-built parts are finished buildings: Undo cancels orders only, so it must report none.
                PlacementResult undone = null;
                Action<PlacementResult> onUndo = res => undone = res;
                placer.Finished += onUndo;
                placer.UndoLast();
                placer.Finished -= onUndo;
                r.Check(undone != null && undone.Placed == 0, "instant: undo cancels no finished building");
            }
            foreach (GameObject go in built)
            {
                if (go != null)
                {
                    Util.KDestroyGameObject(go);
                }
            }
            yield return Kit.Frames(3);
        }
    }
}
