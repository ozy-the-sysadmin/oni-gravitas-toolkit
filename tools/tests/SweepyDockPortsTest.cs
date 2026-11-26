// SweepyDockPorts: Sweepy's Dock with a rail on its conveyor output and a pipe on its liquid output sends swept items
// down the rail and mopped liquid down the pipe (germs kept), stops marking those items for sweeping, and marks them
// again once the rail and pipe are gone. arg: "<dockCell>" or "" (first dock found; one is built near the camera if none).
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using Ports = GravitasToolkit.Features.SweepyDockPorts.Ports;

namespace ToolkitTests
{
    public static class SweepyDockPortsTest
    {
        static bool Marked(GameObject item)
        {
            var c = item != null ? item.GetComponent<Clearable>() : null;
            return c != null && c.isMarkedForClear;
        }

        static string Items(Storage s) =>
            string.Join(", ", s.items.Where(i => i != null).Select(i =>
            {
                var pe = i.GetComponent<PrimaryElement>();
                return pe.ElementID + " " + pe.Mass.ToString("F1") + (Marked(i) ? " [sweep]" : "");
            }).ToArray());

        static GameObject Conduit(int cell, ObjectLayer layer) => Grid.IsValidCell(cell) ? Grid.Objects[cell, (int)layer] : null;

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("SweepyDockPorts " + arg, output);
            var feature = Kit.Feature("SweepyDockPorts");
            if (!r.Require(feature != null && feature.Active, "feature active", feature == null ? "missing" : (feature.Broken ? "broken" : "off"))) { r.Summary(); yield break; }

            GameObject dock = null;
            if (!string.IsNullOrEmpty(arg) && int.TryParse(arg, out int given))
            {
                dock = Grid.Objects[given, (int)ObjectLayer.Building];
            }
            if (dock == null || dock.GetComponent<SweepBotStation>() == null)
            {
                dock = Kit.FindOne(SweepBotStationConfig.ID);
            }
            if (dock == null)
            {
                int at = Kit.FindPlaceableCell(SweepBotStationConfig.ID, Kit.CameraCell(), 15);
                dock = Kit.SpawnBuilding(SweepBotStationConfig.ID, at, out string fail);
                r.Info("built a dock at " + at + (fail != null ? " (" + fail + ")" : ""));
                yield return Kit.Frames(5);
            }
            if (!r.Require(dock != null, "a Sweepy's Dock")) { r.Summary(); yield break; }
            var ports = dock.GetComponent<Ports>();
            if (!r.Require(ports != null, "dock has the ports component")) { r.Summary(); yield break; }
            int origin = Grid.PosToCell(dock);
            int railCell = Grid.OffsetCell(origin, ports.GetSecondaryConduitOffset(ConduitType.Solid));
            int pipeCell = Grid.OffsetCell(origin, ports.GetSecondaryConduitOffset(ConduitType.Liquid));
            r.Info("dock " + origin + " rail port " + railCell + " pipe port " + pipeCell + " power " + dock.GetComponent<Building>().GetPowerInputCell());
            r.Check(railCell != pipeCell, "ports on different cells");
            r.Check(dock.GetComponent<Building>().GetPowerInputCell() != railCell && dock.GetComponent<Building>().GetPowerInputCell() != pipeCell, "ports clear of the power input");
            var op = dock.GetComponent<Operational>();
            r.Info("dock flags: " + string.Join(", ", op.Flags.Select(f => f.Key.Name + "=" + f.Value).ToArray()));

            // Start clean: no conduits on the ports, an empty sweep storage.
            foreach (var go in new[] { Conduit(railCell, ObjectLayer.SolidConduit), Conduit(pipeCell, ObjectLayer.LiquidConduit) })
            {
                if (go != null) Util.KDestroyGameObject(go);
            }
            Storage storage = dock.GetComponent<SweepBotStation>().sweepStorage;
            storage.ConsumeAllIgnoringDisease();
            yield return Kit.Frames(3);

            // What Sweepy would bring: 30 kg of sand, 15 kg of water, 5 kg of polluted water with food germs.
            // Spawned loose and stored a frame later, as Sweepy's unload moves existing items. Storage.AddOre/AddLiquid
            // would store objects not yet spawned: their Clearable.OnSpawn then reads the dock's first Storage (bot
            // material, allowClearable false), clears isMarkedForClear but keeps the clear handle, and the item can
            // never be marked again (base game; seen in test session 1).
            byte germ = Db.Get().Diseases.GetIndex(Db.Get().Diseases.FoodGerms.id);
            Vector3 above = Grid.CellToPosCCC(Grid.CellAbove(origin), Grid.SceneLayer.Ore);
            var loose = new List<GameObject>
            {
                ElementLoader.FindElementByHash(SimHashes.Sand).substance.SpawnResource(above, 30f, 300f, byte.MaxValue, 0, true),
                ElementLoader.FindElementByHash(SimHashes.Water).substance.SpawnResource(above, 15f, 300f, byte.MaxValue, 0, true),
                ElementLoader.FindElementByHash(SimHashes.DirtyWater).substance.SpawnResource(above, 5f, 310f, germ, 50000, true),
            };
            yield return Kit.Frames(2);
            foreach (GameObject go in loose)
            {
                storage.Store(go, true);
            }
            yield return Kit.Frames(3);
            r.Info("before: " + Items(storage));
            r.Check(storage.items.All(Marked), "no conduits: every item marked for sweeping (base game)");

            // Rail and pipe, one segment each, on the ports.
            var rail = Kit.SpawnBuilding("SolidConduit", railCell, out string rf);
            var pipe = Kit.SpawnBuilding("LiquidConduit", pipeCell, out string pf);
            r.Check(rail != null, "rail on the conveyor output", rf);
            r.Check(pipe != null, "pipe on the liquid output", pf);
            Game.Instance.solidConduitSystem.ForceRebuildNetworks();
            Game.Instance.liquidConduitSystem.ForceRebuildNetworks();
            Kit.Unpause();
            yield return Kit.GameSeconds(3f, 20f);
            Kit.Pause();

            r.Info("with conduits: " + Items(storage));
            r.Check(!storage.items.Any(Marked), "nothing left marked for sweeping");
            var railContents = Game.Instance.solidConduitFlow.GetContents(railCell);
            Pickupable onRail = Game.Instance.solidConduitFlow.GetPickupable(railContents.pickupableHandle);
            r.Info("rail cell: " + (onRail != null ? onRail.PrefabID() + " " + onRail.TotalAmount.ToString("F1") : "empty"));
            var pipeContents = Game.Instance.liquidConduitFlow.GetContents(pipeCell);
            r.Info("pipe cell: " + pipeContents.element + " " + pipeContents.mass.ToString("F2") + " kg " + pipeContents.temperature.ToString("F1") + " K germs " + pipeContents.diseaseCount);
            r.Check(onRail != null && onRail.PrimaryElement.ElementID == SimHashes.Sand && onRail.PrimaryElement.Mass <= 20.01f, "sand on the rail, at most 20 kg per packet");
            r.Check(pipeContents.mass > 0f && (pipeContents.element == SimHashes.Water || pipeContents.element == SimHashes.DirtyWater), "liquid in the pipe");
            r.Check(storage.items.All(i => i.GetComponent<PrimaryElement>().ElementID != SimHashes.Sand || i.GetComponent<PrimaryElement>().Mass < 30f), "sand left the dock");

            // Rail and pipe removed: what is left is marked for sweeping again.
            Util.KDestroyGameObject(rail);
            Util.KDestroyGameObject(pipe);
            Kit.Unpause();
            yield return Kit.GameSeconds(2f, 20f);
            Kit.Pause();
            r.Info("after removal: " + Items(storage));
            r.Check(storage.items.Count == 0 || storage.items.All(Marked), "remaining items marked for sweeping again");
            r.Summary();
        }
    }
}
