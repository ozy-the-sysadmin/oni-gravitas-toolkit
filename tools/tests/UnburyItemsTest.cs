// GravitasToolkit UnburyItems ("Free items stuck in Neutronium"). Finds a Neutronium floor in the active world (a natural
// hardness-255 cell with an open cell above it, under at least 2 more Neutronium rows) and checks:
//  1. an ore chunk spawned inside the Neutronium is moved out at once (TryToOffsetIfBuried prefix), not entombed;
//  2. a non-chunk item (a Dusk Cap seed) set into the Neutronium goes back to the cell it came from (OnCellChange prefix);
//  3. an EntombedItemManager entry placed in the Neutronium is turned into a chunk outside by the load pass;
//  4. with the option off, an item spawned in the Neutronium stays entombed there (base game), and turning the option
//     on frees it (OnActiveChanged pass).
// Leaves the test items in place (a few kg of Sandstone at the floor). Run:
//   <toolbox>\harness\oniprobe.ps1 test tools\tests\UnburyItemsTest.cs
using System.Collections;
using System.Text;
using UnityEngine;

namespace OniTests
{
    public static class UnburyItemsTest
    {
        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("UnburyItems", output);
            GravitasToolkit.Core.Feature feature = Kit.Feature("UnburyItems");
            if (!r.Require(feature != null && feature.Active, "feature is active",
                feature == null ? "not registered" : "wanted=" + feature.Wanted + " broken=" + feature.Broken + " conflict=" + feature.ConflictWith))
            {
                r.Summary();
                yield break;
            }

            int floor = FindNeutroniumFloor(Kit.ActiveWorld);
            if (!r.Require(floor != Grid.InvalidCell, "found a Neutronium floor in the active world"))
            {
                r.Summary();
                yield break;
            }
            int above = Grid.CellAbove(floor);
            int deep = Grid.CellBelow(floor);
            r.Info("floor " + Grid.CellToXY(floor) + " open above " + Grid.CellToXY(above));
            Kit.Pause();
            Substance sandstone = ElementLoader.FindElementByHash(SimHashes.SandStone).substance;

            // 1. Spawned inside the Neutronium: moved out by the game's own spawn-time check.
            GameObject chunk = sandstone.SpawnResource(Grid.CellToPosCCC(deep, Grid.SceneLayer.Ore), 5f, 293f, byte.MaxValue, 0, prevent_merge: true);
            yield return Kit.Frames(5);
            int at = Grid.PosToCell(chunk);
            r.Check(chunk != null && !IsNeutronium(at), "spawned chunk left the Neutronium", "now at " + Grid.CellToXY(at) + " " + Grid.Element[at].id);
            r.Check(chunk != null && !chunk.HasTag(GameTags.Entombed), "spawned chunk is not entombed");
            // Expected when the cells beside the buried cell are Neutronium too (the search tries up, sides, then rings).
            r.Check(at == above, "chunk went up to the open cell", "at " + Grid.CellToXY(at));

            // 2. A non-chunk item pushed into the Neutronium from the open cell goes back where it came from.
            GameObject prefab = Assets.GetPrefab(new Tag("MushroomSeed"));
            GameObject item = prefab != null ? Util.KInstantiate(prefab, Grid.CellToPosCBC(above, Grid.SceneLayer.Ore)) : null;
            if (item != null)
            {
                item.SetActive(true);
                yield return Kit.Frames(5);
                item.transform.SetPosition(Grid.CellToPosCBC(floor, Grid.SceneLayer.Ore) + new Vector3(0f, 0.3f, 0f));
                yield return Kit.Frames(5);
                int c = Grid.PosToCell(item);
                r.Check(c == above, "item pushed into Neutronium returned to the cell it came from", "at " + Grid.CellToXY(c));
                r.Check(!item.HasTag(GameTags.Entombed), "item is not entombed");
            }
            else
            {
                r.Info("no MushroomSeed prefab; step 2 skipped");
            }

            // 3. Entombed-item data in the Neutronium: freed by the pass.
            EntombedItemManager manager = SaveGame.Instance.entombedItemManager;
            int before = manager.cells.Count;
            manager.cells.Add(deep);
            manager.elementIds.Add((int)SimHashes.Obsidian);   // not Sandstone: step 1 left a Sandstone chunk the freed one would merge with
            manager.masses.Add(7f);
            manager.temperatures.Add(293f);
            manager.diseaseIndices.Add(byte.MaxValue);
            manager.diseaseCounts.Add(0);
            Game.Instance.GetComponent<EntombedItemVisualizer>().AddItem(deep);
            GravitasToolkit.Features.UnburyItems.FreeAllSafe("test");
            r.Equal(before, manager.cells.Count, "manager entry in Neutronium removed");
            yield return Kit.Frames(5);
            r.Check(!Game.Instance.GetComponent<EntombedItemVisualizer>().IsEntombedItem(deep), "visualizer bubble removed");
            bool found = false;
            foreach (Pickupable p in Components.Pickupables.Items)
            {
                if (p != null && p.storage == null && p.PrimaryElement.ElementID == SimHashes.Obsidian && Mathf.Abs(p.PrimaryElement.Mass - 7f) < 0.01f
                    && !IsNeutronium(Grid.PosToCell(p)))
                {
                    found = true;
                }
            }
            r.Check(found, "a 7 kg Obsidian chunk exists outside the Neutronium");

            // 4. Option off: base game (entombed in place); option on: freed.
            SetOption(false);
            GameObject stuck = sandstone.SpawnResource(Grid.CellToPosCCC(deep, Grid.SceneLayer.Ore), 3f, 293f, byte.MaxValue, 0, prevent_merge: true);
            yield return Kit.Frames(5);
            bool stuckLive = stuck != null && stuck.GetComponent<Pickupable>() != null;
            r.Check(!stuckLive || IsNeutronium(Grid.PosToCell(stuck)), "option off: item stays in the Neutronium");
            int entriesOff = manager.cells.Count;
            r.Info("option off: live=" + stuckLive + " manager entries=" + entriesOff + " (the manager absorbs chunks on its next 33 ms tick)");
            SetOption(true);
            yield return Kit.Frames(5);
            bool stillStuck = false;
            for (int i = 0; i < manager.cells.Count; i++)
            {
                stillStuck |= manager.cells[i] == deep;
            }
            if (stuck != null && stuck.GetComponent<Pickupable>() != null)
            {
                stillStuck |= IsNeutronium(Grid.PosToCell(stuck));
            }
            r.Check(!stillStuck, "option turned on: the stuck item was freed");

            r.Summary();
        }

        // The mod's own path for an options change (as ToggleHelper.cs does).
        private static void SetOption(bool on)
        {
            GravitasToolkit.Core.Options.Instance.UnburyItems = on;
            GravitasToolkit.Core.FeatureRegistry.ApplyOptions();
        }

        private static bool IsNeutronium(int cell) =>
            Grid.IsValidCell(cell) && Grid.Solid[cell] && !Grid.Foundation[cell] && Grid.Element[cell].hardness == byte.MaxValue;

        private static int FindNeutroniumFloor(int world)
        {
            WorldContainer w = ClusterManager.Instance.GetWorld(world);
            for (int x = (int)w.minimumBounds.x; x <= (int)w.maximumBounds.x; x++)
            {
                for (int y = (int)w.minimumBounds.y + 2; y < (int)w.maximumBounds.y - 2; y++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (IsNeutronium(cell) && IsNeutronium(Grid.CellBelow(cell)) && IsNeutronium(Grid.CellBelow(Grid.CellBelow(cell)))
                        && !Grid.Solid[Grid.CellAbove(cell)] && Grid.WorldIdx[Grid.CellAbove(cell)] == world
                        && IsNeutronium(Grid.CellLeft(cell)) && IsNeutronium(Grid.CellRight(cell)))
                    {
                        return cell;
                    }
                }
            }
            return Grid.InvalidCell;
        }
    }
}
