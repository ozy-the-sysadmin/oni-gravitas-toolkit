// FilterableCompost: survey / mark a kind from the Compost's checklist / spawn a new stack / watch delivery / save.
// args: "survey" | "mark:<PrefabId>" | "watch:<PrefabId>" | "state" | "save:<file name>" | "button:<PrefabId>"
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class FilterableCompostTest
    {
        static IEnumerable<Compostable> Loose(int world)
        {
            foreach (Pickupable p in Components.Pickupables.Items)
            {
                if (p == null || p.storage != null) continue;
                Compostable c = p.GetComponent<Compostable>();
                if (c == null) continue;
                if (world >= 0 && p.GetMyWorldId() != world) continue;
                yield return c;
            }
        }

        static Tag KindOf(Compostable c)
        {
            GameObject o = c.isMarkedForCompost ? c.originalPrefab : c.gameObject;
            return o.GetComponent<KPrefabID>().PrefabTag;
        }

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("FilterableCompost " + arg, output);
            var feature = Kit.Feature("FilterableCompost");
            r.Check(feature != null && feature.Active, "feature active");
            var data = GravitasToolkit.Features.FilterableCompostData.Instance;
            r.Check(data != null, "colony data present");
            int world = Kit.ActiveWorld;
            if (arg == "survey")
            {
                foreach (var g in Loose(-1).GroupBy(c => KindOf(c).Name + (c.isMarkedForCompost ? " (marked)" : "") + " w" + c.GetMyWorldId()).OrderBy(g => g.Key))
                    r.Info(g.Key + " x" + g.Count() + " " + g.Sum(c => c.GetComponent<Pickupable>().TotalAmount).ToString("F1"));
                r.Info("chosen: " + string.Join(",", data.Kinds.Select(t => t.Name)));
                r.Info("dupes on world " + world + ": " + Kit.Dupes().Count(d => d.GetMyWorldId() == world));
                r.Summary();
                yield break;
            }
            if (arg == "state")
            {
                r.Info("chosen: " + string.Join(",", data.Kinds.Select(t => t.Name)));
                r.Summary();
                yield break;
            }
            if (arg.StartsWith("save:"))
            {
                string path = System.IO.Path.Combine(SaveLoader.GetActiveSaveFolder(), arg.Substring(5));
                r.Info("saving to " + path);
                SaveLoader.Instance.Save(path, false, true);
                r.Check(System.IO.File.Exists(path), "save written");
                r.Summary();
                yield break;
            }
            string id = arg.Substring(arg.IndexOf(':') + 1);
            Tag kind = new Tag(id);
            if (arg.StartsWith("mark:"))
            {
                Kit.Pause();
                List<Compostable> before = Loose(world).Where(c => !c.isMarkedForCompost && KindOf(c) == kind).ToList();
                r.Info("loose unmarked " + id + " on world " + world + " before: " + before.Count);
                r.Check(!data.Contains(kind), "kind not chosen yet");
                // Click the kind's row in the Compost's checklist, as a player would.
                GameObject compost = Kit.Find("Compost", world).FirstOrDefault();
                Kit.Select(compost);
                yield return Kit.Frames(5);
                var screen = Kit.SideScreen<GravitasToolkit.Features.FilterableCompostSideScreen>();
                if (!r.Require(screen != null, "checklist side screen shown")) { r.Summary(); yield break; }
                var row = screen.rows.FirstOrDefault(kv => kv.Key == kind);
                if (!r.Require(row.Value != null, "row for " + id)) { r.Summary(); yield break; }
                r.Check(row.Value.activeSelf, "row visible (kind discovered)");
                MultiToggle toggle = row.Value.GetComponent<HierarchyReferences>().GetReference<MultiToggle>("Toggle");
                toggle.onClick();
                yield return Kit.Frames(3);
                r.Check(data.Contains(kind), "kind chosen after row click");
                r.Equal(1, toggle.CurrentState, "row checkbox state");
                int unmarked = Loose(world).Count(c => !c.isMarkedForCompost && KindOf(c) == kind && c.GetComponent<MutantPlant>()?.IsOriginal != false);
                int marked = Loose(world).Count(c => c.isMarkedForCompost && KindOf(c) == kind);
                r.Equal(0, unmarked, "no loose unmarked original stacks left");
                r.Check(marked >= before.Count || before.Count == 0, "loose stacks now marked", "marked=" + marked);
                // A new stack dropped on the floor near the Compost.
                int cell = Grid.PosToCell(compost) + Grid.WidthInCells * 0 + 3;
                GameObject prefab = Assets.GetPrefab(kind);
                GameObject spawned = Util.KInstantiate(prefab, Grid.CellToPosCCC(cell, Grid.SceneLayer.Ore));
                spawned.SetActive(true);
                Pickupable sp = spawned.GetComponent<Pickupable>();
                sp.PrimaryElement.Units = 1;
                yield return Kit.Frames(4);
                bool spawnedGone = spawned == null || !spawned.activeInHierarchy;
                int markedAfter = Loose(world).Count(c => c.isMarkedForCompost && KindOf(c) == kind);
                r.Check(spawnedGone && markedAfter > marked, "new stack on the floor got marked", "spawnedGone=" + spawnedGone + " marked " + marked + "->" + markedAfter);
                r.Summary();
                yield break;
            }
            if (arg.StartsWith("watch:"))
            {
                // Run the game and see whether marked stacks of the kind get carried away.
                float StoredIn() => Kit.Find("Compost", world).Sum(c => c.GetComponent<Storage>().GetMassAvailable(new Tag("Compost" + id)) + c.GetComponent<Storage>().items.Where(i => i != null && i.GetComponent<Compostable>() != null && KindOf(i.GetComponent<Compostable>()) == kind).Sum(i => i.GetComponent<PrimaryElement>().Mass));
                float LooseMarked() => Loose(world).Where(c => c.isMarkedForCompost && KindOf(c) == kind).Sum(c => c.GetComponent<PrimaryElement>().Mass);
                float s0 = StoredIn(), l0 = LooseMarked();
                r.Info("start: loose marked mass " + l0.ToString("F2") + ", in composts " + s0.ToString("F2"));
                var saved = new List<KeyValuePair<Prioritizable, PrioritySetting>>();
                foreach (GameObject c in Kit.Find("Compost", world))
                {
                    var pr = c.GetComponent<Prioritizable>();
                    saved.Add(new KeyValuePair<Prioritizable, PrioritySetting>(pr, pr.GetMasterPriority()));
                    pr.SetMasterPriority(new PrioritySetting(PriorityScreen.PriorityClass.basic, 9));
                }
                SpeedControlScreen.Instance.SetSpeed(2);
                Kit.Unpause();
                float t0 = Time.realtimeSinceStartup;
                bool[] res = new bool[1];
                yield return Kit.Until(() => LooseMarked() < l0 - 0.001f, 150f, res);
                Kit.Pause();
                foreach (var kv in saved) kv.Key.SetMasterPriority(kv.Value);
                float s1 = StoredIn(), l1 = LooseMarked();
                r.Info("after " + (Time.realtimeSinceStartup - t0).ToString("F0") + " s real: loose marked mass " + l1.ToString("F2") + ", in composts " + s1.ToString("F2"));
                r.Check(l1 < l0, "marked stacks are being carried away");
                r.Summary();
                yield break;
            }
            r.Summary();
        }
    }
}
