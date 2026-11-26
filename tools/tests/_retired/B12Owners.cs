// Batch 12: for every PerfMonitor target method, the other Harmony owners' patches with their kind and, for prefixes,
// whether the prefix can skip the original (returns bool). No GravitasToolkit state is changed.
using System;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;

namespace ToolkitTests
{
    public static class B12Owners
    {
        public static string Run(string arg)
        {
            var o = new StringBuilder();
            Type hooks = typeof(GravitasToolkit.Features.PerfHooks);
            MethodInfo targetsM = hooks.GetMethod("Targets", BindingFlags.NonPublic | BindingFlags.Static);
            Array targets = (Array)targetsM.Invoke(null, null);
            foreach (object t in targets)
            {
                Type ty = (Type)t.GetType().GetField("Type").GetValue(t);
                string name = (string)t.GetType().GetField("Method").GetValue(t);
                Type[] args = (Type[])t.GetType().GetField("Args").GetValue(t);
                int entry = (int)t.GetType().GetField("Entry").GetValue(t);
                MethodBase m = AccessTools.Method(ty, name, args);
                o.Append('[').Append(entry).Append("] ").Append(ty.Name).Append('.').Append(name).Append(": ");
                if (m == null) { o.Append("not found\n"); continue; }
                Patches info = Harmony.GetPatchInfo(m);
                if (info == null) { o.Append("no patches\n"); continue; }
                foreach (Patch p in info.Prefixes.Where(x => x.owner != "GravitasToolkit.PerfMonitor.Timing"))
                    o.Append(p.owner).Append(":prefix(").Append(p.PatchMethod.ReturnType == typeof(bool) ? "bool" : "void").Append(' ').Append(p.PatchMethod.DeclaringType.Name).Append('.').Append(p.PatchMethod.Name).Append(") ");
                foreach (Patch p in info.Postfixes) o.Append(p.owner).Append(":postfix ");
                foreach (Patch p in info.Transpilers) o.Append(p.owner).Append(":transpiler(").Append(p.PatchMethod.DeclaringType.Name).Append(") ");
                foreach (Patch p in info.Finalizers.Where(x => x.owner != "GravitasToolkit.PerfMonitor.Timing")) o.Append(p.owner).Append(":finalizer ");
                o.Append('\n');
            }
            o.Append("RESULT PASS 1/1\n");
            return o.ToString();
        }
    }
}
