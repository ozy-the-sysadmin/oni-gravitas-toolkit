// ReplacePowerBridges, without the mod (start -WithoutMod -Save RPB.sav, after ReplacePowerBridgesTest "setup"):
// the save loads; the old bridges and plates are there with their connector cells, no order over a bridge, their
// materials loose; the Tile-over-plate and plate-over-Tile orders load and the game finishes them.
// Lab position from rpb.txt (state folder).
using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

namespace OniTests
{
    public static class ReplacePowerBridgesNoMod
    {
        private static string StateFile => Path.Combine(Kit.StateDir, "rpb.txt");

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("ReplacePowerBridges without the mod", output);
            if (!r.Require(File.Exists(StateFile), "lab state file")) { r.Summary(); yield break; }
            string[] p = File.ReadAllText(StateFile).Split(',');
            int x0 = int.Parse(p[0]), y0 = int.Parse(p[1]);
            Func<int, int, int> at = (x, y) => Grid.XYToCell(x0 + x, y0 + y);
            Kit.Pause();

            string[] bridges = { "WireBridge", "WireRefinedBridge", "WireRubberBridge" };
            int[] xs = { 3, 8, 13 };
            for (int i = 0; i < 3; i++)
            {
                int cell = at(xs[i], 3);
                GameObject left = Grid.Objects[Grid.CellLeft(cell), (int)ObjectLayer.WireConnectors];
                GameObject right = Grid.Objects[Grid.CellRight(cell), (int)ObjectLayer.WireConnectors];
                r.Check(left != null && left == right && left.GetComponent<Building>().Def.PrefabID == bridges[i] && left.GetComponent<BuildingComplete>() != null,
                    bridges[i] + ": there with both connector cells");
                r.Check(Grid.Objects[cell, (int)ObjectLayer.Canvases] == null, bridges[i] + ": no order");
            }
            string[] plates = { "WireBridgeHighWattage", "WireRefinedBridgeHighWattage" };
            for (int i = 0; i < 2; i++)
            {
                int cell = at(xs[i], 6);
                GameObject plate = Grid.Objects[cell, (int)ObjectLayer.FoundationTile];
                r.Check(plate != null && plate.GetComponent<Building>().Def.PrefabID == plates[i], plates[i] + ": there");
                r.Check(Grid.Objects[cell, (int)ObjectLayer.ReplacementTile] == null, plates[i] + ": no order");
                r.Check(Grid.Objects[Grid.CellLeft(cell), (int)ObjectLayer.WireConnectors] == plate, plates[i] + ": its connector cell");
            }

            int[] kept = { at(13, 6), at(18, 6) };
            string[] keptNew = { "Tile", "WireBridgeHighWattage" };
            for (int i = 0; i < 2; i++)
            {
                GameObject go = Grid.Objects[kept[i], (int)ObjectLayer.ReplacementTile];
                Constructable order = go != null ? go.GetComponent<Constructable>() : null;
                if (!r.Check(order != null && go.GetComponent<Building>().Def.PrefabID == keptNew[i], keptNew[i] + " order loaded")) continue;
                Storage storage = order.GetComponent<Storage>();
                foreach (Recipe.Ingredient ing in order.Recipe.GetAllIngredients(order.SelectedElementsTags))
                {
                    Element el = ElementLoader.GetElement(ing.tag);
                    storage.Store(el.substance.SpawnResource(order.transform.GetPosition(), ing.amount, 293.15f, byte.MaxValue, 0, prevent_merge: true), true);
                }
                order.OnCompleteWork(null);
            }
            yield return TestLab.RunFor(3f);
            for (int i = 0; i < 2; i++)
            {
                GameObject go = Grid.Objects[kept[i], (int)ObjectLayer.FoundationTile];
                r.Check(go != null && go.GetComponent<BuildingComplete>() != null && go.GetComponent<Building>().Def.PrefabID == keptNew[i], keptNew[i] + " built by the game");
            }
            r.Summary();
        }
    }
}
