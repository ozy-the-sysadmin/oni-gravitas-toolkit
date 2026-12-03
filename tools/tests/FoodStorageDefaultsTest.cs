// FoodStorageDefaults: new food storages get the split filter, and newly discovered foods follow it.
// arg "" (alias "run"), on a freshly loaded save: builds beside the Printing Pod a Ration Box, a Refrigerator, a
//   Refrigerator to edit and one to receive its settings by Copy Settings, and (option off) a Ration Box; checks their
//   filters; discovers foods that spoil and one that does not, and checks where each goes; then saves
//   FoodStorageDefaultsTest.sav (the buildings' cells in food-storage-defaults.txt).
// arg "reload", after "OniTests.TestLab.Load FoodStorageDefaultsTest": the markers and filters came back, a discovery
//   still follows the split; the buildings are removed.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GravitasToolkit.Features;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class FoodStorageDefaultsTest
    {
        private const string SaveName = "FoodStorageDefaultsTest";
        private static string StateFile => Path.Combine(Kit.StateDir, "food-storage-defaults.txt");
        private static readonly string[] Roles = { "box", "fridge", "edited", "copy", "offbox" };

        private static bool Rots(Tag t)
        {
            GameObject p = Assets.TryGetPrefab(t);
            return p != null && p.GetDef<Rottable.Def>() != null;
        }

        /// <summary>The discovered items a food storage offers on one side.</summary>
        private static HashSet<Tag> Split(bool rotting)
        {
            var set = new HashSet<Tag>();
            foreach (Tag cat in TUNING.STORAGEFILTERS.FOOD)
            {
                if (!DiscoveredResources.Instance.TryGetDiscoveredResourcesFromTag(cat, out HashSet<Tag> items)) continue;
                foreach (Tag t in items) if (Assets.TryGetPrefab(t) != null && Rots(t) == rotting) set.Add(t);
            }
            return set;
        }

        private static string Names(IEnumerable<Tag> tags) => string.Join(", ", tags.Select(t => t.Name).OrderBy(n => n).ToArray());

        private static HashSet<Tag> Accepted(GameObject go) => go.GetComponent<TreeFilterable>().AcceptedTags;

        private static bool Marked(GameObject go) => go.GetComponent<FoodStorageDefaultFilter>() != null;

        /// <summary>Undiscovered foods of the running DLCs with a prefab, spoiling or not.</summary>
        private static List<Tag> Undiscovered(bool rotting) =>
            EdiblesManager.GetAllFoodTypes()
                .Where(f => f.CaloriesPerUnit > 0f && f.CanRot == rotting)
                .Select(f => new Tag(f.Id))
                .Where(t => Assets.TryGetPrefab(t) != null && !DiscoveredResources.Instance.IsDiscovered(t))
                .OrderBy(t => t.Name)
                .ToList();

        private static Tag Discover(Report r, List<Tag> pool, string what)
        {
            if (pool.Count == 0) { r.Info("no undiscovered " + what + " left"); return Tag.Invalid; }
            Tag t = pool[0];
            pool.RemoveAt(0);
            DiscoveredResources.Instance.Discover(t);
            r.Info("discovered " + what + " " + t.Name);
            return t;
        }

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("FoodStorageDefaults", output);
            var feature = Kit.Feature("FoodStorageDefaults");
            if (!r.Require(feature != null && feature.Active, "feature active", feature == null ? "missing" : (feature.Broken ? "broken" : "off"))) { r.Summary(); yield break; }
            if (arg == "reload")
            {
                yield return Reload(r);
                r.Summary();
                yield break;
            }

            // Every item the filter offers: the side by Rottable agrees with FoodInfo.CanRot where there is one.
            var offered = TUNING.STORAGEFILTERS.FOOD.SelectMany(c => DiscoveredResources.Instance.GetDiscoveredResourcesFromTag(c)).ToList();
            var mismatch = offered.Where(t => EdiblesManager.GetFoodInfo(t.Name) is EdiblesManager.FoodInfo f && f.CanRot != Rots(t)).ToList();
            r.Check(mismatch.Count == 0, "Rottable agrees with FoodInfo.CanRot", Names(mismatch));
            r.Info("never spoil (all foods): " + Names(EdiblesManager.GetAllFoodTypes().Where(f => !f.CanRot).Select(f => new Tag(f.Id))));
            r.Info("offered without FoodInfo: " + Names(offered.Where(t => EdiblesManager.GetFoodInfo(t.Name) == null)));

            // Existing food storages of the save: no marker, filter untouched by building new ones.
            var existing = Kit.Find("RationBox").Concat(Kit.Find("Refrigerator")).ToList();
            var existingBefore = existing.Select(g => new HashSet<Tag>(Accepted(g))).ToList();

            GameObject pod = Kit.FindOne("Headquarters");
            if (!r.Require(pod != null, "the Printing Pod")) { r.Summary(); yield break; }
            var made = new Dictionary<string, GameObject>();
            string[] ids = { RationBoxConfig.ID, RefrigeratorConfig.ID, RefrigeratorConfig.ID, RefrigeratorConfig.ID, RationBoxConfig.ID };
            for (int i = 0; i < Roles.Length; i++)
            {
                if (Roles[i] == "offbox") SetOpt("FoodStorageDefaults=false", output);
                int cell = Kit.FindPlaceableCell(ids[i], Kit.Cell(pod), 25);
                GameObject go = cell != Grid.InvalidCell ? Kit.SpawnBuilding(ids[i], cell, out string fail) : null;
                if (!r.Require(go != null, "built " + Roles[i], go != null ? "cell " + cell : "no place")) { SetOpt("FoodStorageDefaults=true", output); r.Summary(); yield break; }
                made[Roles[i]] = go;
            }
            SetOpt("FoodStorageDefaults=true", output);
            yield return Kit.Frames(5);
            GameObject box = made["box"], fridge = made["fridge"], edited = made["edited"], copy = made["copy"], offbox = made["offbox"];

            HashSet<Tag> lasting = Split(false), perishable = Split(true);
            r.Info("box: " + Names(Accepted(box)));
            r.Info("fridge: " + Names(Accepted(fridge)));
            r.Check(Accepted(box).SetEquals(lasting), "new Ration Box accepts the discovered foods that never spoil", "want " + Names(lasting));
            r.Check(Accepted(fridge).SetEquals(perishable), "new Refrigerator accepts the discovered foods that spoil", "want " + Names(perishable));
            r.Check(Marked(box) && Marked(fridge), "both carry the marker");
            r.Check(Accepted(offbox).Count == 0 && !Marked(offbox), "option off: new Ration Box accepts nothing, as in the base game", Names(Accepted(offbox)));
            r.Check(Accepted(box).Overlaps(Accepted(fridge)) == false, "no item on both sides");
            r.Check(existing.Count == 0 || existing.Select((g, i) => Accepted(g).SetEquals(existingBefore[i]) && !Marked(g)).All(b => b),
                "existing food storages unchanged, unmarked", existing.Count + " existing");

            var rotPool = Undiscovered(true);
            var lastPool = Undiscovered(false);
            r.Info("undiscovered: spoiling " + rotPool.Count + ", lasting " + lastPool.Count);

            // A spoiling food: to every fridge with the default split, not to the box.
            Tag p0 = Discover(r, rotPool, "spoiling food");
            if (p0.IsValid)
            {
                r.Check(Accepted(fridge).Contains(p0) && Accepted(edited).Contains(p0) && Accepted(copy).Contains(p0), "default fridges take it");
                r.Check(!Accepted(box).Contains(p0), "default box does not");
                r.Check(!Accepted(offbox).Contains(p0), "box built with the option off does not (base game)");
            }

            // Edit one fridge (drop p0), copy its settings to another: both keep exactly that filter.
            var editedSet = new HashSet<Tag>(Accepted(edited));
            editedSet.Remove(p0);
            edited.GetComponent<TreeFilterable>().UpdateFilters(editedSet);
            bool copied = CopyBuildingSettings.ApplyCopy(copy.GetComponent<KPrefabID>(), edited, edited.GetComponent<KPrefabID>(), edited.GetComponent<CopyBuildingSettings>());
            r.Check(copied && Accepted(copy).SetEquals(editedSet), "Copy Settings gives the copied filter", Names(Accepted(copy)));

            Tag l0 = Discover(r, lastPool, "lasting food");
            if (l0.IsValid)
            {
                r.Check(Accepted(box).Contains(l0), "default box takes the new lasting food");
                r.Check(!Accepted(fridge).Contains(l0) && !Accepted(edited).Contains(l0) && !Accepted(copy).Contains(l0), "no fridge takes it");
            }
            Tag p1 = Discover(r, rotPool, "spoiling food");
            if (p1.IsValid)
            {
                r.Check(Accepted(fridge).Contains(p1), "default fridge takes the next spoiling food");
                r.Check(!Accepted(edited).Contains(p1), "edited fridge does not");
                r.Check(!Accepted(copy).Contains(p1), "fridge given settings by Copy Settings does not");
                r.Check(!Accepted(box).Contains(p1), "default box does not");
            }

            // Option off: discovery is the game's again.
            SetOpt("FoodStorageDefaults=false", output);
            var fridgeBefore = new HashSet<Tag>(Accepted(fridge));
            Tag p2 = Discover(r, rotPool, "spoiling food (option off)");
            if (p2.IsValid)
            {
                bool vanillaAdds = DiscoveredResources.Instance.GetDiscoveredResourcesFromTag(DiscoveredResources.GetCategoryForEntity(Assets.GetPrefab(p2).GetComponent<KPrefabID>()))
                    .All(t => t == p2 || fridgeBefore.Contains(t));
                r.Info("base game would add it to the fridge: " + vanillaAdds);
                r.Check(Accepted(fridge).Contains(p2) == vanillaAdds, "option off: default fridge follows the game's rule");
                r.Check(!Accepted(box).Contains(p2), "option off: box does not take it");
            }
            SetOpt("FoodStorageDefaults=true", output);

            // Save with the buildings for "reload".
            File.WriteAllLines(StateFile, Roles.Select(role => role + "|" + Kit.Cell(made[role]) + "|" + Names(Accepted(made[role]))));
            Kit.Pause();
            yield return Kit.Frames(3);
            string saved = SaveLoader.Instance.Save(Kit.SaveDir + SaveName + ".sav", false, false);
            r.Check(File.Exists(saved), "saved " + SaveName + ".sav", saved);
            r.Summary();
        }

        private static IEnumerator Reload(Report r)
        {
            if (!r.Require(File.Exists(StateFile), "state file from the first step")) yield break;
            var made = new Dictionary<string, GameObject>();
            var before = new Dictionary<string, string>();
            foreach (string line in File.ReadAllLines(StateFile))
            {
                string[] p = line.Split('|');
                int cell = int.Parse(p[1]);
                GameObject go = Grid.Objects[cell, (int)ObjectLayer.Building];
                if (r.Require(go != null && go.GetComponent<TreeFilterable>() != null, "found " + p[0] + " at " + cell))
                {
                    made[p[0]] = go;
                    before[p[0]] = p[2];
                }
            }
            if (made.Count != Roles.Length) yield break;
            foreach (string role in Roles)
            {
                r.Check(Names(Accepted(made[role])) == before[role], role + ": filter came back", Names(Accepted(made[role])));
                bool wantMark = role != "offbox";
                r.Check(Marked(made[role]) == wantMark, role + (wantMark ? ": marker came back" : ": no marker"));
            }
            // The box still has its split (the food found while the option was off spoils); the fridge missed that
            // food, so its filter no longer equals the split and it is left to the game, like an edited one.
            Tag l1 = Discover(r, Undiscovered(false), "lasting food");
            if (l1.IsValid)
            {
                r.Check(Accepted(made["box"]).Contains(l1), "after reload, default box takes a new lasting food");
                r.Check(!Accepted(made["fridge"]).Contains(l1) && !Accepted(made["edited"]).Contains(l1), "fridges do not");
            }
            Tag p3 = Discover(r, Undiscovered(true), "spoiling food");
            if (p3.IsValid)
            {
                r.Check(!Accepted(made["box"]).Contains(p3), "box does not take a new spoiling food");
                r.Check(!Accepted(made["fridge"]).Contains(p3), "fridge that missed a food while the option was off is left to the game");
            }
            foreach (GameObject go in made.Values) go.DeleteObject();
            yield return Kit.Frames(2);
            File.Delete(StateFile);
        }
    }
}
