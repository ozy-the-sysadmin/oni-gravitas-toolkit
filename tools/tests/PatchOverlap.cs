// Lists methods patched by both GravitasToolkit and McCore (Harmony owners), and the owner ids seen.
// arg: "" (overlap) | "owners" (patch count per owner)
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;

namespace ToolkitTests
{
    public static class PatchOverlap
    {
        public static string Run(string arg)
        {
            var sb = new StringBuilder();
            var perOwner = new Dictionary<string, int>();
            var both = new List<string>();
            int total = 0;
            foreach (MethodBase m in Harmony.GetAllPatchedMethods())
            {
                total++;
                Patches p = Harmony.GetPatchInfo(m);
                if (p == null) continue;
                var all = p.Prefixes.Concat(p.Postfixes).Concat(p.Transpilers).Concat(p.Finalizers).ToList();
                foreach (string o in all.Select(x => x.owner).Distinct())
                {
                    perOwner.TryGetValue(o, out int n);
                    perOwner[o] = n + 1;
                }
                var ours = all.Where(x => x.owner.IndexOf("GravitasToolkit", System.StringComparison.OrdinalIgnoreCase) >= 0).ToList();
                var mc = all.Where(x => x.owner.IndexOf("McCore", System.StringComparison.OrdinalIgnoreCase) >= 0).ToList();
                if (ours.Count > 0 && mc.Count > 0)
                {
                    string Kinds(List<Patch> l) => string.Join(",", l.Select(x =>
                        (p.Prefixes.Contains(x) ? "pre" : p.Postfixes.Contains(x) ? "post" : p.Transpilers.Contains(x) ? "trans" : "fin")
                        + ":" + x.PatchMethod.DeclaringType?.Name + "." + x.PatchMethod.Name).ToArray());
                    both.Add(m.DeclaringType?.FullName + "." + m.Name + "  GravitasToolkit[" + Kinds(ours) + "]  McCore[" + Kinds(mc) + "]");
                }
            }
            sb.Append("patched methods: ").Append(total).Append('\n');
            foreach (var kv in perOwner.OrderByDescending(k => k.Value)) sb.Append("owner ").Append(kv.Key).Append(": ").Append(kv.Value).Append('\n');
            sb.Append("both GravitasToolkit and McCore: ").Append(both.Count).Append('\n');
            foreach (string s in both.OrderBy(s => s)) sb.Append("  ").Append(s).Append('\n');
            sb.Append("RESULT PASS 1/1");
            return sb.ToString();
        }
    }
}
