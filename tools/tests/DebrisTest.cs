// DebrisCard. arg:
//   "spawn:<cell>"   drops 3 piles of Sand, 2 of Dirt, 1 Algae, 2 seeds (countable) and 1 Copper Ore on the cell
//   "hover:<cell>"   hovers the cell (virtual mouse stays there), prints the hover card text
//   "click:<cell>:<n>" clicks the cell n times, printing the selection after each click
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class DebrisTest
    {
        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("Debris " + arg, output);
            string[] a = arg.Split(':');
            int cell = int.Parse(a[1]);
            while (Grid.IsValidCell(Grid.CellBelow(cell)) && !Grid.Solid[Grid.CellBelow(cell)]) cell = Grid.CellBelow(cell);
            r.Info("cell on floor="+cell);
            Vector3 pos = Grid.CellToPosCBC(cell, Grid.SceneLayer.Ore);
            Vector3 mid = pos + new Vector3(0f, 0.08f, 0f);
            if (a[0] == "spawn")
            {
                void Drop(SimHashes id, float kg, float tC)
                {
                    ElementLoader.FindElementByHash(id).substance.SpawnResource(pos, kg, tC + 273.15f, byte.MaxValue, 0);
                }
                Drop(SimHashes.Sand, 120f, 20f); Drop(SimHashes.Sand, 80f, 30f); Drop(SimHashes.Sand, 50.5f, 25f);
                Drop(SimHashes.Dirt, 200f, 22f); Drop(SimHashes.Dirt, 10f, 22f);
                Drop(SimHashes.Algae, 33f, 18f);
                Drop(SimHashes.Cuprite, 400f, 40f);
                for (int i = 0; i < 2; i++)
                {
                    GameObject seed = Util.KInstantiate(Assets.GetPrefab("BasicSingleHarvestPlantSeed"), pos);
                    seed.SetActive(true);
                }
                yield return Kit.Frames(5);
                r.Info("spawned at " + cell);
            }
            else if (a[0] == "spawnsep")
            {
                // Separate piles of one element (spawned apart so they do not merge, then moved onto the cell),
                // with different temperatures and germs.
                var made = new List<GameObject>();
                for (int i = 0; i < 3; i++)
                {
                    Vector3 away = Grid.CellToPosCBC(Grid.OffsetCell(cell, 0, 3 + 2 * i), Grid.SceneLayer.Ore);
                    GameObject go = ElementLoader.FindElementByHash(SimHashes.SlimeMold).substance.SpawnResource(away, 40f + 10f * i,
                        273.15f + 15f + 10f * i, i == 2 ? byte.MaxValue : Db.Get().Diseases.GetIndex(Db.Get().Diseases.SlimeGerms.id), i == 2 ? 0 : 5000 * (i + 1));
                    made.Add(go);
                }
                yield return Kit.Frames(3);
                foreach (GameObject go in made)
                {
                    go.transform.SetPosition(pos);
                }
                yield return Kit.Frames(5);
                r.Info("slime piles moved onto " + cell + ": " + made.Count);
            }
            else if (a[0] == "prefab")
            {
                // "prefab:<cell>:<PrefabId>:<n>": n instances of a prefab dropped on the cell, with different temperatures.
                int n = int.Parse(a[3]);
                for (int i = 0; i < n; i++)
                {
                    GameObject go = Util.KInstantiate(Assets.GetPrefab(a[2]), pos);
                    go.SetActive(true);
                    go.GetComponent<PrimaryElement>().Temperature = 273.15f + 10f + 15f * i;
                }
                yield return Kit.Frames(5);
                r.Info("dropped " + n + " " + a[2]);
            }
            else if (a[0] == "hover")
            {
                ToolkitProbe.VirtualInput.MoveTo(ToolkitProbe.Coords.WorldToScreen(mid));
                yield return Kit.Frames(10);
                r.Info(Kit.HoverText());
            }
            else if (a[0] == "click")
            {
                int n = int.Parse(a[2]);
                for (int i = 0; i < n; i++)
                {
                    yield return Kit.ClickWorld(mid);
                    yield return Kit.Frames(4);
                    GameObject s = Kit.Selected;
                    PrimaryElement pe = s != null ? s.GetComponent<PrimaryElement>() : null;
                    r.Info("click " + (i + 1) + ": " + (s != null ? s.name + " mass=" + (pe != null ? pe.Mass.ToString("F1") : "?") : "none"));
                }
                ToolkitProbe.VirtualInput.MoveTo(ToolkitProbe.Coords.WorldToScreen(mid));
                yield return Kit.Frames(6);
            }
            r.Summary();
        }
    }
}





