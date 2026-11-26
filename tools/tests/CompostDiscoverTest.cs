// FilterableCompost: a kind discovered while the Compost stays selected appears in its checklist at once.
using System.Collections;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class CompostDiscoverTest
    {
        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("CompostDiscover", output);
            GameObject compost = Kit.Find("Compost", Kit.ActiveWorld).FirstOrDefault();
            Kit.Select(compost);
            yield return Kit.Frames(5);
            var screen = Kit.SideScreen<GravitasToolkit.Features.FilterableCompostSideScreen>();
            if (!r.Require(screen != null, "checklist shown")) { r.Summary(); yield break; }
            var hidden = screen.rows.FirstOrDefault(kv => !kv.Value.activeSelf);
            if (!r.Require(hidden.Value != null, "an undiscovered kind exists")) { r.Summary(); yield break; }
            r.Info("discovering " + hidden.Key.Name + " (" + hidden.Key.ProperNameStripLink() + ")");
            GameObject prefab = Assets.GetPrefab(hidden.Key);
            DiscoveredResources.Instance.Discover(hidden.Key, DiscoveredResources.GetCategoryForEntity(prefab.GetComponent<KPrefabID>()));
            yield return Kit.Frames(2);
            r.Check(hidden.Value.activeSelf, "row appears without reselecting");
            r.Summary();
        }
    }
}
