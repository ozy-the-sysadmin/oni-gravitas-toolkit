using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using KSerialization;

namespace GravitasToolkit.Features.DupeLife
{
    /// <summary>
    /// Reads colonies saved with the standalone Dupe Life mod. A save names each saved class by its full name
    /// (<c>Type.ToString()</c>): the standalone mod's classes were <c>DupeLife.&lt;Part&gt;.&lt;Class&gt;</c>, ours are the same
    /// classes under <c>GravitasToolkit.Features.DupeLife</c>. They cannot keep the old names: with both mods installed,
    /// two classes of one name would make KSerialization pick either one for both, and loading would fail.
    ///
    /// So while the standalone mod is not enabled, the old names are read as ours: KSerialization's type lookup
    /// (<c>Manager.GetType</c>, used for the save's class directory and every field's type) returns our class for an old
    /// name, and <c>SaveLoadRoot.LoadInternal</c> matches a component block saved under an old name to our component.
    /// The colony then saves under the new names. Prefab ids, effect, attribute and tag ids are the standalone mod's own.
    /// While the standalone mod is enabled nothing is renamed and our feature stands down.
    /// </summary>
    internal static class SaveAliases
    {
        private const string OldRoot = "DupeLife.";
        private const string NewRoot = "GravitasToolkit.Features.DupeLife.";

        /// <summary>Old full name -> our class.</summary>
        private static readonly Dictionary<string, Type> types = new Dictionary<string, Type>();

        /// <summary>Old full name -> our full name.</summary>
        private static readonly Dictionary<string, string> names = new Dictionary<string, string>();

        private static bool installed;

        public static void Install()
        {
            if (installed)
            {
                return;
            }
            installed = true;
            foreach (Type type in typeof(SaveAliases).Assembly.GetTypes())
            {
                string name = type.ToString();
                if (name.StartsWith(NewRoot, StringComparison.Ordinal) && type.GetCustomAttribute<SerializationConfig>() != null)
                {
                    string old = OldRoot + name.Substring(NewRoot.Length);
                    types[old] = type;
                    names[old] = name;
                }
            }
            DupeLifeFeature.Patch(AccessTools.Method(typeof(Manager), nameof(Manager.GetType), new[] { typeof(string) }), "KSerialization.Manager.GetType",
                typeof(SaveAliases), prefix: nameof(GetType_Prefix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(SaveLoadRoot), nameof(SaveLoadRoot.LoadInternal)), "SaveLoadRoot.LoadInternal (Dupe Life names)",
                typeof(SaveAliases), transpiler: nameof(LoadInternal_Transpiler));
        }

        /// <summary>Not while the standalone mod is enabled: its classes carry the old names.</summary>
        private static bool Renaming => DupeLifeFeature.Instance != null && DupeLifeFeature.Instance.ConflictWith == null;

        private static bool GetType_Prefix(string type_name, ref Type __result)
        {
            if (type_name != null && type_name.StartsWith(OldRoot, StringComparison.Ordinal) && Renaming && types.TryGetValue(type_name, out Type ours))
            {
                __result = ours;
                return false;
            }
            return true;
        }

        /// <summary>A component name read from the save, renamed when it is one of the standalone mod's.</summary>
        private static string Rename(string saved)
        {
            return saved != null && saved.StartsWith(OldRoot, StringComparison.Ordinal) && Renaming && names.TryGetValue(saved, out string ours) ? ours : saved;
        }

        private static IEnumerable<CodeInstruction> LoadInternal_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo rename = AccessTools.Method(typeof(SaveAliases), nameof(Rename));
            List<CodeInstruction> code = new List<CodeInstruction>(instructions);
            int found = 0;
            for (int i = 0; i < code.Count; i++)
            {
                if (code[i].operand is MethodInfo m && m.Name == "ReadKleiString" && m.ReturnType == typeof(string))
                {
                    code.Insert(i + 1, new CodeInstruction(System.Reflection.Emit.OpCodes.Call, rename));
                    found++;
                    i++;
                }
            }
            if (found != 1)
            {
                throw new InvalidOperationException("expected one ReadKleiString call, found " + found);
            }
            return code;
        }
    }
}
