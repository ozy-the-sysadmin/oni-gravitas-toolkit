// InstantSandbox: with sandbox and its Instant Build setting on, drags the ordinary tools with the virtual mouse and
// checks the result arrives at once (game paused, so no Duplicant can have done it).
// arg: "on" | "off" (sandbox mode + Instant Build) | "dig" | "decon" | "mop" | "pipe" | "harvest"
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class InstantSandboxTest
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static string Move(int c) { Vector2 p = ToolkitProbe.Coords.ToTopLeft(ToolkitProbe.Coords.CellToScreen(c)); return "move:" + p.x.ToString("F1", Inv) + ":" + p.y.ToString("F1", Inv); }

        static IEnumerator Drag(InterfaceTool tool, List<int> cells)
        {
            Vector3 mid = Grid.CellToPosCCC(cells[cells.Count / 2], Grid.SceneLayer.Move);
            CameraController.Instance.SnapTo(new Vector3(mid.x, mid.y, CameraController.Instance.transform.position.z), 8f);
            yield return Kit.Frames(5);
            PlayerController.Instance.ActivateTool(tool);
            yield return Kit.Frames(3);
            var steps = new List<string> { Move(cells[0]), "wait:3", "down:Mouse0", "wait:3" };
            foreach (int c in cells.Skip(1)) { steps.Add(Move(c)); steps.Add("wait:3"); }
            steps.AddRange(new[] { "up:Mouse0", "wait:3", "release" });
            yield return ToolkitProbe.VirtualInput.RunSequence(steps.ToArray(), new StringBuilder());
            SelectTool.Instance.Activate();
            yield return Kit.Frames(10);
        }

        static int FindRun(System.Func<int, bool> ok, int len)
        {
            int centre = Kit.CameraCell();
            WorldContainer wc = ClusterManager.Instance.GetWorld(Grid.WorldIdx[centre]);
            for (int y = (int)wc.maximumBounds.y - 2; y > (int)wc.minimumBounds.y + 1; y--)
                for (int x = (int)wc.minimumBounds.x + 2; x < (int)wc.maximumBounds.x - len - 2; x++)
                {
                    int s = Grid.XYToCell(x, y);
                    bool all = true;
                    for (int i = 0; i < len && all; i++) all = ok(Grid.OffsetCell(s, i, 0));
                    if (all) return s;
                }
            return Grid.InvalidCell;
        }

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("InstantSandbox " + arg, output);
            Kit.Pause();
            if (arg == "on" || arg == "off")
            {
                bool on = arg == "on";
                if (on) SaveGame.Instance.sandboxEnabled = true;
                Game.Instance.SandboxModeActive = on;
                if (!on) SaveGame.Instance.sandboxEnabled = false;
                if (SandboxToolParameterMenu.instance != null) SandboxToolParameterMenu.instance.settings.InstantBuild = true;
                yield return Kit.Frames(3);
                r.Info("sandbox active=" + Game.Instance.SandboxModeActive + " instant=" + (SandboxToolParameterMenu.instance != null && SandboxToolParameterMenu.instance.settings.InstantBuild));
            }
            else if (arg == "dig")
            {
                int s = FindRun(c => Grid.Solid[c] && !Grid.Foundation[c] && Grid.IsVisible(c) && !Diggable.Undiggable(Grid.Element[c])
                    && Grid.Objects[c, (int)ObjectLayer.Building] == null && Grid.Objects[c, 7] == null, 4);
                var cells = Enumerable.Range(0, 4).Select(i => Grid.OffsetCell(s, i, 0)).ToList();
                r.Info("cells " + string.Join(",", cells) + " elements " + string.Join(",", cells.Select(c => Grid.Element[c].id)));
                yield return Drag(DigTool.Instance, cells);
                Kit.Unpause(); yield return Kit.Frames(5); Kit.Pause();
                r.Info("after: solid=" + string.Join(",", cells.Select(c => Grid.Solid[c])) + " dig orders=" + cells.Count(c => Grid.Objects[c, 7] != null));
                r.Check(cells.All(c => !Grid.Solid[c]), "cells dug at once");
            }
            else if (arg == "decon")
            {
                int s = Kit.FindPlaceableCell("Ladder", Kit.CameraCell(), 30);
                var placed = new List<GameObject>();
                for (int i = 0; i < 3; i++) { var g = Kit.SpawnBuilding("Ladder", Grid.OffsetCell(s, 0, i), out string f); if (g != null) placed.Add(g); }
                yield return Kit.Frames(3);
                r.Info("ladders placed " + placed.Count + " at " + s);
                yield return Drag(DeconstructTool.Instance, Enumerable.Range(0, 3).Select(i => Grid.OffsetCell(s, 0, i)).ToList());
                r.Check(placed.All(g => g == null), "ladders deconstructed at once", string.Join(",", placed.Select(g => g == null ? "gone" : "still there")));
            }
            else if (arg == "mop")
            {
                int s = FindRun(c => !Grid.Solid[c] && Grid.IsVisible(c) && Grid.Solid[Grid.CellBelow(c)] && Grid.Objects[c, (int)ObjectLayer.Building] == null && Grid.Element[c].IsGas, 3);
                var cells = Enumerable.Range(0, 3).Select(i => Grid.OffsetCell(s, i, 0)).ToList();
                foreach (int c in cells) SimMessages.AddRemoveSubstance(c, SimHashes.DirtyWater, CellEventLogger.Instance.FallingWaterAddToSim, 40f, 300f, byte.MaxValue, 0);
                Kit.Unpause(); yield return Kit.Frames(5); Kit.Pause();
                r.Info("puddles: " + string.Join(",", cells.Select(c => Grid.Element[c].id + " " + Grid.Mass[c].ToString("F1"))));
                int bottlesBefore = Kit.Find("DirtyWater").Count;
                yield return Drag(MopTool.Instance, cells);
                Kit.Unpause(); yield return Kit.Frames(8); Kit.Pause();
                r.Info("after: " + string.Join(",", cells.Select(c => Grid.Element[c].id + " " + Grid.Mass[c].ToString("F1"))));
                var bottles = Object.FindObjectsByType<Pickupable>(FindObjectsSortMode.None).Where(p => p != null && p.PrefabID() == SimHashes.DirtyWater.CreateTag() && cells.Contains(Grid.PosToCell(p))).ToList();
                r.Info("polluted water bottles on those cells: " + bottles.Count + " (" + string.Join(",", bottles.Select(b => b.GetComponent<PrimaryElement>().Mass.ToString("F1"))) + " kg)");
                r.Check(cells.All(c => !Grid.Element[c].IsLiquid) && bottles.Count > 0, "liquid mopped at once and bottled");
            }
            else if (arg == "pipe")
            {
                var flow = Game.Instance.liquidConduitFlow;
                int target = Grid.InvalidCell;
                foreach (var go in Kit.Find("LiquidConduit", Kit.ActiveWorld).Take(3000))
                {
                    int c = Grid.PosToCell(go);
                    if (Grid.IsVisible(c) && flow.GetContents(c).mass > 1f) { target = c; break; }
                }
                if (!r.Require(target != Grid.InvalidCell, "a liquid pipe with contents")) { r.Summary(); yield break; }
                r.Info("pipe cell " + target + " contents " + flow.GetContents(target).element + " " + flow.GetContents(target).mass);
                yield return Drag(EmptyPipeTool.Instance, new List<int> { target });
                r.Info("after: contents " + flow.GetContents(target).mass + "; DebugHandler.InstantBuildMode=" + DebugHandler.InstantBuildMode);
                r.Check(flow.GetContents(target).mass <= 0.001f, "pipe emptied at once");
                r.Check(!DebugHandler.InstantBuildMode, "debug instant flag lowered again");
            }
            else if (arg == "harvest")
            {
                Harvestable ready = Components.HarvestDesignatables.Items.Where(h => h != null && h.GetMyWorldId() == Kit.ActiveWorld)
                    .Select(h => h.GetComponent<Harvestable>()).FirstOrDefault(h => h != null && h.CanBeHarvested && Grid.IsVisible(Grid.PosToCell(h)));
                if (!r.Require(ready != null, "a plant ready to harvest")) { r.Summary(); yield break; }
                int c = Grid.PosToCell(ready);
                r.Info("plant " + ready.name + " at " + c);
                yield return Drag(HarvestTool.Instance, new List<int> { c });
                r.Check(ready == null || !ready.CanBeHarvested, "harvested at once");
            }
            r.Summary();
        }
    }
}

