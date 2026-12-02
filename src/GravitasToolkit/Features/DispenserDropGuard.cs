using System;
using System.Collections.Generic;
using HarmonyLib;
using KSerialization;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Adds a Protect Drops button to the Automatic Dispenser. With it on, the items lying where the
    /// dispenser drops them are stored only by storage with a higher priority than the dispenser, so
    /// Duplicants and Auto-Sweepers no longer carry them straight back in (the dispenser's own store
    /// errand has its own priority) to be dropped again. Errands that use the items (building,
    /// cooking, fabricating, feeding) still take them. Off for each dispenser until pressed.
    ///
    /// The protected area is the dispenser's drop cell and the open cells below it down to the floor,
    /// recomputed whenever the dispenser drops, so items that fall still count. Every Duplicant and
    /// Flydo fetch, sweeping included, goes through FetchManager.IsFetchablePickup; its postfix can
    /// only turn a yes into a no for a storage errand (StorageFetch, FoodFetch). Auto-Sweepers pick up
    /// in SweepStates.TryStore, compared with the priority of their dock.
    /// </summary>
    [FeatureInfo(FeatureCategory.Storage, "building:ObjectDispenser", Tags = FeatureTags.SavedWithColony, IdeaBy = "Thunderoux", IdeaMod = "No More Dispenser Loops")]
    internal sealed class DispenserDropGuard : Feature
    {
        // Like the game's own toggles, the button names what pressing it does.
        internal const string ButtonIcon = "action_move_to_storage";
        internal const float ButtonSortOrder = 0.99f;
        internal static LocString EnableText = "Protect Drops";
        internal static LocString EnableTooltip = "Only storage with a higher priority than this dispenser may collect the items it drops\n\nDuplicants and Auto-Sweepers stop carrying them back in, but still use them for building, cooking and other errands";
        internal static LocString DisableText = "Unprotect Drops";
        internal static LocString DisableTooltip = "Let any storage collect the items this dispenser drops, as normal";
        internal static LocString StatusName = "Drops Protected";
        internal static LocString StatusTooltip = "Only storage with a higher priority than this dispenser collects the items it drops";

        /// <summary>The most cells below the drop cell that count, for a drop into a deep shaft.</summary>
        private const int MaxFallCells = 32;

        private static DispenserDropGuard instance;

        private static StatusItem protectedStatus;

        private static ChoreType storageFetch;
        private static ChoreType foodFetch;

        /// <summary>Spawned settings, so turning the option on or off reaches the existing dispensers.</summary>
        internal static readonly List<DispenserDropGuardSetting> Live = new List<DispenserDropGuardSetting>();

        /// <summary>
        /// Protected cells and the dispenser that protects them. Written on the main thread only; read by fetch
        /// checks, which the game may run on worker threads while the main thread waits.
        /// </summary>
        internal static readonly Dictionary<int, DispenserDropGuardSetting> Zone = new Dictionary<int, DispenserDropGuardSetting>();

        private static readonly List<Tag> dispenserPrefabs = new List<Tag> { new Tag(ObjectDispenserConfig.ID) };

        public DispenserDropGuard()
        {
            instance = this;
        }

        public override string Id => "DispenserDropGuard";

        public override bool IsWanted(Options options) => options.DispenserDropGuard;

        public override string[] ConflictingMods => new[] { "3846784537.Steam" };

        internal static bool IsActive => instance != null && instance.Active;

        internal static StatusItem ProtectedStatus
        {
            get
            {
                if (protectedStatus == null)
                {
                    protectedStatus = new StatusItem("GravitasToolkit_DispenserDropGuard", StatusName, StatusTooltip, "",
                        StatusItem.IconType.Info, NotificationType.Neutral, false, OverlayModes.None.ID);
                }
                return protectedStatus;
            }
        }

        protected override void InstallPatches()
        {
            // Spawned objects are destroyed without OnCleanUp when the colony is left.
            ForgetOnSceneLoad(() =>
            {
                Live.Clear();
                Zone.Clear();
            });
            Postfix(AccessTools.Method(typeof(ObjectDispenserConfig), nameof(ObjectDispenserConfig.DoPostConfigureComplete)),
                nameof(DoPostConfigureComplete_Postfix), "ObjectDispenserConfig.DoPostConfigureComplete");
            Postfix(AccessTools.Method(typeof(ObjectDispenser), nameof(ObjectDispenser.DropHeldItems)),
                nameof(DropHeldItems_Postfix), "ObjectDispenser.DropHeldItems");
            Postfix(AccessTools.Method(typeof(FetchManager), nameof(FetchManager.IsFetchablePickup)),
                nameof(IsFetchablePickup_Postfix), "FetchManager.IsFetchablePickup");
            Prefix(AccessTools.Method(typeof(SweepStates), nameof(SweepStates.TryStore)),
                nameof(TryStore_Prefix), "SweepStates.TryStore");
        }

        protected override void OnActiveChanged()
        {
            bool active = Active;
            if (active)
            {
                PrefabComponents.Attach(dispenserPrefabs, go => go.AddOrGet<DispenserDropGuardSetting>());
            }
            foreach (DispenserDropGuardSetting setting in Live)
            {
                if (setting != null)
                {
                    setting.Refresh();
                }
            }
            GameObject selected = SelectTool.Instance != null && SelectTool.Instance.selected != null
                ? SelectTool.Instance.selected.gameObject
                : null;
            if (selected != null && Game.Instance != null && selected.GetComponent<DispenserDropGuardSetting>() != null)
            {
                Game.Instance.userMenu.Refresh(selected);
            }
        }

        // The component is on the prefab only while the option is on; off, only dispensers loaded with a saved
        // setting keep it, unused. Turned on later, OnActiveChanged adds it to the prefab and the dispensers built.
        private static void DoPostConfigureComplete_Postfix(GameObject go)
        {
            try
            {
                PrefabComponents.AddOrKeep<DispenserDropGuardSetting>(go, IsActive);
            }
            catch (Exception e)
            {
                Log.WarnOnce("DispenserDropGuard.Prefab", e);
            }
        }

        private static void DropHeldItems_Postfix(ObjectDispenser __instance)
        {
            try
            {
                if (!IsActive)
                {
                    return;
                }
                DispenserDropGuardSetting setting = __instance.GetComponent<DispenserDropGuardSetting>();
                if (setting != null)
                {
                    setting.Refresh();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("DispenserDropGuard.Drop", e);
            }
        }

        private static void IsFetchablePickup_Postfix(Pickupable pickup, FetchChore chore, ref bool __result)
        {
            try
            {
                if (!__result || Zone.Count == 0 || !IsActive || pickup == null || chore == null
                    || !Zone.TryGetValue(pickup.cachedCell, out DispenserDropGuardSetting guard))
                {
                    return;
                }
                if (storageFetch == null)
                {
                    storageFetch = Db.Get().ChoreTypes.StorageFetch;
                    foodFetch = Db.Get().ChoreTypes.FoodFetch;
                }
                if (chore.choreType != storageFetch && chore.choreType != foodFetch)
                {
                    return;
                }
                if (!guard.Allows(chore.masterPriority))
                {
                    __result = false;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("DispenserDropGuard.Fetch", e);
            }
        }

        private static bool TryStore_Prefix(GameObject go, SweepStates.Instance smi, ref bool __result)
        {
            try
            {
                if (Zone.Count == 0 || !IsActive || go == null || smi == null)
                {
                    return true;
                }
                Pickupable pickupable = go.GetComponent<Pickupable>();
                if (pickupable == null || !Zone.TryGetValue(pickupable.cachedCell, out DispenserDropGuardSetting guard))
                {
                    return true;
                }
                StorageUnloadMonitor.Instance monitor = smi.storageMonitor;
                Storage dock = monitor != null ? monitor.sm.sweepLocker.Get(monitor) : null;
                Prioritizable dockPriority = dock != null ? dock.GetComponent<Prioritizable>() : null;
                if (dockPriority != null && guard.Allows(dockPriority.GetMasterPriority()))
                {
                    return true;
                }
                __result = false;
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("DispenserDropGuard.Sweep", e);
                return true;
            }
        }

        /// <summary>The drop cell, then each open cell below it down to the floor.</summary>
        internal static void CollectZone(ObjectDispenser dispenser, List<int> cells)
        {
            cells.Clear();
            Rotatable rotatable = dispenser.GetComponent<Rotatable>();
            CellOffset offset = rotatable != null ? rotatable.GetRotatedCellOffset(dispenser.dropOffset) : dispenser.dropOffset;
            int cell = Grid.OffsetCell(Grid.PosToCell(dispenser), offset);
            if (!Grid.IsValidCell(cell))
            {
                return;
            }
            cells.Add(cell);
            for (int i = 0; i < MaxFallCells && !Grid.Solid[cell]; i++)
            {
                cell = Grid.CellBelow(cell);
                if (!Grid.IsValidCell(cell) || Grid.Solid[cell])
                {
                    break;
                }
                cells.Add(cell);
            }
        }
    }

    /// <summary>
    /// Per-dispenser Protect Drops switch, saved with the colony and shown as a user-menu button while
    /// the feature is on. Top-level class: the save file names components by type name, so this name and
    /// the field name must not change. A save loads without the mod: the game skips the unknown component
    /// and the dispenser's drops are stored as normal again.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class DispenserDropGuardSetting : KMonoBehaviour
    {
        /// <summary>Protect the drops. Off for new dispensers and for colonies saved without the feature.</summary>
        [Serialize]
        public bool protectDrops;

        // Filled in by the game when the component spawns.
#pragma warning disable CS0649
        [MyCmpGet]
        private ObjectDispenser dispenser;

        [MyCmpGet]
        private Prioritizable prioritizable;

        [MyCmpGet]
        private KSelectable selectable;
#pragma warning restore CS0649

        private Guid statusHandle = Guid.Empty;

        /// <summary>The cells this dispenser holds in <see cref="DispenserDropGuard.Zone"/>.</summary>
        private readonly List<int> zoneCells = new List<int>();

        private static readonly List<int> scratch = new List<int>();

        private static readonly Action<object, object> OnRefreshUserMenuDelegate = (component, data) => ((DispenserDropGuardSetting)component).OnRefreshUserMenu();
        private static readonly Action<object, object> OnCopySettingsDelegate = (component, data) => ((DispenserDropGuardSetting)component).OnCopySettings(data);

        private bool IsOn => protectDrops && DispenserDropGuard.IsActive;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            Subscribe((int)GameHashes.RefreshUserMenu, OnRefreshUserMenuDelegate, this);
            Subscribe((int)GameHashes.CopySettings, OnCopySettingsDelegate, this);
            DispenserDropGuard.Live.Add(this);
            Refresh();
        }

        protected override void OnCleanUp()
        {
            DispenserDropGuard.Live.Remove(this);
            ClearZone();
            base.OnCleanUp();
        }

        /// <summary>Whether storage at this priority may collect this dispenser's drops.</summary>
        internal bool Allows(PrioritySetting storagePriority)
        {
            return prioritizable != null && storagePriority > prioritizable.GetMasterPriority();
        }

        /// <summary>Recomputes the protected cells and the status item from the setting and the option.</summary>
        internal void Refresh()
        {
            try
            {
                ClearZone();
                if (IsOn && dispenser != null)
                {
                    DispenserDropGuard.CollectZone(dispenser, scratch);
                    foreach (int cell in scratch)
                    {
                        DispenserDropGuard.Zone[cell] = this;
                        zoneCells.Add(cell);
                    }
                    scratch.Clear();
                }
                if (selectable != null && isSpawned)
                {
                    statusHandle = selectable.ToggleStatusItem(DispenserDropGuard.ProtectedStatus, statusHandle, IsOn, this);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("DispenserDropGuard.Refresh", e);
            }
        }

        private void ClearZone()
        {
            foreach (int cell in zoneCells)
            {
                if (DispenserDropGuard.Zone.TryGetValue(cell, out DispenserDropGuardSetting owner) && owner == this)
                {
                    DispenserDropGuard.Zone.Remove(cell);
                }
            }
            zoneCells.Clear();
        }

        private void OnRefreshUserMenu()
        {
            try
            {
                if (!DispenserDropGuard.IsActive || Game.Instance == null)
                {
                    return;
                }
                KIconButtonMenu.ButtonInfo button = protectDrops
                    ? new KIconButtonMenu.ButtonInfo(DispenserDropGuard.ButtonIcon, DispenserDropGuard.DisableText, () => SetProtect(false),
                        tooltipText: DispenserDropGuard.DisableTooltip)
                    : new KIconButtonMenu.ButtonInfo(DispenserDropGuard.ButtonIcon, DispenserDropGuard.EnableText, () => SetProtect(true),
                        tooltipText: DispenserDropGuard.EnableTooltip);
                // AddButton wraps the click so that the menu is refreshed afterwards.
                Game.Instance.userMenu.AddButton(gameObject, button, DispenserDropGuard.ButtonSortOrder);
            }
            catch (Exception e)
            {
                Log.WarnOnce("DispenserDropGuard.UserMenu", e);
            }
        }

        private void OnCopySettings(object data)
        {
            try
            {
                GameObject source = data as GameObject;
                DispenserDropGuardSetting sourceSetting = source != null ? source.GetComponent<DispenserDropGuardSetting>() : null;
                if (sourceSetting != null)
                {
                    SetProtect(sourceSetting.protectDrops);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("DispenserDropGuard.CopySettings", e);
            }
        }

        internal void SetProtect(bool value)
        {
            protectDrops = value;
            Refresh();
        }
    }
}
