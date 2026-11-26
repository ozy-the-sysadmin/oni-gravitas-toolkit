// Diagnostic: run the PLib registry owner's ApplyLatest by hand (what its Mod.PostLoad prefix should have done).
using System;
using System.Reflection;
using HarmonyLib;

namespace ToolkitTests
{
    public static class PlibApplyLatest
    {
        public static string Run(string arg)
        {
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = null;
                try { t = a.GetType("PeterHan.PLib.Core.PRegistryComponent", false); } catch { }
                if (t == null || AccessTools.Field(t, "instance")?.GetValue(null) == null) continue;
                AccessTools.Method(t, "ApplyLatest").Invoke(null, null);
                return "invoked ApplyLatest in " + a.GetName().Name + " instantiated=" + AccessTools.Field(t, "instantiated").GetValue(null) + "\nRESULT PASS 1/1";
            }
            return "no registry\nRESULT FAIL 1/1 failed";
        }
    }
}
