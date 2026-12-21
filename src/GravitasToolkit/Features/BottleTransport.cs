using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;
using TUNING;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Lets automation move bottled liquid and canistered gas: Auto-Sweepers pick up and deliver them,
    /// Conveyor Loaders accept them, rails carry them.
    ///
    /// In the base game a bottle or canister is an element chunk whose prefab tag (Water, Oxygen...) is
    /// not in <c>Assets.SolidTransferArmConeyableTags</c>, the per-prefab list an arm's pickup scan checks
    /// first, and the Conveyor Loader's filter list has no liquid or gas category. Nothing else in the
    /// chain cares about the element state: the rail, its sensors, filter and meter go by prefab tag and
    /// mass, the rail splits anything over 20 kg like ore, the chute drops what it receives as an item
    /// (it does not vent gas) and the receptacle offers it for removal.
    ///
    /// So the feature adds the liquid and gas chunk tags to that list while active (immediate on/off,
    /// nothing added to the arm's scan) and gives the loader prefab the liquid and gas filter categories at
    /// load (restart). Safety: containers that a building offers in place (a filler holding a full one, a
    /// Pitcher Pump, an Ice Liquefier) carry the GasSource/LiquidSource tag; arms skip those, and loaders
    /// never request them (the same rule as the emptiers' "Disable Auto-Bottle"). Storages that do not
    /// allow removal (emptiers, reservoirs, a Duplicant's hands, a filler that is still filling) keep
    /// their items private to the fetch system, as for any material.
    /// </summary>
    [FeatureInfo(FeatureCategory.Storage, "building:GasBottler|sprite:overlay_conveyor", Tags = FeatureTags.ChangesBalance, Summary = "Auto-Sweepers also pick up loose bottles of liquid and canisters of gas and deliver them like any material.", Stage = FeatureStage.Beta)]
    internal sealed class BottleTransport : Feature
    {
        private static BottleTransport instance;

        /// <summary>Prefab tags of the liquid and gas chunks that the base game does not let arms carry. Written only while prefabs load.</summary>
        private static readonly HashSet<Tag> bottleTags = new HashSet<Tag>();

        /// <summary>The loader prefab was given the liquid and gas filter categories at load.</summary>
        private static bool loadersTakeFluids;

        /// <summary>Tags of a container that a building offers in place for collection.</summary>
        private static readonly Tag[] SourceTags = { GameTags.LiquidSource, GameTags.GasSource };

        private static readonly Predicate<Pickupable> IsSourceItem = p => p != null && p.KPrefabID != null && p.KPrefabID.HasAnyTags(SourceTags);

        public BottleTransport()
        {
            instance = this;
        }

        public override string Id => "BottleTransport";

        public override bool IsWanted(Options options) => options.BottleTransport;

        private static bool IsActive => instance != null && instance.Active;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(Assets), nameof(Assets.AddPrefab), new[] { typeof(KPrefabID) }),
                nameof(AddPrefab_Postfix), "Assets.AddPrefab");
            Postfix(AccessTools.Method(typeof(Pickupable), nameof(Pickupable.CouldBePickedUpByTransferArm), new[] { typeof(int) }),
                nameof(CouldBePickedUpByTransferArm_Postfix), "Pickupable.CouldBePickedUpByTransferArm");
            Postfix(AccessTools.Method(typeof(FetchAreaChore.StatesInstance), nameof(FetchAreaChore.StatesInstance.Begin)),
                nameof(Begin_Postfix), "FetchAreaChore.StatesInstance.Begin");
            Postfix(AccessTools.Method(typeof(SolidConduitInboxConfig), nameof(SolidConduitInboxConfig.DoPostConfigureComplete)),
                nameof(InboxConfig_Postfix), "SolidConduitInboxConfig.DoPostConfigureComplete");
            Postfix(AccessTools.Method(typeof(SolidConduitInbox), nameof(SolidConduitInbox.OnPrefabInit)),
                nameof(InboxPrefabInit_Postfix), "SolidConduitInbox.OnPrefabInit");
        }

        protected override void OnActiveChanged()
        {
            // Main thread; arm scans only run inside SolidTransferArm.BatchUpdate, which waits for its jobs.
            bool active = Active;
            foreach (Tag tag in bottleTags)
            {
                if (active)
                {
                    Assets.SolidTransferArmConeyableTags.Add(tag);
                }
                else
                {
                    Assets.SolidTransferArmConeyableTags.Remove(tag);
                }
            }
        }

        private static void AddPrefab_Postfix(KPrefabID prefab)
        {
            try
            {
                if (prefab == null || prefab.GetComponent<SubstanceChunk>() == null)
                {
                    return;
                }
                PrimaryElement element = prefab.GetComponent<PrimaryElement>();
                Element el = element != null ? element.Element : null;
                Tag tag = prefab.PrefabTag;
                // A liquid the game already lets arms carry (its element tags name a locker category) stays as it is.
                if (el == null || !(el.IsLiquid || el.IsGas) || bottleTags.Contains(tag) || Assets.IsTagSolidTransferArmConveyable(tag))
                {
                    return;
                }
                bottleTags.Add(tag);
                if (IsActive)
                {
                    Assets.SolidTransferArmConeyableTags.Add(tag);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("BottleTransport.AddPrefab", e);
            }
        }

        /// <summary>
        /// Called from the arm's pickup scan on the job threads, for each item of a conveyable type in range:
        /// no Unity calls, no allocation. A loose item has no storage and passes at once.
        /// </summary>
        private static void CouldBePickedUpByTransferArm_Postfix(Pickupable __instance, ref bool __result)
        {
            if (!__result || (object)__instance.storage == null)
            {
                return;
            }
            try
            {
                KPrefabID id = __instance.KPrefabID;
                if (bottleTags.Contains(id.PrefabTag) && id.HasAnyTags(SourceTags))
                {
                    __result = false;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("BottleTransport.ArmPickup", e);
            }
        }

        /// <summary>
        /// The errand also gathers more of the same item within 3 tiles of the first, from storages too; for an
        /// arm, leave out containers that a filler or pump is offering in place.
        /// </summary>
        private static void Begin_Postfix(FetchAreaChore.StatesInstance __instance, Chore.Precondition.Context context)
        {
            try
            {
                if (!IsActive || context.consumerState == null || !context.consumerState.hasSolidTransferArm)
                {
                    return;
                }
                List<Pickupable> list = __instance.fetchables;
                if (list == null || list.Count < 2 || list[0] == null || !bottleTags.Contains(list[0].KPrefabID.PrefabTag))
                {
                    return;
                }
                list.RemoveAll(IsSourceItem);
            }
            catch (Exception e)
            {
                Log.WarnOnce("BottleTransport.FetchBegin", e);
            }
        }

        private static void InboxConfig_Postfix(GameObject go)
        {
            try
            {
                if (!IsActive || go == null)
                {
                    return;
                }
                Storage storage = go.GetComponent<Storage>();
                if (storage == null)
                {
                    return;
                }
                var filters = new List<Tag>(storage.storageFilters ?? new List<Tag>());
                foreach (Tag tag in STORAGEFILTERS.LIQUIDS)
                {
                    if (!filters.Contains(tag))
                    {
                        filters.Add(tag);
                    }
                }
                foreach (Tag tag in STORAGEFILTERS.GASES)
                {
                    if (!filters.Contains(tag))
                    {
                        filters.Add(tag);
                    }
                }
                storage.storageFilters = filters;
                loadersTakeFluids = true;
            }
            catch (Exception e)
            {
                Log.WarnOnce("BottleTransport.LoaderPrefab", e);
            }
        }

        // Before the loader's first request (OnSpawn): it must not ask for containers a filler or pump is holding.
        private static void InboxPrefabInit_Postfix(SolidConduitInbox __instance)
        {
            try
            {
                FilteredStorage filtered = loadersTakeFluids ? __instance.filteredStorage : null;
                if (filtered != null && filtered.forbiddenTags == null)
                {
                    filtered.forbiddenTags = SourceTags;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("BottleTransport.LoaderInit", e);
            }
        }
    }
}
