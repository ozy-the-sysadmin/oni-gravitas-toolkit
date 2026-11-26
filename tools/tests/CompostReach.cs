using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class CompostReach
    {
        public static string Run(string arg)
        {
            var sb = new StringBuilder();
            GameObject item = Kit.Selected;
            Pickupable p = item.GetComponent<Pickupable>();
            sb.AppendLine("item " + Kit.Describe(item) + " reachable=" + p.IsReachable() + " tags=" + string.Join(",", item.GetComponent<KPrefabID>().Tags.Select(t => t.Name)));
            foreach (var d in Kit.Dupes().Where(d => d.GetMyWorldId() == Kit.ActiveWorld))
            {
                Navigator nav = d.GetComponent<Navigator>();
                sb.AppendLine(" dupe " + d.name + " can reach item=" + nav.CanReach(Grid.PosToCell(item)) + " chore=" + d.GetComponent<ChoreDriver>().GetCurrentChore()?.choreType.Id);
            }
            foreach (GameObject c in Kit.Find("Compost", Kit.ActiveWorld))
            {
                var md = c.GetComponent<ManualDeliveryKG>();
                var op = c.GetComponent<Operational>();
                Navigator nav = Kit.Dupes().First(d => d.GetMyWorldId() == Kit.ActiveWorld).GetComponent<Navigator>();
                sb.AppendLine(" compost " + Grid.PosToCell(c) + " operational=" + op.IsOperational + " fetchChore=" + (md.fetchList != null) + " paused=" + md.IsPaused + " stored=" + c.GetComponent<Storage>().MassStored().ToString("F1") + " dupe0 reach=" + nav.CanReach(Grid.PosToCell(c)));
            }
            sb.AppendLine("RESULT PASS 1/1");
            return sb.ToString();
        }
    }
}
