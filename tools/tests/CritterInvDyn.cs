// CritterInventory: rows follow births/deaths/moves. Spawns a wild Hatch near the camera on the active world,
// reads the pinned "Hatch (Wild)" row, kills it, reads again. arg "world:<id>" reports panel rows after switching world.
using System.Collections;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class CritterInvDyn
    {
        static string PanelValue(string rowName)
        {
            var h = PinnedResourcesPanel.Instance.rowContainer.GetComponentsInChildren<HierarchyReferences>(false).FirstOrDefault(x => x.name == rowName);
            return h == null ? "(no row)" : h.GetReference<LocText>("ValueLabel").text;
        }

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("CritterInvDyn " + arg, output);
            if (arg.StartsWith("world:"))
            {
                ClusterManager.Instance.SetActiveWorld(int.Parse(arg.Substring(6)));
                yield return Kit.RealSeconds(1.5f);
                var rows = PinnedResourcesPanel.Instance.rowContainer.GetComponentsInChildren<HierarchyReferences>(false).Where(x => x.name.StartsWith("GravitasToolkitCritter_")).Select(x => x.name + "=" + x.GetReference<LocText>("ValueLabel").text).ToArray();
                r.Info("panel critter rows: " + string.Join(", ", rows));
                r.Summary();
                yield break;
            }
            string row = "GravitasToolkitCritter_Hatch_Wild";
            Kit.Unpause();
            yield return Kit.RealSeconds(1.2f);
            string v0 = PanelValue(row);
            int cell = Kit.CameraCell();
            GameObject hatch = Util.KInstantiate(Assets.GetPrefab("Hatch"), Grid.CellToPosCBC(cell, Grid.SceneLayer.Creatures));
            hatch.SetActive(true);
            yield return Kit.RealSeconds(1.5f);
            string v1 = PanelValue(row);
            r.Check(int.Parse(v1) == int.Parse(v0) + 1, "spawned wild hatch counted", v0 + " -> " + v1);
            hatch.GetSMI<DeathMonitor.Instance>().Kill(Db.Get().Deaths.Generic);
            yield return Kit.RealSeconds(1.5f);
            string v2 = PanelValue(row);
            r.Check(v2 == v0, "dead hatch no longer counted", v1 + " -> " + v2);
            Kit.Pause();
            r.Summary();
        }
    }
}
