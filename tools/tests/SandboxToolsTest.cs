// SandboxTools. arg:
//   "destroyrow"            activates the sandbox Destroy tool; reports whether the "Destroy" choice row shows
//   "filter:<n>"            sets the Destroy choice (0 Everything, 1 Elements, 2 Items, 3 Critters, 4 Buildings, ...)
//   "paint:<n>"             spawns a ladder on a natural-floor cell with sand dropped on it and a solid cell next to it,
//                           sets choice n, paints those cells with the Destroy tool and reports what is left
//   "spawner"               activates the Spawner; lists the filter categories and counts of the added ones
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class SandboxToolsTest
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string Move(int c) { Vector2 p = ToolkitProbe.Coords.ToTopLeft(ToolkitProbe.Coords.CellToScreen(c)); return "move:" + p.x.ToString("F1", Inv) + ":" + p.y.ToString("F1", Inv); }

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("SandboxTools " + arg, output);
            string[] a = arg.Split(':');
            var feat = GravitasToolkit.Features.SandboxTools.instance;
            if (a[0] == "destroyrow")
            {
                PlayerController.Instance.ActivateTool(SandboxDestroyerTool.instance);
                yield return Kit.Frames(5);
                var row = feat.filterRow;
                r.Check(row != null && row.row != null && row.row.activeInHierarchy, "Destroy choice row shown", row == null ? "no row" : "label " + string.Join("|", Kit.Texts(row.row)));
            }
            else if (a[0] == "filter")
            {
                feat.SetFilter((GravitasToolkit.Features.SandboxTools.DestroyFilter)int.Parse(a[1]));
                r.Info("filter=" + feat.filter);
            }
            else if (a[0] == "paint")
            {
                int n = int.Parse(a[1]);
                int ladderCell = Kit.FindPlaceableCell("Ladder", Kit.CameraCell(), 30);
                GameObject ladder = Kit.SpawnBuilding("Ladder", ladderCell, out string fail);
                ElementLoader.FindElementByHash(SimHashes.Sand).substance.SpawnResource(Grid.CellToPosCBC(ladderCell, Grid.SceneLayer.Ore), 50f, 300f, byte.MaxValue, 0);
                yield return Kit.Frames(5);
                Element gasBefore = Grid.Element[ladderCell];
                int solidCell = Grid.CellBelow(ladderCell);
                r.Info("ladder at " + ladderCell + " in " + gasBefore.id + "; cell below " + Grid.Element[solidCell].id + " solid=" + Grid.Solid[solidCell] + " foundation=" + Grid.Foundation[solidCell]);
                feat.SetFilter((GravitasToolkit.Features.SandboxTools.DestroyFilter)n);
                Vector3 mid = Grid.CellToPosCCC(ladderCell, Grid.SceneLayer.Move);
                CameraController.Instance.SnapTo(new Vector3(mid.x, mid.y, CameraController.Instance.transform.position.z), 8f);
                yield return Kit.Frames(5);
                var settings = SandboxToolParameterMenu.instance.settings;
                int brush = settings.GetIntSetting("SandboxTools.BrushSize");
                settings.SetIntSetting("SandboxTools.BrushSize", 1);
                PlayerController.Instance.ActivateTool(SandboxDestroyerTool.instance);
                yield return Kit.Frames(3);
                yield return ToolkitProbe.VirtualInput.RunSequence(new[] { Move(ladderCell), "wait:3", "down:Mouse0", "wait:3", "up:Mouse0", "wait:3", "release" }, new StringBuilder());
                SelectTool.Instance.Activate();
                settings.SetIntSetting("SandboxTools.BrushSize", brush);
                Kit.Unpause(); yield return Kit.Frames(6); Kit.Pause();
                var items = new List<ScenePartitionerEntry>();
                Grid.CellToXY(ladderCell, out int x, out int y);
                GameScenePartitioner.Instance.GatherEntries(x, y, 1, 1, GameScenePartitioner.Instance.pickupablesLayer, items);
                r.Info("after (filter " + feat.filter + "): ladder " + (ladder == null ? "gone" : "still there") + "; element " + Grid.Element[ladderCell].id
                    + "; items on cell " + items.Count(e => e.obj is Pickupable p && p != null && !p.HasTag(GameTags.BaseMinion)));
            }
            else if (a[0] == "spawner")
            {
                PlayerController.Instance.ActivateTool(PlayerController.Instance.tools.First(t => t is SandboxSpawnerTool));
                yield return Kit.Frames(5);
                var sel = SandboxToolParameterMenu.instance.entitySelector;
                r.Info("spawner options=" + sel.options.Length + " filters: " + string.Join(", ", sel.filters.Select(f => f.Name)));
                foreach (var f in sel.filters.Where(f => f.Name == "Artifacts" || f.Name == "Geysers and vents" || f.Name == "Other items"))
                {
                    var hits = sel.options.Where(o => f.condition(o)).Select(o => ((KPrefabID)o).PrefabTag.Name).ToList();
                    r.Info(f.Name + ": " + hits.Count + " e.g. " + string.Join(", ", hits.Take(8)));
                }
                SelectTool.Instance.Activate();
            }
            r.Summary();
        }
    }
}


