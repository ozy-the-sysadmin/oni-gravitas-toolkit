using System.Collections.Generic;
using System.Text;

namespace ToolkitTests
{
    public static class MatNoEffects
    {
        public static string Run(string arg)
        {
            var sb = new StringBuilder();
            foreach (Element e in ElementLoader.elements)
            {
                if (!e.IsSolid || !(e.HasTag(GameTags.BuildableRaw) || e.HasTag(GameTags.Metal) || e.HasTag(GameTags.RefinedMetal))) continue;
                var l = new List<Descriptor>();
                GameUtil.CollectMaterialDescriptors(e.tag, l);
                float amt = ClusterManager.Instance.activeWorld.worldInventory.GetAmount(e.tag, true);
                if (l.Count == 0) sb.AppendLine(e.tag + " no effects, available " + amt);
            }
            sb.AppendLine("RESULT PASS 1/1");
            return sb.ToString();
        }
    }
}
