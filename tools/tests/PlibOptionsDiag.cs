// Diagnostic: who patches ModsScreen.BuildDisplay, which POptions instance won, what it has registered.
using System;
using System.Collections;
using System.Reflection;
using System.Text;
using HarmonyLib;

namespace ToolkitTests
{
    public static class PlibOptionsDiag
    {
        public static string Run(string arg)
        {
            var sb = new StringBuilder();
            MethodInfo bd = AccessTools.Method(typeof(ModsScreen), "BuildDisplay");
            var info = Harmony.GetPatchInfo(bd);
            sb.AppendLine("BuildDisplay patches: " + (info == null ? "none" : ""));
            if (info != null)
            {
                foreach (var p in info.Prefixes) sb.AppendLine(" prefix " + p.owner + " " + p.PatchMethod.DeclaringType.AssemblyQualifiedName);
                foreach (var p in info.Postfixes) sb.AppendLine(" postfix " + p.owner + " " + p.PatchMethod.DeclaringType.AssemblyQualifiedName);
                foreach (var p in info.Transpilers) sb.AppendLine(" transpiler " + p.owner + " " + p.PatchMethod.DeclaringType.AssemblyQualifiedName);
            }
            var reg = PeterHan.PLib.Core.PRegistry.Instance;
            sb.AppendLine("registry: " + (reg == null ? "null" : reg.GetType().AssemblyQualifiedName));
            string id = typeof(PeterHan.PLib.Options.POptions).FullName;
            if (reg != null)
            {
                var all = reg.GetAllComponents(id);
                if (all != null)
                    foreach (var c in all)
                        sb.AppendLine(" candidate " + c.Version + " from " + c.GetOwningAssembly()?.FullName + " type " + c.GetType().FullName);
                var latest = reg.GetLatestVersion(id);
                sb.AppendLine(" latest " + (latest == null ? "null" : latest.Version + " " + latest.GetOwningAssembly()?.FullName));
            }
            // every loaded POptions type: its static Instance and registered table
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = null;
                try { t = a.GetType("PeterHan.PLib.Options.POptions", false); } catch { }
                if (t == null) continue;
                object inst = null;
                try { inst = AccessTools.Property(t, "Instance")?.GetValue(null); } catch (Exception e) { sb.AppendLine("  inst err " + e.Message); }
                sb.Append("POptions in " + a.GetName().Name + " v" + AccessTools.Field(t, "VERSION")?.GetValue(null) + " Instance=" + (inst == null ? "null" : "set"));
                if (inst != null)
                {
                    var regd = AccessTools.Field(t, "registered")?.GetValue(inst) as IDictionary;
                    if (regd != null) foreach (DictionaryEntry e in regd) sb.Append(" [" + e.Key + "]");
                }
                sb.AppendLine();
            }
            var pl = Harmony.GetPatchInfo(AccessTools.Method(typeof(KMod.Mod), "PostLoad"));
            sb.AppendLine("Mod.PostLoad patches:");
            if (pl != null)
            {
                foreach (var p in pl.Prefixes) sb.AppendLine(" prefix " + p.owner + " " + p.PatchMethod.DeclaringType.AssemblyQualifiedName + "." + p.PatchMethod.Name);
                foreach (var p in pl.Postfixes) sb.AppendLine(" postfix " + p.owner + " " + p.PatchMethod.DeclaringType.AssemblyQualifiedName + "." + p.PatchMethod.Name);
            }
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = null;
                try { t = a.GetType("PeterHan.PLib.Core.PRegistryComponent", false); } catch { }
                if (t == null) continue;
                object inst = AccessTools.Field(t, "instance")?.GetValue(null);
                sb.AppendLine("PRegistryComponent in " + a.GetName().Name + " instance=" + (inst == null ? "null" : "set") + " instantiated=" + AccessTools.Field(t, "instantiated")?.GetValue(null));
                if (inst != null)
                {
                    foreach (string f in new[] { "forwardedComponents", "instantiatedComponents", "latestComponents" })
                    {
                        var d = AccessTools.Field(t, f)?.GetValue(inst) as IDictionary;
                        sb.Append("  " + f + ":");
                        if (d != null) foreach (DictionaryEntry e in d) sb.Append(" " + e.Key + "=" + (e.Value == null ? "null" : e.Value.GetType().Name));
                        sb.AppendLine();
                    }
                }
            }
            var mods = Global.Instance.modManager.mods;
            for (int i = 0; i < mods.Count; i++)
                sb.AppendLine("mod " + i + " " + mods[i].staticID + " enabledForActiveDlc=" + mods[i].IsEnabledForActiveDlc() + " title=" + mods[i].title);
            sb.AppendLine("RESULT PASS 1/1");
            return sb.ToString();
        }
    }
}
