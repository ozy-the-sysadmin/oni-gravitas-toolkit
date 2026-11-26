// Small batch-4 diagnostics. arg "bc:<cell>": the building at cell: def mass, construction elements, primary mass, deconstructable.
using System.Linq;
using UnityEngine;

namespace ToolkitTests
{
    public static class Probe4
    {
        public static string Run(string arg)
        {
            string[] p = arg.Split(':');
            if (p[0] == "bc")
            {
                GameObject go = Grid.Objects[int.Parse(p[1]), (int)ObjectLayer.Building];
                if (go == null) return "none";
                var b = go.GetComponent<BuildingComplete>();
                var d = go.GetComponent<Deconstructable>();
                var pe = go.GetComponent<PrimaryElement>();
                return Kit.Describe(go) + "\n defMass=" + string.Join(",", b.Def.Mass.Select(m => m.ToString()).ToArray())
                    + " elements=" + (d == null || d.constructionElements == null ? "null" : string.Join(",", d.constructionElements.Select(t => t.Name).ToArray()))
                    + " allowDecon=" + (d != null && d.allowDeconstruction) + " primary=" + pe.ElementID + " " + pe.Mass + "\nRESULT PASS 1/1";
            }
            return "unknown\nRESULT FAIL 1/1";
        }
    }
}
