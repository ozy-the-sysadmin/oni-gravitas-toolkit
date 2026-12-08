// MiniPodDeconstruct. arg: "wait:<cell>" (unpause at speed 3 until the Mini-Pod at cell is gone, max 300 s real)
//   | "rebuild:<nearCell>" (place a build order for a Mini-Pod near cell and report the result)
using System.Collections;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OniTests
{
    public static class MiniPodTest
    {
        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("MiniPod " + arg, output);
            string[] a = arg.Split(':');
            if (a[0] == "wait")
            {
                int cell = int.Parse(a[1]);
                GameObject pod = Grid.Objects[cell, (int)ObjectLayer.Building];
                if (!r.Require(pod != null, "pod at cell")) { r.Summary(); yield break; }
                r.Info("marked=" + pod.GetComponent<Deconstructable>().IsMarkedForDeconstruction());
                SpeedControlScreen.Instance.SetSpeed(2);
                Kit.Unpause();
                float t0 = Time.realtimeSinceStartup;
                bool[] res = new bool[1];
                yield return Kit.Until(() => pod == null, 300f, res);
                Kit.Pause();
                r.Check(res[0], "Mini-Pod deconstructed by a Duplicant", "after " + (Time.realtimeSinceStartup - t0).ToString("F0") + " s real");
                r.Summary();
                yield break;
            }
            if (a[0] == "rebuild")
            {
                BuildingDef def = Assets.GetBuildingDef("ExobaseHeadquarters");
                int near = int.Parse(a[1]);
                GameObject old = Grid.Objects[near, (int)ObjectLayer.Building];
                if (old != null && old.GetComponent<Constructable>() != null)
                {
                    old.Trigger((int)GameHashes.Cancel);
                    yield return Kit.Frames(5);
                }
                int cell = Kit.FindPlaceableCell("ExobaseHeadquarters", near, 25);
                r.Info("placeable cell=" + cell);
                string fail;
                bool ok = def.IsValidPlaceLocation(null, near, Orientation.Neutral, out fail);
                r.Info("at original cell: valid=" + ok + " fail=" + fail);
                if (Grid.IsValidCell(cell))
                {
                    // A real build order, built by Duplicants, from a material this asteroid has in stock.
                    WorldInventory inv = ClusterManager.Instance.GetWorld(Grid.WorldIdx[cell]).worldInventory;
                    Tag[] mats = new Tag[def.MaterialCategory.Length];
                    for (int i = 0; i < mats.Length; i++)
                    {
                        mats[i] = Tag.Invalid;
                        foreach (string catPart in def.MaterialCategory[i].Split('&'))
                        {
                            foreach (Element e in ElementLoader.elements)
                            {
                                if (e.HasTag(catPart) && inv.GetAmount(e.tag, false) >= def.Mass[i])
                                {
                                    mats[i] = e.tag;
                                    break;
                                }
                            }
                            if (mats[i].IsValid) break;
                        }
                        r.Info("material " + i + " (" + def.MaterialCategory[i] + ", " + def.Mass[i] + " kg) = " + mats[i]);
                    }
                    GameObject placed = def.TryPlace(null, Grid.CellToPosCBC(cell, Grid.SceneLayer.Building), Orientation.Neutral, mats, "DEFAULT_FACADE");
                    r.Check(placed != null, "build order placed", placed != null ? placed.name : "null");
                    // A second one on the same world must be refused (one per asteroid).
                    int cell2 = Kit.FindPlaceableCell("ExobaseHeadquarters", near, 25);
                    r.Info("second placeable cell (expect -1 / invalid)=" + cell2);
                }
                r.Summary();
                yield break;
            }
            r.Summary();
        }
    }
}
