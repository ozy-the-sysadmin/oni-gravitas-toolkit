using System;
using System.Collections.Generic;
using Klei.AI;
using KSerialization;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// A robot's booster slot, saved with the colony. Top-level class: the save file names components by
    /// type name, so this name and the field names must not change. A save loads without the mod: the game
    /// skips this component and the booster storage, and the installed booster, which is written into the
    /// robot's own carry storage while saving (see <see cref="RobotBoosters"/>), is dropped beside the robot.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class RobotBoosterSlot : KMonoBehaviour
    {
        /// <summary>The booster the player chose (prefab id), or Tag.Invalid.</summary>
        [Serialize]
        public Tag chosen = Tag.Invalid;

        /// <summary>The installed booster item, found again after loading.</summary>
        [Serialize]
        public Ref<KPrefabID> installedRef = new Ref<KPrefabID>();

        private static readonly Action<object, object> OnStorageChangeDelegate = (component, data) => ((RobotBoosterSlot)component).OnStorageChange();
        private static readonly Action<object, object> OnDiedDelegate = (component, data) => ((RobotBoosterSlot)component).OnDied();
        private static readonly Action<object, object> OnTagsChangedDelegate = (component, data) => ((RobotBoosterSlot)component).OnTagsChanged(data);
        private static readonly Action<object> TidyCallback = OnScheduledTidy;

        /// <summary>The robot does not fetch its own booster: it would carry it in the storage it empties at each errand.</summary>
        /// <summary>Made on each use, so its description is read after a translation has loaded.</summary>
        private static Chore.Precondition NotTheRobot => new Chore.Precondition
        {
            id = "GravitasToolkit_NotTheBoostedRobot",
            description = RobotBoosters.NotSelfDescription,
            fn = delegate(ref Chore.Precondition.Context context, object data)
            {
                return !ReferenceEquals(context.consumerState.gameObject, data);
            },
            canExecuteOnAnyThread = true,
        };

        private static readonly Tag[] ForbiddenTags = { GameTags.Assigned };

        private static StatusItem installedStatus;
        private static StatusItem awaitingStatus;

        // Filled in by the game when the component spawns.
#pragma warning disable CS0649
        [MyCmpGet]
        private KPrefabID prefabId;

        [MyCmpGet]
        private KSelectable selectable;
#pragma warning restore CS0649

        private Storage boosterStorage;
        private Storage carryStorage;
        private GameObject installed;
        private KPrefabID installedId;
        private int assigneeHandle = -1;
        private Action<object> onAssigneeChanged;
        private FetchChore fetchChore;
        private Tag fetchTag = Tag.Invalid;
        private BoosterEffect appliedEffect;
        private AttributeModifier appliedDrain;
        private Guid statusHandle = Guid.Empty;
        private StatusItem statusShown;
        private bool tidyScheduled;
        private GameObject savedItem;

        internal GameObject Installed => installed;

        internal bool Requesting => fetchChore != null;

        internal bool IsDead => prefabId != null && prefabId.HasTag(GameTags.Dead);

        /// <summary>The slot can be used here: the feature is on, the colony has boosters, and this robot takes some.</summary>
        internal bool Offered => RobotBoosters.IsActive && RobotBoosters.ContentAvailable && boosterStorage != null
            && prefabId != null && RobotBoosters.BoostersFor(prefabId.PrefabTag).Length != 0;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            carryStorage = GetComponent<Storage>();
            foreach (Storage storage in GetComponents<Storage>())
            {
                if (storage.storageID == RobotBoosters.BoosterStorageId)
                {
                    boosterStorage = storage;
                    break;
                }
            }
            if (carryStorage == boosterStorage)
            {
                carryStorage = null;
            }
            onAssigneeChanged = OnAssigneeChanged;
            try
            {
                RecoverAfterLoad();
            }
            catch (Exception e)
            {
                Log.WarnOnce("RobotBoosters.Load", e);
            }
            Subscribe((int)GameHashes.OnStorageChange, OnStorageChangeDelegate, this);
            Subscribe((int)GameHashes.Died, OnDiedDelegate, this);
            Subscribe((int)GameHashes.TagsChanged, OnTagsChangedDelegate, this);
            RobotBoosters.Live.Add(this);
            try
            {
                Refresh();
            }
            catch (Exception e)
            {
                Log.WarnOnce("RobotBoosters.Spawn", e);
            }
        }

        protected override void OnCleanUp()
        {
            RobotBoosters.Live.Remove(this);
            try
            {
                CancelRequest();
                Unwatch();
                if (prefabId != null)
                {
                    RobotBoosters.SetPerks(prefabId.InstanceID, null);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RobotBoosters.CleanUp", e);
            }
            base.OnCleanUp();
        }

        /// <summary>
        /// The booster was saved in the carry storage, which drops everything on load; take it back. Anything
        /// else in the booster storage (an older save's other storage, matched by position) is dropped.
        /// </summary>
        private void RecoverAfterLoad()
        {
            if (boosterStorage == null)
            {
                return;
            }
            KPrefabID saved = installedRef.Get();
            GameObject go = saved != null ? saved.gameObject : null;
            if (go != null && go.GetComponent<BionicUpgradeComponent>() != null)
            {
                Pickupable pickupable = go.GetComponent<Pickupable>();
                if (pickupable != null && pickupable.storage != null && pickupable.storage != boosterStorage)
                {
                    pickupable.storage.Drop(go);
                }
                if (!boosterStorage.items.Contains(go))
                {
                    boosterStorage.Store(go, true);
                }
                Adopt(go);
            }
            else
            {
                installedRef.Set(null);
            }
            DropStrays();
        }

        // ---- State ---------------------------------------------------------------------------------

        /// <summary>Checks the slot against the option, the choice and the robot, and fixes what differs.</summary>
        internal void Refresh()
        {
            if (boosterStorage == null || prefabId == null)
            {
                return;
            }
            bool active = RobotBoosters.IsActive && RobotBoosters.ContentAvailable;
            bool dead = prefabId.HasTag(GameTags.Dead);
            if (installed != null && !boosterStorage.items.Contains(installed))
            {
                Forget();
            }
            if (chosen.IsValid && !RobotBoosters.IsOffered(prefabId.PrefabTag, chosen))
            {
                chosen = Tag.Invalid;
            }
            if (active && installed != null)
            {
                if (installed.HasTag(GameTags.Assigned))
                {
                    // The player gave it to a Bionic Duplicant: let it go, and do not ask for another.
                    if (installed.PrefabID() == chosen)
                    {
                        chosen = Tag.Invalid;
                    }
                    DropInstalled();
                }
                else if (installed.PrefabID() != chosen)
                {
                    DropInstalled();
                }
            }
            BoosterEffect wanted = chosen.IsValid ? RobotBoosters.GetEffect(chosen) : null;
            bool request = active && !dead && installed == null && wanted != null && !prefabId.HasTag(GameTags.Stored);
            if (fetchChore != null && (!request || fetchTag != chosen))
            {
                CancelRequest();
            }
            if (request && fetchChore == null)
            {
                StartRequest(wanted);
            }
            Apply(active && !dead && installed != null ? RobotBoosters.GetEffect(installed.PrefabID()) : null);
            UpdateStatus(active);
            RobotBoosterSideScreen.RefreshIfShowing(this);
        }

        /// <summary>The side screen's choice: a second click on the chosen booster clears it.</summary>
        internal void Choose(Tag booster)
        {
            chosen = chosen == booster ? Tag.Invalid : booster;
            Refresh();
        }

        private void Adopt(GameObject go)
        {
            Unwatch();
            installed = go;
            installedId = go.GetComponent<KPrefabID>();
            installedRef.Set(installedId);
            if (installedId != null)
            {
                assigneeHandle = installedId.Subscribe((int)GameHashes.AssigneeChanged, onAssigneeChanged);
            }
        }

        private void Forget()
        {
            Unwatch();
            installed = null;
            installedId = null;
            installedRef.Set(null);
        }

        private void Unwatch()
        {
            if (assigneeHandle != -1)
            {
                if (installedId != null)
                {
                    installedId.Unsubscribe(assigneeHandle);
                }
                assigneeHandle = -1;
            }
        }

        private void DropInstalled()
        {
            GameObject go = installed;
            Forget();
            if (go != null && boosterStorage.items.Contains(go))
            {
                boosterStorage.Drop(go);
            }
        }

        private void DropStrays()
        {
            List<GameObject> items = boosterStorage.items;
            for (int i = items.Count - 1; i >= 0; i--)
            {
                if (i < items.Count && items[i] != installed)
                {
                    boosterStorage.Drop(items[i]);
                }
            }
        }

        // ---- Events --------------------------------------------------------------------------------

        // Fires for every storage of the robot (carrying too), so it only looks at the booster storage's count.
        // A delivery arrives inside FetchAreaChore, which still uses the item afterwards: act on the next tick.
        private void OnStorageChange()
        {
            if (boosterStorage == null || tidyScheduled || GameScheduler.Instance == null)
            {
                return;
            }
            List<GameObject> items = boosterStorage.items;
            if (installed != null ? (items.Count == 1 && items[0] == installed) : items.Count == 0)
            {
                return;
            }
            tidyScheduled = true;
            GameScheduler.Instance.ScheduleNextGameTick("GravitasToolkit.RobotBooster", TidyCallback, this);
        }

        private static void OnScheduledTidy(object data)
        {
            RobotBoosterSlot slot = data as RobotBoosterSlot;
            if (slot == null)
            {
                return;
            }
            slot.tidyScheduled = false;
            try
            {
                slot.Tidy();
            }
            catch (Exception e)
            {
                Log.WarnOnce("RobotBoosters.Delivery", e);
            }
        }

        /// <summary>Takes a delivered booster as the installed one, drops anything else, then refreshes.</summary>
        private void Tidy()
        {
            if (boosterStorage == null)
            {
                return;
            }
            if (installed != null && !boosterStorage.items.Contains(installed))
            {
                Forget();
            }
            if (installed == null)
            {
                foreach (GameObject item in boosterStorage.items)
                {
                    if (item != null && item.PrefabID() == chosen && !item.HasTag(GameTags.Assigned))
                    {
                        Adopt(item);
                        break;
                    }
                }
            }
            DropStrays();
            Refresh();
        }

        private void OnDied()
        {
            try
            {
                DropInstalled();
                Refresh();
            }
            catch (Exception e)
            {
                Log.WarnOnce("RobotBoosters.Died", e);
            }
        }

        // A Rover revived by the RoverRecharge feature loses its Dead tag; a robot loaded into a rocket gets Stored.
        private void OnTagsChanged(object data)
        {
            try
            {
                if (data is Boxed<TagChangedEventData> boxed)
                {
                    Tag tag = boxed.value.tag;
                    if (tag == GameTags.Dead || tag == GameTags.Stored)
                    {
                        Refresh();
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("RobotBoosters.Tags", e);
            }
        }

        private void OnAssigneeChanged(object data)
        {
            try
            {
                Refresh();
            }
            catch (Exception e)
            {
                Log.WarnOnce("RobotBoosters.Assignee", e);
            }
        }

        // ---- Delivery ------------------------------------------------------------------------------

        /// <summary>One booster of the chosen kind, not assigned to a Bionic Duplicant, brought by anyone but this robot.</summary>
        private void StartRequest(BoosterEffect effect)
        {
            fetchChore = new FetchChore(Db.Get().ChoreTypes.EquipmentFetch, boosterStorage, effect.Mass,
                new HashSet<Tag> { effect.Id }, FetchChore.MatchCriteria.MatchID, Tag.Invalid,
                ForbiddenTags, null, true, OnFetchComplete, null, null, Operational.State.None);
            fetchChore.allowMultifetch = false;
            fetchChore.AddPrecondition(NotTheRobot, gameObject);
            fetchTag = effect.Id;
        }

        private void CancelRequest()
        {
            if (fetchChore != null)
            {
                FetchChore chore = fetchChore;
                fetchChore = null;
                fetchTag = Tag.Invalid;
                // A Duplicant already carrying the booster drops it (FetchAreaChore stops when its only delivery is cancelled).
                chore.Cancel("RobotBoosterSlot.CancelRequest");
            }
        }

        private void OnFetchComplete(Chore chore)
        {
            if (chore == fetchChore)
            {
                fetchChore = null;
                fetchTag = Tag.Invalid;
            }
        }

        // ---- Effect --------------------------------------------------------------------------------

        private void Apply(BoosterEffect effect)
        {
            float drain = effect != null ? RobotBoosters.BatteryDrainFraction : 0f;
            float drainValue = effect != null ? -BatteryDrainRate(out _) * drain : 0f;
            if (effect == appliedEffect && (appliedDrain == null ? drainValue == 0f : appliedDrain.Value == drainValue))
            {
                return;
            }
            Attributes attributes = gameObject.GetAttributes();
            if (appliedEffect != null)
            {
                foreach (AttributeModifier modifier in appliedEffect.Modifiers)
                {
                    attributes.Remove(modifier);
                }
            }
            if (appliedDrain != null)
            {
                attributes.Remove(appliedDrain);
                appliedDrain = null;
            }
            appliedEffect = effect;
            if (effect != null)
            {
                foreach (AttributeModifier modifier in effect.Modifiers)
                {
                    attributes.Add(modifier);
                }
                if (drainValue != 0f)
                {
                    BatteryDrainRate(out string deltaAttribute);
                    appliedDrain = new AttributeModifier(deltaAttribute, drainValue, effect.Name);
                    attributes.Add(appliedDrain);
                }
            }
            RobotBoosters.SetPerks(prefabId.InstanceID, effect != null && effect.Perks.Length != 0 ? effect.Perks : null);
        }

        /// <summary>The robot's base battery use in J/s (its trait's), and the attribute that drives it.</summary>
        private float BatteryDrainRate(out string deltaAttribute)
        {
            Tag robot = prefabId.PrefabTag;
            if (robot == ScoutRoverConfig.ID)
            {
                deltaAttribute = Db.Get().Amounts.InternalChemicalBattery.deltaAttribute.Id;
                return TUNING.ROBOTS.SCOUTBOT.BATTERY_DEPLETION_RATE;
            }
            if (robot == MorbRoverConfig.ID)
            {
                deltaAttribute = Db.Get().Amounts.InternalBioBattery.deltaAttribute.Id;
                return TUNING.ROBOTS.MORBBOT.BATTERY_DEPLETION_RATE;
            }
            if (robot == FetchDroneConfig.ID)
            {
                deltaAttribute = Db.Get().Amounts.InternalElectroBank.deltaAttribute.Id;
                return TUNING.ROBOTS.FETCHDRONE.BATTERY_DEPLETION_RATE;
            }
            deltaAttribute = null;
            return 0f;
        }

        // ---- Status --------------------------------------------------------------------------------

        private void UpdateStatus(bool active)
        {
            StatusItem wanted = null;
            if (active && installed != null && !IsDead)
            {
                wanted = InstalledStatus;
            }
            else if (fetchChore != null)
            {
                wanted = AwaitingStatus;
            }
            if (wanted == statusShown || selectable == null)
            {
                return;
            }
            if (statusHandle != Guid.Empty)
            {
                statusHandle = selectable.RemoveStatusItem(statusHandle);
            }
            statusShown = wanted;
            if (wanted != null)
            {
                statusHandle = selectable.AddStatusItem(wanted, this);
            }
        }

        private static StatusItem InstalledStatus
        {
            get
            {
                if (installedStatus == null)
                {
                    installedStatus = new StatusItem("GravitasToolkit_RobotBoosterInstalled", RobotBoosters.StatusInstalledName,
                        RobotBoosters.StatusInstalledTooltip, "", StatusItem.IconType.Info, NotificationType.Neutral, false,
                        default(HashedString));
                    installedStatus.resolveStringCallback = ResolveStatus;
                }
                return installedStatus;
            }
        }

        private static StatusItem AwaitingStatus
        {
            get
            {
                if (awaitingStatus == null)
                {
                    awaitingStatus = new StatusItem("GravitasToolkit_RobotBoosterAwaiting", RobotBoosters.StatusAwaitingName,
                        RobotBoosters.StatusAwaitingTooltip, "", StatusItem.IconType.Info, NotificationType.Neutral, false,
                        default(HashedString));
                    awaitingStatus.resolveStringCallback = ResolveStatus;
                }
                return awaitingStatus;
            }
        }

        private static string ResolveStatus(string text, object data)
        {
            RobotBoosterSlot slot = data as RobotBoosterSlot;
            if (slot == null)
            {
                return text;
            }
            Tag booster = slot.installed != null ? slot.installed.PrefabID() : slot.chosen;
            BoosterEffect effect = booster.IsValid ? RobotBoosters.GetEffect(booster) : null;
            if (effect == null)
            {
                return text;
            }
            text = text.Replace("{Booster}", effect.Name);
            if (text.Contains("{Effects}"))
            {
                text = text.Replace("{Effects}", effect.Describe(slot.gameObject));
            }
            return text;
        }

        // ---- Saving --------------------------------------------------------------------------------

        /// <summary>Puts the installed booster in the carry storage's item list for the save; true when moved.</summary>
        internal bool MoveToCarryStorageForSave()
        {
            savedItem = null;
            if (installed == null || boosterStorage == null || carryStorage == null || !boosterStorage.items.Contains(installed))
            {
                return false;
            }
            boosterStorage.items.Remove(installed);
            carryStorage.items.Add(installed);
            savedItem = installed;
            return true;
        }

        internal void MoveBackAfterSave()
        {
            GameObject go = savedItem;
            savedItem = null;
            if (go == null)
            {
                return;
            }
            carryStorage.items.Remove(go);
            if (!boosterStorage.items.Contains(go))
            {
                boosterStorage.items.Add(go);
            }
        }
    }
}
