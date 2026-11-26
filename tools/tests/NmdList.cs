// NoManualDelivery: which building prefabs get (or would get) the Automatable checkbox, and why.
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class NmdList
    {
        public static string Run(string arg)
        {
            var sb = new StringBuilder();
            var f = (GravitasToolkit.Features.NoManualDelivery)Kit.Feature("NoManualDelivery");
            sb.AppendLine("feature active=" + f.Active + " prefabs marked=" + f.prefabs.Count);
            foreach (BuildingDef def in Assets.BuildingDefs.OrderBy(d => d.PrefabID))
            {
                GameObject p = def.BuildingComplete;
                if (p == null) continue;
                bool marked = f.prefabs.Contains(def.PrefabID);
                bool would = p.GetComponent<Storage>() != null && (p.GetComponent<ManualDeliveryKG>() != null || p.GetComponent<ComplexFabricator>() != null
                    || p.GetComponent<PlantablePlot>() != null || p.GetComponent<CreatureFeeder>() != null || p.GetComponent<FishFeeder>() != null);
                if (!marked && !would) continue;
                string why = (p.GetComponent<ManualDeliveryKG>() != null ? "MDKG " : "") + (p.GetComponent<ComplexFabricator>() != null ? "Fab " : "") +
                    (p.GetComponent<PlantablePlot>() != null ? "Plot " : "") + (p.GetComponent<CreatureFeeder>() != null ? "Feeder " : "") + (p.GetComponent<FishFeeder>() != null ? "FishFeeder " : "") +
                    (p.GetComponent<RocketModule>() != null || p.GetComponent<RocketModuleCluster>() != null ? "ROCKET " : "") +
                    (p.GetComponent<Automatable>() != null && !marked ? "native-automatable " : "");
                var mds = p.GetComponents<ManualDeliveryKG>().Select(m => m.RequestedItemTag.Name + "/" + m.choreTypeIDHash.HashValue).ToArray();
                sb.AppendLine((marked ? "[x] " : "[ ] ") + def.PrefabID + " \"" + STRINGS.UI.StripLinkFormatting(def.Name) + "\" " + why + string.Join(",", mds));
            }
            sb.Append("RESULT PASS 1/1");
            return sb.ToString();
        }
    }
}
