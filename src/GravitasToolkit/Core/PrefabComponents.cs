using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace GravitasToolkit.Core
{
    /// <summary>
    /// Saved components a feature puts on game objects. While the feature is on they are on the prefabs (turned on in
    /// game, <see cref="Attach"/> adds them to the prefabs and every object made from them). While it is off they are
    /// only declared optional (<see cref="KeepIfSaved{T}"/>, <see cref="KeepOnSaveGame{T}"/>): the game then adds one
    /// to an object while loading it only if the save holds that component's data for that object. So a colony that
    /// never used the feature gets nothing, and one that did keeps its data, inert, until the option is on again.
    /// </summary>
    internal static class PrefabComponents
    {
        private static readonly List<KPrefabID> scratch = new List<KPrefabID>();

        /// <summary>Our component types the game may have to create while loading, by saved type name.</summary>
        private static readonly Dictionary<string, Type> keptTypes = new Dictionary<string, Type>();

        /// <summary>Components kept on the colony's SaveGame object.</summary>
        private static readonly List<Type> keptOnSaveGame = new List<Type>();

        /// <summary>SaveLoadRoot's list of optional component type names (DeclareOptionalComponent adds to it).</summary>
        private static AccessTools.FieldRef<SaveLoadRoot, List<string>> optionalNames;

        /// <summary>False when the load patch could not be applied: off-feature data is then dropped on load, as before.</summary>
        private static bool canKeep;

        /// <summary>
        /// SaveLoadRoot.LoadInternal creates a declared optional component with Type.GetType(name), which finds only
        /// Assembly-CSharp and mscorlib types: the call is replaced by <see cref="FindType"/>. Same result for the
        /// game's own types (Assembly-CSharp first).
        /// </summary>
        internal static void Install(Harmony harmony)
        {
            try
            {
                optionalNames = AccessTools.FieldRefAccess<SaveLoadRoot, List<string>>("m_optionalComponentTypeNames");
                harmony.Patch(AccessTools.Method(typeof(SaveLoadRoot), nameof(SaveLoadRoot.LoadInternal)),
                    transpiler: new HarmonyMethod(typeof(PrefabComponents), nameof(LoadInternal_Transpiler)));
                harmony.Patch(AccessTools.Method(typeof(SaveGame), nameof(SaveGame.OnPrefabInit)),
                    postfix: new HarmonyMethod(typeof(PrefabComponents), nameof(SaveGame_OnPrefabInit_Postfix)));
                canKeep = true;
            }
            catch (Exception e)
            {
                Log.Warn("saved data of options that are off cannot be kept on this game build: " + e);
            }
        }

        private static IEnumerable<CodeInstruction> LoadInternal_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo getType = AccessTools.Method(typeof(Type), nameof(Type.GetType), new[] { typeof(string) });
            MethodInfo find = AccessTools.Method(typeof(PrefabComponents), nameof(FindType));
            List<CodeInstruction> code = new List<CodeInstruction>(instructions);
            int replaced = 0;
            foreach (CodeInstruction instruction in code)
            {
                if (instruction.Calls(getType))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = find;
                    replaced++;
                }
            }
            if (replaced != 1)
            {
                throw new InvalidOperationException("expected one Type.GetType(string) call, found " + replaced);
            }
            return code;
        }

        private static Type FindType(string name)
        {
            if (name != null && keptTypes.TryGetValue(name, out Type type))
            {
                return type;
            }
            return typeof(SaveLoadRoot).Assembly.GetType(name) ?? Type.GetType(name);
        }

        /// <summary>
        /// For a prefab whose feature is off: the game adds <typeparamref name="T"/> to an object of it while loading
        /// only when the save has that component's data for the object. Nothing happens if the prefab already has it.
        /// </summary>
        public static void KeepIfSaved<T>(GameObject prefab) where T : KMonoBehaviour
        {
            if (!canKeep || prefab == null || prefab.GetComponent<T>() != null)
            {
                return;
            }
            Declare(prefab.GetComponent<SaveLoadRoot>(), typeof(T));
        }

        /// <summary>Adds <typeparamref name="T"/> when <paramref name="on"/>, otherwise keeps it only where a save has it.</summary>
        public static void AddOrKeep<T>(GameObject prefab, bool on) where T : KMonoBehaviour
        {
            if (on)
            {
                prefab.AddOrGet<T>();
            }
            else
            {
                KeepIfSaved<T>(prefab);
            }
        }

        /// <summary>
        /// Keeps <typeparamref name="T"/> on the colony's SaveGame object when a loaded save has it. Call once, at start-up;
        /// the feature itself adds it while it is on.
        /// </summary>
        public static void KeepOnSaveGame<T>() where T : KMonoBehaviour
        {
            if (!keptOnSaveGame.Contains(typeof(T)))
            {
                keptOnSaveGame.Add(typeof(T));
            }
        }

        private static void SaveGame_OnPrefabInit_Postfix(SaveGame __instance)
        {
            try
            {
                SaveLoadRoot root = __instance.GetComponent<SaveLoadRoot>();
                foreach (Type type in keptOnSaveGame)
                {
                    if (__instance.GetComponent(type) == null)
                    {
                        Declare(root, type);
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PrefabComponents.SaveGame", e);
            }
        }

        private static void Declare(SaveLoadRoot root, Type type)
        {
            if (root == null)
            {
                return;
            }
            string name = type.ToString();
            keptTypes[name] = type;
            List<string> names = optionalNames(root);
            if (!names.Contains(name))
            {
                names.Add(name);
            }
        }

        /// <summary>Runs <paramref name="add"/> (an idempotent AddOrGet) on the prefabs named and on their live objects.</summary>
        public static void Attach(IList<Tag> prefabIds, Action<GameObject> add)
        {
            for (int i = 0; i < prefabIds.Count; i++)
            {
                GameObject prefab = Assets.TryGetPrefab(prefabIds[i]);
                if (prefab != null)
                {
                    add(prefab);
                }
            }
            if (Game.Instance == null)
            {
                return;
            }
            // Copied first: adding a component can spawn objects, which registers them in the tracker.
            scratch.Clear();
            foreach (KPrefabID id in KPrefabIDTracker.Get().prefabIdMap.Values)
            {
                if (id != null && prefabIds.Contains(id.PrefabTag))
                {
                    scratch.Add(id);
                }
            }
            try
            {
                foreach (KPrefabID id in scratch)
                {
                    if (id != null)
                    {
                        add(id.gameObject);
                    }
                }
            }
            finally
            {
                scratch.Clear();
            }
        }
    }
}
