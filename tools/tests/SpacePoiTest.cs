// SpacePoiInfo: opens the starmap, selects a revealed harvestable (or artifact) space POI, prints its configuration,
// the expected figures and the rows of the details panel's Point of Interest section.
// arg: "list" | "select:<index>" | "close"
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class SpacePoiTest
    {
        static List<ClusterGridEntity> Pois() => Object.FindObjectsByType<ClusterGridEntity>(FindObjectsSortMode.None)
            .Where(e => (e.GetComponent<HarvestablePOIClusterGridEntity>() != null || e.GetComponent<ArtifactPOIConfigurator>() != null)
                && ClusterGrid.Instance.IsCellVisible(e.Location))
            .OrderBy(e => e.name).ToList();

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("SpacePoi " + arg, output);
            string[] a = arg.Split(':');
            var pois = Pois();
            if (a[0] == "list")
            {
                for (int i = 0; i < pois.Count; i++)
                {
                    var h = pois[i].GetSMI<HarvestablePOIStates.Instance>();
                    var art = pois[i].GetComponent<ArtifactPOIConfigurator>();
                    r.Info(i + ": " + pois[i].name + " harvestable=" + (h != null) + (h != null ? " capacity=" + h.poiCapacity + "/" + h.configuration.GetMaxCapacity() + " recharge=" + h.configuration.GetRechargeTime() : "") + " artifact=" + (art != null));
                }
                r.Summary();
                yield break;
            }
            if (a[0] == "close")
            {
                ManagementMenu.Instance.CloseAll();
                r.Summary();
                yield break;
            }
            ClusterGridEntity poi = pois[int.Parse(a[1])];
            if (a.Length > 2)
            {
                // "select:<i>:<kg>": take that mass out first, as a drillcone would.
                var hd = poi.GetSMI<HarvestablePOIStates.Instance>();
                if (hd != null) hd.DeltaPOICapacity(-float.Parse(a[2]));
                Kit.Unpause();
                yield return Kit.Frames(3);
                Kit.Pause();
            }
            if (!ClusterMapScreen.Instance.gameObject.activeInHierarchy) ManagementMenu.Instance.OpenClusterMap();
            yield return Kit.Frames(10);
            ClusterMapSelectTool.Instance.Select(poi.GetComponent<KSelectable>(), true);
            yield return Kit.Frames(15);
            var hp = poi.GetSMI<HarvestablePOIStates.Instance>();
            if (hp != null)
            {
                var c = hp.configuration;
                float max = c.GetMaxCapacity(), rech = c.GetRechargeTime(), cap = hp.poiCapacity;
                float perCycle = max * 600f / rech;
                float sinceStart = GameClock.Instance.GetTimeSinceStartOfCycle();
                r.Info("capacity=" + cap + " max=" + max + " rechargeTime=" + rech + " s -> refill/cycle=" + perCycle + " kg; cycles to full=" + ((max - cap) / perCycle).ToString("F3")
                    + "; time since cycle start=" + sinceStart);
                foreach (var kv in c.GetElementsWithWeights()) r.Info("element " + kv.Key + " weight " + kv.Value);
            }
            var art2 = poi.GetComponent<ArtifactPOIConfigurator>();
            if (art2 != null)
            {
                var asmi = art2.GetSMI<ArtifactPOIStates.Instance>();
                if (asmi != null) r.Info("artifact recharge time=" + asmi.configuration.GetRechargeTime() + " s, destroyOnHarvest=" + asmi.configuration.DestroyOnHarvest() + " charge=" + asmi.poiCharge);
            }
            // The rows of the Point of Interest section of the details panel.
            var sis = Object.FindObjectsByType<SimpleInfoScreen>(FindObjectsSortMode.None).FirstOrDefault();
            if (sis != null && sis.spacePOIPanel != null)
            {
                foreach (Transform row in sis.spacePOIPanel.Content)
                {
                    if (!row.gameObject.activeSelf) continue;
                    r.Info("row: " + string.Join(" | ", Kit.Texts(row.gameObject)));
                }
            }
            r.Summary();
        }
    }
}
