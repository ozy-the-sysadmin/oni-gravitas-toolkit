// FilterableCompost off at run time: a new EggShell stack stays unmarked; back on: it gets marked.
using System.Collections;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class CompostToggleTest
    {
        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("CompostToggle", output);
            var o = GravitasToolkit.Core.Options.Instance;
            var f = Kit.Feature("FilterableCompost");
            Tag eggShell = new Tag("EggShell");
            // The kind must be chosen for "marked when turned back on" to mean anything; chosen as the checklist would.
            bool chosenBefore = GravitasToolkit.Features.FilterableCompost.IsChosen(eggShell);
            if (!chosenBefore) GravitasToolkit.Features.FilterableCompost.ToggleKind(eggShell);
            o.FilterableCompost = false;
            GravitasToolkit.Core.FeatureRegistry.ApplyOptions();
            r.Check(!f.Active, "feature off");
            GameObject compost = Kit.Find("Compost", Kit.ActiveWorld).FirstOrDefault();
            int cell = Grid.PosToCell(compost) + 3;
            GameObject go = Util.KInstantiate(Assets.GetPrefab(new Tag("EggShell")), Grid.CellToPosCCC(cell, Grid.SceneLayer.Ore));
            go.SetActive(true);
            yield return Kit.Frames(4);
            r.Check(go != null && go.activeInHierarchy && !go.GetComponent<Compostable>().isMarkedForCompost, "new stack stays unmarked while off");
            o.FilterableCompost = true;
            GravitasToolkit.Core.FeatureRegistry.ApplyOptions();
            yield return Kit.Frames(2);
            r.Check(f.Active, "feature on");
            r.Check(go == null || !go.activeInHierarchy, "stack marked when turned back on");
            if (!chosenBefore) GravitasToolkit.Features.FilterableCompost.ToggleKind(eggShell);
            r.Summary();
        }
    }
}
