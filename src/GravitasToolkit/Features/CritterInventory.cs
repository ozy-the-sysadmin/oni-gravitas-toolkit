using System;
using HarmonyLib;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Lists the critters of the active asteroid with the resources.
    ///
    /// In U60 the resource list on the right of the screen is PinnedResourcesPanel (pinned, notified and
    /// newly discovered items) and its "See all" window is AllResourcesScreen; the older
    /// ResourceCategoryScreen is still in the code but no longer created. The All Resources window gets
    /// two categories, "Critters (Tame)" and "Critters (Wild)", with a row per kind (each morph apart)
    /// that has critters on the asteroid; clicking a row pins it, as for a resource. Pinned kinds show
    /// in the panel with their count; clicking one there selects and centres its critters in turn.
    /// Hovering a row gives adults, babies and eggs.
    ///
    /// Counting walks the game's lists of brains and incubating eggs at most about once a second, only
    /// when a panel refreshes. Rows are clones of the screens' own prefabs kept outside the screens'
    /// tables, and pins are kept in this mod's own saved component, so WorldInventory and everything
    /// that reads it are untouched.
    /// </summary>
    [FeatureInfo(FeatureCategory.Information, "sprite:codexIconCritters", IdeaBy = "Peter Han", IdeaMod = "Critter Inventory")]
    internal sealed class CritterInventory : Feature
    {
        private static CritterInventory instance;

        public CritterInventory()
        {
            instance = this;
        }

        public static bool IsActive => instance != null && instance.Active;

        public override string Id => "CritterInventory";

        public override string[] ConflictingMods => new[] { "PeterHan.CritterInventory" };

        public override bool IsWanted(Options options) => options.CritterInventory;

        protected override void InstallPatches()
        {
            PrefabComponents.KeepOnSaveGame<CritterInventoryPins>();
            Postfix(AccessTools.Method(typeof(SaveGame), nameof(SaveGame.OnPrefabInit)),
                nameof(SaveGame_OnPrefabInit_Postfix), "SaveGame.OnPrefabInit");
            Postfix(AccessTools.Method(typeof(PinnedResourcesPanel), nameof(PinnedResourcesPanel.Populate)),
                nameof(Pinned_Populate_Postfix), "PinnedResourcesPanel.Populate");
            Postfix(AccessTools.Method(typeof(PinnedResourcesPanel), nameof(PinnedResourcesPanel.Refresh)),
                nameof(Pinned_Refresh_Postfix), "PinnedResourcesPanel.Refresh");
            Postfix(AccessTools.Method(typeof(PinnedResourcesPanel), nameof(PinnedResourcesPanel.UnPinAll)),
                nameof(Pinned_UnPinAll_Postfix), "PinnedResourcesPanel.UnPinAll");
            Postfix(AccessTools.Method(typeof(AllResourcesScreen), nameof(AllResourcesScreen.SpawnRows)),
                nameof(All_SpawnRows_Postfix), "AllResourcesScreen.SpawnRows");
            Postfix(AccessTools.Method(typeof(AllResourcesScreen), nameof(AllResourcesScreen.RefreshRows)),
                nameof(All_RefreshRows_Postfix), "AllResourcesScreen.RefreshRows");
            Postfix(AccessTools.Method(typeof(AllResourcesScreen), nameof(AllResourcesScreen.SearchFilter)),
                nameof(All_SearchFilter_Postfix), "AllResourcesScreen.SearchFilter");
        }

        protected override void OnActiveChanged()
        {
            bool active = Active;
            if (active && SaveGame.Instance != null)
            {
                SaveGame.Instance.gameObject.AddOrGet<CritterInventoryPins>();
            }
            CritterCensus.Invalidate();
            PinnedCritterRows.Sync(PinnedResourcesPanel.Instance, active, false);
            AllResourcesScreen screen = AllResourcesScreen.Instance;
            if (screen != null)
            {
                AllResourcesCritterRows.EnsureCategories(screen, active);
                AllResourcesCritterRows.Refresh(screen, active);
            }
        }

        // ---- Patches ----------------------------------------------------------------------------

        // Only while the option is on; off, a colony keeps it only if its save has it (KeepOnSaveGame). Turned on
        // in game, OnActiveChanged adds it.
        private static void SaveGame_OnPrefabInit_Postfix(SaveGame __instance)
        {
            try
            {
                if (IsActive)
                {
                    __instance.gameObject.AddOrGet<CritterInventoryPins>();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("CritterInventory.SaveGame.OnPrefabInit", e);
            }
        }

        // Runs on spawn and on every change of active world; the panel has just re-sorted its rows.
        private static void Pinned_Populate_Postfix(PinnedResourcesPanel __instance)
        {
            try
            {
                CritterCensus.Invalidate();
                PinnedCritterRows.Sync(__instance, IsActive, true);
            }
            catch (Exception e)
            {
                Log.WarnOnce("CritterInventory.Pinned.Populate", e);
            }
        }

        private static void Pinned_Refresh_Postfix(PinnedResourcesPanel __instance)
        {
            try
            {
                PinnedCritterRows.Sync(__instance, IsActive, false);
            }
            catch (Exception e)
            {
                Log.WarnOnce("CritterInventory.Pinned.Refresh", e);
            }
        }

        // The panel's "clear all" unpins every resource of the active world; unpin its critters too.
        private static void Pinned_UnPinAll_Postfix()
        {
            try
            {
                CritterInventoryPins pins = CritterInventoryPins.Instance;
                if (IsActive && pins != null && ClusterManager.Instance != null)
                {
                    pins.UnpinAll(ClusterManager.Instance.activeWorldId);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("CritterInventory.Pinned.UnPinAll", e);
            }
        }

        private static void All_SpawnRows_Postfix(AllResourcesScreen __instance)
        {
            try
            {
                AllResourcesCritterRows.EnsureCategories(__instance, IsActive);
                AllResourcesCritterRows.Refresh(__instance, IsActive);
            }
            catch (Exception e)
            {
                Log.WarnOnce("CritterInventory.All.SpawnRows", e);
            }
        }

        private static void All_RefreshRows_Postfix(AllResourcesScreen __instance)
        {
            try
            {
                AllResourcesCritterRows.Refresh(__instance, IsActive);
            }
            catch (Exception e)
            {
                Log.WarnOnce("CritterInventory.All.RefreshRows", e);
            }
        }

        private static void All_SearchFilter_Postfix(AllResourcesScreen __instance, string search)
        {
            try
            {
                AllResourcesCritterRows.SetFilter(__instance, search, IsActive);
            }
            catch (Exception e)
            {
                Log.WarnOnce("CritterInventory.All.SearchFilter", e);
            }
        }
    }
}
