using System;
using System.Collections.Generic;
using Database;
using HarmonyLib;
using Klei.AI;
using GravitasToolkit.Core;
using TUNING;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The second set of rooms: Museum, Pantry, Substation, Locker Room, Mud Room, Bathhouse, Gym and Service Bay.
    /// Each rewards something the game already measures elsewhere (morale, rot rate, battery leak, suit wear, work
    /// speed, attribute experience), by a bounded amount, and only for buildings or Duplicants in that room.
    /// Every bonus is driven by the game's room events (UpdateRoom on the room's buildings) or by the moment of use
    /// (a shower finished, a suit taken off, a lubrication); nothing scans periodically. Nothing is saved.
    /// </summary>
    internal sealed partial class MoreRooms
    {
        // ---- Player-facing text ---------------------------------------------------------------------
        private static LocString MuseumName = "Museum";
        private static LocString MuseumDescription = "A hall of fine art, curated to the highest standard.\n\nPassing through a Museum will raise the Morale of Duplicants more than a Gallery or Park.";
        private static LocString MuseumTooltip = "Passing through a Museum will raise the Morale of Duplicants. It replaces a Park or Gallery bonus; a Museum and a Nature Reserve replace each other";
        private static LocString MuseumEffect = "- Morale bonus";
        private static LocString MuseumArtworksName = "Four finished artworks";
        private static LocString MuseumArtworksDescription = "Requires four or more completed sculptures or paintings";
        private static LocString MuseumMasterpiecesName = "Two masterpieces";
        private static LocString MuseumMasterpiecesDescription = "Requires two or more artworks of the highest quality";
        private static LocString MuseumEffectName = "Museum";
        private static LocString MuseumEffectTooltip = "This Duplicant recently passed through a Museum";

        private static LocString PantryName = "Pantry";
        private static LocString PantryDescription = "A cool, orderly room set aside for storing food.\n\nFood kept in a Pantry's Refrigerators and Ration Boxes spoils more slowly.";
        private static LocString PantryTooltip = "Food stored in a Pantry's Refrigerators and Ration Boxes spoils more slowly";
        private static LocString PantryEffect = "- Slower food spoilage";
        private static LocString PantryStoragesName = "Two food storages";
        private static LocString PantryStoragesDescription = "Requires two or more Refrigerators or Ration Boxes";
        private static LocString NoCookingName = "No cooking stations";
        private static LocString NoCookingDescription = "Cannot contain cooking stations";
        private static LocString PantryStatusTooltip = "This storage is in a Pantry\n\nFood stored here spoils {0} slower";
        private static LocString PantryModifierName = "Pantry";

        private static LocString SubstationName = "Substation";
        private static LocString SubstationDescription = "A room set aside for storing power, away from the generators that make it.\n\nBatteries in a Substation lose less charge over time.";
        private static LocString SubstationTooltip = "Batteries in a Substation lose less charge over time";
        private static LocString SubstationEffect = "- Less battery self-discharge";
        private static LocString SubstationBatteriesName = "Two batteries";
        private static LocString SubstationBatteriesDescription = "Requires two or more batteries (transformers do not count)";
        private static LocString NoGeneratorsName = "No generators";
        private static LocString NoGeneratorsDescription = "Cannot contain generators. Power Bank dischargers and transformers are allowed";
        private static LocString SubstationStatusTooltip = "This battery is in a Substation\n\nIt loses {0} less charge over time";

        private static LocString LockerRoomName = "Locker Room";
        private static LocString LockerRoomDescription = "A changing room where suits are taken off, checked and stowed.\n\nSuits taken off in a Locker Room lose less durability.";
        private static LocString LockerRoomTooltip = "Suits taken off in a Locker Room lose less durability for the time they were worn";
        private static LocString LockerRoomEffect = "- Suit durability bonus";
        private static LocString SuitDocksName = "Two suit docks";
        private static LocString SuitDocksDescription = "Requires two or more Exosuit, Jet Suit, Lead Suit or Oxygen Mask docks";
        private static LocString CheckpointName = "Checkpoint";
        private static LocString CheckpointDescription = "Requires an Exosuit, Jet Suit, Lead Suit or Oxygen Mask Checkpoint";

        private static LocString MudRoomName = "Mud Room";
        private static LocString MudRoomDescription = "An entrance room where Duplicants clean up before coming inside.\n\nDuplicants wash faster at wash stations and Ore Scrubbers in a Mud Room.";
        private static LocString MudRoomTooltip = "Duplicants wash faster at wash stations and Ore Scrubbers in a Mud Room";
        private static LocString MudRoomEffect = "- Washing speed bonus";
        private static LocString HandWashName = "Two wash stations";
        private static LocString HandWashDescription = "Requires two or more Wash Basins, Sinks, Hand Sanitizers or Decontamination Showers";
        private static LocString NoToiletsName = "No toilets";
        private static LocString NoToiletsDescription = "Cannot contain toilets (a room with a toilet and a wash station is a Latrine or Washroom)";
        private static LocString WashStatusTooltip = "This station is in a {1}\n\nDuplicants use it {0} faster";

        private static LocString BathhouseName = "Bathhouse";
        private static LocString BathhouseDescription = "A quiet, well-kept room of showers.\n\nShowering in a Bathhouse improves Duplicants' Morale on top of the Shower's own bonus. Its wash stations work as in a Mud Room.";
        private static LocString BathhouseTooltip = "Showering in a Bathhouse will improve Duplicants' Morale";
        private static LocString BathhouseEffect = "- Morale bonus";
        private static LocString ShowersName = "Two showers";
        private static LocString ShowersDescription = "Requires two or more Showers";
        private static LocString BathhouseEffectName = "Bathhouse";
        private static LocString BathhouseEffectTooltip = "This Duplicant showered in a Bathhouse";

        private static LocString GymName = "Gym";
        private static LocString GymDescription = "A room where Duplicants keep fit on Manual Generators.\n\nDuplicants running Manual Generators in a Gym gain Athletics faster.";
        private static LocString GymTooltip = "Duplicants running Manual Generators in a Gym gain Athletics faster";
        private static LocString GymEffect = "- Athletics training bonus";
        private static LocString GymGeneratorsName = "Two Manual Generators";
        private static LocString GymGeneratorsDescription = "Requires two or more Manual Generators";
        private static LocString NoOtherGeneratorsName = "No other generators";
        private static LocString NoOtherGeneratorsDescription = "Cannot contain generators other than Manual Generators";
        private static LocString GymStatusTooltip = "This generator is in a Gym\n\nDuplicants running it gain {0} more Athletics experience";

        private static LocString ServiceBayName = "Service Bay";
        private static LocString ServiceBayDescription = "A clean, quiet bay for the upkeep of Bionic Duplicants.\n\nBionic Duplicants lubricated at a Service Bay's Lubrication Station gain Morale.";
        private static LocString ServiceBayTooltip = "Bionic Duplicants lubricated at a Service Bay's Lubrication Station gain Morale. A Gunk Extractor here gives no Washroom bonus";
        private static LocString ServiceBayEffect = "- Morale bonus for Bionic Duplicants";
        private static LocString ServiceBayEffectName = "Service Bay";
        private static LocString ServiceBayEffectTooltip = "This Duplicant was serviced in a Service Bay";

        // ---- Ids ------------------------------------------------------------------------------------
        private const string MuseumId = "GravitasToolkit_Museum";
        private const string PantryId = "GravitasToolkit_Pantry";
        private const string SubstationId = "GravitasToolkit_Substation";
        private const string LockerRoomId = "GravitasToolkit_LockerRoom";
        private const string MudRoomId = "GravitasToolkit_MudRoom";
        private const string BathhouseId = "GravitasToolkit_Bathhouse";
        private const string GymId = "GravitasToolkit_Gym";
        private const string ServiceBayId = "GravitasToolkit_ServiceBay";
        private const string MuseumEffectId = "GravitasToolkit_RoomMuseum";
        private const string BathhouseEffectId = "GravitasToolkit_RoomBathhouse";
        private const string ServiceBayEffectId = "GravitasToolkit_RoomServiceBay";
        // Own stomp groups: one Bathhouse and one Service Bay bonus at a time, not in place of a vanilla bonus.
        private const string BathhouseStompGroup = "GravitasToolkit_Bathhouse";
        private const string ServiceBayStompGroup = "GravitasToolkit_ServiceBay";
        private static readonly Tag GunkExtractorTag = TagManager.Create("GunkEmptier");

        // Tags set on building prefabs at start-up (prefab tags are not saved).
        internal static readonly Tag MasterpieceTag = TagManager.Create("GravitasToolkit_Masterpiece");
        internal static readonly Tag PantryStorageTag = TagManager.Create("GravitasToolkit_PantryStorage");
        internal static readonly Tag SubstationBatteryTag = TagManager.Create("GravitasToolkit_SubstationBattery");
        internal static readonly Tag OtherGeneratorTag = TagManager.Create("GravitasToolkit_Generator");
        internal static readonly Tag ManualGeneratorTag = TagManager.Create("GravitasToolkit_ManualGenerator");
        internal static readonly Tag SuitDockTag = TagManager.Create("GravitasToolkit_SuitDock");
        internal static readonly Tag CheckpointTag = TagManager.Create("GravitasToolkit_Checkpoint");
        internal static readonly Tag HandWashTag = TagManager.Create("GravitasToolkit_HandWash");
        internal static readonly Tag ShowerTag = TagManager.Create("GravitasToolkit_Shower");

        internal static ModRoomType Museum;
        internal static ModRoomType Pantry;
        internal static ModRoomType Substation;
        internal static ModRoomType LockerRoom;
        internal static ModRoomType MudRoom;
        internal static ModRoomType Bathhouse;
        internal static ModRoomType Gym;
        internal static ModRoomType ServiceBay;

        private static AttributeModifier pantryRotModifier;

        private static void ClearNewRooms()
        {
            Museum = Pantry = Substation = LockerRoom = MudRoom = Bathhouse = Gym = ServiceBay = null;
            pantryRotModifier = null;
        }

        // ---- Registration (called from the RoomTypes constructor postfix) ------------------------------

        private static void RegisterNewRooms(RoomTypes types, Options options, RoomTypeCategories categories)
        {
            if (options.MoreRoomsMuseum)
            {
                Effect effect = MoraleEffect(MuseumEffectId, MuseumEffectName, MuseumEffectTooltip, MoreRoomsTuning.MuseumMorale,
                    MoreRoomsTuning.MuseumDurationCycles, ParkStompGroup, MoreRoomsTuning.MuseumStompPriority);
                Museum = Register(types, new ModRoomType(MuseumId, MuseumName, MuseumDescription, MuseumTooltip, MuseumEffect,
                    categories.Recreation,
                    new RoomConstraints.Constraint(bc => Museum.enabled && bc.HasTag(ArtworkTag) && bc.HasTag(GameTags.Decoration), null,
                        MoreRoomsTuning.MuseumMinArtworks, MuseumArtworksName, MuseumArtworksDescription),
                    new[]
                    {
                        HasTagCount(MasterpieceTag, MoreRoomsTuning.MuseumMinMasterpieces, MuseumMasterpiecesName, MuseumMasterpiecesDescription),
                        RoomConstraints.NO_INDUSTRIAL_MACHINERY,
                        MinSize(MoreRoomsTuning.MuseumMinSize),
                        MaxSize(MoreRoomsTuning.MuseumMaxSize),
                    },
                    new[] { effect.Id }, 22, new RoomType[] { Gallery }, 2, o => o.MoreRoomsMuseum));
                Museum.legendAfter = new RoomType[] { Gallery, types.NatureReserve };
            }
            if (options.MoreRoomsPantry)
            {
                pantryRotModifier = new AttributeModifier(Db.Get().Amounts.Rot.deltaAttribute.Id, MoreRoomsTuning.PantryRotReduction, PantryModifierName, true);
                Pantry = Register(types, new ModRoomType(PantryId, PantryName, PantryDescription, PantryTooltip, PantryEffect,
                    categories.Food,
                    new RoomConstraints.Constraint(bc => Pantry.enabled && bc.HasTag(PantryStorageTag), null,
                        MoreRoomsTuning.PantryMinStorages, PantryStoragesName, PantryStoragesDescription),
                    new[]
                    {
                        NoneWithTag(RoomConstraints.ConstraintTags.CookTop, NoCookingName, NoCookingDescription),
                        RoomConstraints.NO_INDUSTRIAL_MACHINERY,
                        MinSize(MoreRoomsTuning.PantryMinSize),
                        MaxSize(MoreRoomsTuning.PantryMaxSize),
                    },
                    null, 23, null, 1, o => o.MoreRoomsPantry));
                Pantry.legendAfter = new RoomType[] { types.Kitchen };
            }
            if (options.MoreRoomsSubstation)
            {
                Substation = Register(types, new ModRoomType(SubstationId, SubstationName, SubstationDescription, SubstationTooltip, SubstationEffect,
                    categories.Industrial,
                    new RoomConstraints.Constraint(bc => Substation.enabled && bc.HasTag(SubstationBatteryTag), null,
                        MoreRoomsTuning.SubstationMinBatteries, SubstationBatteriesName, SubstationBatteriesDescription),
                    new[]
                    {
                        new RoomConstraints.Constraint(null, room => !AnyWithTag(room, OtherGeneratorTag) && !AnyWithTag(room, ManualGeneratorTag), 1,
                            NoGeneratorsName, NoGeneratorsDescription),
                        MinSize(MoreRoomsTuning.SubstationMinSize),
                        MaxSize(MoreRoomsTuning.SubstationMaxSize),
                    },
                    null, 24, null, 1, o => o.MoreRoomsSubstation));
                Substation.legendAfter = new RoomType[] { types.PowerPlant };
            }
            if (options.MoreRoomsLockerRoom)
            {
                LockerRoom = Register(types, new ModRoomType(LockerRoomId, LockerRoomName, LockerRoomDescription, LockerRoomTooltip, LockerRoomEffect,
                    categories.Industrial,
                    new RoomConstraints.Constraint(bc => LockerRoom.enabled && bc.HasTag(SuitDockTag), null,
                        MoreRoomsTuning.LockerRoomMinDocks, SuitDocksName, SuitDocksDescription),
                    new[]
                    {
                        HasTagCount(CheckpointTag, 1, CheckpointName, CheckpointDescription),
                        MinSize(MoreRoomsTuning.LockerRoomMinSize),
                        MaxSize(MoreRoomsTuning.LockerRoomMaxSize),
                    },
                    null, 25, null, 1, o => o.MoreRoomsLockerRoom));
                LockerRoom.legendAfter = new RoomType[] { Workshop, Substation, types.PowerPlant };
            }
            if (options.MoreRoomsMudRoom)
            {
                MudRoom = Register(types, new ModRoomType(MudRoomId, MudRoomName, MudRoomDescription, MudRoomTooltip, MudRoomEffect,
                    categories.Bathroom,
                    new RoomConstraints.Constraint(bc => MudRoom.enabled && bc.HasTag(HandWashTag), null,
                        MoreRoomsTuning.MudRoomMinWashStations, HandWashName, HandWashDescription),
                    new[]
                    {
                        NoneWithTag(RoomConstraints.ConstraintTags.ToiletType, NoToiletsName, NoToiletsDescription),
                        MinSize(MoreRoomsTuning.MudRoomMinSize),
                        MaxSize(MoreRoomsTuning.MudRoomMaxSize),
                    },
                    null, 26, null, 1, o => o.MoreRoomsMudRoom));
                MudRoom.legendAfter = new RoomType[] { PrivateWashroom, types.PlumbedBathroom };
            }
            if (options.MoreRoomsBathhouse)
            {
                Effect effect = MoraleEffect(BathhouseEffectId, BathhouseEffectName, BathhouseEffectTooltip, MoreRoomsTuning.BathhouseMorale,
                    MoreRoomsTuning.BathhouseDurationCycles, BathhouseStompGroup, 0);
                Bathhouse = Register(types, new ModRoomType(BathhouseId, BathhouseName, BathhouseDescription, BathhouseTooltip, BathhouseEffect,
                    categories.Bathroom,
                    new RoomConstraints.Constraint(bc => Bathhouse.enabled && bc.HasTag(ShowerTag), null,
                        MoreRoomsTuning.BathhouseMinShowers, ShowersName, ShowersDescription),
                    new[]
                    {
                        NoneWithTag(RoomConstraints.ConstraintTags.ToiletType, NoToiletsName, NoToiletsDescription),
                        RoomConstraints.DECORATIVE_ITEM,
                        RoomConstraints.IS_BACKWALLED,
                        RoomConstraints.NO_INDUSTRIAL_MACHINERY,
                        MinSize(MoreRoomsTuning.BathhouseMinSize),
                        MaxSize(MoreRoomsTuning.BathhouseMaxSize),
                    },
                    new[] { effect.Id }, 27, new RoomType[] { MudRoom }, 1, o => o.MoreRoomsBathhouse));
                Bathhouse.legendAfter = new RoomType[] { MudRoom, PrivateWashroom, types.PlumbedBathroom };
            }
            if (options.MoreRoomsGym)
            {
                Gym = Register(types, new ModRoomType(GymId, GymName, GymDescription, GymTooltip, GymEffect,
                    categories.Recreation,
                    new RoomConstraints.Constraint(bc => Gym.enabled && bc.HasTag(ManualGeneratorTag), null,
                        MoreRoomsTuning.GymMinGenerators, GymGeneratorsName, GymGeneratorsDescription),
                    new[]
                    {
                        NoneWithTag(OtherGeneratorTag, NoOtherGeneratorsName, NoOtherGeneratorsDescription),
                        RoomConstraints.DECORATIVE_ITEM,
                        MinSize(MoreRoomsTuning.GymMinSize),
                        MaxSize(MoreRoomsTuning.GymMaxSize),
                    },
                    null, 28, null, 1, o => o.MoreRoomsGym));
                Gym.legendAfter = new RoomType[] { types.RecRoom };
            }
            // Klei's Bionic room category exists only while the Bionic Booster Pack is subscribed.
            if (options.MoreRoomsServiceBay && DlcManager.IsContentSubscribed(DlcManager.DLC3_ID) && categories.Bionic != null)
            {
                Effect effect = MoraleEffect(ServiceBayEffectId, ServiceBayEffectName, ServiceBayEffectTooltip, MoreRoomsTuning.ServiceBayMorale,
                    MoreRoomsTuning.ServiceBayDurationCycles, ServiceBayStompGroup, 0);
                RoomConstraints.Constraint lubrication = RoomConstraints.BIONIC_LUBRICATION;
                ServiceBay = Register(types, new ModRoomType(ServiceBayId, ServiceBayName, ServiceBayDescription, ServiceBayTooltip, ServiceBayEffect,
                    categories.Bionic,
                    // OilChangerWorkableUse calls TriggerRoomEffects with the Lubrication Station: no caller of our own needed.
                    new RoomConstraints.Constraint(bc => ServiceBay.enabled && lubrication.building_criteria(bc), null, 1,
                        lubrication.name, lubrication.description),
                    new[]
                    {
                        RoomConstraints.DECORATIVE_ITEM,
                        RoomConstraints.NO_INDUSTRIAL_MACHINERY,
                        MinSize(MoreRoomsTuning.ServiceBayMinSize),
                        MaxSize(MoreRoomsTuning.ServiceBayMaxSize),
                    },
                    new[] { effect.Id }, 29, null, 1, o => o.MoreRoomsServiceBay));
                ServiceBay.legendAfter = new RoomType[] { Bathhouse, MudRoom, PrivateWashroom, types.PlumbedBathroom };
                ServiceBay.requiredDlc = DlcManager.DLC3_ID;
                ServiceBay.ignoresVanilla = OnlyGunkExtractors;
            }
        }

        private static RoomConstraints.Constraint HasTagCount(Tag tag, int count, string name, string description)
        {
            return new RoomConstraints.Constraint(bc => bc.HasTag(tag), null, count, name, description);
        }

        private static RoomConstraints.Constraint NoneWithTag(Tag tag, string name, string description)
        {
            return new RoomConstraints.Constraint(null, room => !AnyWithTag(room, tag), 1, name, description);
        }

        private static bool AnyWithTag(Room room, Tag tag)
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

        /// <summary>
        /// The Gunk Extractor counts as a toilet, so a Service Bay with one would otherwise give way to an (unfinished)
        /// Latrine. When every toilet in the room is a Gunk Extractor the bay keeps its type. A finished Latrine or
        /// Washroom still wins, because vanilla types never give way to this one.
        /// </summary>
        private static bool OnlyGunkExtractors(Room room, RoomType vanilla)
        {
            RoomTypes types = Db.Get().RoomTypes;
            if (vanilla != types.Latrine && vanilla != types.PlumbedBathroom)
            {
                return false;
            }
            List<KPrefabID> buildings = room.buildings;
            for (int i = 0; i < buildings.Count; i++)
            {
                KPrefabID building = buildings[i];
                if (building != null && building.HasTag(RoomConstraints.ConstraintTags.ToiletType) && building.PrefabTag != GunkExtractorTag)
                {
                    return false;
                }
            }
            return true;
        }

        // ---- Building preparation (called from the RegisterBuilding postfix) ---------------------------

        private static void PrepareNewRoomBuilding(GameObject go)
        {
            if (Pantry != null && (go.GetComponent<Refrigerator>() != null || go.GetComponent<RationBox>() != null))
            {
                go.AddTag(PantryStorageTag);
                go.AddOrGet<PantryStorage>();
            }
            if (Substation != null && go.GetComponent<Battery>() != null && go.GetComponent<PowerTransformer>() == null
                && go.GetComponent<ModuleBattery>() == null)
            {
                go.AddTag(SubstationBatteryTag);
                go.AddOrGet<SubstationBattery>();
            }
            if (Substation != null || Gym != null)
            {
                if (go.GetComponent<ManualGenerator>() != null)
                {
                    go.AddTag(ManualGeneratorTag);
                    if (Gym != null)
                    {
                        go.AddOrGet<GymGenerator>();
                    }
                }
                else if (go.GetComponent<Generator>() != null && go.GetComponent<ElectrobankDischarger>() == null)
                {
                    go.AddTag(OtherGeneratorTag);
                }
            }
            if (LockerRoom != null)
            {
                if (go.GetComponent<SuitLocker>() != null)
                {
                    go.AddTag(SuitDockTag);
                }
                if (go.GetComponent<SuitMarker>() != null)
                {
                    go.AddTag(CheckpointTag);
                }
            }
            if (MudRoom != null || Bathhouse != null)
            {
                if (go.GetComponent<HandSanitizer>() != null)
                {
                    go.AddTag(HandWashTag);
                    go.AddOrGet<WashStationBonus>();
                }
                else if (go.GetComponent<OreScrubber.Work>() != null)
                {
                    go.AddOrGet<WashStationBonus>();
                }
            }
            if (Bathhouse != null && go.GetComponent<Shower>() != null)
            {
                go.AddTag(ShowerTag);
            }
        }

        // ---- Patches for the bonuses that happen at the moment of use ------------------------------------

        private void InstallBonusPatches()
        {
            Postfix(AccessTools.Method(typeof(Artable), nameof(Artable.RefreshDecorTag)),
                nameof(RefreshDecorTag_Postfix), "Artable.RefreshDecorTag");
            Prefix(AccessTools.Method(typeof(Equipment), nameof(Equipment.Unequip), new[] { typeof(Equippable) }),
                nameof(Unequip_Prefix), "Equipment.Unequip");
            Postfix(AccessTools.Method(typeof(ManualGenerator), nameof(ManualGenerator.OnWorkTick)),
                nameof(ManualGeneratorWorkTick_Postfix), "ManualGenerator.OnWorkTick");
            Postfix(AccessTools.Method(typeof(Shower), nameof(Shower.OnCompleteWork)),
                nameof(ShowerComplete_Postfix), "Shower.OnCompleteWork");
        }

        /// <summary>Marks finished artworks of the highest quality for the Museum. Artable re-evaluates the room itself when its Decoration tag changes; this does the same for the masterpiece mark.</summary>
        private static void RefreshDecorTag_Postfix(Artable __instance)
        {
            if (Museum == null)
            {
                return;
            }
            try
            {
                KPrefabID id = __instance.GetComponent<KPrefabID>();
                string stage = __instance.CurrentStage;
                bool masterpiece = false;
                if (!string.IsNullOrEmpty(stage) && stage != Artable.defaultArtworkId)
                {
                    ArtableStage artableStage = Db.GetArtableStages().TryGet(stage);
                    masterpiece = artableStage != null && artableStage.statusItem != null
                        && artableStage.statusItem.StatusType == ArtableStatuses.ArtableStatusType.LookingGreat;
                }
                if (id == null || masterpiece == id.HasTag(MasterpieceTag))
                {
                    return;
                }
                if (masterpiece)
                {
                    id.AddTag(MasterpieceTag);
                }
                else
                {
                    id.RemoveTag(MasterpieceTag);
                }
                if (Game.Instance != null && Game.Instance.roomProber != null)
                {
                    Game.Instance.roomProber.TriggerBuildingChangedEvent(Grid.PosToCell(__instance), id);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("MoreRooms.Masterpiece", e);
            }
        }

        /// <summary>
        /// A suit taken off in a Locker Room loses less durability: the same mechanism as the game's Exosuit Durability
        /// perk (moving the equip time forward before Durability.OnUnequipped measures it). A prefix on
        /// Equipment.Unequip runs before slot.Unassign() fires the unequip event that charges the durability, so it
        /// counts on the dock path; the game's own perk, applied later in Unequip, does not (measured in game, U60).
        /// </summary>
        private static void Unequip_Prefix(Equipment __instance, Equippable equippable)
        {
            if (LockerRoom == null || !LockerRoom.enabled || equippable == null)
            {
                return;
            }
            try
            {
                Durability durability = equippable.GetComponent<Durability>();
                if (durability == null || !durability.isEquipped || GameClock.Instance == null || Game.Instance == null)
                {
                    return;
                }
                AssignableSlotInstance slot = __instance.GetSlot(equippable.slot);
                GameObject wearer = __instance.GetTargetGameObject();
                if (slot == null || slot.IsUnassigning() || wearer == null)
                {
                    return;
                }
                Room room = Game.Instance.roomProber.GetRoomOfGameObject(wearer);
                if (room == null || room.roomType != LockerRoom)
                {
                    return;
                }
                float worn = GameClock.Instance.GetTimeInCycles() - durability.TimeEquipped;
                if (worn > 0f)
                {
                    durability.TimeEquipped += worn * MoreRoomsTuning.LockerRoomDurabilityBonus;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("MoreRooms.LockerRoom", e);
            }
        }

        /// <summary>Extra Athletics experience for running a Manual Generator in a Gym, on top of the generator's own.</summary>
        private static void ManualGeneratorWorkTick_Postfix(ManualGenerator __instance, WorkerBase worker, float dt)
        {
            if (Gym == null || !Gym.enabled || GymGenerator.Boosted.Count == 0 || worker == null)
            {
                return;
            }
            try
            {
                if (!GymGenerator.Boosted.Contains(__instance))
                {
                    return;
                }
                AttributeLevels levels = worker.GetComponent<AttributeLevels>();
                if (levels != null)
                {
                    levels.AddExperience(Db.Get().Attributes.Athletics.Id, dt,
                        DUPLICANTSTATS.ATTRIBUTE_LEVELING.ALL_DAY_EXPERIENCE * MoreRoomsTuning.GymAthleticsBonus);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("MoreRooms.Gym", e);
            }
        }

        /// <summary>The Bathhouse bonus, given when a shower in one is finished (the Shower adds its own Showered effect).</summary>
        private static void ShowerComplete_Postfix(Shower __instance, WorkerBase worker)
        {
            if (Bathhouse == null || !Bathhouse.enabled || worker == null)
            {
                return;
            }
            try
            {
                Room room = Game.Instance.roomProber.GetRoomOfGameObject(__instance.gameObject);
                Effects effects = worker.GetComponent<Effects>();
                if (room != null && room.roomType == Bathhouse && effects != null)
                {
                    Bathhouse.TriggerRoomEffects(__instance.GetComponent<KPrefabID>(), effects);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("MoreRooms.Bathhouse", e);
            }
        }

        // ---- Components: a bonus on a building while it stands in a given room ---------------------------

        private static StatusItem MakeStatusItem(string id, string name, string tooltip)
        {
            return new StatusItem(id, name, tooltip, "", StatusItem.IconType.Info, NotificationType.Neutral, false, OverlayModes.None.ID, 129022, false);
        }

        /// <summary>
        /// Applies a bonus while the building stands in one of the given room types, driven by the game's UpdateRoom
        /// event (sent to every building of a room when it is created, re-typed or removed). Not saved.
        /// </summary>
        [SkipSaveFileSerialization]
        internal abstract class RoomBonusBuilding : KMonoBehaviour
        {
            private static readonly Action<object, object> OnUpdateRoom = (component, data) => ((RoomBonusBuilding)component).UpdateRoom(data as Room);

            private bool bonusOn;
            private Guid statusHandle;

            protected override void OnSpawn()
            {
                base.OnSpawn();
                try
                {
                    if (Init())
                    {
                        Subscribe(UpdateRoomHash, OnUpdateRoom, this);
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("MoreRooms.BonusSpawn", e);
                }
            }

            protected override void OnCleanUp()
            {
                try
                {
                    Set(false, null);
                }
                catch (Exception e)
                {
                    Log.WarnOnce("MoreRooms.BonusCleanUp", e);
                }
                base.OnCleanUp();
            }

            /// <summary>Finds the components it works on; false when this building cannot take the bonus.</summary>
            protected abstract bool Init();

            protected abstract bool IsBonusRoom(ModRoomType type);

            protected abstract void Apply(bool on);

            protected abstract StatusItem GetStatusItem(ModRoomType type);

            private void UpdateRoom(Room room)
            {
                try
                {
                    ModRoomType type = room == null ? null : room.roomType as ModRoomType;
                    bool on = type != null && type.enabled && IsBonusRoom(type);
                    Set(on, type);
                }
                catch (Exception e)
                {
                    Log.WarnOnce("MoreRooms.BonusRoom", e);
                }
            }

            private void Set(bool on, ModRoomType type)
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

        /// <summary>
        /// While a Refrigerator or Ration Box stands in a Pantry, every food item stored in it carries the Pantry rot
        /// modifier (<see cref="PantryFood"/>). Items are attached and detached on the storage's OnStorageChange event
        /// (store, remove, drop, eat, split, absorb, destroy), and all at once when the room starts or stops being a
        /// Pantry. Nothing is patched and nothing is saved.
        /// </summary>
        [SkipSaveFileSerialization]
        internal sealed class PantryStorage : RoomBonusBuilding
        {
            private const int OnStorageChangeHash = -1697596308;
            private static readonly Action<object, object> OnStorageChange = (component, data) => ((PantryStorage)component).StorageChanged(data as GameObject);
            private static StatusItem statusItem;
            private Storage[] storages;
            private int storageHandle = -1;

            protected override bool Init()
            {
                storages = GetComponents<Storage>();
                return storages.Length > 0;
            }

            protected override bool IsBonusRoom(ModRoomType type) => type == Pantry;

            protected override void Apply(bool on)
            {
                if (on)
                {
                    if (storageHandle == -1)
                    {
                        storageHandle = Subscribe(OnStorageChangeHash, OnStorageChange, this);
                    }
                }
                else if (storageHandle != -1)
                {
                    Unsubscribe(storageHandle);
                    storageHandle = -1;
                }
                foreach (Storage storage in storages)
                {
                    List<GameObject> items = storage.items;
                    for (int i = 0; i < items.Count; i++)
                    {
                        if (on)
                        {
                            PantryFood.Attach(items[i], storage);
                        }
                        else
                        {
                            PantryFood.Detach(items[i], storage);
                        }
                    }
                }
            }

            /// <summary>The event carries the item that came or went (for a stack absorbed on arrival, the absorbed one).</summary>
            private void StorageChanged(GameObject item)
            {
                if ((object)item == null)
                {
                    return;
                }
                try
                {
                    foreach (Storage storage in storages)
                    {
                        if (storage.items.Contains(item))
                        {
                            PantryFood.Attach(item, storage);
                            return;
                        }
                    }
                    foreach (Storage storage in storages)
                    {
                        PantryFood.Detach(item, storage);
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("MoreRooms.PantryStore", e);
                }
            }

            protected override StatusItem GetStatusItem(ModRoomType type)
            {
                return statusItem ?? (statusItem = MakeStatusItem("GravitasToolkit_PantryBonus", PantryName,
                    string.Format(PantryStatusTooltip, GameUtil.GetFormattedPercent(MoreRoomsTuning.PantryRotReduction * 100f))));
            }
        }

        /// <summary>
        /// The Pantry modifier on one stored food item: a multiplier on its Rot delta attribute (0.15 on the absolute
        /// total, i.e. a negative rate ×0.85). Rottable.Instance.RefreshModifiers calls ClearModifiers on that attribute
        /// every second, which would wipe a modifier added once; ClearModifiers and Add both invoke the attribute's OnDirty
        /// listeners, so a listener re-adds the modifier as soon as the list is cleared, before the game re-adds its own.
        /// As before, preserved (dried, entombed) and spiced food gets none, decided at each refresh. A listener on the
        /// attribute also makes McCore's RotSkip run the game's refresh for that item instead of skipping it.
        /// </summary>
        private sealed class PantryFood
        {
            /// <summary>Items carrying the modifier; at most one owner storage each. Emptied on scene load.</summary>
            internal static readonly Dictionary<GameObject, PantryFood> Attached = new Dictionary<GameObject, PantryFood>();
            private static Tag spiceTag;

            private readonly GameObject item;
            private readonly Pickupable pickupable;
            private readonly KPrefabID prefabId;
            private readonly AttributeInstance delta;
            private readonly System.Action onDirty;
            private Storage owner;

            private PantryFood(GameObject item, Pickupable pickupable, KPrefabID prefabId, AttributeInstance delta, Storage owner)
            {
                this.item = item;
                this.pickupable = pickupable;
                this.prefabId = prefabId;
                this.delta = delta;
                this.owner = owner;
                onDirty = OnDirty;
            }

            internal static void Attach(GameObject item, Storage storage)
            {
                if (item == null || pantryRotModifier == null)
                {
                    return;
                }
                if (Attached.TryGetValue(item, out PantryFood food))
                {
                    // Moved straight from one Pantry storage to another: the new one's event comes first.
                    food.owner = storage;
                    return;
                }
                AmountInstance rot = Db.Get().Amounts.Rot.Lookup(item);
                Pickupable pickupable = item.GetComponent<Pickupable>();
                KPrefabID prefabId = item.GetComponent<KPrefabID>();
                if (rot == null || rot.deltaAttribute == null || pickupable == null || prefabId == null)
                {
                    return;
                }
                if (spiceTag == Tag.Invalid)
                {
                    spiceTag = Db.Get().Spices.PreservingSpice.Id;
                }
                food = new PantryFood(item, pickupable, prefabId, rot.deltaAttribute, storage);
                Attached.Add(item, food);
                food.delta.OnDirty = (System.Action)Delegate.Combine(food.delta.OnDirty, food.onDirty);
                food.Ensure();
            }

            internal static void Detach(GameObject item, Storage storage)
            {
                // Reference test, not Unity's: an item being destroyed (eaten, spoiled, absorbed) must still be let go.
                if ((object)item != null && Attached.TryGetValue(item, out PantryFood food) && ReferenceEquals(food.owner, storage))
                {
                    food.Remove();
                }
            }

            private void Remove()
            {
                Attached.Remove(item);
                delta.OnDirty = (System.Action)Delegate.Remove(delta.OnDirty, onDirty);
                delta.Remove(pantryRotModifier);
            }

            private void OnDirty()
            {
                try
                {
                    // Left its storage by a path that raises no storage event (block_events): let go now.
                    if (pickupable == null || owner == null || pickupable.storage != owner)
                    {
                        Remove();
                        return;
                    }
                    Ensure();
                }
                catch (Exception e)
                {
                    Log.WarnOnce("MoreRooms.PantryFood", e);
                }
            }

            /// <summary>Adds the modifier once, unless the food is preserved or spiced (its rate can be zero or positive there).</summary>
            private void Ensure()
            {
                if (pantryRotModifier == null || prefabId.HasAnyTags(Rottable.PRESERVED_TAGS) || prefabId.HasTag(spiceTag))
                {
                    return;
                }
                var modifiers = delta.Modifiers;
                for (int i = 0; i < modifiers.Count; i++)
                {
                    if (modifiers[i] == pantryRotModifier)
                    {
                        return;
                    }
                }
                delta.Add(pantryRotModifier);
            }
        }

        /// <summary>Lowers a battery's self-discharge while it stands in a Substation (Battery.joulesLostPerSecond is not saved).</summary>
        [SkipSaveFileSerialization]
        internal sealed class SubstationBattery : RoomBonusBuilding
        {
            private static StatusItem statusItem;
            private Battery battery;
            private float baseLeak;

            protected override bool Init()
            {
                battery = GetComponent<Battery>();
                if (battery == null)
                {
                    return false;
                }
                baseLeak = battery.joulesLostPerSecond;
                return true;
            }

            protected override bool IsBonusRoom(ModRoomType type) => type == Substation;

            protected override void Apply(bool on)
            {
                battery.joulesLostPerSecond = on ? baseLeak * (1f - MoreRoomsTuning.SubstationLeakReduction) : baseLeak;
            }

            protected override StatusItem GetStatusItem(ModRoomType type)
            {
                return statusItem ?? (statusItem = MakeStatusItem("GravitasToolkit_SubstationBonus", SubstationName,
                    string.Format(SubstationStatusTooltip, GameUtil.GetFormattedPercent(MoreRoomsTuning.SubstationLeakReduction * 100f))));
            }
        }

        /// <summary>Speeds up a hand-wash station or Ore Scrubber in a Mud Room or Bathhouse, through the game's unsaved Workable efficiency boosts.</summary>
        [SkipSaveFileSerialization]
        internal sealed class WashStationBonus : RoomBonusBuilding
        {
            private const int BoostProviderId = 0x51C07A02;
            private static StatusItem mudRoomStatus;
            private static StatusItem bathhouseStatus;
            private Workable workable;

            protected override bool Init()
            {
                workable = GetComponent<HandSanitizer.Work>();
                if (workable == null)
                {
                    workable = GetComponent<OreScrubber.Work>();
                }
                return workable != null;
            }

            protected override bool IsBonusRoom(ModRoomType type) => type == MudRoom || type == Bathhouse;

            protected override void Apply(bool on)
            {
                if (on)
                {
                    workable.AddEfficiencyBoost(BoostProviderId, MudRoomName, MoreRoomsTuning.MudRoomWashSpeedBonus);
                }
                else
                {
                    workable.RemoveEfficiencyBoost(BoostProviderId);
                }
            }

            protected override StatusItem GetStatusItem(ModRoomType type)
            {
                string percent = GameUtil.GetFormattedPercent(MoreRoomsTuning.MudRoomWashSpeedBonus * 100f);
                if (type == Bathhouse)
                {
                    return bathhouseStatus ?? (bathhouseStatus = MakeStatusItem("GravitasToolkit_BathhouseWashBonus", BathhouseName,
                        string.Format(WashStatusTooltip, percent, BathhouseName)));
                }
                return mudRoomStatus ?? (mudRoomStatus = MakeStatusItem("GravitasToolkit_MudRoomBonus", MudRoomName,
                    string.Format(WashStatusTooltip, percent, MudRoomName)));
            }
        }

        /// <summary>Lists Manual Generators in a Gym for the experience postfix.</summary>
        [SkipSaveFileSerialization]
        internal sealed class GymGenerator : RoomBonusBuilding
        {
            internal static readonly HashSet<ManualGenerator> Boosted = new HashSet<ManualGenerator>();
            private static StatusItem statusItem;
            private ManualGenerator generator;

            protected override bool Init()
            {
                generator = GetComponent<ManualGenerator>();
                return generator != null;
            }

            protected override bool IsBonusRoom(ModRoomType type) => type == Gym;

            protected override void Apply(bool on)
            {
                if (on)
                {
                    Boosted.Add(generator);
                }
                else
                {
                    Boosted.Remove(generator);
                }
            }

            protected override StatusItem GetStatusItem(ModRoomType type)
            {
                return statusItem ?? (statusItem = MakeStatusItem("GravitasToolkit_GymBonus", GymName,
                    string.Format(GymStatusTooltip, GameUtil.GetFormattedPercent(MoreRoomsTuning.GymAthleticsBonus * 100f))));
            }
        }
    }
}
