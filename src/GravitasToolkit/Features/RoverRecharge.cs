using System;
using System.Collections.Generic;
using HarmonyLib;
using KSerialization;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Spaced Out with the Bionic Booster Pack: Rovers take Power Banks.
    ///
    /// In the base game a Rover (ScoutRover) runs on an internal battery (InternalChemicalBattery,
    /// 180 kJ, -30 J/s: 10 cycles) that cannot be recharged outside its module; at 0 the battery monitor
    /// kills it (RobotBatteryMonitor.deadBattery -> DeathMonitor.Kill) and it stays on the floor, dead,
    /// until deconstructed. The Flydo, by contrast, is fed Power Banks by Duplicants (ManualDeliveryKG,
    /// RepairFetch errand) and comes back to life when one arrives.
    ///
    /// With the feature on, a Rover whose battery is at or below its low-battery mark (20%), or that has
    /// shut down, asks for one charged Power Bank with a RepairFetch errand of its own, like the Flydo's.
    /// The bank is delivered into a small hidden storage added to the Rover; its charge goes into the
    /// battery joule for joule (the game shows both in joules), and the bank is spent the way the Flydo
    /// spends it (Electrobank.RemovePower with drop: a rechargeable bank becomes an empty one on the
    /// floor, a disposable one is used up). A shut-down Rover is brought back to life: death state,
    /// Dead tag, robot AI, battery monitor and animation are reset to an ordinary living Rover.
    /// Atomic (self-charging) banks are never requested. Each Rover has an Enable/Disable Delivery
    /// button, saved with the colony.
    ///
    /// Rovers cannot run the errand themselves (RepairFetch is in the Tidying group, which robots
    /// cannot do), so a Rover alone on another asteroid needs a Duplicant or a Flydo to bring the bank.
    /// The Biobot is left alone: its battery is a different, pathogen-fed one, and the game queues its
    /// deconstruction as soon as it dies.
    /// </summary>
    [FeatureInfo(FeatureCategory.Robots, "building:ScoutRover|sprite:ic_rocket", Tags = FeatureTags.ChangesBalance, Dlc = FeatureDlc.SpacedOut | FeatureDlc.BionicBooster, Summary = "A Rover whose battery runs low asks for a Power Bank, and a Duplicant or Flydo brings one.", Stage = FeatureStage.Alpha)]
    internal sealed class RoverRecharge : Feature
    {
        internal static LocString StatusName = "Awaiting Power Bank";
        internal static LocString StatusTooltip = "A Duplicant will bring a Power Bank on a Repair Supply errand. Its charge goes into this Rover's battery\n\nA Rover that has shut down starts working again when the Power Bank arrives";

        internal const string ButtonIcon = "action_move_to_storage";
        internal static LocString DisableText = "Disable Delivery";
        internal static LocString DisableTooltip = "Do not bring Power Banks to this Rover\n\nIts battery runs down and it shuts down when the battery is empty";
        internal static LocString EnableText = "Enable Delivery";
        internal static LocString EnableTooltip = "Bring a Power Bank to this Rover when its battery is low or empty\n\nThe Power Bank's charge goes into the battery, and a Rover that has shut down starts working again";

        /// <summary>storageID of the storage added to the Rover; the game's own carry storage is found first by GetComponent.</summary>
        internal static readonly Tag BankStorageId = new Tag("GravitasToolkit_RoverPowerBank");

        internal static readonly List<RoverPowerBankUser> Live = new List<RoverPowerBankUser>();

        private static RoverRecharge instance;

        public RoverRecharge()
        {
            instance = this;
        }

        public override string Id => "RoverRecharge";

        public override bool IsWanted(Options options) => options.RoverRecharge;

        internal static bool IsActive => instance != null && instance.Active;

        /// <summary>Power Banks exist only with the Bionic Booster Pack active in this colony.</summary>
        internal static bool BanksAvailable => Game.Instance != null && Game.IsDlcActiveForCurrentSave(DlcManager.DLC3_ID);

        protected override void InstallPatches()
        {
            // Spawned objects are destroyed without OnCleanUp when the colony is left.
            ForgetOnSceneLoad(Live.Clear);
            Postfix(AccessTools.Method(typeof(ScoutRoverConfig), nameof(ScoutRoverConfig.CreatePrefab)),
                nameof(CreatePrefab_Postfix), "ScoutRoverConfig.CreatePrefab");
        }

        protected override void OnActiveChanged()
        {
            for (int i = Live.Count - 1; i >= 0; i--)
            {
                try
                {
                    Live[i].Refresh();
                }
                catch (Exception e)
                {
                    Log.WarnOnce("RoverRecharge.ActiveChanged", e);
                }
            }
            GameObject selected = SelectTool.Instance != null && SelectTool.Instance.selected != null
                ? SelectTool.Instance.selected.gameObject
                : null;
            if (selected != null && Game.Instance != null && selected.GetComponent<RoverPowerBankUser>() != null)
            {
                Game.Instance.userMenu.Refresh(selected);
            }
        }

        // Installed only when the option is on at start-up (turning it on needs a restart; turned off in game,
        // the parts stay inert until then): a storage added to live Rovers later would break the order in which
        // saves match a Rover's storages, which RobotBoosters also extends. The storage is
        // added after BaseRoverConfig's carry storage, so GetComponent<Storage> (RobotAi's DropAll, carrying)
        // still finds that one; a save loaded without the mod skips this second storage by position.
        private static void CreatePrefab_Postfix(GameObject __result)
        {
            try
            {
                if (__result == null)
                {
                    return;
                }
                Storage storage = __result.AddComponent<Storage>();
                storage.storageID = BankStorageId;
                storage.capacityKg = 40f;
                storage.showInUI = false;
                storage.allowItemRemoval = false;
                storage.storageFilters = new List<Tag> { GameTags.ChargedPortableBattery };
                storage.SetDefaultStoredItemModifiers(new List<Storage.StoredItemModifier>
                {
                    Storage.StoredItemModifier.Hide,
                    Storage.StoredItemModifier.Insulate,
                });
                __result.AddOrGet<RoverPowerBankUser>();
            }
            catch (Exception e)
            {
                Log.WarnOnce("RoverRecharge.CreatePrefab", e);
            }
        }
    }

    /// <summary>
    /// Per-Rover Power Bank handling, saved with the colony. Top-level class: the save file names
    /// components by type name, so this name and the field name must not change. A save loads without
    /// the mod: the game skips this component and the extra storage, and the request is a chore that
    /// is never saved, so a Rover revived by it is an ordinary Rover.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class RoverPowerBankUser : KMonoBehaviour, ISim4000ms
    {
        /// <summary>The player lets Power Banks be brought to this Rover. On for new Rovers and older colonies.</summary>
        [Serialize]
        public bool deliveryEnabled = true;

        private const float RequestKg = 20f;

        private static readonly Tag[] ForbiddenBanks = { new Tag(SelfChargingElectrobankConfig.ID) };

        private static StatusItem awaitingStatus;

        private static readonly Action<object, object> OnRefreshUserMenuDelegate = (component, data) => ((RoverPowerBankUser)component).OnRefreshUserMenu();
        private static readonly Action<object, object> OnStorageChangeDelegate = (component, data) => ((RoverPowerBankUser)component).OnStorageChange();        private static readonly Action<object> ConsumeCallback = OnScheduledConsume;

        // Filled in by the game when the component spawns.
#pragma warning disable CS0649
        [MyCmpGet]
        private KPrefabID prefabId;

        [MyCmpGet]
        private KSelectable selectable;

        [MyCmpGet]
        private Deconstructable deconstructable;
#pragma warning restore CS0649

        private Storage bankStorage;
        private FetchChore fetchChore;
        private Guid statusHandle = Guid.Empty;
        private bool consumeScheduled;

        private static StatusItem AwaitingStatus
        {
            get
            {
                if (awaitingStatus == null)
                {
                    awaitingStatus = new StatusItem("GravitasToolkit_RoverAwaitingPowerBank", RoverRecharge.StatusName, RoverRecharge.StatusTooltip,
                        "", StatusItem.IconType.Info, NotificationType.Neutral, false, default(HashedString));
                }
                return awaitingStatus;
            }
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            foreach (Storage storage in GetComponents<Storage>())
            {
                if (storage.storageID == RoverRecharge.BankStorageId)
                {
                    bankStorage = storage;
                    break;
                }
            }
            Subscribe((int)GameHashes.RefreshUserMenu, OnRefreshUserMenuDelegate, this);
            // Both storages announce changes on the Rover itself.
            Subscribe((int)GameHashes.OnStorageChange, OnStorageChangeDelegate, this);
            RoverRecharge.Live.Add(this);
        }

        protected override void OnCleanUp()
        {
            RoverRecharge.Live.Remove(this);
            try
            {
                CancelRequest();
            }
            catch (Exception e)
            {
                Log.WarnOnce("RoverRecharge.CleanUp", e);
            }
            base.OnCleanUp();
        }

        public void Sim4000ms(float dt)
        {
            try
            {
                Refresh();
            }
            catch (Exception e)
            {
                Log.WarnOnce("RoverRecharge.Check", e);
            }
        }

        /// <summary>Uses a bank that is waiting in the storage, then opens or closes the request as needed.</summary>
        internal void Refresh()
        {
            if (bankStorage == null || prefabId == null)
            {
                return;
            }
            if (bankStorage.Count > 0)
            {
                if (RoverRecharge.IsActive)
                {
                    TryConsume();
                }
                else
                {
                    // Nothing is lost when the option is turned off with a bank on its way in.
                    bankStorage.DropAll();
                }
            }
            bool want = RoverRecharge.IsActive
                && deliveryEnabled
                && bankStorage.Count == 0
                && !prefabId.HasTag(GameTags.Stored)
                && (deconstructable == null || !deconstructable.IsMarkedForDeconstruction())
                && RoverRecharge.BanksAvailable
                && NeedsCharge();
            if (want && fetchChore == null)
            {
                StartRequest();
            }
            else if (!want && fetchChore != null)
            {
                CancelRequest();
            }
        }

        private bool NeedsCharge()
        {
            if (prefabId.HasTag(GameTags.Dead) || IsDying())
            {
                return true;
            }
            RobotBatteryMonitor.Instance battery = gameObject.GetSMI<RobotBatteryMonitor.Instance>();
            if (battery == null || battery.amountInstance == null)
            {
                return false;
            }
            float threshold = battery.def != null ? battery.def.lowBatteryWarningPercent : 0.2f;
            return battery.amountInstance.value <= battery.amountInstance.GetMax() * threshold;
        }

        private bool IsDying()
        {
            DeathMonitor.Instance death = gameObject.GetSMI<DeathMonitor.Instance>();
            return death != null && death.IsInsideState(death.sm.dying_creature);
        }

        /// <summary>The Flydo's request (RepairFetch, one charged bank), owned here rather than by a ManualDeliveryKG so nothing of it is saved.</summary>
        private void StartRequest()
        {
            fetchChore = new FetchChore(Db.Get().ChoreTypes.RepairFetch, bankStorage, RequestKg,
                new HashSet<Tag> { GameTags.ChargedPortableBattery }, FetchChore.MatchCriteria.MatchTags, Tag.Invalid,
                ForbiddenBanks, null, true, OnFetchComplete, null, null, Operational.State.None);
            fetchChore.allowMultifetch = false;
            if (selectable != null && statusHandle == Guid.Empty)
            {
                statusHandle = selectable.AddStatusItem(AwaitingStatus, this);
            }
        }

        private void CancelRequest()
        {
            if (fetchChore != null)
            {
                FetchChore chore = fetchChore;
                fetchChore = null;
                chore.Cancel("RoverPowerBankUser.CancelRequest");
            }
            HideStatus();
        }

        private void HideStatus()
        {
            if (statusHandle != Guid.Empty)
            {
                if (selectable != null)
                {
                    selectable.RemoveStatusItem(statusHandle);
                }
                statusHandle = Guid.Empty;
            }
        }

        private void OnFetchComplete(Chore chore)
        {
            if (chore == fetchChore)
            {
                fetchChore = null;
                HideStatus();
            }
        }

        // The bank arrives inside FetchAreaChore's delivery, which still uses it afterwards (FetchAreaEnd):
        // spend it on the next frame rather than inside the Store call.
        private void OnStorageChange()
        {
            if (consumeScheduled || bankStorage == null || bankStorage.Count == 0 || GameScheduler.Instance == null)
            {
                return;
            }
            consumeScheduled = true;
            GameScheduler.Instance.ScheduleNextGameTick("GravitasToolkit.RoverPowerBank", ConsumeCallback, this);
        }

        private static void OnScheduledConsume(object data)
        {
            RoverPowerBankUser user = data as RoverPowerBankUser;
            if (user == null)
            {
                return;
            }
            user.consumeScheduled = false;
            try
            {
                user.Refresh();
            }
            catch (Exception e)
            {
                Log.WarnOnce("RoverRecharge.Consume", e);
            }
        }

        /// <summary>
        /// Moves the stored banks' charge into the battery, as much as fits, and spends them like the
        /// Flydo does. Whatever is left of a bank (charge that did not fit, an emptied bank that is kept)
        /// is dropped at the Rover.
        /// </summary>
        private void TryConsume()
        {
            bool dead = prefabId.HasTag(GameTags.Dead);
            if (!dead && IsDying())
            {
                // The death animation is still playing; revive once it is over (next check).
                return;
            }
            RobotBatteryMonitor.Instance battery = gameObject.GetSMI<RobotBatteryMonitor.Instance>();
            Klei.AI.AmountInstance amount =battery != null ? battery.amountInstance : null;
            if (amount == null)
            {
                bankStorage.DropAll();
                return;
            }
            // A dead Rover's battery is empty whatever the amount reads (it is not watched once dead).
            float current = dead ? 0f : amount.value;
            float max = amount.GetMax();
            float gained = 0f;
            for (int i = bankStorage.items.Count - 1; i >= 0; i--)
            {
                if (i >= bankStorage.items.Count)
                {
                    continue;
                }
                GameObject go = bankStorage.items[i];
                if (go == null)
                {
                    continue;
                }
                Electrobank bank = go.GetComponent<Electrobank>();
                if (bank != null)
                {
                    float take = Mathf.Min(bank.Charge, Mathf.Max(0f, max - current - gained));
                    if (take > 0f)
                    {
                        bank.RemovePower(take, true);
                        gained += take;
                    }
                }
                // A spent disposable bank has removed itself; a rechargeable one was swapped for an empty
                // bank outside the storage.
                if (bankStorage.items.Contains(go))
                {
                    bankStorage.Drop(go);
                }
            }
            if (gained <= 0f)
            {
                return;
            }
            amount.SetValue(current + gained);
            if (PopFXManager.Instance != null)
            {
                PopFXManager.Instance.SpawnFX(PopFXManager.Instance.sprite_Plus, GameUtil.GetFormattedJoules(gained), transform);
            }
            if (dead)
            {
                Revive(battery);
            }
        }

        /// <summary>Undoes what RobotBatteryMonitor.deadBattery, DeathMonitor and RobotAi.dead did, in that order of dependency.</summary>
        private void Revive(RobotBatteryMonitor.Instance battery)
        {
            if (deconstructable != null && deconstructable.IsMarkedForDeconstruction())
            {
                deconstructable.CancelDeconstruction();
            }
            DeathMonitor.Instance death = gameObject.GetSMI<DeathMonitor.Instance>();
            if (death != null)
            {
                // Clear the cause first: DeathMonitor.alive leaves for dying_creature while it is set.
                death.sm.death.Set(null, death);
                death.GoTo(death.sm.alive);
            }
            prefabId.RemoveTag(GameTags.Dead);
            prefabId.RemoveTag(GameTags.Corpse);
            RobotAi.Instance ai = gameObject.GetSMI<RobotAi.Instance>();
            if (ai != null)
            {
                // Leaving RobotAi.dead restarts the brain, disables the Deconstructable component and stops the
                // dead-fall monitor. Its Deconstruct menu button stays, as on any living Rover (the component is
                // spawned, and its handlers subscribed, while disabled).
                ai.GoTo(ai.sm.alive);
            }
            if (battery != null)
            {
                battery.GoTo(battery.sm.drainingStates);
            }
            KBatchedAnimController anim = GetComponent<KBatchedAnimController>();
            if (anim != null)
            {
                anim.Play("idle_loop", KAnim.PlayMode.Loop);
            }
            if (Game.Instance != null)
            {
                Game.Instance.userMenu.Refresh(gameObject);
            }
        }

        private void OnRefreshUserMenu()
        {
            try
            {
                if (!RoverRecharge.IsActive || Game.Instance == null || !RoverRecharge.BanksAvailable
                    || prefabId == null || prefabId.HasTag(GameTags.Stored))
                {
                    return;
                }
                KIconButtonMenu.ButtonInfo button = deliveryEnabled
                    ? new KIconButtonMenu.ButtonInfo(RoverRecharge.ButtonIcon, RoverRecharge.DisableText, () => SetDelivery(false),
                        tooltipText: RoverRecharge.DisableTooltip)
                    : new KIconButtonMenu.ButtonInfo(RoverRecharge.ButtonIcon, RoverRecharge.EnableText, () => SetDelivery(true),
                        tooltipText: RoverRecharge.EnableTooltip);
                // AddButton wraps the click so that the menu is refreshed afterwards.
                Game.Instance.userMenu.AddButton(gameObject, button);
            }
            catch (Exception e)
            {
                Log.WarnOnce("RoverRecharge.UserMenu", e);
            }
        }

        private void SetDelivery(bool value)
        {
            try
            {
                deliveryEnabled = value;
                Refresh();
            }
            catch (Exception e)
            {
                Log.WarnOnce("RoverRecharge.Toggle", e);
            }
        }
    }
}
