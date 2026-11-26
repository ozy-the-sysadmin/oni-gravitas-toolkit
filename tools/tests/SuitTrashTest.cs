// SuitTrashOutput: a worn-out suit converted next to a dock goes onto the dock's outputs, with what it held.
// args:
//   "<dockCell>"      rail only (no pipes on the fluid outputs): worn Atmo Suit AND its oxygen canister reach a
//                     receptacle on the rail (the fallback that keeps rail-only setups working).
//   "gas:<dockCell>"  rail + a gas pipe dragged from the gas output into a Gas Reservoir: the worn suit reaches the
//                     receptacle, the 30 kg of oxygen reaches the reservoir through the pipe (no canister on the rail,
//                     none left on the floor).
//   "liquid:<jetDockCell>"  Jet Suit Dock only: rail + gas pipe into a Gas Reservoir + liquid pipe from the liquid output
//                     into a Liquid Reservoir; a worn Jet Suit with 30 kg oxygen and 25 kg Petroleum: worn suit in the
//                     receptacle, oxygen in the gas reservoir, fuel in the liquid reservoir, nothing on the floor.
//   "jetrail:<jetDockCell>" Jet Suit Dock, rail only: worn suit, oxygen canister and fuel bottle all reach the receptacle.
//   "port:<dockCell>" reports the port cells only.
// The dock cell is any cell of a SuitLocker / JetSuitLocker / LeadSuitLocker / OxygenMaskLocker (probe `find?id=`).
// Rails, gas and liquid pipes near the ports are removed first (test save only).
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class SuitTrashTest
    {
        const float OxygenKg = 30f;
        const float FuelKg = 25f;

        static string RailItems(IEnumerable<int> cells)
        {
            var flow = Game.Instance.solidConduitFlow;
            var sb = new List<string>();
            foreach (int c in cells)
            {
                var contents = flow.GetContents(c);
                Pickupable p = flow.GetPickupable(contents.pickupableHandle);
                if (p != null) sb.Add(c + ":" + p.PrefabID() + " " + p.TotalAmount.ToString("F1"));
            }
            return string.Join(", ", sb.ToArray());
        }

        static UtilityConnections Dir(int from, int to)
        {
            Grid.CellToXY(from, out int fx, out int fy);
            Grid.CellToXY(to, out int tx, out int ty);
            if (tx > fx) return UtilityConnections.Right;
            if (tx < fx) return UtilityConnections.Left;
            return ty > fy ? UtilityConnections.Up : UtilityConnections.Down;
        }

        // L-shaped path, horizontal first (leaves the dock sideways), then vertical. Used for the rail.
        static List<int> LPath(int from, int to)
        {
            Grid.CellToXY(from, out int px, out int py);
            Grid.CellToXY(to, out int bx, out int by);
            var cells = new List<int> { from };
            int x = px, y = py;
            while (x != bx) { x += System.Math.Sign(bx - x); cells.Add(Grid.XYToCell(x, y)); }
            while (y != by) { y += System.Math.Sign(by - y); cells.Add(Grid.XYToCell(x, y)); }
            return cells;
        }

        // Pipe path: one cell right (out of the dock), vertical to the target row, then horizontal. It reaches a
        // reservoir's top-row input from the side, clear of its bottom output port.
        static List<int> PipePath(int from, int to)
        {
            Grid.CellToXY(from, out int px, out int py);
            Grid.CellToXY(to, out int bx, out int by);
            var cells = new List<int> { from };
            int x = px + 1, y = py;
            cells.Add(Grid.XYToCell(x, y));
            while (y != by) { y += System.Math.Sign(by - y); cells.Add(Grid.XYToCell(x, y)); }
            while (x != bx) { x += System.Math.Sign(bx - x); cells.Add(Grid.XYToCell(x, y)); }
            return cells;
        }

        static void ClearLayer(int around, ObjectLayer layer)
        {
            for (int dx = -1; dx <= 9; dx++)
                for (int dy = -4; dy <= 8; dy++)
                {
                    int c0 = Grid.OffsetCell(around, dx, dy);
                    var old = Grid.IsValidCell(c0) ? Grid.Objects[c0, (int)layer] : null;
                    if (old != null) { Util.KDestroyGameObject(old); }
                }
        }

        // A reservoir near `near` and a pipe dragged from `port` to its input. Returns its storage, or null.
        static IEnumerator PipeToReservoir(Report r, GameObject dock, string pipeDef, string resDef, int port, int near, Storage[] result)
        {
            int resCell = Kit.FindPlaceableCell(resDef, near, 10);
            var res = Kit.SpawnBuilding(resDef, resCell, out string rfail);
            if (!r.Require(res != null, resDef, rfail)) yield break;
            int resIn = res.GetComponent<Building>().GetUtilityInputCell();
            r.Info(resDef + " at " + resCell + " input " + resIn);
            var pipe = PipePath(port, resIn);
            Kit.Focus(dock, 14f);
            yield return Kit.Frames(5);
            yield return Kit.DragUtility(pipeDef, pipe);
            ObjectLayer layer = pipeDef == "GasConduit" ? ObjectLayer.GasConduit : ObjectLayer.LiquidConduit;
            int built = pipe.Count(c => Grid.Objects[c, (int)layer] != null);
            r.Check(built == pipe.Count, pipeDef + " built " + built + "/" + pipe.Count);
            r.Check(!res.HasTag(GameTags.HasInvalidPorts), resDef + " ports valid");
            result[0] = res.GetComponent<Storage>();
        }

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("SuitTrash " + arg, output);
            string mode = arg.Contains(":") ? arg.Substring(0, arg.IndexOf(':')) : "rail";
            int dockCell = int.Parse(arg.Contains(":") ? arg.Substring(arg.IndexOf(':') + 1) : arg);
            bool jet = mode == "liquid" || mode == "jetrail";
            bool gasPipe = mode == "gas" || mode == "liquid";
            bool liquidPipe = mode == "liquid";
            GameObject dock = Grid.Objects[dockCell, (int)ObjectLayer.Building];
            var outp = dock != null ? dock.GetComponent<GravitasToolkit.Features.SuitTrashOutput.Output>() : null;
            if (!r.Require(outp != null, "dock has the output component")) { r.Summary(); yield break; }
            int origin = Grid.PosToCell(dock);
            int port = Grid.OffsetCell(origin, outp.GetSecondaryConduitOffset(ConduitType.Solid));
            int gasPort = Grid.OffsetCell(origin, outp.GetSecondaryConduitOffset(ConduitType.Gas));
            bool hasLiquid = outp.HasSecondaryConduitType(ConduitType.Liquid);
            int liquidPort = hasLiquid ? Grid.OffsetCell(origin, outp.GetSecondaryConduitOffset(ConduitType.Liquid)) : Grid.InvalidCell;
            r.Info("dock " + dock.PrefabID() + " at " + origin + " rail port " + port + " offset " + outp.GetSecondaryConduitOffset(ConduitType.Solid)
                + " | gas port " + gasPort + " offset " + outp.GetSecondaryConduitOffset(ConduitType.Gas)
                + " | liquid port " + (hasLiquid ? liquidPort + " offset " + outp.GetSecondaryConduitOffset(ConduitType.Liquid) : "none"));
            r.Check(outp.HasSecondaryConduitType(ConduitType.Gas), "dock declares a gas output");
            r.Check(Grid.Objects[gasPort, (int)ObjectLayer.GasConduitConnection] == dock, "gas port cell claimed by the dock");
            r.Check(hasLiquid == (dock.PrefabID().Name == "JetSuitLocker"), "liquid output on the Jet Suit Dock only");
            if (hasLiquid) r.Check(Grid.Objects[liquidPort, (int)ObjectLayer.LiquidConduitConnection] == dock, "liquid port cell claimed by the dock");
            r.Check(!dock.HasTag(GameTags.HasInvalidPorts), "no overlapping ports");
            if (mode == "port") { r.Summary(); yield break; }
            if (jet && !r.Require(hasLiquid, "this mode needs a Jet Suit Dock")) { r.Summary(); yield break; }
            // Clear rails and pipes left by an earlier run (and any colony pipes there: test save only).
            ClearLayer(port, ObjectLayer.SolidConduit);
            ClearLayer(gasPort, ObjectLayer.GasConduit);
            if (hasLiquid) ClearLayer(liquidPort, ObjectLayer.LiquidConduit);
            yield return Kit.Frames(3);
            // A Conveyor Receptacle near the dock, and an L-shaped rail from the port to its input.
            int boxCell = Kit.FindPlaceableCell("SolidConduitOutbox", Grid.OffsetCell(dockCell, 3, 0), 6);
            var box = Kit.SpawnBuilding("SolidConduitOutbox", boxCell, out string bfail);
            if (!r.Require(box != null, "receptacle", bfail)) { r.Summary(); yield break; }
            // A receptacle holds 100 kg and a worn suit weighs 200: it takes the suit, then refuses the canister and the
            // fuel bottle queued behind it (base game; Duplicants would empty it). Room for everything in the test.
            box.GetComponent<Storage>().capacityKg = 1000f;
            int boxIn = box.GetComponent<Building>().GetUtilityInputCell();
            r.Info("receptacle at " + boxCell + " input " + boxIn);
            var cells = LPath(port, boxIn);
            foreach (int c in cells)
            {
                if (Grid.Objects[c, (int)ObjectLayer.SolidConduit] == null)
                {
                    var go = Kit.SpawnBuilding("SolidConduit", c, out string fail);
                    r.Check(go != null, "rail at " + c, fail);
                }
            }
            // Instant builds do not join segments: connect them as a drag would (ran in game for this test).
            for (int i = 0; i < cells.Count; i++)
            {
                UtilityConnections con = 0;
                if (i > 0) con |= Dir(cells[i], cells[i - 1]);
                if (i < cells.Count - 1) con |= Dir(cells[i], cells[i + 1]);
                Game.Instance.solidConduitSystem.SetConnections(con, cells[i], true);
                var tile = Grid.Objects[cells[i], (int)ObjectLayer.SolidConduit].GetComponent<KAnimGraphTileVisualizer>();
                if (tile != null) tile.UpdateConnections(con);
            }
            Game.Instance.solidConduitSystem.ForceRebuildNetworks();
            Storage gasTank = null, liquidTank = null;
            var holder = new Storage[1];
            if (gasPipe)
            {
                yield return PipeToReservoir(r, dock, "GasConduit", "GasReservoir", gasPort, Grid.OffsetCell(dockCell, 6, 0), holder);
                gasTank = holder[0];
                if (gasTank == null) { r.Summary(); yield break; }
                r.Check(Game.Instance.gasConduitFlow.HasConduit(gasPort), "gas conduit on the gas port");
            }
            if (liquidPipe)
            {
                holder[0] = null;
                yield return PipeToReservoir(r, dock, "LiquidConduit", "LiquidReservoir", liquidPort, Grid.OffsetCell(dockCell, 6, 6), holder);
                liquidTank = holder[0];
                if (liquidTank == null) { r.Summary(); yield break; }
                r.Check(Game.Instance.liquidConduitFlow.HasConduit(liquidPort), "liquid conduit on the liquid port");
            }
            yield return Kit.Frames(5);
            float gasBefore = gasTank != null ? gasTank.GetMassAvailable(SimHashes.Oxygen) : 0f;
            float liquidBefore = liquidTank != null ? liquidTank.GetMassAvailable(SimHashes.Petroleum) : 0f;
            // Worn-out suit with oxygen (and, for a jet suit, fuel) left in it, at the dock.
            GameObject suit = GameUtil.KInstantiate(Assets.GetPrefab(jet ? "Jet_Suit" : "Atmo_Suit"), Grid.CellToPosCBC(dockCell, Grid.SceneLayer.Ore), Grid.SceneLayer.Ore);
            suit.SetActive(true);
            yield return Kit.Frames(2);
            suit.GetComponent<Storage>().AddGasChunk(SimHashes.Oxygen, OxygenKg, 293f, byte.MaxValue, 0, false);
            if (jet)
            {
                var fuel = suit.GetComponent<JetSuitTank>();
                fuel.lastFuelUsed = SimHashes.Petroleum;
                fuel.amount = FuelKg;
            }
            var ids = new HashSet<int>(Object.FindObjectsByType<Pickupable>(FindObjectsSortMode.None).Select(p => p.GetInstanceID()));
            suit.GetComponent<Durability>().ConvertToWornObject();
            yield return Kit.Frames(2);
            var created = Object.FindObjectsByType<Pickupable>(FindObjectsSortMode.None).Where(p => !ids.Contains(p.GetInstanceID()) && Grid.PosToCell(p) == dockCell).ToList();
            r.Info("dropped at dock: " + string.Join(", ", created.Select(p => p.PrefabID() + " " + p.TotalAmount.ToString("F1")).ToArray()));
            Pickupable canister = created.FirstOrDefault(p => p.PrefabID() == SimHashes.Oxygen.CreateTag());
            Pickupable bottle = created.FirstOrDefault(p => p.PrefabID() == SimHashes.Petroleum.CreateTag());
            if (jet) r.Check(bottle != null, "fuel bottle dropped");
            Kit.Unpause();
            int rounds = gasPipe ? 30 : 12;
            for (int k = 0; k < rounds; k++)
            {
                yield return Kit.GameSeconds(2f, 10f);
                r.Info("t+" + (2 * k + 2) + " rail: " + RailItems(cells)
                    + (gasPipe ? " | O2 canister " + (canister != null ? canister.TotalAmount.ToString("F2") : "gone")
                        + " gas reservoir +" + (gasTank.GetMassAvailable(SimHashes.Oxygen) - gasBefore).ToString("F2") : "")
                    + (liquidPipe ? " | fuel bottle " + (bottle != null ? bottle.TotalAmount.ToString("F2") : "gone")
                        + " liquid reservoir +" + (liquidTank.GetMassAvailable(SimHashes.Petroleum) - liquidBefore).ToString("F2") : "")
                    + " | items: " + string.Join(";", created.Where(p => p != null).Select(p => p.PrefabID() + "@" + Grid.PosToCell(p) + (p.storage != null ? " in " + p.storage.name : "")).ToArray()));
                bool gasDone = !gasPipe || (canister == null && gasTank.GetMassAvailable(SimHashes.Oxygen) - gasBefore >= OxygenKg - 0.1f);
                bool liquidDone = !liquidPipe || (bottle == null && liquidTank.GetMassAvailable(SimHashes.Petroleum) - liquidBefore >= FuelKg - 0.1f);
                if (gasPipe && gasDone && liquidDone) break;
            }
            Kit.Pause();
            r.Info("on rail: " + RailItems(cells));
            var left = created.Where(p => p != null && p.storage == null && Grid.PosToCell(p) == dockCell).Select(p => p.PrefabID().ToString()).ToArray();
            r.Info("still on the floor: " + string.Join(", ", left));
            string inBox = string.Join(", ", box.GetComponent<Storage>().items.Select(i => i.PrefabID() + " " + i.GetComponent<PrimaryElement>().Mass.ToString("F1")).ToArray());
            r.Info("in receptacle: " + inBox);
            string worn = jet ? "Worn_Jet_Suit" : "Worn_Atmo_Suit";
            r.Check(inBox.Contains(worn), "worn suit reached the receptacle");
            if (gasPipe)
            {
                float gained = gasTank.GetMassAvailable(SimHashes.Oxygen) - gasBefore;
                r.Check(!inBox.Contains("Oxygen"), "no oxygen canister on the rail");
                r.Check(canister == null, "canister emptied and removed");
                r.Check(Mathf.Abs(gained - OxygenKg) < 0.1f, "oxygen reached the gas reservoir through the pipe", gained.ToString("F2") + " kg");
            }
            else
            {
                r.Check(inBox.Contains("Oxygen"), "oxygen canister reached the receptacle by rail");
            }
            if (liquidPipe)
            {
                float gained = liquidTank.GetMassAvailable(SimHashes.Petroleum) - liquidBefore;
                r.Check(!inBox.Contains("Petroleum"), "no fuel bottle on the rail");
                r.Check(bottle == null, "fuel bottle emptied and removed");
                r.Check(Mathf.Abs(gained - FuelKg) < 0.1f, "fuel reached the liquid reservoir through the pipe", gained.ToString("F2") + " kg");
            }
            else if (jet)
            {
                r.Check(inBox.Contains("Petroleum"), "fuel bottle reached the receptacle by rail");
            }
            r.Summary();
        }
    }
}
