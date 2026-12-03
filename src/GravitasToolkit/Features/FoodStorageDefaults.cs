using System;
using System.Collections.Generic;
using HarmonyLib;
using KSerialization;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// A newly built Ration Box accepts only the discovered foods that never spoil, and a newly built Refrigerator or
    /// Mini Fridge only those that do, so Duplicants stop filling an unrefrigerated box with perishables. In the base
    /// game a new food storage accepts nothing until the player ticks its filter.
    ///
    /// "Spoils" means the item's prefab has a <see cref="Rottable.Def"/>: the game adds one to every food whose
    /// FoodInfo.CanRot is true (EntityTemplates.ExtendEntityToFood). Everything else the filter offers (foods with
    /// CanRot false, and medicine) goes to the Ration Box.
    ///
    /// Hooks. BuildingDef.Build makes every new building: a finished construction site, instant and sandbox builds;
    /// loading a save never calls it. Its postfix fills the new storage's TreeFilterable before the building spawns,
    /// exactly as a loaded save would have it, so TreeFilterable.OnSpawn applies the filter. Copy Settings and a
    /// blueprint's settings arrive after the spawn through TreeFilterable.UpdateFilters and replace the default.
    ///
    /// Discovery. TreeFilterable.OnDiscover adds a new item only when its whole category is already accepted, which a
    /// split filter never is. A storage built with the default carries a <see cref="FoodStorageDefaultFilter"/>
    /// marker; while its filter still equals the split as it was before the discovery, the prefix puts the new food
    /// on its side and skips the game's handler. Any other storage, or one whose filter was edited, keeps the game's
    /// handling; so is a storage that missed a food discovered while the option was off. The set alone cannot tell a default storage from an existing one whose player ticked everything while
    /// only one side was discovered, hence the marker; a save without the mod drops it and keeps the filter.
    /// </summary>
    [FeatureInfo(FeatureCategory.Storage, "building:Refrigerator|building:RationBox", Tags = FeatureTags.SavedWithColony,
        Summary = "A new Ration Box takes only food that never spoils, a new Refrigerator only food that does.")]
    internal sealed class FoodStorageDefaults : Feature
    {
        private enum Side
        {
            None,
            Lasting,
            Perishable,
        }

        private static FoodStorageDefaults instance;

        /// <summary>Whether an item spoils, by prefab tag; filled as items are classified (bounded by the prefab count).</summary>
        private static readonly Dictionary<Tag, bool> spoils = new Dictionary<Tag, bool>();

        private static readonly HashSet<Tag> scratch = new HashSet<Tag>();

        public FoodStorageDefaults()
        {
            instance = this;
        }

        public override string Id => "FoodStorageDefaults";

        public override bool IsWanted(Options options) => options.FoodStorageDefaults;

        internal static bool IsActive => instance != null && instance.Active;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(BuildingConfigManager), nameof(BuildingConfigManager.RegisterBuilding)),
                nameof(RegisterBuilding_Postfix), "BuildingConfigManager.RegisterBuilding");
            Postfix(AccessTools.Method(typeof(BuildingDef), nameof(BuildingDef.Build),
                    new[] { typeof(int), typeof(Orientation), typeof(Storage), typeof(IList<Tag>), typeof(float), typeof(bool), typeof(float) }),
                nameof(Build_Postfix), "BuildingDef.Build");
            Prefix(AccessTools.Method(typeof(TreeFilterable), nameof(TreeFilterable.OnDiscover)),
                nameof(OnDiscover_Prefix), "TreeFilterable.OnDiscover");
        }

        private static Side SideOf(GameObject go)
        {
            if (go.GetComponent<Refrigerator>() != null)
            {
                return Side.Perishable;
            }
            return go.GetComponent<RationBox>() != null ? Side.Lasting : Side.None;
        }

        /// <summary>The side an item belongs to; None when it has no prefab.</summary>
        private static Side SideOfItem(Tag item)
        {
            if (!spoils.TryGetValue(item, out bool rots))
            {
                GameObject prefab = Assets.TryGetPrefab(item);
                if (prefab == null)
                {
                    return Side.None;
                }
                rots = prefab.GetDef<Rottable.Def>() != null;
                spoils[item] = rots;
            }
            return rots ? Side.Perishable : Side.Lasting;
        }

        /// <summary>Fills <paramref name="into"/> with the discovered items the storage offers on <paramref name="side"/>.</summary>
        private static void CollectSplit(Storage storage, Side side, HashSet<Tag> into)
        {
            into.Clear();
            DiscoveredResources discovered = DiscoveredResources.Instance;
            foreach (Tag category in storage.storageFilters)
            {
                if (!discovered.TryGetDiscoveredResourcesFromTag(category, out HashSet<Tag> items))
                {
                    continue;
                }
                foreach (Tag item in items)
                {
                    if (SideOfItem(item) == side)
                    {
                        into.Add(item);
                    }
                }
            }
        }

        // The marker is never on the prefabs: declared optional, the game re-adds it while loading only to the storages
        // saved with it, whether this option is on or off.
        private static void RegisterBuilding_Postfix(BuildingConfigManager __instance, IBuildingConfig config)
        {
            try
            {
                if (config == null || !__instance.configTable.TryGetValue(config, out BuildingDef def)
                    || def == null || def.BuildingComplete == null)
                {
                    return;
                }
                GameObject prefab = def.BuildingComplete;
                if (SideOf(prefab) != Side.None && prefab.GetComponent<TreeFilterable>() != null)
                {
                    PrefabComponents.KeepIfSaved<FoodStorageDefaultFilter>(prefab);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("FoodStorageDefaults.RegisterBuilding", e);
            }
        }

        private static void Build_Postfix(GameObject __result)
        {
            try
            {
                if (!IsActive || __result == null || DiscoveredResources.Instance == null)
                {
                    return;
                }
                Side side = SideOf(__result);
                TreeFilterable filterable = side != Side.None ? __result.GetComponent<TreeFilterable>() : null;
                Storage storage = filterable != null ? filterable.GetFilterStorage() : null;
                if (storage == null || filterable.AcceptedTags.Count > 0)
                {
                    return;
                }
                HashSet<Tag> split = new HashSet<Tag>();
                CollectSplit(storage, side, split);
                if (filterable.isSpawned)
                {
                    filterable.UpdateFilters(split);
                }
                else
                {
                    // Spawning applies it, as for a building loaded from a save.
                    filterable.AcceptedTags.UnionWith(split);
                    filterable.AcceptedTags.ExceptWith(filterable.ForbiddenTags);
                }
                __result.AddOrGet<FoodStorageDefaultFilter>();
            }
            catch (Exception e)
            {
                Log.WarnOnce("FoodStorageDefaults.Build", e);
            }
        }

        private static bool OnDiscover_Prefix(TreeFilterable __instance, Tag category_tag, Tag tag)
        {
            try
            {
                if (!IsActive || __instance.preventAutoAddOnDiscovery || __instance.GetComponent<FoodStorageDefaultFilter>() == null)
                {
                    return true;
                }
                Side side = SideOf(__instance.gameObject);
                Storage storage = __instance.GetFilterStorage();
                Side itemSide = SideOfItem(tag);
                if (side == Side.None || itemSide == Side.None || storage == null || !storage.storageFilters.Contains(category_tag))
                {
                    return true;
                }
                // The discovery is already recorded: the split before it is the current one without the new item.
                CollectSplit(storage, side, scratch);
                scratch.Remove(tag);
                bool untouched = scratch.SetEquals(__instance.AcceptedTags);
                scratch.Clear();
                if (!untouched)
                {
                    return true;
                }
                __instance.RefreshStatusItems();
                if (itemSide == side)
                {
                    __instance.AddTagToFilter(tag);
                }
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("FoodStorageDefaults.OnDiscover", e);
                scratch.Clear();
                return true;
            }
        }
    }

    /// <summary>
    /// Marks a food storage built with the default filter, so a newly discovered food is added to it on its side.
    /// Top-level class: the save file names components by type name, so this name must not change. A save loads
    /// without the mod: the game skips the unknown component and the storage keeps its filter.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class FoodStorageDefaultFilter : KMonoBehaviour
    {
    }
}
