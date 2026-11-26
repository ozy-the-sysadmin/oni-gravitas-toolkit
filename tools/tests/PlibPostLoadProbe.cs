// Diagnostic: does the PLib registry's Mod.PostLoad prefix fire when Mod.PostLoad is called now?
using System;
using System.Reflection;
using System.Runtime.Serialization;
using HarmonyLib;

namespace ToolkitTests
{
    public static class PlibPostLoadProbe
    {
        public static string Run(string arg)
        {
            Type t = null;
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type c = null;
                try { c = a.GetType("PeterHan.PLib.Core.PRegistryComponent", false); } catch { }
                if (c != null && AccessTools.Field(c, "instance")?.GetValue(null) != null) t = c;
            }
            if (t == null) return "no registry\nRESULT FAIL 1/1 failed";
            object before = AccessTools.Field(t, "instantiated").GetValue(null);
            // A blank Mod: loaded_content is 0, so the original body does nothing; only the prefix acts.
            var blank = (KMod.Mod)FormatterServices.GetUninitializedObject(typeof(KMod.Mod));
            blank.PostLoad(null);
            object after = AccessTools.Field(t, "instantiated").GetValue(null);
            return "owner=" + t.Assembly.GetName().Name + " instantiated before=" + before + " after direct PostLoad call=" + after + "\nRESULT PASS 1/1";
        }
    }
}
