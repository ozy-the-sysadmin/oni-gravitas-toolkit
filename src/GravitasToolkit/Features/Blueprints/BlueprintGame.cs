using System;
using System.Collections.Generic;
using System.Reflection;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.Blueprints
{
    /// <summary>What kind of port a building has at a cell (for mirroring and power analysis).</summary>
    public enum PortKind : byte
    {
        ConduitIn,
        ConduitOut,
        PowerIn,
        PowerOut,
        LogicIn,
        LogicOut,
        ParticleIn,
        ParticleOut,
    }

    /// <summary>One port of a def, at its offset from the origin cell for the Neutral orientation.</summary>
    public struct DefPort
    {
        public PortKind Kind;

        /// <summary>For conduit ports; None otherwise.</summary>
        public ConduitType Conduit;

        public CellOffset Offset;
    }

    /// <summary>
    /// Everything that resolves a blueprint's stored strings against the running game: defs, materials,
    /// facades, DLC, research, ports and footprints, plus the capture metadata (creator, asteroid, version).
    /// Main thread only. Lookups are cached per session; the caches never hold colony objects.
    /// </summary>
    public static class BlueprintGame
    {
        private static Dictionary<string, BuildingDef> defsById;
        private static int defsCount = -1;
        private static HashSet<string> modDefIds;
        private static readonly Dictionary<BuildingDef, DefPort[]> portsByDef = new Dictionary<BuildingDef, DefPort[]>();
        private static readonly Dictionary<Tag, List<Tag>> materialsByCategory = new Dictionary<Tag, List<Tag>>();
        private static string gameVersion;

        /// <summary>Forgets cached lookups (scene change: DLC content and discovered state differ per colony).</summary>
        internal static void ForgetColony()
        {
            materialsByCategory.Clear();
        }

        // ---- Defs ------------------------------------------------------------------------------------

        /// <summary>The def for a prefab id, or null when this game has no such building (missing DLC or mod).</summary>
        public static BuildingDef Def(string prefabId)
        {
            if (string.IsNullOrEmpty(prefabId) || Assets.BuildingDefs == null)
            {
                return null;
            }
            if (defsById == null || defsCount != Assets.BuildingDefs.Count)
            {
                defsById = new Dictionary<string, BuildingDef>(Assets.BuildingDefs.Count);
                foreach (BuildingDef def in Assets.BuildingDefs)
                {
                    if (def != null && def.PrefabID != null)
                    {
                        defsById[def.PrefabID] = def;
                    }
                }
                defsCount = Assets.BuildingDefs.Count;
            }
            defsById.TryGetValue(prefabId, out BuildingDef found);
            return found;
        }

        /// <summary>True for buildings registered by a mod (their config type is not in the game's assembly).</summary>
        public static bool IsModContent(BuildingDef def)
        {
            if (def == null)
            {
                return false;
            }
            if (modDefIds == null)
            {
                modDefIds = new HashSet<string>();
                BuildingConfigManager manager = BuildingConfigManager.Instance;
                if (manager != null && manager.configTable != null)
                {
                    Assembly game = typeof(Game).Assembly;
                    foreach (KeyValuePair<IBuildingConfig, BuildingDef> pair in manager.configTable)
                    {
                        if (pair.Key != null && pair.Value != null && pair.Key.GetType().Assembly != game)
                        {
                            modDefIds.Add(pair.Value.PrefabID);
                        }
                    }
                }
            }
            return modDefIds.Contains(def.PrefabID);
        }

        /// <summary>Parts of such defs store their name, footprint and layer, so a reader without them can show a placeholder.</summary>
        public static bool NeedsStoredIdentity(BuildingDef def)
        {
            string[] dlc = def.GetRequiredDlcIds();
            return (dlc != null && dlc.Length > 0) || IsModContent(def);
        }

        /// <summary>Buildings a blueprint may hold: buildable from the menu, not unique, not a rocket part.</summary>
        public static bool IsCapturable(BuildingDef def)
        {
            return def != null && def.ShowInBuildMenu && !def.Deprecated && !def.DebugOnly && !def.OnePerWorld
                && BlueprintLayers.Of(def).HasValue && def.BuildingComplete != null;
        }

        // ---- Footprints ------------------------------------------------------------------------------

        /// <summary>Neutral-orientation offsets of a w×h footprint, as BuildingDef.GenerateOffsets makes them
        /// (x from w/2 - w + 1, y from 0).</summary>
        public static CellOffset[] OffsetsFor(int width, int height)
        {
            CellOffset[] offsets = new CellOffset[width * height];
            int x0 = width / 2 - width + 1;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    offsets[y * width + x] = new CellOffset(x0 + x, y);
                }
            }
            return offsets;
        }

        /// <summary>Appends the part's cells (blueprint-local) to <paramref name="cells"/>: from the def when known,
        /// else from the stored footprint, else the origin cell only.</summary>
        public static void Footprint(BlueprintPart part, BuildingDef def, List<Vector2I> cells)
        {
            CellOffset[] offsets = def != null ? def.PlacementOffsets : null;
            if (offsets == null)
            {
                if (part.Width > 0 && part.Height > 0)
                {
                    offsets = OffsetsFor(part.Width, part.Height);
                }
                else
                {
                    cells.Add(new Vector2I(part.X, part.Y));
                    return;
                }
            }
            for (int i = 0; i < offsets.Length; i++)
            {
                CellOffset r = Rotatable.GetRotatedCellOffset(offsets[i], part.Orientation);
                cells.Add(new Vector2I(part.X + r.x, part.Y + r.y));
            }
        }

        // ---- Ports -----------------------------------------------------------------------------------

        /// <summary>The def's utility, power, automation and particle ports (Neutral offsets), from the def and its
        /// BuildingComplete prefab (secondary conduit ports, LogicPorts). Cached per def.</summary>
        public static DefPort[] PortsOf(BuildingDef def)
        {
            if (def == null)
            {
                return Array.Empty<DefPort>();
            }
            if (portsByDef.TryGetValue(def, out DefPort[] cached))
            {
                return cached;
            }
            List<DefPort> ports = new List<DefPort>();
            if (def.InputConduitType != ConduitType.None)
            {
                Add(ports, PortKind.ConduitIn, def.InputConduitType, def.UtilityInputOffset);
            }
            if (def.OutputConduitType != ConduitType.None)
            {
                Add(ports, PortKind.ConduitOut, def.OutputConduitType, def.UtilityOutputOffset);
            }
            if (def.RequiresPowerInput)
            {
                Add(ports, PortKind.PowerIn, ConduitType.None, def.PowerInputOffset);
            }
            if (def.RequiresPowerOutput)
            {
                Add(ports, PortKind.PowerOut, ConduitType.None, def.PowerOutputOffset);
            }
            if (def.UseHighEnergyParticleInputPort)
            {
                Add(ports, PortKind.ParticleIn, ConduitType.None, def.HighEnergyParticleInputOffset);
            }
            if (def.UseHighEnergyParticleOutputPort)
            {
                Add(ports, PortKind.ParticleOut, ConduitType.None, def.HighEnergyParticleOutputOffset);
            }
            AddLogic(ports, def.LogicInputPorts, PortKind.LogicIn);
            AddLogic(ports, def.LogicOutputPorts, PortKind.LogicOut);
            GameObject prefab = def.BuildingComplete;
            if (prefab != null)
            {
                LogicPorts logic = prefab.GetComponent<LogicPorts>();
                if (logic != null)
                {
                    AddLogic(ports, logic.inputPortInfo, PortKind.LogicIn);
                    AddLogic(ports, logic.outputPortInfo, PortKind.LogicOut);
                }
                foreach (ISecondaryInput input in prefab.GetComponents<ISecondaryInput>())
                {
                    AddSecondary(ports, input.HasSecondaryConduitType, input.GetSecondaryConduitOffset, PortKind.ConduitIn);
                }
                foreach (ISecondaryOutput output in prefab.GetComponents<ISecondaryOutput>())
                {
                    AddSecondary(ports, output.HasSecondaryConduitType, output.GetSecondaryConduitOffset, PortKind.ConduitOut);
                }
            }
            DefPort[] result = ports.ToArray();
            portsByDef[def] = result;
            return result;
        }

        private static void Add(List<DefPort> ports, PortKind kind, ConduitType conduit, CellOffset offset)
        {
            foreach (DefPort existing in ports)
            {
                if (existing.Kind == kind && existing.Conduit == conduit && existing.Offset == offset)
                {
                    return;
                }
            }
            ports.Add(new DefPort { Kind = kind, Conduit = conduit, Offset = offset });
        }

        private static void AddLogic(List<DefPort> ports, IList<LogicPorts.Port> list, PortKind kind)
        {
            if (list == null)
            {
                return;
            }
            for (int i = 0; i < list.Count; i++)
            {
                Add(ports, kind, ConduitType.None, list[i].cellOffset);
            }
        }

        private static void AddSecondary(List<DefPort> ports, Func<ConduitType, bool> has, Func<ConduitType, CellOffset> offset, PortKind kind)
        {
            for (ConduitType type = ConduitType.Gas; type <= ConduitType.Solid; type++)
            {
                if (has(type))
                {
                    Add(ports, kind, type, offset(type));
                }
            }
        }

        // ---- Materials -------------------------------------------------------------------------------

        /// <summary>Resolves a stored material name to an element or a material prefab (wood, fibre...).
        /// False when this game has neither.</summary>
        public static bool TryMaterial(string name, out Tag tag, out Element element)
        {
            element = null;
            tag = Tag.Invalid;
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }
            Tag t = new Tag(name);
            element = ElementLoader.GetElement(t);
            if (element != null)
            {
                tag = element.tag;
                return true;
            }
            if (Assets.TryGetPrefab(t) != null)
            {
                tag = t;
                return true;
            }
            return false;
        }

        public static bool IsDiscovered(Tag tag)
        {
            return DiscoveredResources.Instance != null && DiscoveredResources.Instance.IsDiscovered(tag);
        }

        /// <summary>How much the active world (and the worlds it shares with) has, as the build menu counts it.</summary>
        public static float Stock(Tag tag)
        {
            WorldContainer world = ClusterManager.Instance != null ? ClusterManager.Instance.activeWorld : null;
            return world != null && world.worldInventory != null ? world.worldInventory.GetAmount(tag, true) : 0f;
        }

        /// <summary>The material's name in the player's language, or null when it is unknown here or not yet
        /// discovered (undiscovered materials are never named).</summary>
        public static string MaterialDisplayName(string name)
        {
            if (!TryMaterial(name, out Tag tag, out Element element) || !IsDiscovered(tag))
            {
                return null;
            }
            return element != null ? element.name : tag.ProperNameStripLink();
        }

        /// <summary>Elements and material prefabs that satisfy a recipe ingredient's category ("Metal", or
        /// "A&amp;B" meaning any of A or B), as MaterialSelectionPanel.Filter finds them. Cached per colony.</summary>
        public static List<Tag> MaterialsFor(string category)
        {
            Tag key = new Tag(category);
            if (materialsByCategory.TryGetValue(key, out List<Tag> cached))
            {
                return cached;
            }
            List<Tag> result = new List<Tag>();
            foreach (string part in category.Split('&'))
            {
                Tag tag = new Tag(part);
                if (ElementLoader.elements != null)
                {
                    foreach (Element element in ElementLoader.elements)
                    {
                        if ((element.tag == tag || element.HasTag(tag)) && !result.Contains(element.tag))
                        {
                            result.Add(element.tag);
                        }
                    }
                }
                if (GameTags.MaterialBuildingElements.Contains(tag))
                {
                    foreach (GameObject prefab in Assets.GetPrefabsWithTag(tag))
                    {
                        KPrefabID id = prefab.GetComponent<KPrefabID>();
                        if (id != null && !result.Contains(id.PrefabTag))
                        {
                            result.Add(id.PrefabTag);
                        }
                    }
                }
            }
            materialsByCategory[key] = result;
            return result;
        }

        // ---- Facades ---------------------------------------------------------------------------------

        /// <summary>The facade resource when it exists in this game and the player owns it; null otherwise
        /// (the part then gets the default look).</summary>
        public static Database.BuildingFacadeResource OwnedFacade(string facadeId, BuildingDef def)
        {
            if (string.IsNullOrEmpty(facadeId) || facadeId == "DEFAULT_FACADE")
            {
                return null;
            }
            Database.BuildingFacadeResource facade = Db.GetBuildingFacades().TryGet(facadeId);
            if (facade == null || (def != null && facade.PrefabID != def.PrefabID))
            {
                return null;
            }
            return facade.IsUnlocked() ? facade : null;
        }

        // ---- Availability ----------------------------------------------------------------------------

        /// <summary>True when research does not limit building (sandbox or debug instant build), as in PlanScreen.</summary>
        public static bool ResearchIgnored => Game.Instance != null && (Game.Instance.SandboxModeActive || DebugHandler.InstantBuildMode);

        /// <summary>The game's own instant-build switch, as BuildTool.TryBuild reads it.</summary>
        public static bool InstantBuild => DebugHandler.InstantBuildMode
            || (Game.Instance != null && Game.Instance.SandboxModeActive && SandboxToolParameterMenu.instance != null
                && SandboxToolParameterMenu.instance.settings.InstantBuild);

        // ---- Capture metadata ------------------------------------------------------------------------

        /// <summary>"U60-763796": the running build, read at run time (KleiVersion.ChangeList is a const and
        /// would otherwise be the reference build's number compiled into this mod).</summary>
        public static string GameVersion()
        {
            if (gameVersion == null)
            {
                string prefix = "U";
                string change = "?";
                try
                {
                    prefix = LaunchInitializer.BuildPrefix();
                    FieldInfo field = typeof(KleiVersion).GetField("ChangeList", BindingFlags.Public | BindingFlags.Static);
                    if (field != null)
                    {
                        change = Convert.ToString(field.GetValue(null), System.Globalization.CultureInfo.InvariantCulture);
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("Blueprints.GameVersion", e);
                }
                gameVersion = prefix + "-" + change;
            }
            return gameVersion;
        }

        public static string ModVersion()
        {
            return "Gravitas Toolkit " + typeof(BlueprintGame).Assembly.GetName().Version;
        }

        /// <summary>The cycle as the game shows it (GameClock.GetCycle() + 1); -1 outside a colony.</summary>
        public static int CurrentCycle()
        {
            return GameClock.Instance != null ? GameClock.Instance.GetCycle() + 1 : -1;
        }

        /// <summary>The name to put in "Created by": the option's name, else the platform's user name; empty when
        /// the player turned names off or no platform user exists. Never the operating system's user name.</summary>
        public static string DefaultCreator()
        {
            Options options = Options.Instance;
            if (options != null && !options.BlueprintsSignName)
            {
                return string.Empty;
            }
            string chosen = options?.BlueprintsCreatorName;
            if (!string.IsNullOrWhiteSpace(chosen))
            {
                return Clip(chosen.Trim(), BlueprintFormat.MaxString);
            }
            try
            {
                if (DistributionPlatform.Initialized && DistributionPlatform.Inst.LocalUser != null)
                {
                    return Clip(DistributionPlatform.Inst.LocalUser.Name ?? string.Empty, BlueprintFormat.MaxString);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.DefaultCreator", e);
            }
            return string.Empty;
        }

        /// <summary>The colony's start asteroid: display text and its settings key (ClusterManager.GetStartWorld,
        /// WorldContainer.worldType, named through Strings.Get as the starmap does).</summary>
        public static void StartAsteroid(out string name, out string id)
        {
            name = string.Empty;
            id = string.Empty;
            try
            {
                WorldContainer start = ClusterManager.Instance != null ? ClusterManager.Instance.GetStartWorld() : null;
                if (start != null && !string.IsNullOrEmpty(start.worldType))
                {
                    id = start.worldType;
                    name = Strings.Get(start.worldType);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.StartAsteroid", e);
            }
        }

        /// <summary>The asteroid name for a stored id in the player's language, or null when this game does not know it.</summary>
        public static string AsteroidName(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }
            StringEntry entry;
            return Strings.TryGet(new StringKey(id), out entry) ? entry.String : null;
        }

        internal static string Clip(string s, int max)
        {
            return s.Length <= max ? s : s.Substring(0, max);
        }
    }
}
