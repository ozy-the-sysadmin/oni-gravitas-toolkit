using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Multiplies the capacity of the player's storage buildings, one multiplier per group. At 1 (the
    /// default) nothing is touched: no prefab, building, component or save byte differs from the base game.
    ///
    /// Why changing one number is enough. A building's capacity is Storage.capacityKg, a plain field that
    /// is not saved: every building, loaded or newly built, copies it from its prefab. Everything else reads
    /// it live: the side-screen limit (IUserControlledCapacity.MaxCapacity / UserMaxCapacity, which is
    /// min(saved limit, capacityKg)), the FilteredStorage delivery request and fill meter, the Smart Storage
    /// Bin and Refrigerator "full" signals, the reservoirs' meter and Smart Reservoir percentages, the
    /// capacity status line and the "Storage capacity" line in the build menu and info panel
    /// (Storage.CollectDescriptors). Two copies must follow it: a reservoir's ConduitConsumer.capacityKG
    /// (which would otherwise still cap pipe intake at the old figure) and the Storage Tile's
    /// StorageTile.Def.MaxCapacity (its slider maximum; the def object is shared by every tile).
    ///
    /// Applied to the prefabs when they are created (so the Codex, generated at start-up, also shows it)
    /// and, on an options change, to the prefabs and every building already built.
    ///
    /// Nothing is ever dropped or deleted. A saved limit above a lowered capacity is clamped by the game's
    /// own getter and comes back if the capacity is raised again; it is not rewritten. A building holding
    /// more than a lowered capacity keeps its contents: Storage.Store never enforces capacity, deliveries
    /// and pipe intake stop until it is below the capacity, and meters clamp to full. This is also what
    /// the base game does with such a building when the mod is removed.
    /// </summary>
    [FeatureInfo(FeatureCategory.Storage, "building:StorageLocker", Tags = FeatureTags.ChangesBalance, Summary = "Multiplies how much storage buildings hold, with one multiplier per kind of storage.")]
    internal sealed class StorageCapacity : Feature
    {
        /// <summary>
        /// Slider range. 1 is the game's own capacity and the default. 10 is the requested ceiling: a 200 t
        /// Storage Bin or a 10 t Gas Reservoir is generous already, and a plain player setting needs no more.
        /// Material cost is deliberately not scaled: this is a convenience choice, not a new tier.
        /// </summary>
        internal const float MinMultiplier = 1f;
        internal const float MaxMultiplier = 10f;

        private enum Group
        {
            Solid,
            Food,
            Liquid,
            Gas,
        }

        /// <summary>One storage building type, with the values the game gave its prefab.</summary>
        private sealed class Target
        {
            public readonly Group Group;
            public bool Recorded;
            public float BaseStorage;
            public float BaseConduit = float.NaN;
            public float BaseTileMax = float.NaN;

            /// <summary>Multiplier currently applied to the prefab; 1 means untouched.</summary>
            public float Applied = 1f;

            public Target(Group group)
            {
                Group = group;
            }
        }

        // Included: buildings the player builds to keep things in. Each reads its capacity live (see above).
        private static readonly Dictionary<Tag, Target> Targets = new Dictionary<Tag, Target>
        {
            { new Tag(StorageLockerConfig.ID), new Target(Group.Solid) },
            { new Tag(StorageLockerSmartConfig.ID), new Target(Group.Solid) },
            { new Tag(StorageTileConfig.ID), new Target(Group.Solid) },
            { new Tag(ObjectDispenserConfig.ID), new Target(Group.Solid) },
            { new Tag(RationBoxConfig.ID), new Target(Group.Food) },
            { new Tag(RefrigeratorConfig.ID), new Target(Group.Food) },
            { new Tag(MiniFridgeConfig.ID), new Target(Group.Food) },
            { new Tag(LiquidReservoirConfig.ID), new Target(Group.Liquid) },
            { new Tag(GasReservoirConfig.ID), new Target(Group.Gas) },
        };

        private static StorageCapacity instance;

        public StorageCapacity()
        {
            instance = this;
        }

        public override string Id => "StorageCapacity";

        public override bool IsWanted(Options options) => options.StorageCapacity;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(BuildingConfigManager), nameof(BuildingConfigManager.RegisterBuilding)),
                nameof(RegisterBuilding_Postfix), "BuildingConfigManager.RegisterBuilding");
        }

        public override void OnOptionsChanged() => ApplyAll();

        protected override void OnActiveChanged() => ApplyAll();

        private float Multiplier(Group group)
        {
            if (!Active)
            {
                return 1f;
            }
            Options o = Options.Instance;
            float value;
            switch (group)
            {
                case Group.Solid:
                    value = o.StorageCapacitySolid;
                    break;
                case Group.Food:
                    value = o.StorageCapacityFood;
                    break;
                case Group.Liquid:
                    value = o.StorageCapacityLiquid;
                    break;
                default:
                    value = o.StorageCapacityGas;
                    break;
            }
            // A hand-edited config file may hold anything.
            return float.IsNaN(value) ? 1f : Mathf.Clamp(value, MinMultiplier, MaxMultiplier);
        }

        // ---- Prefabs ----------------------------------------------------------------------------

        private static void RegisterBuilding_Postfix(BuildingConfigManager __instance, IBuildingConfig config)
        {
            try
            {
                if (!instance.Active || config == null || !__instance.configTable.TryGetValue(config, out BuildingDef def)
                    || def == null || def.BuildingComplete == null || !Targets.TryGetValue(def.Tag, out Target target))
                {
                    return;
                }
                float mult = instance.Multiplier(target.Group);
                if (mult != target.Applied)
                {
                    ApplyToPrefab(target, def.BuildingComplete, mult);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("StorageCapacity.RegisterBuilding", e);
            }
        }

        /// <summary>Records the game's values the first time a prefab is touched, then scales them.</summary>
        private static void ApplyToPrefab(Target target, GameObject prefab, float mult)
        {
            Storage storage = prefab.GetComponent<Storage>();
            if (storage == null)
            {
                return;
            }
            ConduitConsumer consumer = prefab.GetComponent<ConduitConsumer>();
            StorageTile.Def tileDef = prefab.GetDef<StorageTile.Def>();
            if (!target.Recorded)
            {
                target.BaseStorage = storage.capacityKg;
                if (consumer != null)
                {
                    target.BaseConduit = consumer.capacityKG;
                }
                if (tileDef != null)
                {
                    target.BaseTileMax = tileDef.MaxCapacity;
                }
                target.Recorded = true;
            }
            storage.capacityKg = target.BaseStorage * mult;
            if (consumer != null && IsFinite(target.BaseConduit))
            {
                consumer.capacityKG = target.BaseConduit * mult;
            }
            if (tileDef != null && IsFinite(target.BaseTileMax))
            {
                tileDef.MaxCapacity = target.BaseTileMax * mult;
            }
            target.Applied = mult;
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        // ---- Options changed --------------------------------------------------------------------

        /// <summary>
        /// Brings prefabs and built buildings to the current multipliers. Does nothing for a group whose
        /// multiplier did not change, so with the feature off or every group at 1 nothing is touched.
        /// </summary>
        private void ApplyAll()
        {
            Dictionary<Tag, Target> changed = null;
            foreach (KeyValuePair<Tag, Target> pair in Targets)
            {
                Target target = pair.Value;
                float mult = Multiplier(target.Group);
                if (mult == target.Applied)
                {
                    continue;
                }
                GameObject prefab = Assets.TryGetPrefab(pair.Key);
                if (prefab == null)
                {
                    // Its DLC is not enabled: there is nothing of this type to change.
                    continue;
                }
                ApplyToPrefab(target, prefab, mult);
                if (changed == null)
                {
                    changed = new Dictionary<Tag, Target>();
                }
                changed[pair.Key] = target;
            }
            if (changed == null || Game.Instance == null)
            {
                return;
            }
            // Rare (once per options change): one pass over the buildings.
            List<BuildingComplete> buildings = Components.BuildingCompletes.Items;
            for (int i = 0; i < buildings.Count; i++)
            {
                BuildingComplete building = buildings[i];
                try
                {
                    if (building != null && changed.TryGetValue(building.PrefabID(), out Target target))
                    {
                        ApplyToBuilding(building.gameObject, target);
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("StorageCapacity.ApplyToBuilding", e);
                }
            }
        }

        /// <summary>Sets one built building's capacity, then refreshes what the game only recomputes on events.</summary>
        private static void ApplyToBuilding(GameObject go, Target target)
        {
            Storage storage = go.GetComponent<Storage>();
            if (storage == null)
            {
                return;
            }
            storage.capacityKg = target.BaseStorage * target.Applied;
            ConduitConsumer consumer = go.GetComponent<ConduitConsumer>();
            if (consumer != null && IsFinite(target.BaseConduit))
            {
                consumer.capacityKG = target.BaseConduit * target.Applied;
            }
            // FilteredStorage (bins, tiles, dispensers, food storages) listens for this event alone: it
            // re-creates its delivery request for the new free space and updates the fill meter.
            go.Trigger((int)GameHashes.UserSettingsChanged);
            StorageLockerSmart smartBin = go.GetComponent<StorageLockerSmart>();
            if (smartBin != null)
            {
                smartBin.UpdateLogicAndActiveState();
            }
            Refrigerator fridge = go.GetComponent<Refrigerator>();
            if (fridge != null)
            {
                fridge.UpdateLogicCircuit();
            }
            Reservoir reservoir = go.GetComponent<Reservoir>();
            if (reservoir != null && reservoir.meter != null)
            {
                reservoir.OnStorageChange(null);
            }
            StorageTile.Instance tile = go.GetSMI<StorageTile.Instance>();
            if (tile != null)
            {
                tile.RefreshAmountMeter();
            }
            // The Smart Reservoir re-reads its percentage every 200 ms by itself.
        }
    }
}
