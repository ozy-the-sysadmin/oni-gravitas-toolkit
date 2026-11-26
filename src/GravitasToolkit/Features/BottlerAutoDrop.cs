using System;
using System.Collections.Generic;
using HarmonyLib;
using KSerialization;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Adds an Enable Auto-Drop button to the Canister Filler (GasBottler) and the Bottle Filler
    /// (LiquidBottler). With it on, a canister or bottle is dropped on the floor as soon as it is full
    /// and the building starts the next one, instead of holding it until a Duplicant collects it.
    ///
    /// Both buildings use the Bottler component. Its state machine fills the storage from the pipe up
    /// to the player's capacity, plays the "working" animation, then sits in operational.ready, where
    /// the stored item is offered to Duplicants in place (Bottler is the pickup workable, the item is
    /// tagged GasSource/LiquidSource so emptiers set to "Disable Auto-Bottle" ignore it). The feature
    /// adds an Enter action to that state (state machines are rebuilt on every load, so it is added in
    /// a postfix on InitializeStates) which asks the building's <see cref="BottlerAutoDropper"/> to
    /// drop the contents on the next game tick, outside the state machine's own actions. The drop is
    /// the one the building's Empty Storage errand does (Storage.Drop): the item stays on the
    /// building's origin cell, the storage change sends the state machine back to "empty", and its
    /// own handlers release the item (source tag, pickup workable, offsets). Nothing else polls.
    ///
    /// Only full containers are dropped: a partial one left when the pipe runs dry, or a full one in a
    /// building that is switched off, stays in the building as usual (Empty Storage still works).
    /// A container a Duplicant has already reserved or is collecting is left to that Duplicant.
    /// </summary>
    [FeatureInfo(FeatureCategory.Storage, "building:LiquidBottler", Tags = FeatureTags.SavedWithColony)]
    internal sealed class BottlerAutoDrop : Feature
    {
        // Player-visible text: translatable (Core/StringTables.cs, documentation/translations.md).
        // Like the game's own toggles (Enable/Disable Auto-Bottle on the emptiers), the button names what pressing it does.
        internal const string ButtonIcon = "action_empty_contents";
        // Just before the buttons at 1 (Disable Building, Empty Storage, Copy Settings): in the two-column menu it then
        // sits directly above Empty Storage whether or not the autorepair button (0.5) is shown.
        internal const float ButtonSortOrder = 0.99f;
        internal static LocString EnableText = "Enable Auto-Drop";
        internal static LocString EnableTooltipGas = "Drop each canister on the floor as soon as it is full and start filling the next one\n\nDuplicants no longer need to collect canisters from this building";
        internal static LocString EnableTooltipLiquid = "Drop each bottle on the floor as soon as it is full and start filling the next one\n\nDuplicants no longer need to collect bottles from this building";
        internal static LocString DisableText = "Disable Auto-Drop";
        internal static LocString DisableTooltipGas = "Keep each full canister in this building until a Duplicant collects it";
        internal static LocString DisableTooltipLiquid = "Keep each full bottle in this building until a Duplicant collects it";
        internal static LocString StatusName = "Auto-Drop Enabled";
        internal static LocString StatusTooltipGas = "Each full canister is dropped on the floor and the next one is started";
        internal static LocString StatusTooltipLiquid = "Each full bottle is dropped on the floor and the next one is started";

        private static BottlerAutoDrop instance;

        private static StatusItem autoDropStatus;

        /// <summary>Spawned droppers, so turning the option on or off reaches the existing buildings.</summary>
        internal static readonly List<BottlerAutoDropper> Live = new List<BottlerAutoDropper>();

        public BottlerAutoDrop()
        {
            instance = this;
        }

        public override string Id => "BottlerAutoDrop";

        public override bool IsWanted(Options options) => options.BottlerAutoDrop;

        internal static bool IsActive => instance != null && instance.Active;

        internal static StatusItem AutoDropStatus
        {
            get
            {
                if (autoDropStatus == null)
                {
                    autoDropStatus = new StatusItem("GravitasToolkit_BottlerAutoDrop", StatusName, StatusTooltipGas, "",
                        StatusItem.IconType.Info, NotificationType.Neutral, false, OverlayModes.None.ID);
                    autoDropStatus.resolveTooltipCallback = (str, data) =>
                        data is BottlerAutoDropper dropper && !dropper.IsGas ? StatusTooltipLiquid : StatusTooltipGas;
                }
                return autoDropStatus;
            }
        }

        protected override void InstallPatches()
        {
            // Spawned objects are destroyed without OnCleanUp when the colony is left.
            ForgetOnSceneLoad(Live.Clear);
            Postfix(AccessTools.Method(typeof(BuildingConfigManager), nameof(BuildingConfigManager.RegisterBuilding)),
                nameof(RegisterBuilding_Postfix), "BuildingConfigManager.RegisterBuilding");
            Postfix(AccessTools.Method(typeof(Bottler.Controller), nameof(Bottler.Controller.InitializeStates)),
                nameof(InitializeStates_Postfix), "Bottler.Controller.InitializeStates");
        }

        protected override void OnActiveChanged()
        {
            bool active = Active;
            if (active)
            {
                PrefabComponents.Attach(fillerPrefabs, AddDropper);
            }
            foreach (BottlerAutoDropper dropper in Live)
            {
                if (dropper == null)
                {
                    continue;
                }
                dropper.RefreshStatus();
                if (active)
                {
                    // Buildings that filled up while the option was off.
                    dropper.ScheduleDrop();
                }
            }
            GameObject selected = SelectTool.Instance != null && SelectTool.Instance.selected != null
                ? SelectTool.Instance.selected.gameObject
                : null;
            if (selected != null && Game.Instance != null && selected.GetComponent<BottlerAutoDropper>() != null)
            {
                Game.Instance.userMenu.Refresh(selected);
            }
        }

        /// <summary>Filler prefabs, recorded as they are registered.</summary>
        private static readonly List<Tag> fillerPrefabs = new List<Tag>();

        private static void AddDropper(GameObject go)
        {
            go.AddOrGet<BottlerAutoDropper>();
        }

        // The component is on the filler prefabs only while the option is on; off, only fillers loaded with a saved
        // setting keep it, unused. Turned on later, OnActiveChanged adds it to the prefabs and the fillers already built.
        private static void RegisterBuilding_Postfix(BuildingConfigManager __instance, IBuildingConfig config)
        {
            try
            {
                if (config == null || !__instance.configTable.TryGetValue(config, out BuildingDef def)
                    || def == null || def.BuildingComplete == null)
                {
                    return;
                }
                if (def.BuildingComplete.GetComponent<Bottler>() != null)
                {
                    fillerPrefabs.Add(def.BuildingComplete.PrefabID());
                    PrefabComponents.AddOrKeep<BottlerAutoDropper>(def.BuildingComplete, IsActive);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("BottlerAutoDrop.RegisterBuilding", e);
            }
        }

        private static void InitializeStates_Postfix(Bottler.Controller __instance)
        {
            __instance.operational.ready.Enter("GravitasToolkit.BottlerAutoDrop", smi =>
            {
                // An exception in a state action stops every state machine in the game (PITFALLS.md #49).
                try
                {
                    if (!IsActive)
                    {
                        return;
                    }
                    BottlerAutoDropper dropper = smi.master.GetComponent<BottlerAutoDropper>();
                    if (dropper != null)
                    {
                        dropper.ScheduleDrop();
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("BottlerAutoDrop.ReadyEnter", e);
                }
            });
        }
    }

    /// <summary>
    /// Per-filler auto-drop switch, saved with the colony and shown as a user-menu button while the
    /// feature is on. Top-level class: the save file names components by type name, so this name and
    /// the field name must not change. A save loads without the mod: the game skips the unknown
    /// component, and since nothing about a drop is saved, the filler simply holds its next full
    /// container for a Duplicant again.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class BottlerAutoDropper : KMonoBehaviour
    {
        /// <summary>Drop full containers. Off for new buildings and for colonies saved without the feature.</summary>
        [Serialize]
        public bool autoDrop;

        // Filled in by the game when the component spawns.
#pragma warning disable CS0649
        [MyCmpGet]
        private Bottler bottler;

        [MyCmpGet]
        private KSelectable selectable;
#pragma warning restore CS0649

        private Guid statusHandle = Guid.Empty;

        private bool dropScheduled;

        private static readonly List<GameObject> dropScratch = new List<GameObject>();

        private static readonly Action<object, object> OnRefreshUserMenuDelegate = (component, data) => ((BottlerAutoDropper)component).OnRefreshUserMenu();
        private static readonly Action<object, object> OnCopySettingsDelegate = (component, data) => ((BottlerAutoDropper)component).OnCopySettings(data);
        private static readonly Action<object> DropCallback = OnScheduledDrop;

        internal bool IsGas => bottler == null || bottler.consumer == null || bottler.consumer.conduitType == ConduitType.Gas;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            Subscribe((int)GameHashes.RefreshUserMenu, OnRefreshUserMenuDelegate, this);
            Subscribe((int)GameHashes.CopySettings, OnCopySettingsDelegate, this);
            BottlerAutoDrop.Live.Add(this);
            try
            {
                RefreshStatus();
            }
            catch (Exception e)
            {
                Log.WarnOnce("BottlerAutoDrop.Status", e);
            }
            // A filler saved while full (its container reserved by a Duplicant, or saved with the option off).
            ScheduleDrop();
        }

        protected override void OnCleanUp()
        {
            BottlerAutoDrop.Live.Remove(this);
            base.OnCleanUp();
        }

        private void OnRefreshUserMenu()
        {
            try
            {
                if (!BottlerAutoDrop.IsActive || Game.Instance == null)
                {
                    return;
                }
                bool gas = IsGas;
                KIconButtonMenu.ButtonInfo button = autoDrop
                    ? new KIconButtonMenu.ButtonInfo(BottlerAutoDrop.ButtonIcon, BottlerAutoDrop.DisableText, () => SetAutoDrop(false),
                        tooltipText: gas ? BottlerAutoDrop.DisableTooltipGas : BottlerAutoDrop.DisableTooltipLiquid)
                    : new KIconButtonMenu.ButtonInfo(BottlerAutoDrop.ButtonIcon, BottlerAutoDrop.EnableText, () => SetAutoDrop(true),
                        tooltipText: gas ? BottlerAutoDrop.EnableTooltipGas : BottlerAutoDrop.EnableTooltipLiquid);
                // AddButton wraps the click so that the menu is refreshed afterwards.
                Game.Instance.userMenu.AddButton(gameObject, button, BottlerAutoDrop.ButtonSortOrder);
            }
            catch (Exception e)
            {
                Log.WarnOnce("BottlerAutoDrop.UserMenu", e);
            }
        }

        private void OnCopySettings(object data)
        {
            try
            {
                GameObject source = data as GameObject;
                BottlerAutoDropper sourceDropper = source != null ? source.GetComponent<BottlerAutoDropper>() : null;
                if (sourceDropper != null)
                {
                    SetAutoDrop(sourceDropper.autoDrop);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("BottlerAutoDrop.CopySettings", e);
            }
        }

        private void SetAutoDrop(bool value)
        {
            autoDrop = value;
            try
            {
                RefreshStatus();
            }
            catch (Exception e)
            {
                Log.WarnOnce("BottlerAutoDrop.Status", e);
            }
            ScheduleDrop();
        }

        internal void RefreshStatus()
        {
            if (selectable == null || !isSpawned)
            {
                return;
            }
            statusHandle = selectable.ToggleStatusItem(BottlerAutoDrop.AutoDropStatus, statusHandle, autoDrop && BottlerAutoDrop.IsActive, this);
        }

        /// <summary>
        /// Drops on the next game tick: never inside the state machine's Enter actions, and never
        /// during a load, before the storage and the pickup state of its items are settled. Paused,
        /// the drop waits for the game to run.
        /// </summary>
        internal void ScheduleDrop()
        {
            if (dropScheduled || !autoDrop || !BottlerAutoDrop.IsActive || GameScheduler.Instance == null)
            {
                return;
            }
            try
            {
                GameScheduler.Instance.ScheduleNextGameTick("GravitasToolkit.BottlerAutoDrop", DropCallback, this);
                dropScheduled = true;
            }
            catch (Exception e)
            {
                Log.WarnOnce("BottlerAutoDrop.Schedule", e);
            }
        }

        private static void OnScheduledDrop(object data)
        {
            BottlerAutoDropper dropper = data as BottlerAutoDropper;
            if (dropper == null)
            {
                return;
            }
            dropper.dropScheduled = false;
            try
            {
                dropper.DropIfFull();
            }
            catch (Exception e)
            {
                Log.WarnOnce("BottlerAutoDrop.Drop", e);
            }
        }

        private void DropIfFull()
        {
            if (!autoDrop || !BottlerAutoDrop.IsActive || bottler == null || bottler.storage == null)
            {
                return;
            }
            // Ready is the state for "full and offered for pickup"; it is never entered while switched off.
            Bottler.Controller.Instance smi = bottler.smi;
            if (smi == null || smi.GetCurrentState() != smi.sm.operational.ready)
            {
                return;
            }
            // A Duplicant collecting it, or on the way to it, keeps it.
            if (bottler.worker != null)
            {
                return;
            }
            Storage storage = bottler.storage;
            dropScratch.Clear();
            foreach (GameObject item in storage.items)
            {
                if (item == null)
                {
                    continue;
                }
                Pickupable pickupable = item.GetComponent<Pickupable>();
                if (pickupable != null && pickupable.ReservedAmount > 0f)
                {
                    dropScratch.Clear();
                    return;
                }
                dropScratch.Add(item);
            }
            try
            {
                foreach (GameObject item in dropScratch)
                {
                    // The storage change moves the state machine back to "empty", whose handlers release
                    // the item from the building; release again in case it was not the one they saw.
                    GameObject dropped = storage.Drop(item);
                    Pickupable pickupable = dropped != null ? dropped.GetComponent<Pickupable>() : null;
                    if (pickupable != null)
                    {
                        bottler.ReleaseBottledPickupable(pickupable);
                    }
                }
            }
            finally
            {
                dropScratch.Clear();
            }
        }
    }
}
