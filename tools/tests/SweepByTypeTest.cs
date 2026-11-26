// SweepByType: with the Sweep tool active, untick one item's category in the panel, drag over two different items:
// only the ticked kind is marked. Then tick it again: everything is swept as usual.
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class SweepByTypeTest
    {
        static GameObject SpawnOre(SimHashes e, int cell)
        {
            Element el = ElementLoader.FindElementByHash(e);
            return el.substance.SpawnResource(Grid.CellToPosCCC(cell, Grid.SceneLayer.Ore), 10f, 293f, byte.MaxValue, 0);
        }

        static bool Marked(GameObject go) => go != null && go.GetComponent<Clearable>().isMarkedForClear;

        static IEnumerator Drag(int from, int to)
        {
            yield return ToolkitProbe.VirtualInput.RunSequence(new[] { "cell:" + from, "wait:3", "down:Mouse0", "wait:3", "cell:" + to, "wait:5", "up:Mouse0", "wait:3", "release" }, new StringBuilder());
        }

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("SweepByType", output);
            Kit.Pause();
            if (!r.Require(PlayerController.Instance.ActiveTool == ClearTool.Instance, "Sweep tool active (select it first with the K key)")) { r.Summary(); yield break; }
            var side = GravitasToolkit.Features.SweepByType.screen;
            r.Check(GravitasToolkit.Features.SweepByType.panel != null && GravitasToolkit.Features.SweepByType.panel.activeInHierarchy, "panel shown");
            // Two floor cells next to each other, in view.
            int c0 = Kit.CameraCell();
            int a = Grid.InvalidCell;
            for (int i = 0; i < 400 && a == Grid.InvalidCell; i++)
            {
                int c = c0 + (i % 20) - 10 - Grid.WidthInCells * (i / 20);
                int b0 = c + 1;
                if (Grid.IsValidCell(c) && !Grid.Solid[c] && !Grid.Solid[b0] && Grid.Solid[Grid.CellBelow(c)] && Grid.Solid[Grid.CellBelow(b0)]
                    && Grid.Objects[c, (int)ObjectLayer.Pickupables] == null && Grid.Objects[b0, (int)ObjectLayer.Pickupables] == null && Grid.IsVisible(c))
                    a = c;
            }
            if (!r.Require(a != Grid.InvalidCell, "found two empty floor cells")) { r.Summary(); yield break; }
            int b = a + 1;
            CameraController.Instance.SetPosition(Grid.CellToPosCCC(a, Grid.SceneLayer.Front));
            GameObject sand = SpawnOre(SimHashes.SandStone, a);
            GameObject dirt = SpawnOre(SimHashes.Dirt, b);
            yield return Kit.Frames(5);
            Tag dirtCat = DiscoveredResources.GetCategoryForEntity(dirt.GetComponent<KPrefabID>());
            Tag sandCat = DiscoveredResources.GetCategoryForEntity(sand.GetComponent<KPrefabID>());
            r.Info("cells " + a + "," + b + " sandstone category " + sandCat + ", dirt category " + dirtCat);
            if (!r.Require(dirtCat != sandCat && side.tagRowMap.ContainsKey(dirtCat), "dirt's category has a row")) { r.Summary(); yield break; }
            // Untick dirt's category by its checkbox, like a player.
            side.tagRowMap[dirtCat].checkBoxToggle.onClick();
            yield return Kit.Frames(3);
            r.Check(!GravitasToolkit.Features.SweepByType.sweepAll, "no longer sweeping everything");
            r.Check(!GravitasToolkit.Features.SweepByType.IsTicked(SimHashes.Dirt.CreateTag()), "dirt unticked");
            yield return Drag(a, b);
            r.Check(Marked(sand), "sandstone (ticked) marked for sweeping");
            r.Check(!Marked(dirt), "dirt (unticked) left alone");
            sand.GetComponent<Clearable>().CancelClearing();
            // Tick it again: back to everything.
            side.tagRowMap[dirtCat].checkBoxToggle.onClick();
            yield return Kit.Frames(3);
            yield return Drag(a, b);
            r.Check(GravitasToolkit.Features.SweepByType.sweepAll, "sweeping everything again");
            r.Check(Marked(sand) && Marked(dirt), "both marked with everything ticked");
            sand.GetComponent<Clearable>().CancelClearing();
            dirt.GetComponent<Clearable>().CancelClearing();
            r.Summary();
        }
    }
}
