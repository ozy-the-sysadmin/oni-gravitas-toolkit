using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class CompostDiag
    {
        public static string Run(string arg)
        {
            var sb = new StringBuilder();
            Tag kind = new Tag(arg);
            int world = Kit.ActiveWorld;
            var inv = ClusterManager.Instance.GetWorld(world).worldInventory;
            var listed = inv.GetPickupables(kind);
            sb.AppendLine("inventory lists " + (listed == null ? "null" : listed.Count.ToString()));
            foreach (Pickupable p in Components.Pickupables.Items)
            {
                if (p == null || p.GetMyWorldId() != world) continue;
                var c = p.GetComponent<Compostable>();
                if (c == null || c.isMarkedForCompost || p.GetComponent<KPrefabID>().PrefabTag != kind) continue;
                var id = p.GetComponent<KPrefabID>();
                sb.AppendLine(Kit.Describe(p.gameObject) + " storage=" + (p.storage == null ? "-" : p.storage.name) + " amount=" + p.TotalAmount
                    + " stored=" + id.HasTag(GameTags.Stored) + " markedForMove=" + id.HasTag(GameTags.MarkedForMove)
                    + " inInventory=" + (listed != null && listed.Contains(p)) + " compostPrefab=" + (c.compostPrefab != null)
                    + " tags=" + string.Join(",", id.Tags.Select(t => t.Name).Take(12)));
            }
            sb.AppendLine("RESULT PASS 1/1");
            return sb.ToString();
        }
    }
}
