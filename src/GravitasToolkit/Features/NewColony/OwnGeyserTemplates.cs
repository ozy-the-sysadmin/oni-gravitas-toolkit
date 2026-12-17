using System;
using System.Collections.Generic;
using HarmonyLib;
using TemplateClasses;

namespace GravitasToolkit.Features.NewColony
{
    /// <summary>
    /// A map piece for geyser types the game ships without one of their own (the Aquatic Planet Pack's Polluted Brine
    /// Vent only comes inside its abyss set-pieces), so New colony can add them like any other: the game's generic geyser
    /// piece (geysers/generic, a small rock shell) with that type's geyser in place of the random one. The game loads
    /// pieces from files only, so TemplateCache answers for these names from here.
    /// </summary>
    internal static class OwnGeyserTemplates
    {
        private const string Own = "GravitasToolkit_";
        private const string Prefix = "geysers/" + Own;
        private const string Generic = "geysers/generic";
        private const string GenericGeyser = "GeyserGeneric";

        private static readonly Dictionary<string, TemplateContainer> built = new Dictionary<string, TemplateContainer>();
        private static Func<bool> active = () => false;

        internal static void Install(Core.Feature host, Func<bool> isActive)
        {
            active = isActive;
            host.PatchShared(typeof(OwnGeyserTemplates), AccessTools.Method(typeof(TemplateCache), nameof(TemplateCache.TemplateExists)),
                "TemplateCache.TemplateExists", prefix: nameof(TemplateExists_Prefix));
            host.PatchShared(typeof(OwnGeyserTemplates), AccessTools.Method(typeof(TemplateCache), nameof(TemplateCache.GetTemplate)),
                "TemplateCache.GetTemplate", prefix: nameof(GetTemplate_Prefix));
        }

        /// <summary>The name of this mod's piece for a geyser type.</summary>
        internal static string NameFor(string typeId) => Prefix + typeId;

        /// <summary>"GravitasToolkit_murky_brine" -> "murky_brine"; any other file name in the geysers folder as it is.</summary>
        internal static string TypeIn(string fileName) =>
            fileName.StartsWith(Own, StringComparison.Ordinal) ? fileName.Substring(Own.Length) : fileName;

        private static string TypeOf(string path) =>
            path != null && path.StartsWith(Prefix, StringComparison.Ordinal) ? path.Substring(Prefix.Length) : null;

        private static bool TemplateExists_Prefix(string templatePath, ref bool __result)
        {
            try
            {
                if (active() && TypeOf(templatePath) != null)
                {
                    __result = true;
                    return false;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("OwnGeyserTemplates.Exists", e);
            }
            return true;
        }

        private static bool GetTemplate_Prefix(string templatePath, ref TemplateContainer __result)
        {
            try
            {
                string type = active() ? TypeOf(templatePath) : null;
                if (type == null)
                {
                    return true;
                }
                lock (built)
                {
                    if (!built.TryGetValue(type, out TemplateContainer template))
                    {
                        template = Build(templatePath, type);
                        built[type] = template;
                    }
                    __result = template;
                }
                return __result == null;
            }
            catch (Exception e)
            {
                Log.WarnOnce("OwnGeyserTemplates.Get", e);
                return true;
            }
        }

        private static TemplateContainer Build(string name, string type)
        {
            TemplateContainer generic = TemplateCache.GetTemplate(Generic);
            if (generic == null)
            {
                return null;
            }
            // Built by hand: the game's cloner cannot copy a template (Vector2f is not serializable). The parts that are
            // not changed are shared with the generic piece, which nothing writes to; only the geyser is a new object.
            TemplateContainer copy = new TemplateContainer
            {
                name = name,
                priority = generic.priority,
                info = generic.info,
                cells = generic.cells,
                buildings = generic.buildings,
                pickupables = generic.pickupables,
                elementalOres = generic.elementalOres,
                backwallEntities = generic.backwallEntities,
                otherEntities = new List<Prefab>(),
            };
            foreach (Prefab entity in generic.otherEntities ?? new List<Prefab>())
            {
                if (entity.id == GenericGeyser)
                {
                    Prefab geyser = entity.Clone(Vector2I.zero);
                    geyser.id = GenericGeyser + "_" + type;
                    copy.otherEntities.Add(geyser);
                }
                else
                {
                    copy.otherEntities.Add(entity);
                }
            }
            return copy;
        }
    }
}
