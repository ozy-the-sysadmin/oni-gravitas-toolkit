// CritterInventory: compare the All Resources critter rows with an independent count of the world's critters.
// arg: "list" (rows vs truth), "search:<text>" (set the search box), "pin:<rowname>" (click a row), "cycle:<n>" (click the
// first pinned panel row n times, report selections), "scroll" (scroll the list to the critter categories)
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ToolkitTests
{
    public static class CritterInvTest
    {
        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("CritterInv " + arg, output);
            int world = ClusterManager.Instance.activeWorldId;
            var screen = AllResourcesScreen.Instance;
            // The critter rows only refresh while the window is shown (as the game's own rows); open it as "See all" does.
            if (!screen.IsScreenActive())
            {
                screen.Show(true);
                yield return Kit.Frames(5);
            }
            if (arg.StartsWith("search:"))
            {
                screen.searchInputField.text = arg.Substring(7); screen.SearchFilter(arg.Substring(7));
                yield return Kit.Frames(5);
                r.Summary();
                yield break;
            }
            if (arg == "scroll")
            {
                var sr = screen.GetComponentInChildren<UnityEngine.UI.ScrollRect>();
                sr.verticalNormalizedPosition = 0f;
                yield return Kit.Frames(3);
                r.Summary();
                yield break;
            }
            if (arg.StartsWith("pin:"))
            {
                string name = arg.Substring(4);
                GameObject row = screen.GetComponentsInChildren<HierarchyReferences>(false)
                    .Select(h => h.gameObject).FirstOrDefault(g => g.name == name);
                r.Require(row != null, "row " + name);
                if (row != null)
                {
                    var ped = new PointerEventData(UnityEngine.EventSystems.EventSystem.current) { button = PointerEventData.InputButton.Left };
                    ExecuteEvents.Execute(row, ped, ExecuteEvents.pointerClickHandler);
                }
                yield return Kit.Frames(5);
                r.Summary();
                yield break;
            }
            if (arg.StartsWith("cycle:"))
            {
                int n = int.Parse(arg.Substring(6));
                var panel = PinnedResourcesPanel.Instance;
                var rows = panel.rowContainer.GetComponentsInChildren<HierarchyReferences>(false).Where(h => h.name.StartsWith("GravitasToolkitCritter_")).ToList();
                r.Require(rows.Count > 0, "pinned critter rows in panel", string.Join(",", rows.Select(x => x.name).ToArray()));
                if (rows.Count == 0) { r.Summary(); yield break; }
                var seen = new List<string>();
                for (int i = 0; i < n; i++)
                {
                    var ped = new PointerEventData(UnityEngine.EventSystems.EventSystem.current) { button = PointerEventData.InputButton.Left };
                    ExecuteEvents.Execute(rows[0].gameObject, ped, ExecuteEvents.pointerClickHandler);
                    yield return Kit.Frames(3);
                    var sel = Kit.Selected;
                    seen.Add(sel == null ? "null" : sel.name + "#" + sel.GetInstanceID());
                }
                r.Info("selected: " + string.Join(" ", seen.ToArray()));
                r.Check(seen.Distinct().Count() == System.Math.Min(n, seen.Distinct().Count()) && seen.All(s => s != "null"), "each click selects a critter");
                r.Summary();
                yield break;
            }
            // Truth.
            var truth = new Dictionary<string, int>();
            foreach (Brain b in Components.Brains.Items)
            {
                if (!(b is CreatureBrain) || b.GetMyWorldId() != world) continue;
                var id = b.GetComponent<KPrefabID>();
                if (id.HasTag(GameTags.Robot) || id.HasTag(GameTags.Dead)) continue;
                Tag adult = id.PrefabTag;
                var bm = b.gameObject.GetDef<BabyMonitor.Def>();
                if (bm != null) adult = bm.adultPrefab;
                bool tameable = Assets.GetPrefab(adult).GetDef<WildnessMonitor.Def>() != null;
                bool tame = tameable && !id.HasTag(GameTags.Creatures.Wild);
                string key = (tame ? "T " : "W ") + adult.ProperNameStripLink();
                truth[key] = truth.TryGetValue(key, out int c) ? c + 1 : 1;
            }
            yield return Kit.Frames(70); // census refreshes at most once a second
            screen.RefreshRows();
            yield return Kit.Frames(3);
            var shown = new Dictionary<string, int>();
            foreach (var cat in new[] { "GravitasToolkitCritters_Tame", "GravitasToolkitCritters_Wild" })
            {
                var catGo = screen.rootListContainer.transform.Find(cat);
                if (catGo == null) { r.Info("no category " + cat); continue; }
                r.Info(cat + " active=" + catGo.gameObject.activeSelf + " total=" + catGo.GetComponent<HierarchyReferences>().GetReference<LocText>("TotalLabel").text);
                foreach (var h in catGo.GetComponentsInChildren<HierarchyReferences>(false).Where(x => x.name.StartsWith("GravitasToolkitCritter_")))
                {
                    string nm = h.GetReference<LocText>("NameLabel").text;
                    int v = int.Parse(h.GetReference<LocText>("TotalLabel").text);
                    shown[(cat.EndsWith("Tame") ? "T " : "W ") + nm] = v;
                }
            }
            foreach (var k in truth.Keys.Union(shown.Keys).OrderBy(x => x))
            {
                truth.TryGetValue(k, out int t);
                shown.TryGetValue(k, out int s);
                r.Check(t == s, k, "truth " + t + " shown " + s);
            }
            r.Summary();
        }
    }
}

