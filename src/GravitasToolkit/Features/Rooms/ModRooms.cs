using System;
using System.Collections.Generic;
using Database;
using HarmonyLib;
using GravitasToolkit.Core;
using STRINGS;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>A room type added by one of this mod's features: marks it for the ambiguity prefix and holds its switch.</summary>
    internal sealed class ModRoomType : RoomType
    {
        /// <summary>Types this one upgrades (vanilla or this mod's): they give way to it when it is fully satisfied.</summary>
        public readonly RoomType[] upgradeOf;
        /// <summary>
        /// Between two unrelated types of this mod, a higher rank wins when it is fully met; between equal ranks the first
        /// registered that is fully met wins (RoomTypes.GetRoomType order). 0: Gallery (art is decor in many rooms);
        /// 1: the purpose rooms; 2: Museum (a deliberate art hall that nothing of this mod takes over).
        /// </summary>
        public readonly int rank;
        /// <summary>Whether the owning feature and the room's own option are on now.</summary>
        public readonly Func<bool> isOn;
        public bool enabled;
        /// <summary>The legend shows this type right after the first of these that is listed (the legend sort is by sortKey alone).</summary>
        public RoomType[] legendAfter;
        /// <summary>Optional: true when this type need not step aside for that vanilla type in this room.</summary>
        public Func<Room, RoomType, bool> ignoresVanilla;
        /// <summary>DLC that must be active in the current save for the legend to list this type, or null.</summary>
        public string requiredDlc;

        public ModRoomType(string id, string name, string description, string tooltip, string effect, RoomTypeCategory category,
            RoomConstraints.Constraint primary, RoomConstraints.Constraint[] additional, string[] effects, int sortKey,
            RoomType[] upgradeOf, int rank, Func<bool> isOn)
            : base(id, name, description, tooltip, effect, category, primary, additional,
                new RoomDetails.Detail[] { RoomDetails.SIZE, RoomDetails.BUILDING_COUNT },
                0, null, false, false, effects, sortKey)
        {
            this.upgradeOf = upgradeOf == null ? null : Array.FindAll(upgradeOf, t => t != null);
            this.rank = rank;
            this.isOn = isOn;
        }

        public bool Upgrades(RoomType other)
        {
            return upgradeOf != null && Array.IndexOf(upgradeOf, other) >= 0;
        }
    }

    /// <summary>
    /// What the room types of MoreRooms and GymSchedule share: their registration, how the game chooses between them
    /// and its own types, the overlay legend, switching them at run time, and the bonus-in-a-room component.
    ///
    /// Vanilla rooms are never taken over. The game picks a room's type in RoomTypes.GetRoomType: the first fully
    /// satisfied type that is not "ambiguous" with another (HasAmbiguousRoomType). These types are registered after
    /// the game's own, and a prefix on HasAmbiguousRoomType makes them (a) never make a vanilla type ambiguous and
    /// (b) step aside whenever the primary building of any vanilla type is in the cavity. So a cavity the game
    /// recognises keeps its type; only a Miscellaneous Room can become one of these, unless a type upgrades a
    /// vanilla one (the Private Washroom).
    ///
    /// Room types are registered at start-up (the Db is built once) by the features' RoomTypes constructor postfixes;
    /// switching one off at run time makes its constraint fail, and the affected rooms are re-evaluated at once.
    /// The patches here are installed once, by the first of those features that is installed.
    /// </summary>
    internal static class ModRooms
    {
        /// <summary>Set on generator prefabs at start-up while a type that counts generators is registered (prefab tags are not saved).</summary>
        internal static readonly Tag ManualGeneratorTag = TagManager.Create("GravitasToolkit_ManualGenerator");
        internal static readonly Tag OtherGeneratorTag = TagManager.Create("GravitasToolkit_Generator");

        private static readonly List<ModRoomType> registered = new List<ModRoomType>();
        /// <summary>Null until installed; then whether every shared patch applied.</summary>
        private static bool? installed;
        /// <summary>A registered type counts generators: tag them as buildings register.</summary>
        private static bool tagGenerators;

        internal static IReadOnlyList<ModRoomType> Registered => registered;

        /// <summary>Installs the shared patches through the first feature that asks; a later feature that finds them failed is marked broken too.</summary>
        internal static void Install(Feature owner)
        {
            if (installed == null)
            {
                bool ok = owner.PatchShared(typeof(ModRooms), AccessTools.Constructor(typeof(RoomTypes), new[] { typeof(ResourceSet) }),
                    "RoomTypes(ResourceSet)", prefix: nameof(RoomTypes_Ctor_Prefix));
                ok &= owner.PatchShared(typeof(ModRooms), AccessTools.Method(typeof(RoomTypes), nameof(RoomTypes.HasAmbiguousRoomType)),
                    "RoomTypes.HasAmbiguousRoomType", prefix: nameof(HasAmbiguousRoomType_Prefix));
                ok &= owner.PatchShared(typeof(ModRooms), AccessTools.Method(typeof(OverlayModes.Rooms), nameof(OverlayModes.Rooms.GetCustomLegendData)),
                    "OverlayModes.Rooms.GetCustomLegendData", postfix: nameof(RoomsLegend_Postfix));
                ok &= owner.PatchShared(typeof(ModRooms), AccessTools.Method(typeof(BuildingConfigManager), nameof(BuildingConfigManager.RegisterBuilding)),
                    "BuildingConfigManager.RegisterBuilding", postfix: nameof(RegisterBuilding_Postfix));
                installed = ok;
            }
            else if (installed == false)
            {
                owner.MarkBroken("the shared room patches could not be installed");
            }
        }

        // ---- Registration -----------------------------------------------------------------------------

        private static void RoomTypes_Ctor_Prefix()
        {
            registered.Clear();
            tagGenerators = false;
        }

        /// <summary>Adds a type to the game's list; call from a RoomTypes constructor postfix.</summary>
        internal static ModRoomType Register(RoomTypes types, ModRoomType type, bool countsGenerators = false)
        {
            types.Add(type);
            registered.Add(type);
            type.enabled = type.isOn();
            tagGenerators |= countsGenerators;
            return type;
        }

        private static void RegisterBuilding_Postfix(BuildingConfigManager __instance, IBuildingConfig config)
        {
            if (!tagGenerators)
            {
                return;
            }
            try
            {
                if (config == null || !__instance.configTable.TryGetValue(config, out BuildingDef def) || def == null || def.BuildingComplete == null)
                {
                    return;
                }
                GameObject go = def.BuildingComplete;
                if (go.GetComponent<ManualGenerator>() != null)
                {
                    go.AddTag(ManualGeneratorTag);
                }
                else if (go.GetComponent<Generator>() != null && go.GetComponent<ElectrobankDischarger>() == null)
                {
                    go.AddTag(OtherGeneratorTag);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ModRooms.RegisterBuilding", e);
            }
        }

        // ---- Constraints ------------------------------------------------------------------------------

        internal static RoomConstraints.Constraint MinSize(int cells)
        {
            return new RoomConstraints.Constraint(null, room => room.cavity.NumCells >= cells, 1,
                string.Format(ROOMS.CRITERIA.MINIMUM_SIZE.NAME, cells), string.Format(ROOMS.CRITERIA.MINIMUM_SIZE.DESCRIPTION, cells));
        }

        internal static RoomConstraints.Constraint MaxSize(int cells)
        {
            return new RoomConstraints.Constraint(null, room => room.cavity.NumCells <= cells, 1,
                string.Format(ROOMS.CRITERIA.MAXIMUM_SIZE.NAME, cells), string.Format(ROOMS.CRITERIA.MAXIMUM_SIZE.DESCRIPTION, cells));
        }

        internal static RoomConstraints.Constraint HasTagCount(Tag tag, int count, string name, string description)
        {
            return new RoomConstraints.Constraint(bc => bc.HasTag(tag), null, count, name, description);
        }

        internal static RoomConstraints.Constraint NoneWithTag(Tag tag, string name, string description)
        {
            return new RoomConstraints.Constraint(null, room => !AnyWithTag(room, tag), 1, name, description);
        }

        internal static bool AnyWithTag(Room room, Tag tag)
        {
            List<KPrefabID> buildings = room.buildings;
            for (int i = 0; i < buildings.Count; i++)
            {
                KPrefabID building = buildings[i];
                if (building != null && building.HasTag(tag))
                {
                    return true;
                }
            }
            return false;
        }

        // ---- Room type selection ----------------------------------------------------------------------

        private static bool HasAmbiguousRoomType_Prefix(Room room, RoomType suspected_type, RoomType potential_type, ref bool __result)
        {
            ModRoomType potential = potential_type as ModRoomType;
            ModRoomType suspected = suspected_type as ModRoomType;
            if (potential == null && suspected == null)
            {
                return true;
            }
            try
            {
                if (suspected == null)
                {
                    // A vanilla type only gives way to an upgrade of itself.
                    __result = potential.Upgrades(suspected_type)
                        && potential.isSatisfactory(room) == RoomType.RoomIdentificationResult.all_satisfied;
                }
                else if (potential == null)
                {
                    // One of ours steps aside for any vanilla type whose primary building is present (Neutral never counts).
                    __result = potential_type != Db.Get().RoomTypes.Neutral
                        && !suspected.Upgrades(potential_type)
                        && (suspected.ignoresVanilla == null || !suspected.ignoresVanilla(room, potential_type))
                        && potential_type.isSatisfactory(room) != RoomType.RoomIdentificationResult.primary_unsatisfied;
                }
                else if (potential.Upgrades(suspected))
                {
                    // Our own upgrades (Museum over Gallery, Bathhouse over Mud Room) win only when fully met.
                    __result = potential.isSatisfactory(room) == RoomType.RoomIdentificationResult.all_satisfied;
                }
                else if (suspected.Upgrades(potential))
                {
                    __result = false;
                }
                else
                {
                    // A higher rank wins only when it is fully met, so a room never drops to Miscellaneous because a
                    // few buildings of another type stand in it (two Refrigerators in a Gallery keep it a Gallery
                    // unless it also makes a whole Pantry).
                    __result = potential.rank > suspected.rank
                        && potential.isSatisfactory(room) == RoomType.RoomIdentificationResult.all_satisfied;
                }
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("ModRooms.HasAmbiguousRoomType", e);
                return true;
            }
        }

        // ---- Overlay legend ---------------------------------------------------------------------------

        /// <summary>
        /// The Rooms overlay legend sorts room types by sortKey with List.Sort, which is not stable and does not group by
        /// category: moves each of these types right after its anchor, and drops types that are switched off or whose DLC
        /// is not active in this save.
        /// </summary>
        private static void RoomsLegend_Postfix(List<LegendEntry> __result)
        {
            try
            {
                if (__result == null)
                {
                    return;
                }
                foreach (ModRoomType type in registered)
                {
                    int from = FindLegendEntry(__result, type);
                    if (from < 0)
                    {
                        continue;
                    }
                    LegendEntry entry = __result[from];
                    __result.RemoveAt(from);
                    if (!type.enabled || (type.requiredDlc != null && !Game.IsDlcActiveForCurrentSave(type.requiredDlc)))
                    {
                        continue;
                    }
                    int after = -1;
                    if (type.legendAfter != null)
                    {
                        foreach (RoomType anchor in type.legendAfter)
                        {
                            if (anchor != null && (after = FindLegendEntry(__result, anchor)) >= 0)
                            {
                                break;
                            }
                        }
                    }
                    __result.Insert(after < 0 ? Math.Min(from, __result.Count) : after + 1, entry);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ModRooms.Legend", e);
            }
        }

        private static int FindLegendEntry(List<LegendEntry> entries, RoomType type)
        {
            string prefix = type.Name + "\n";
            for (int i = 0; i < entries.Count; i++)
            {
                LegendEntry e = entries[i];
                if (e != null && e.name != null && e.name.StartsWith(prefix, StringComparison.Ordinal))
                {
                    return i;
                }
            }
            return -1;
        }

        // ---- Switching rooms on and off at run time ---------------------------------------------------

        /// <summary>Reads every type's switch; re-types the rooms that can change when one flipped. For OnActiveChanged and OnOptionsChanged.</summary>
        internal static void RefreshEnabled()
        {
            bool changed = false;
            foreach (ModRoomType type in registered)
            {
                bool enabled = type.isOn();
                changed |= enabled != type.enabled;
                type.enabled = enabled;
            }
            if (changed)
            {
                ReevaluateRooms();
            }
        }

        /// <summary>Re-types every room whose type can change with these switches. One-off, on an options change.</summary>
        private static void ReevaluateRooms()
        {
            if (Game.Instance == null || Game.Instance.roomProber == null)
            {
                return;
            }
            RoomTypes types = Db.Get().RoomTypes;
            List<CavityInfo> cavities = new List<CavityInfo>();
            foreach (Room room in Game.Instance.roomProber.rooms)
            {
                RoomType type = room.roomType;
                if (type == types.Neutral || type is ModRoomType || type == types.Latrine || type == types.PlumbedBathroom)
                {
                    cavities.Add(room.cavity);
                }
            }
            foreach (CavityInfo cavity in cavities)
            {
                Game.Instance.roomProber.UpdateRoom(cavity);
            }
        }

        // ---- Components: a bonus on a building while it stands in a given room ---------------------------

        /// <summary>A room bonus's status line; {0} in <paramref name="tooltip"/> is <paramref name="share"/> as a percentage when shown.</summary>
        internal static StatusItem MakeStatusItem(string id, string name, string tooltip, Func<float> share)
        {
            return new StatusItem(id, name, tooltip, "", StatusItem.IconType.Info, NotificationType.Neutral, false, OverlayModes.None.ID, 129022, false)
            {
                resolveTooltipCallback = (text, data) => string.Format(text, GameUtil.GetFormattedPercent(share() * 100f)),
            };
        }
    }

    /// <summary>
    /// Applies a bonus while the building stands in one of the given room types (this mod's or the game's), driven by
    /// the game's UpdateRoom event (sent to every building of a room when it is created, re-typed or removed). A bonus
    /// in a game room has no room switch to re-type the room, so it sets FollowsOptions and is refreshed through
    /// RefreshOptionBonuses when its option changes, which also gives every bonus its new strength. Not saved.
    /// </summary>
    [SkipSaveFileSerialization]
    internal abstract class RoomBonusBuilding : KMonoBehaviour
    {
        private static readonly Action<object, object> OnUpdateRoom = (component, data) => ((RoomBonusBuilding)component).UpdateRoom(data as Room);

        private static readonly HashSet<RoomBonusBuilding> spawned = new HashSet<RoomBonusBuilding>();

        private bool bonusOn;
        private Guid statusHandle;

        /// <summary>The bonus has a switch of its own besides the room type (a bonus in a game room).</summary>
        protected virtual bool FollowsOptions => false;

        /// <summary>Re-evaluates every bonus that follows an option, and the strength of those that apply; call when options change.</summary>
        internal static void RefreshOptionBonuses()
        {
            foreach (RoomBonusBuilding building in spawned)
            {
                if (building.FollowsOptions)
                {
                    building.Refresh();
                }
                if (building.bonusOn)
                {
                    building.Rescale();
                }
            }
        }

        /// <summary>For ForgetOnSceneLoad: a colony that is left destroys its buildings without OnCleanUp.</summary>
        internal static void ForgetColony() => spawned.Clear();

        protected override void OnSpawn()
        {
            base.OnSpawn();
            try
            {
                if (Init())
                {
                    Subscribe((int)GameHashes.UpdateRoom, OnUpdateRoom, this);
                    spawned.Add(this);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("ModRooms.BonusSpawn", e);
            }
        }

        protected override void OnCleanUp()
        {
            spawned.Remove(this);
            try
            {
                Set(false, null);
            }
            catch (Exception e)
            {
                Log.WarnOnce("ModRooms.BonusCleanUp", e);
            }
            base.OnCleanUp();
        }

        /// <summary>Finds the components it works on; false when this building cannot take the bonus.</summary>
        protected abstract bool Init();

        /// <summary>A type of this mod counts only while it is enabled; the caller need not check that.</summary>
        protected abstract bool IsBonusRoom(RoomType type);

        protected abstract void Apply(bool on);

        /// <summary>The bonus applies and its strength may have changed; for a bonus that copies its strength into the building.</summary>
        protected virtual void Rescale()
        {
        }

        protected abstract StatusItem GetStatusItem(RoomType type);

        private void Refresh()
        {
            if (Game.Instance != null && Game.Instance.roomProber != null)
            {
                UpdateRoom(Game.Instance.roomProber.GetRoomOfGameObject(gameObject));
            }
        }

        private void UpdateRoom(Room room)
        {
            try
            {
                RoomType type = room?.roomType;
                bool on = type != null && (!(type is ModRoomType modType) || modType.enabled) && IsBonusRoom(type);
                Set(on, type);
            }
            catch (Exception e)
            {
                Log.WarnOnce("ModRooms.BonusRoom", e);
            }
        }

        private void Set(bool on, RoomType type)
        {
            if (on == bonusOn)
            {
                return;
            }
            bonusOn = on;
            Apply(on);
            KSelectable selectable = GetComponent<KSelectable>();
            if (selectable == null)
            {
                return;
            }
            if (statusHandle != Guid.Empty)
            {
                selectable.RemoveStatusItem(statusHandle);
                statusHandle = Guid.Empty;
            }
            if (on)
            {
                statusHandle = selectable.AddStatusItem(GetStatusItem(type), this);
            }
        }
    }
    /// <summary>A room bonus that speeds up the building's work through the game's Workable efficiency boosts, which are not saved.</summary>
    [SkipSaveFileSerialization]
    internal abstract class EfficiencyRoomBonus : RoomBonusBuilding
    {
        protected Workable workable;

        /// <summary>Provider id of the boost on the Workable: unique per bonus; instance ids of support buildings never take these values in practice.</summary>
        protected abstract int BoostProviderId { get; }

        protected abstract string BoostName { get; }

        protected abstract float Bonus { get; }

        protected override void Apply(bool on)
        {
            if (on)
            {
                workable.AddEfficiencyBoost(BoostProviderId, BoostName, Bonus);
            }
            else
            {
                workable.RemoveEfficiencyBoost(BoostProviderId);
            }
        }

        protected override void Rescale()
        {
            Apply(false);
            Apply(true);
        }
    }
}
