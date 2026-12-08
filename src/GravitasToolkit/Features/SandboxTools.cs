using System;
using System.Collections.Generic;
using HarmonyLib;
using PeterHan.PLib.Options;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Two additions to the sandbox tools.
    ///
    /// 1. A "what to destroy" choice for the Destroy tool. The base tool wipes a cell completely
    ///    (GameUtil.DestroyCell: buildings, pipes and wires, plants, items, critters, the element and
    ///    the natural backwall). With the choice set to one kind, only that kind is removed. The
    ///    choice is a row in the sandbox settings panel, built with the game's own selector row
    ///    (SandboxToolParameterMenu.SpawnSelector), shown only while the Destroy tool is active.
    ///
    /// 2. More things in the Spawner's list: artifacts, geysers and vents, and loose items that fit
    ///    none of the game's categories. The game builds the list from every prefab that matches one
    ///    of its category filters; the feature adds three categories and the prefabs they bring in.
    /// </summary>
    [FeatureInfo(FeatureCategory.Sandbox, "sprite:brush|sprite:icon_action_deconstruct", IdeaBy = "Peter Han", IdeaMod = "Sandbox Tools")]
    internal sealed class SandboxTools : Feature
    {
        /// <summary>Where the Destroy filter was kept before it moved to Options; read once, then deleted.</summary>
        private const string OldFilterPrefsKey = "GravitasToolkit.SandboxDestroyFilter";

        // Player-visible text (STRINGS.GRAVITASTOOLKIT.SANDBOX_TOOLS).
        private static LocString RowLabel = "Destroy";
        private static LocString FilterEverything = "Everything";
        private static LocString FilterElements = "Elements";
        private static LocString FilterItems = "Items";
        private static LocString FilterCritters = "Critters";
        private static LocString FilterBuildings = "Buildings";
        private static LocString FilterPlants = "Plants";
        private static LocString FilterPipesAndWires = "Pipes and wires";
        private static LocString FilterNaturalBackwall = "Natural backwall";

        /// <summary>Names by DestroyFilter, read each time.</summary>
        private static string[] FilterNames => new string[]
        {
            FilterEverything, FilterElements, FilterItems, FilterCritters, FilterBuildings, FilterPlants, FilterPipesAndWires, FilterNaturalBackwall,
        };

        private const int FilterCount = 8;
        private static LocString ArtifactsName = "Artifacts";
        private static LocString GeysersName = "Geysers and vents";
        private static LocString OtherItemsName = "Other items";

        private enum DestroyFilter
        {
            Everything,
            Elements,
            Items,
            Critters,
            Buildings,
            Plants,
            PipesAndWires,
            NaturalBackwall,
        }

        private static readonly ObjectLayer[] BuildingLayers =
        {
            ObjectLayer.Building,
            ObjectLayer.FoundationTile,
            ObjectLayer.Backwall,
        };

        private static readonly ObjectLayer[] PlantLayers = { ObjectLayer.Plants };

        private static readonly ObjectLayer[] UtilityLayers =
        {
            ObjectLayer.GasConduit,
            ObjectLayer.GasConduitConnection,
            ObjectLayer.LiquidConduit,
            ObjectLayer.LiquidConduitConnection,
            ObjectLayer.SolidConduit,
            ObjectLayer.SolidConduitConnection,
            ObjectLayer.Wire,
            ObjectLayer.WireConnectors,
            ObjectLayer.WireTile,
            ObjectLayer.LogicWire,
            ObjectLayer.LogicGate,
        };

        private static SandboxTools instance;

        private DestroyFilter filter;
        private SandboxToolParameterMenu.SelectorValue filterRow;

        // Objects already destroyed in the current frame: destruction is deferred to the end of the
        // frame, so a building spanning several painted cells would otherwise be destroyed once per cell.
        private readonly HashSet<int> destroyedThisFrame = new HashSet<int>();
        private int destroyedFrame = -1;

        public SandboxTools()
        {
            instance = this;
        }

        public override string Id => "SandboxTools";

        public override string[] ConflictingMods => new[] { "PeterHan.SandboxTools" };

        public override bool IsWanted(Options options) => options.SandboxTools;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(SandboxToolParameterMenu), nameof(SandboxToolParameterMenu.OnSpawn)),
                nameof(Menu_OnSpawn_Postfix), "SandboxToolParameterMenu.OnSpawn");
            Postfix(AccessTools.Method(typeof(SandboxToolParameterMenu), nameof(SandboxToolParameterMenu.DisableParameters)),
                nameof(DisableParameters_Postfix), "SandboxToolParameterMenu.DisableParameters");
            Postfix(AccessTools.Method(typeof(SandboxDestroyerTool), nameof(SandboxDestroyerTool.OnActivateTool)),
                nameof(Destroyer_OnActivateTool_Postfix), "SandboxDestroyerTool.OnActivateTool");
            Prefix(AccessTools.Method(typeof(SandboxDestroyerTool), nameof(SandboxDestroyerTool.OnPaintCell)),
                nameof(Destroyer_OnPaintCell_Prefix), "SandboxDestroyerTool.OnPaintCell");
            Postfix(AccessTools.Method(typeof(SandboxToolParameterMenu), nameof(SandboxToolParameterMenu.ConfigureEntitySelector)),
                nameof(ConfigureEntitySelector_Postfix), "SandboxToolParameterMenu.ConfigureEntitySelector");
        }

        // ---- Destroy filter: the settings row ---------------------------------------------------

        private static void Menu_OnSpawn_Postfix(SandboxToolParameterMenu __instance)
        {
            try
            {
                // The panel is rebuilt with every colony; so is the row.
                instance.filterRow = null;
                if (!instance.Active)
                {
                    return;
                }
                MoveOldFilterPref();
                int saved = Options.Instance.SandboxToolsDestroyFilter;
                instance.filter = saved >= 0 && saved < FilterCount ? (DestroyFilter)saved : DestroyFilter.Everything;

                object[] options = new object[FilterCount];
                for (int i = 0; i < options.Length; i++)
                {
                    options[i] = (DestroyFilter)i;
                }
                var row = new SandboxToolParameterMenu.SelectorValue(
                    options,
                    option => instance.SetFilter((DestroyFilter)option),
                    option => FilterNames[(int)(DestroyFilter)option],
                    null,
                    option => null,
                    RowLabel);
                __instance.SpawnSelector(row);
                instance.filterRow = row;
                instance.RefreshRowButton();
                row.row.SetActive(false);
            }
            catch (Exception e)
            {
                instance.filterRow = null;
                Log.WarnOnce("SandboxTools.Menu", e);
            }
        }

        private static void MoveOldFilterPref()
        {
            if (!KPlayerPrefs.HasKey(OldFilterPrefsKey))
            {
                return;
            }
            Options.Instance.SandboxToolsDestroyFilter = KPlayerPrefs.GetInt(OldFilterPrefsKey, 0);
            KPlayerPrefs.DeleteKey(OldFilterPrefsKey);
            KPlayerPrefs.Save();
            POptions.WriteSettings(Options.Instance);
        }

        private void SetFilter(DestroyFilter value)
        {
            filter = value;
            Options.Instance.SandboxToolsDestroyFilter = (int)value;
            POptions.WriteSettings(Options.Instance);
            RefreshRowButton();
        }

        private void RefreshRowButton()
        {
            if (filterRow != null && filterRow.button != null)
            {
                LocText label = filterRow.button.GetComponentInChildren<LocText>();
                if (label != null)
                {
                    label.text = FilterNames[(int)filter];
                }
            }
        }

        private static void DisableParameters_Postfix()
        {
            try
            {
                SandboxToolParameterMenu.SelectorValue row = instance.filterRow;
                if (row != null && row.row != null)
                {
                    row.row.SetActive(false);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SandboxTools.DisableParameters", e);
            }
        }

        private static void Destroyer_OnActivateTool_Postfix()
        {
            try
            {
                SandboxToolParameterMenu.SelectorValue row = instance.filterRow;
                if (row != null && row.row != null)
                {
                    row.row.SetActive(instance.Active);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SandboxTools.Destroyer.OnActivateTool", e);
            }
        }

        // ---- Destroy filter: the destruction ----------------------------------------------------

        private static bool Destroyer_OnPaintCell_Prefix(SandboxDestroyerTool __instance, int cell)
        {
            try
            {
                if (!instance.Active || instance.filterRow == null || instance.filter == DestroyFilter.Everything)
                {
                    return true;
                }
                // The base tool's bookkeeping, which the original would have done.
                if (!__instance.visitedCells.Contains(cell))
                {
                    __instance.visitedCells.Add(cell);
                }
                instance.DestroyOnly(cell, instance.filter);
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("SandboxTools.Destroyer.OnPaintCell", e);
                return true;
            }
        }

        private void DestroyOnly(int cell, DestroyFilter what)
        {
            if (Time.frameCount != destroyedFrame)
            {
                destroyedFrame = Time.frameCount;
                destroyedThisFrame.Clear();
            }
            switch (what)
            {
                case DestroyFilter.Elements:
                    FallingWater.instance.ClearParticles(cell);
                    World.Instance.GetComponent<UnstableGroundManager>().ClearCell(cell);
                    SimHashes replacement = Grid.Element[cell].id == SimHashes.Void ? SimHashes.Void : SimHashes.Vacuum;
                    SimMessages.ReplaceElement(cell, replacement, CellEventLogger.Instance.SandBoxTool, 0f, 0f);
                    break;
                case DestroyFilter.Items:
                    DestroyPickupables(cell, critters: false);
                    break;
                case DestroyFilter.Critters:
                    DestroyPickupables(cell, critters: true);
                    break;
                case DestroyFilter.Buildings:
                    DestroyLayers(cell, BuildingLayers);
                    break;
                case DestroyFilter.Plants:
                    DestroyLayers(cell, PlantLayers);
                    break;
                case DestroyFilter.PipesAndWires:
                    DestroyLayers(cell, UtilityLayers);
                    break;
                case DestroyFilter.NaturalBackwall:
                    if (BackwallManager.HasBackwall(cell))
                    {
                        SimMessages.Dig(cell, -1, skipEvent: true, backwall: true);
                    }
                    break;
            }
        }

        private void DestroyLayers(int cell, ObjectLayer[] layers)
        {
            foreach (ObjectLayer layer in layers)
            {
                Destroy(Grid.Objects[cell, (int)layer]);
            }
        }

        private void DestroyPickupables(int cell, bool critters)
        {
            Grid.CellToXY(cell, out int x, out int y);
            ListPool<ScenePartitionerEntry, SandboxTools>.PooledList entries = ListPool<ScenePartitionerEntry, SandboxTools>.Allocate();
            GameScenePartitioner.Instance.GatherEntries(x, y, 1, 1, GameScenePartitioner.Instance.pickupablesLayer, entries);
            foreach (ScenePartitionerEntry entry in entries)
            {
                Pickupable pickupable = entry.obj as Pickupable;
                if (pickupable == null)
                {
                    continue;
                }
                KPrefabID prefab = pickupable.GetComponent<KPrefabID>();
                // Duplicants are never touched by either choice.
                if (prefab == null || prefab.HasTag(GameTags.BaseMinion) || prefab.HasTag(GameTags.Creature) != critters)
                {
                    continue;
                }
                Destroy(pickupable.gameObject);
            }
            entries.Recycle();
        }

        private void Destroy(GameObject target)
        {
            if (target != null && destroyedThisFrame.Add(target.GetInstanceID()))
            {
                Util.KDestroyGameObject(target);
            }
        }

        // ---- Spawner: more categories -----------------------------------------------------------

        private static void ConfigureEntitySelector_Postfix(SandboxToolParameterMenu __instance)
        {
            try
            {
                if (instance.Active)
                {
                    instance.ExtendSpawner(__instance);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SandboxTools.ConfigureEntitySelector", e);
            }
        }

        private void ExtendSpawner(SandboxToolParameterMenu menu)
        {
            SandboxToolParameterMenu.SelectorValue original = menu.entitySelector;
            if (original == null || original.options == null || original.filters == null)
            {
                return;
            }
            HashSet<object> listed = new HashSet<object>(original.options);
            HashSet<object> otherItems = new HashSet<object>();
            List<object> options = new List<object>(original.options);
            foreach (KPrefabID prefab in Assets.Prefabs)
            {
                if (prefab == null || listed.Contains(prefab) || prefab.HasTag(GameTags.HideFromSpawnTool)
                    || !Game.IsCorrectDlcActiveForCurrentSave(prefab))
                {
                    continue;
                }
                if (IsArtifact(prefab) || IsGeyser(prefab))
                {
                    options.Add(prefab);
                }
                else if (prefab.GetComponent<Pickupable>() != null && prefab.GetComponent<Navigator>() == null
                    && !prefab.HasTag(GameTags.DeprecatedContent))
                {
                    options.Add(prefab);
                    otherItems.Add(prefab);
                }
            }

            var filters = new List<SandboxToolParameterMenu.SelectorValue.SearchFilter>(original.filters)
            {
                new SandboxToolParameterMenu.SelectorValue.SearchFilter(ArtifactsName, entity => IsArtifact(entity as KPrefabID)),
                new SandboxToolParameterMenu.SelectorValue.SearchFilter(GeysersName, entity => IsGeyser(entity as KPrefabID)),
                new SandboxToolParameterMenu.SelectorValue.SearchFilter(OtherItemsName, otherItems.Contains),
            };
            menu.entitySelector = new SandboxToolParameterMenu.SelectorValue(options.ToArray(), original.onValueChanged,
                original.getOptionName, original.filterOptionFunction, original.getOptionSprite, original.labelText, filters.ToArray());
        }

        private static bool IsArtifact(KPrefabID prefab)
        {
            return prefab != null && prefab.HasTag(GameTags.Artifact);
        }

        private static bool IsGeyser(KPrefabID prefab)
        {
            return prefab != null && prefab.HasTag(GameTags.GeyserFeature);
        }
    }
}
