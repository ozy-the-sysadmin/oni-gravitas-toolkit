// "Keeping data when off" for the two buildings GravitasToolkit adds (test session of 2026-11-22). arg: ';'-separated steps.
//   place:<x>,<y>  (BuildableVacillator and BuildableBackwall on at start, in a colony with room: Lab1 carve first) a finished
//                  Neural Vacillator near x,y, an unbuilt Vacillator site and an unbuilt Natural Backwall order; cells in
//                  <StateDir>\keepoff.txt; saves ToolkitTest\KeepOff.sav
//   check          (after a restart with both options off and "TestLab.Load KeepOff") all three are there and offered nowhere
//   use            charges the finished Vacillator, puts a Duplicant missing one of its traits beside it and assigns it; the
//                  Duplicant works it, the side screen's finish (SetWorkTime 0) ends it: one trait gained, charge used
//   decon          charges it again and deconstructs it: one Vacillator Recharge and its materials drop, the building is gone
//   backwall       finishes the backwall order with Sandstone in its storage: the cell gets natural backwall, nothing is left
//   diag           whether those objects are in the save manager's lists (an object joins them in its OnSpawn: a save made
//                  in the same frame as the spawn leaves it out; "place" waits 10 frames)
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GravitasToolkit.Features;
using UnityEngine;

namespace ToolkitTests
{
    public static class KeepOffTest
    {
        private const string VacId = BuildableVacillatorConfig.ID;
        private const string BackwallId = NaturalBackwallConfig.ID;
        private static string StateFile => Path.Combine(Kit.StateDir, "keepoff.txt");

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("KeepOff " + arg, output);
            foreach (string raw in (arg ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string step = raw.Trim();
                int colon = step.IndexOf(':');
                string name = colon < 0 ? step : step.Substring(0, colon);
                string rest = colon < 0 ? "" : step.Substring(colon + 1);
                r.Info("> " + step);
                IEnumerator body = null;
                switch (name)
                {
                    case "place": body = Place(r, rest); break;
                    case "check": Check(r); break;
                    case "use": body = Use(r); break;
                    case "decon": body = Decon(r); break;
                    case "backwall": body = Backwall(r); break;
                    case "diag":
                    {
                        foreach (string id in new[] { VacId, "Headquarters" })
                        {
                            GameObject go = Kit.Find(id).FirstOrDefault();
                            SaveLoadRoot root = go != null ? go.GetComponent<SaveLoadRoot>() : null;
                            string where = "";
                            foreach (var kv in SaveLoader.Instance.saveManager.GetLists())
                            {
                                if (root != null && kv.Value.Contains(root)) where += "[" + kv.Key.Name + "]";
                            }
                            r.Info(id + ": saveLoadTag=[" + (go != null ? go.GetComponent<KPrefabID>().GetSaveLoadTag().Name : "-") + "] in lists " + where
                                + " sceneObjects keys with GravitasToolkit: " + string.Join(",", SaveLoader.Instance.saveManager.GetLists().Keys.Where(k => k.Name.Contains("GravitasToolkit")).Select(k => k.Name + "x" + SaveLoader.Instance.saveManager.GetLists()[k].Count).ToArray()));
                        }
                        foreach (string id in new[] { VacId, VacId + "UnderConstruction", BackwallId + "UnderConstruction", "Refrigerator" })
                        {
                            GameObject go = Kit.Find(id).FirstOrDefault();
                            SaveLoadRoot root = go != null ? go.GetComponent<SaveLoadRoot>() : null;
                            var lists = SaveLoader.Instance.saveManager.GetLists();
                            bool listed = root != null && lists.TryGetValue(go.PrefabID(), out List<SaveLoadRoot> l) && l.Contains(root);
                            GameObject prefab = Assets.TryGetPrefab(new Tag(id));
                            r.Info(id + ": live=" + (go != null) + " root=" + (root != null) + " registered=" + (root != null && root.registered) + " listed=" + listed
                                + " prefabRoot=" + (prefab != null && prefab.GetComponent<SaveLoadRoot>() != null) + " inPrefabMap=" + (SaveLoader.Instance.saveManager.prefabMap.ContainsKey(new Tag(id))));
                        }
                        break;
                    }
                    default: r.Check(false, "unknown step " + name); break;
                }
                if (body != null)
                {
                    yield return body;
                }
            }
            r.Summary();
        }

        private static Dictionary<string, int> Cells()
        {
            var cells = new Dictionary<string, int>();
            if (File.Exists(StateFile))
            {
                foreach (string line in File.ReadAllLines(StateFile))
                {
                    string[] p = line.Split('|');
                    cells[p[0]] = int.Parse(p[1]);
                }
            }
            return cells;
        }

        private static IEnumerator Place(Report r, string at)
        {
            string[] xy = at.Split(',');
            int near = Grid.XYToCell(int.Parse(xy[0]), int.Parse(xy[1]));
            r.Check(Kit.Feature("BuildableVacillator").Active && Kit.Feature("BuildableBackwall").Active, "both options on");
            BuildingDef vac = Assets.GetBuildingDef(VacId);
            int vacCell = Kit.FindPlaceableCell(VacId, near);
            GameObject built = vacCell != Grid.InvalidCell ? Kit.SpawnBuilding(VacId, vacCell, out string fail) : null;
            if (!r.Require(built != null, "finished Vacillator built", "cell " + vacCell)) yield break;
            // A construction site beside it: placed, never built.
            int siteCell = Grid.InvalidCell;
            for (int dx = 5; dx < 30 && siteCell == Grid.InvalidCell; dx++)
            {
                int c = Grid.OffsetCell(vacCell, dx, 0);
                if (Grid.IsValidCell(c) && vac.IsValidPlaceLocation(null, c, Orientation.Neutral, out _) && vac.IsValidBuildLocation(null, c, Orientation.Neutral, false, out _))
                {
                    siteCell = c;
                }
            }
            GameObject site = siteCell != Grid.InvalidCell ? vac.TryPlace(null, Grid.CellToPosCBC(siteCell, Grid.SceneLayer.Building), Orientation.Neutral, vac.DefaultElements().ToArray()) : null;
            r.Check(site != null, "Vacillator construction site placed", "cell " + siteCell);
            // A backwall order on an open cell without backwall.
            BuildingDef bw = Assets.GetBuildingDef(BackwallId);
            int bwCell = Grid.InvalidCell;
            Vector2I c0 = Grid.CellToXY(near);
            for (int rad = 0; rad < 25 && bwCell == Grid.InvalidCell; rad++)
            {
                for (int dy = 0; dy <= rad && bwCell == Grid.InvalidCell; dy++)
                {
                    for (int dx = -rad; dx <= rad; dx++)
                    {
                        int c = Grid.XYToCell(c0.x + dx, c0.y + dy + 4);
                        if (Grid.IsValidCell(c) && Grid.IsVisible(c) && !Grid.Solid[c] && !BackwallManager.HasBackwall(c)
                            && Grid.Objects[c, (int)ObjectLayer.Backwall] == null && Grid.Objects[c, (int)ObjectLayer.Building] == null
                            && bw.IsValidPlaceLocation(null, c, Orientation.Neutral, out _))
                        {
                            bwCell = c;
                            break;
                        }
                    }
                }
            }
            GameObject order = bwCell != Grid.InvalidCell ? bw.TryPlace(null, Grid.CellToPosCBC(bwCell, Grid.SceneLayer.Building), Orientation.Neutral, new[] { SimHashes.SandStone.CreateTag() }) : null;
            r.Check(order != null, "Natural Backwall order placed", "cell " + bwCell);
            File.WriteAllLines(StateFile, new[] { "vac|" + vacCell, "site|" + siteCell, "bw|" + bwCell });
            // New objects join the save list in their OnSpawn, a frame or more later: saved at once, they would be missing.
            yield return Kit.Frames(10);
            string saved = SaveLoader.Instance.Save(Kit.SaveDir + "KeepOff.sav", false, false);
            r.Check(File.Exists(saved), "saved KeepOff.sav", saved);
        }

        private static GameObject At(int cell, ObjectLayer layer, string prefix) =>
            Grid.IsValidCell(cell) && Grid.Objects[cell, (int)layer] != null && Grid.Objects[cell, (int)layer].PrefabID().Name.StartsWith(prefix, StringComparison.Ordinal)
                ? Grid.Objects[cell, (int)layer] : null;

        private static void Check(Report r)
        {
            Dictionary<string, int> cells = Cells();
            r.Check(!Kit.Feature("BuildableVacillator").Active && !Kit.Feature("BuildableBackwall").Active, "both options off");
            GameObject vac = cells.TryGetValue("vac", out int v) ? At(v, ObjectLayer.Building, VacId) : null;
            r.Check(vac != null && vac.GetComponent<BuildingComplete>() != null, "built Vacillator kept", vac?.PrefabID().Name);
            r.Check(vac != null && vac.GetComponent<VacillatorChargeReturn>() != null, "it keeps its charge return");
            GameObject site = cells.TryGetValue("site", out int s) ? At(s, ObjectLayer.Building, VacId) : null;
            r.Check(site != null && site.GetComponent<Constructable>() != null, "Vacillator construction site kept", site?.PrefabID().Name);
            GameObject order = cells.TryGetValue("bw", out int b) ? At(b, ObjectLayer.Backwall, BackwallId) : null;
            r.Check(order != null && order.GetComponent<Constructable>() != null, "backwall order kept", order?.PrefabID().Name);
            foreach (string id in new[] { VacId, BackwallId })
            {
                BuildingDef def = Assets.GetBuildingDef(id);
                bool planned = TUNING.BUILDINGS.PLANORDER.Any(p => p.buildingAndSubcategoryData.Any(kv => kv.Key == id));
                bool researched = Db.Get().Techs.resources.Any(t => t.unlockedItemIDs.Contains(id));
                r.Check(def != null && !def.ShowInBuildMenu && !planned && !researched, id + " offered nowhere");
            }
        }

        private static IEnumerator RunUntil(Func<bool> done, float seconds, bool[] ok, System.Action each = null)
        {
            ok[0] = false;
            SpeedControlScreen.Instance.SetSpeed(2);
            Kit.Unpause();
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < seconds)
            {
                each?.Invoke();
                if (done())
                {
                    ok[0] = true;
                    break;
                }
                yield return null;
            }
            Kit.Pause();
        }

        private static GeneShuffler Shuffler(Report r)
        {
            GameObject vac = Cells().TryGetValue("vac", out int v) ? At(v, ObjectLayer.Building, VacId) : null;
            GeneShuffler s = vac != null ? vac.GetComponent<GeneShuffler>() : null;
            r.Require(s != null && vac.GetComponent<BuildingComplete>() != null, "the built Vacillator");
            return s;
        }

        private static void Charge(GeneShuffler s)
        {
            if (s.IsConsumed)
            {
                GameObject charge = Util.KInstantiate(Assets.GetPrefab(GeneShufflerRechargeConfig.tag), s.transform.GetPosition());
                charge.SetActive(true);
                s.storage.Store(charge, true);
            }
        }

        private static void Fill(MinionIdentity m)
        {
            // A long errand: keep the Duplicant fed, rested and out of the cold.
            foreach (string amount in new[] { "Calories", "Stamina", "Bladder", "Breath", "Stress" })
            {
                var inst = Db.Get().Amounts.TryGet(amount)?.Lookup(m.gameObject);
                if (inst != null)
                {
                    inst.value = amount == "Bladder" || amount == "Stress" ? 0f : inst.GetMax();
                }
            }
        }

        private static IEnumerator Use(Report r)
        {
            GeneShuffler s = Shuffler(r);
            if (s == null) yield break;
            bool[] ok = new bool[1];
            Charge(s);
            yield return RunUntil(() => !s.IsConsumed && s.geneShufflerSMI.GetCurrentState() == s.geneShufflerSMI.sm.idle, 20f, ok);
            if (!r.Require(ok[0], "charged and idle", s.geneShufflerSMI.GetCurrentState()?.name)) yield break;
            string[] shuffle = TUNING.DUPLICANTSTATS.GENESHUFFLERTRAITS.Select(t => t.id).ToArray();
            MinionIdentity dupe = Kit.Dupes().Where(d => d.GetMyWorldId() == s.GetMyWorldId() && d.GetComponent<Klei.AI.Traits>() != null
                && !shuffle.All(t => d.GetComponent<Klei.AI.Traits>().HasTrait(t))).OrderBy(d => (d.transform.position - s.transform.position).sqrMagnitude).FirstOrDefault();
            if (!r.Require(dupe != null, "a Duplicant missing one of its traits")) yield break;
            int before = shuffle.Count(t => dupe.GetComponent<Klei.AI.Traits>().HasTrait(t));
            dupe.transform.SetPosition(Grid.CellToPosCBC(Grid.OffsetCell(Grid.PosToCell(s), -3, 0), Grid.SceneLayer.Move));
            s.assignable.Assign(dupe.assignableProxy.Get());
            yield return RunUntil(() => s.WorkComplete, 120f, ok, () => Fill(dupe));
            if (!r.Check(ok[0], "the assigned Duplicant runs the neural process", "state " + s.geneShufflerSMI.GetCurrentState()?.name)) yield break;
            s.SetWorkTime(0f);
            yield return RunUntil(() => s.IsConsumed && !s.IsWorking, 30f, ok, () => Fill(dupe));
            yield return Kit.Frames(5);
            int after = shuffle.Count(t => dupe.GetComponent<Klei.AI.Traits>().HasTrait(t));
            r.Check(after == before + 1 && s.IsConsumed, "one trait gained, charge used", "traits " + before + " -> " + after + ", consumed " + s.IsConsumed);
        }

        private static IEnumerator Decon(Report r)
        {
            GeneShuffler s = Shuffler(r);
            if (s == null) yield break;
            bool[] ok = new bool[1];
            Charge(s);
            yield return RunUntil(() => !s.IsConsumed, 20f, ok);
            if (!r.Require(ok[0], "charged again")) yield break;
            int cell = Grid.PosToCell(s);
            var before = new HashSet<int>(Components.Pickupables.Items.Where(pk => pk != null).Select(pk => pk.GetInstanceID()));
            s.GetComponent<Deconstructable>().OnCompleteWork(null);
            yield return RunUntil(() => false, 2f, ok);
            List<Pickupable> drops = Components.Pickupables.Items.Where(pk => pk != null && pk.storage == null && !before.Contains(pk.GetInstanceID())
                && pk.GetComponent<MinionIdentity>() == null && Grid.GetCellDistance(cell, Grid.PosToCell(pk)) < 6).ToList();
            r.Info("drops: " + string.Join(", ", drops.Select(pk => pk.KPrefabID.PrefabTag.Name + " " + pk.PrimaryElement.Mass.ToString("F0")).ToArray()));
            r.Equal(1, drops.Count(pk => pk.KPrefabID.PrefabTag == GeneShufflerRechargeConfig.tag), "one Vacillator Recharge returned");
            r.Check(drops.Any(pk => pk.KPrefabID.PrefabTag == SimHashes.Steel.CreateTag()), "materials returned (Steel)");
            r.Check(At(cell, ObjectLayer.Building, VacId) == null, "Vacillator gone");
        }

        private static IEnumerator Backwall(Report r)
        {
            GameObject order = Cells().TryGetValue("bw", out int cell) ? At(cell, ObjectLayer.Backwall, BackwallId) : null;
            Constructable c = order != null ? order.GetComponent<Constructable>() : null;
            if (!r.Require(c != null, "the backwall order")) yield break;
            GameObject sand = ElementLoader.FindElementByHash(SimHashes.SandStone).substance.SpawnResource(order.transform.GetPosition(), 30f, 293f, byte.MaxValue, 0);
            c.storage.Store(sand, true);
            c.OnCompleteWork(null);
            bool[] ok = new bool[1];
            yield return RunUntil(() => BackwallManager.HasBackwall(cell), 5f, ok);
            yield return Kit.Frames(5);
            r.Check(ok[0], "the order became natural backwall");
            r.Check(Grid.Objects[cell, (int)ObjectLayer.Backwall] == null && Kit.Find(BackwallId).Count == 0, "nothing of GravitasToolkit left there");
        }
    }
}
