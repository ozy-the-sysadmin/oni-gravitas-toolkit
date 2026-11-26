using System;
using System.Collections.Generic;
using Database;
using HarmonyLib;
using Klei.AI;
using GravitasToolkit.Core;
using STRINGS;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Every magnitude of the extra rooms, with the vanilla value it is measured against (U60; room
    /// effect values from the game's modifiers table in resources.assets, other values from the code).
    /// Rebalancing is a one-line change here.
    /// </summary>
    internal static class MoreRoomsTuning
    {
        // ---- Workshop: the industrial counterpart of the Laboratory --------------------------------
        /// <summary>Added to the work efficiency of Duplicant-operated fabrication stations. Laboratory: +0.10 for science buildings (Workable.GetEfficiencyMultiplier).</summary>
        public const float WorkshopEfficiencyBonus = 0.10f;
        /// <summary>Laboratory: two science buildings.</summary>
        public const int WorkshopMinStations = 2;
        /// <summary>Laboratory: 32 to 120 tiles.</summary>
        public const int WorkshopMinSize = 32;
        public const int WorkshopMaxSize = 120;

        // ---- Gallery: a Park made of artworks ------------------------------------------------------
        /// <summary>Morale on passing through. Park: +3 (RoomPark); Nature Reserve: +6. Same stomp group, so never on top of a Park.</summary>
        public const float GalleryMorale = 3f;
        /// <summary>Park: 0.4 cycles.</summary>
        public const float GalleryDurationCycles = 0.4f;
        /// <summary>Park: two wild plants (plus its Park Sign).</summary>
        public const int GalleryMinArtworks = 2;
        /// <summary>Park: 12 to 64 tiles.</summary>
        public const int GalleryMinSize = 12;
        public const int GalleryMaxSize = 64;

        // ---- Private Washroom: the Washroom's upgrade, as the Private Bedroom is the Luxury Barracks' --
        /// <summary>Morale after using its toilet. Latrine +1, Washroom +2; sleep: Barracks +1, Luxury Barracks +2, Private Bedroom +3.</summary>
        public const float PrivateWashroomMorale = 3f;
        /// <summary>Latrine and Washroom: 1.1 cycles.</summary>
        public const float PrivateWashroomDurationCycles = 1.1f;
        /// <summary>Washroom: 12 to 64 tiles.</summary>
        public const int PrivateWashroomMinSize = 12;
        public const int PrivateWashroomMaxSize = 64;

        // ---- Museum: the Gallery's upgrade, as the Nature Reserve is the Park's -----------------------
        /// <summary>Morale on passing through. Park +3, Nature Reserve +6 (0.4 cycles, stomp group Park). Stays below the Nature Reserve.</summary>
        public const float MuseumMorale = 5f;
        public const float MuseumDurationCycles = 0.4f;
        /// <summary>Stomp priority in the Park group. Park 0, Nature Reserve 1: a Park visit cannot replace it, a Nature Reserve visit can (and the other way round).</summary>
        public const int MuseumStompPriority = 1;
        /// <summary>Nature Reserve: four wild plants.</summary>
        public const int MuseumMinArtworks = 4;
        /// <summary>Artworks at the highest quality ("Masterpiece"), which only a Duplicant with the top art skill makes.</summary>
        public const int MuseumMinMasterpieces = 2;
        /// <summary>Nature Reserve: 32 to 120 tiles.</summary>
        public const int MuseumMinSize = 32;
        public const int MuseumMaxSize = 120;

        // ---- Pantry: food storage in a room of its own ------------------------------------------------
        /// <summary>
        /// Multiplier on the rot rate of food stored in its Refrigerators and Ration Boxes (0.15 = 15% slower).
        /// Vanilla: refrigerated -0.2 vs -0.7 per second, normal atmosphere -0.3; Preserving Spice +0.5 flat, which stops
        /// refrigerated food rotting altogether. Applied as a multiplier on Rot's delta attribute.
        /// </summary>
        public const float PantryRotReduction = 0.15f;
        public const int PantryMinStorages = 2;
        /// <summary>Kitchen: 12 to 96 tiles; Mess Hall 12 to 64.</summary>
        public const int PantryMinSize = 12;
        public const int PantryMaxSize = 64;

        // ---- Substation: batteries without generators ------------------------------------------------
        /// <summary>
        /// Share of a battery's self-discharge removed. Vanilla leak: Battery 1.67 J/s (1 kJ per cycle), Jumbo Battery 3.33 J/s
        /// (2 kJ per cycle), Smart Battery 0.67 J/s (0.4 kJ per cycle). Halving saves at most ~1 kJ per Jumbo per cycle.
        /// </summary>
        public const float SubstationLeakReduction = 0.5f;
        public const int SubstationMinBatteries = 2;
        /// <summary>Power Plant: 12 to 120 tiles.</summary>
        public const int SubstationMinSize = 12;
        public const int SubstationMaxSize = 96;

        // ---- Locker Room: a suit dock row closed off by doors ------------------------------------------
        /// <summary>
        /// Share of the durability an outing costs that is refunded when the suit is taken off in a Locker Room.
        /// Vanilla: the Exosuit Durability perk 25% (EQUIPMENT.SUITS.SUIT_DURABILITY_SKILL_BONUS, same mechanism, but
        /// applied too late to count when a suit is docked); the Reinforced difficulty setting 50%. Atmo Suit loses 10% per cycle worn, Oxygen Mask 20%.
        /// </summary>
        public const float LockerRoomDurabilityBonus = 0.2f;
        public const int LockerRoomMinDocks = 2;
        public const int LockerRoomMinSize = 12;
        public const int LockerRoomMaxSize = 64;

        // ---- Mud Room: wash stations in a room at the edge of the base ---------------------------------
        /// <summary>
        /// Added to the work efficiency of hand-wash stations and Ore Scrubbers in the room: Wash Basin and Sink 5 s to 4 s,
        /// Ore Scrubber 10.2 s to 8.2 s. Germs removed and water used per wash are unchanged.
        /// Vanilla: a lit workplace +0.15, Laboratory +0.10.
        /// </summary>
        public const float MudRoomWashSpeedBonus = 0.25f;
        public const int MudRoomMinWashStations = 2;
        public const int MudRoomMinSize = 12;
        public const int MudRoomMaxSize = 64;

        // ---- Bathhouse: the Mud Room's upgrade with showers -------------------------------------------
        /// <summary>Morale after showering there, on top of Showered (+3 for 0.9 cycles). Latrine to Washroom is +1, Washroom to Private Washroom +1.</summary>
        public const float BathhouseMorale = 2f;
        /// <summary>Showered: 0.9 cycles.</summary>
        public const float BathhouseDurationCycles = 0.9f;
        public const int BathhouseMinShowers = 2;
        public const int BathhouseMinSize = 12;
        public const int BathhouseMaxSize = 64;

        // ---- Gym: manual generators in a room of their own --------------------------------------------
        /// <summary>
        /// Extra Athletics experience while running a Manual Generator there, as a share of what it gives already
        /// (ATTRIBUTE_LEVELING.ALL_DAY_EXPERIENCE = 1.25). Vanilla experience multipliers range 1.25 (all-day jobs) to 4
        /// (part-day jobs): +25% keeps the generator an all-day job.
        /// </summary>
        public const float GymAthleticsBonus = 0.25f;
        public const int GymMinGenerators = 2;
        public const int GymMinSize = 12;
        public const int GymMaxSize = 64;

        // ---- Service Bay (Bionic Booster Pack): Klei's unused Bionic room category ----------------------
        /// <summary>
        /// Morale after being lubricated at its Lubrication Station. Bionic Duplicants never eat, so never get a Mess Hall's
        /// +3 to +6. Fresh Oil gives +3 (Crude Oil, Tallow) or +2 (Phyto Oil) for 8 cycles.
        /// </summary>
        public const float ServiceBayMorale = 2f;
        /// <summary>As Fresh Oil: 8 cycles, about one oil tank (200 kg at 1/30 kg/s is 10 cycles; refill at 20%).</summary>
        public const float ServiceBayDurationCycles = 8f;
        public const int ServiceBayMinSize = 12;
        public const int ServiceBayMaxSize = 64;
    }

    /// <summary>
    /// Adds room types to the game's room system. Each is a RoomType in Db.RoomTypes, so the room overlay, its
    /// legend, the room criteria panel and the codex show them like the game's own rooms. The first three
    /// (Workshop, Gallery, Private Washroom) are here; the others are in Features\MoreRooms\.
    ///
    /// Vanilla rooms are never taken over. The game picks a room's type in RoomTypes.GetRoomType: the first
    /// fully satisfied type that is not "ambiguous" with another (HasAmbiguousRoomType). These types are
    /// registered after the game's own, and a prefix on HasAmbiguousRoomType makes them (a) never make a
    /// vanilla type ambiguous and (b) step aside whenever the primary building of any vanilla type is in
    /// the cavity. So a cavity the game recognises keeps its type; only a Miscellaneous Room can become
    /// one of these. The one deliberate exception is the Private Washroom, an upgrade of the Washroom and
    /// Latrine, the way the game's Private Bedroom upgrades the Luxury Barracks.
    ///
    /// Nothing is saved: rooms are recomputed by the game, the components added to buildings are not
    /// serialised, and morale effects stored on Duplicants are skipped by Effects.OnDeserialized when the
    /// mod is gone. Room types are registered at start-up (the Db is built once); switching a room off
    /// at run time makes its constraint fail, and the affected rooms are re-evaluated at once.
    /// </summary>
    [FeatureInfo(FeatureCategory.Rooms, "sprite:overlay_rooms|sprite:codexIconRooms", Tags = FeatureTags.ChangesBalance, Summary = "Adds new room types (Workshop, Gallery, Private Washroom, Museum, Pantry, Substation, Locker Room, Mud Room, Bathhouse, Gym, Service Bay), each with its own bonus.")]
    internal sealed partial class MoreRooms : Feature
    {
        // ---- Player-facing text ---------------------------------------------------------------------
        private static LocString WorkshopName = "Workshop";
        private static LocString WorkshopDescription = "A dedicated space for turning raw materials into something useful.\n\nDuplicants operating fabrication stations built in a Workshop work faster.";
        private static LocString WorkshopTooltip = "Duplicants operating fabrication stations built in a Workshop work faster";
        private static LocString WorkshopEffect = "- Fabrication speed bonus";
        private static LocString WorkshopStationsName = "Two fabrication stations";
        private static LocString WorkshopStationsDescription = "Requires two or more fabrication stations operated by Duplicants (cooking and medicine stations do not count)";
        private static LocString WorkshopStatusName = "Workshop";
        private static LocString WorkshopStatusTooltip = "This station is in a Workshop\n\nDuplicants operating it work {0} faster";

        private static LocString GalleryName = "Gallery";
        private static LocString GalleryDescription = "A quiet space where finished artworks can be properly appreciated.\n\nPassing through a Gallery will raise the Morale of Duplicants, as a Park does.";
        private static LocString GalleryTooltip = "Passing through a Gallery will raise the Morale of Duplicants. It does not add to a Park or Nature Reserve bonus";
        private static LocString GalleryEffect = "- Morale bonus";
        private static LocString GalleryArtworksName = "Two finished artworks";
        private static LocString GalleryArtworksDescription = "Requires two or more completed sculptures or paintings";
        private static LocString GalleryEffectName = "Gallery";
        private static LocString GalleryEffectTooltip = "This Duplicant recently passed through a Gallery\n\nSuch fine craftsmanship!";

        private static LocString PrivateWashroomName = "Private Washroom";
        private static LocString PrivateWashroomDescription = "A fully plumbed washroom with a single toilet and no queue outside the door.\n\nUsing a Private Washroom will improve Duplicants' Morale more than a Washroom.";
        private static LocString PrivateWashroomTooltip = "Using a Private Washroom will improve Duplicants' Morale more than a Washroom";
        private static LocString PrivateWashroomEffect = "- Morale bonus";
        private static LocString SingleToiletName = "Single flush toilet";
        private static LocString SingleToiletDescription = "Must contain exactly one toilet, and it must be a Lavatory or a Gunk Extractor";
        private static LocString PrivateWashroomEffectName = "Private Washroom";
        private static LocString PrivateWashroomEffectTooltip = "This Duplicant used a toilet in a Private Washroom";

        // ---- Ids ------------------------------------------------------------------------------------
        private const string WorkshopId = "GravitasToolkit_Workshop";
        private const string GalleryId = "GravitasToolkit_Gallery";
        private const string PrivateWashroomId = "GravitasToolkit_PrivateWashroom";
        private const string GalleryEffectId = "GravitasToolkit_RoomGallery";
        private const string PrivateWashroomEffectId = "GravitasToolkit_RoomPrivateWashroom";

        // Vanilla stomp groups (modifiers table): one Park-type and one Bathroom-type bonus at a time.
        private const string ParkStompGroup = "Park";
        private const string BathroomStompGroup = "Bathroom";

        // GameHashes.UpdateRoom and GameHashes.ChangeRoom.
        private const int UpdateRoomHash = 144050788;
        private const int ChangeRoomHash = -832141045;

        /// <summary>Not saved; set on prefabs at start-up (finished artworks also carry GameTags.Decoration, set by Artable.RefreshDecorTag).</summary>
        internal static readonly Tag ArtworkTag = TagManager.Create("GravitasToolkit_Artwork");
        /// <summary>Not saved; set on each qualifying fabricator as it spawns.</summary>
        internal static readonly Tag WorkshopStationTag = TagManager.Create("GravitasToolkit_WorkshopStation");

        private static MoreRooms instance;

        internal static ModRoomType Workshop;
        internal static ModRoomType Gallery;
        internal static ModRoomType PrivateWashroom;
        private static readonly List<ModRoomType> registered = new List<ModRoomType>();

        public MoreRooms()
        {
            instance = this;
        }

        public override string Id => "MoreRooms";

        public override bool IsWanted(Options options) => options.MoreRooms;

        /// <summary>A RoomType of this feature: marks it for the ambiguity prefix and holds its switch.</summary>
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
            public readonly Func<Options, bool> optionFlag;
            public bool enabled;
            /// <summary>The legend shows this type right after the first of these that is listed (the legend sort is by sortKey alone).</summary>
            public RoomType[] legendAfter;
            /// <summary>Optional: true when this type need not step aside for that vanilla type in this room.</summary>
            public Func<Room, RoomType, bool> ignoresVanilla;
            /// <summary>DLC that must be active in the current save for the legend to list this type, or null.</summary>
            public string requiredDlc;

            public ModRoomType(string id, string name, string description, string tooltip, string effect, RoomTypeCategory category,
                RoomConstraints.Constraint primary, RoomConstraints.Constraint[] additional, string[] effects, int sortKey,
                RoomType[] upgradeOf, int rank, Func<Options, bool> optionFlag)
                : base(id, name, description, tooltip, effect, category, primary, additional,
                    new RoomDetails.Detail[] { RoomDetails.SIZE, RoomDetails.BUILDING_COUNT },
                    0, null, false, false, effects, sortKey)
            {
                this.upgradeOf = upgradeOf == null ? null : Array.FindAll(upgradeOf, t => t != null);
                this.rank = rank;
                this.optionFlag = optionFlag;
            }

            public bool Upgrades(RoomType other)
            {
                return upgradeOf != null && Array.IndexOf(upgradeOf, other) >= 0;
            }
        }

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Constructor(typeof(RoomTypes), new[] { typeof(ResourceSet) }),
                nameof(RoomTypes_Ctor_Postfix), "RoomTypes(ResourceSet)");
            Prefix(AccessTools.Method(typeof(RoomTypes), nameof(RoomTypes.HasAmbiguousRoomType)),
                nameof(HasAmbiguousRoomType_Prefix), "RoomTypes.HasAmbiguousRoomType");
            Postfix(AccessTools.Method(typeof(BuildingConfigManager), nameof(BuildingConfigManager.RegisterBuilding)),
                nameof(RegisterBuilding_Postfix), "BuildingConfigManager.RegisterBuilding");
            Postfix(AccessTools.Method(typeof(BuildRoomType), nameof(BuildRoomType.Success)),
                nameof(BuildRoomType_Success_Postfix), "BuildRoomType.Success");
            Postfix(AccessTools.Method(typeof(OverlayModes.Rooms), nameof(OverlayModes.Rooms.GetCustomLegendData)),
                nameof(RoomsLegend_Postfix), "OverlayModes.Rooms.GetCustomLegendData");
            InstallBonusPatches();
            ForgetOnSceneLoad(() =>
            {
                GymGenerator.Boosted.Clear();
                PantryFood.Attached.Clear();
            });
        }

        /// <summary>
        /// The Rooms overlay legend sorts room types by sortKey with List.Sort, which is not stable and does not group by
        /// category: moves each of these types right after its anchor, and drops types whose DLC is not active in this save.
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
                    if (type.requiredDlc != null && !Game.IsDlcActiveForCurrentSave(type.requiredDlc))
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
                Log.WarnOnce("MoreRooms.Legend", e);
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

        protected override void OnActiveChanged()
        {
            RefreshEnabled();
        }

        public override void OnOptionsChanged()
        {
            RefreshEnabled();
        }

        // ---- Registration -----------------------------------------------------------------------------

        private static void RoomTypes_Ctor_Postfix(RoomTypes __instance)
        {
            try
            {
                registered.Clear();
                Workshop = Gallery = PrivateWashroom = null;
                ClearNewRooms();
                Options options = Options.Instance;
                if (!instance.Active || options == null)
                {
                    return;
                }
                RoomTypeCategories categories = Db.Get().RoomTypeCategories;
                if (options.MoreRoomsWorkshop)
                {
                    Workshop = Register(__instance, new ModRoomType(WorkshopId, WorkshopName, WorkshopDescription, WorkshopTooltip, WorkshopEffect,
                        categories.Industrial,
                        new RoomConstraints.Constraint(bc => Workshop.enabled && bc.HasTag(WorkshopStationTag), null,
                            MoreRoomsTuning.WorkshopMinStations, WorkshopStationsName, WorkshopStationsDescription),
                        new[] { MinSize(MoreRoomsTuning.WorkshopMinSize), MaxSize(MoreRoomsTuning.WorkshopMaxSize) },
                        null, 16, null, 1, o => o.MoreRoomsWorkshop));
                }
                if (options.MoreRoomsGallery)
                {
                    Effect effect = MoraleEffect(GalleryEffectId, GalleryEffectName, GalleryEffectTooltip,
                        MoreRoomsTuning.GalleryMorale, MoreRoomsTuning.GalleryDurationCycles, ParkStompGroup, 0);
                    Gallery = Register(__instance, new ModRoomType(GalleryId, GalleryName, GalleryDescription, GalleryTooltip, GalleryEffect,
                        categories.Recreation,
                        new RoomConstraints.Constraint(bc => Gallery.enabled && bc.HasTag(ArtworkTag) && bc.HasTag(GameTags.Decoration), null,
                            MoreRoomsTuning.GalleryMinArtworks, GalleryArtworksName, GalleryArtworksDescription),
                        new[] { RoomConstraints.NO_INDUSTRIAL_MACHINERY, MinSize(MoreRoomsTuning.GalleryMinSize), MaxSize(MoreRoomsTuning.GalleryMaxSize) },
                        new[] { effect.Id }, 21, null, 0, o => o.MoreRoomsGallery));
                }
                if (options.MoreRoomsPrivateWashroom)
                {
                    Effect effect = MoraleEffect(PrivateWashroomEffectId, PrivateWashroomEffectName, PrivateWashroomEffectTooltip,
                        MoreRoomsTuning.PrivateWashroomMorale, MoreRoomsTuning.PrivateWashroomDurationCycles, BathroomStompGroup, 0);
                    PrivateWashroom = Register(__instance, new ModRoomType(PrivateWashroomId, PrivateWashroomName, PrivateWashroomDescription,
                        PrivateWashroomTooltip, PrivateWashroomEffect, categories.Bathroom,
                        new RoomConstraints.Constraint(
                            bc => PrivateWashroom.enabled && bc.HasTag(RoomConstraints.ConstraintTags.FlushToiletType),
                            SingleToilet, 1, SingleToiletName, SingleToiletDescription),
                        new[]
                        {
                            RoomConstraints.ADVANCEDWASHSTATION,
                            RoomConstraints.NO_INDUSTRIAL_MACHINERY,
                            RoomConstraints.DECORATIVE_ITEM,
                            RoomConstraints.IS_BACKWALLED,
                            MinSize(MoreRoomsTuning.PrivateWashroomMinSize),
                            MaxSize(MoreRoomsTuning.PrivateWashroomMaxSize),
                        },
                        new[] { effect.Id }, 2, new[] { __instance.Latrine, __instance.PlumbedBathroom }, 1, o => o.MoreRoomsPrivateWashroom));
                    PrivateWashroom.legendAfter = new[] { __instance.PlumbedBathroom };
                }
                RegisterNewRooms(__instance, options, categories);
                foreach (ModRoomType type in registered)
                {
                    type.enabled = type.optionFlag(options);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("MoreRooms.Register", e);
            }
        }

        private static ModRoomType Register(RoomTypes types, ModRoomType type)
        {
            types.Add(type);
            registered.Add(type);
            return type;
        }

        private static Effect MoraleEffect(string id, string name, string tooltip, float morale, float cycles, string stompGroup, int stompPriority)
        {
            // As the game's own room effects (modifiers table): not listed as a status, floating text on gain.
            Effect effect = new Effect(id, name, tooltip, cycles * 600f, false, true, false, (string)null, -1f, stompGroup);
            effect.stompPriority = stompPriority;
            effect.Add(new AttributeModifier(Db.Get().Attributes.QualityOfLife.Id, morale, name));
            Db.Get().effects.Add(effect);
            return effect;
        }

        private static RoomConstraints.Constraint MinSize(int cells)
        {
            return new RoomConstraints.Constraint(null, room => room.cavity.NumCells >= cells, 1,
                string.Format(ROOMS.CRITERIA.MINIMUM_SIZE.NAME, cells), string.Format(ROOMS.CRITERIA.MINIMUM_SIZE.DESCRIPTION, cells));
        }

        private static RoomConstraints.Constraint MaxSize(int cells)
        {
            return new RoomConstraints.Constraint(null, room => room.cavity.NumCells <= cells, 1,
                string.Format(ROOMS.CRITERIA.MAXIMUM_SIZE.NAME, cells), string.Format(ROOMS.CRITERIA.MAXIMUM_SIZE.DESCRIPTION, cells));
        }

        // Exactly one toilet of any kind (an Outhouse beside a Lavatory spoils it).
        private static bool SingleToilet(Room room)
        {
            int toilets = 0;
            List<KPrefabID> buildings = room.buildings;
            for (int i = 0; i < buildings.Count; i++)
            {
                KPrefabID building = buildings[i];
                if (building != null && building.HasTag(RoomConstraints.ConstraintTags.ToiletType) && ++toilets > 1)
                {
                    return false;
                }
            }
            return toilets == 1;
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
                Log.WarnOnce("MoreRooms.HasAmbiguousRoomType", e);
                return true;
            }
        }

        // The "Get a Room" achievement asks for a Washroom; a Private Washroom is one.
        private static void BuildRoomType_Success_Postfix(BuildRoomType __instance, ref bool __result)
        {
            try
            {
                if (__result || PrivateWashroom == null || !PrivateWashroom.Upgrades(__instance.roomType) || Game.Instance == null)
                {
                    return;
                }
                foreach (Room room in Game.Instance.roomProber.rooms)
                {
                    if (room.roomType == PrivateWashroom)
                    {
                        __result = true;
                        return;
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("MoreRooms.BuildRoomType", e);
            }
        }

        // ---- Switching rooms on and off at run time ---------------------------------------------------

        private void RefreshEnabled()
        {
            Options options = Options.Instance;
            bool changed = false;
            foreach (ModRoomType type in registered)
            {
                bool enabled = Active && options != null && type.optionFlag(options);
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

        // ---- Components on buildings ------------------------------------------------------------------

        private static void RegisterBuilding_Postfix(BuildingConfigManager __instance, IBuildingConfig config)
        {
            try
            {
                if (config == null || !__instance.configTable.TryGetValue(config, out BuildingDef def) || def == null || def.BuildingComplete == null)
                {
                    return;
                }
                GameObject go = def.BuildingComplete;
                if ((Gallery != null || Museum != null) && go.GetComponent<Artable>() != null)
                {
                    go.AddTag(ArtworkTag);
                    go.AddOrGet<GalleryArtwork>();
                }
                if (Workshop != null && go.GetComponent<ComplexFabricator>() != null)
                {
                    go.AddOrGet<WorkshopStation>();
                }
                PrepareNewRoomBuilding(go);
            }
            catch (Exception e)
            {
                Log.WarnOnce("MoreRooms.RegisterBuilding", e);
            }
        }

        /// <summary>Gives the Gallery's or Museum's morale bonus to a Duplicant entering the room, as the Park Sign does for a Park.</summary>
        [SkipSaveFileSerialization]
        internal sealed class GalleryArtwork : KMonoBehaviour
        {
            private static readonly Action<object, object> OnChangeRoom = (component, data) => ((GalleryArtwork)component).Trigger(data as GameObject);

            protected override void OnPrefabInit()
            {
                base.OnPrefabInit();
                Subscribe(ChangeRoomHash, OnChangeRoom, this);
            }

            private void Trigger(GameObject visitor)
            {
                try
                {
                    if (visitor == null)
                    {
                        return;
                    }
                    Room room = Game.Instance.roomProber.GetRoomOfGameObject(gameObject);
                    if (room == null || !(room.roomType is ModRoomType type) || !type.enabled || (type != Gallery && type != Museum))
                    {
                        return;
                    }
                    Effects effects = visitor.GetComponent<Effects>();
                    if (effects != null)
                    {
                        // Checks this artwork against the primary constraint (it must be finished).
                        type.TriggerRoomEffects(GetComponent<KPrefabID>(), effects);
                    }
                }
                catch (Exception e)
                {
                    Log.WarnOnce("MoreRooms.Gallery", e);
                }
            }
        }

        /// <summary>
        /// Marks a Duplicant-operated fabrication station for the Workshop and applies the Workshop's work
        /// efficiency bonus while the station stands in one. Uses the game's own Workable efficiency boosts,
        /// which are not saved.
        /// </summary>
        [SkipSaveFileSerialization]
        internal sealed class WorkshopStation : KMonoBehaviour
        {
            /// <summary>Provider id of the boost on the Workable; instance ids of support buildings never take this value in practice.</summary>
            private const int BoostProviderId = 0x51C07A01;

            private static StatusItem statusItem;

            private static readonly Action<object, object> OnUpdateRoom = (component, data) => ((WorkshopStation)component).UpdateRoom(data as Room);

            private Workable workable;
            private bool boosted;
            private Guid statusHandle;

            protected override void OnSpawn()
            {
                base.OnSpawn();
                try
                {
                    // Decided here, not on the prefab: subclasses set their chore type in OnPrefabInit, the Egg Cracker in OnSpawn.
                    ComplexFabricator fabricator = GetComponent<ComplexFabricator>();
                    workable = GetComponent<ComplexFabricatorWorkable>();
                    if (fabricator == null || workable == null || !fabricator.duplicantOperated
                        || fabricator.choreType != Db.Get().ChoreTypes.Fabricate || GetComponent<EggCracker>() != null)
                    {
                        return;
                    }
                    GetComponent<KPrefabID>().AddTag(WorkshopStationTag);
                    Subscribe(UpdateRoomHash, OnUpdateRoom, this);
                }
                catch (Exception e)
                {
                    Log.WarnOnce("MoreRooms.WorkshopSpawn", e);
                }
            }

            protected override void OnCleanUp()
            {
                SetBoost(false);
                base.OnCleanUp();
            }

            private void UpdateRoom(Room room)
            {
                try
                {
                    SetBoost(room != null && Workshop != null && Workshop.enabled && room.roomType == Workshop);
                }
                catch (Exception e)
                {
                    Log.WarnOnce("MoreRooms.WorkshopRoom", e);
                }
            }

            private void SetBoost(bool on)
            {
                if (on == boosted || workable == null)
                {
                    return;
                }
                boosted = on;
                KSelectable selectable = GetComponent<KSelectable>();
                if (on)
                {
                    workable.AddEfficiencyBoost(BoostProviderId, WorkshopName, MoreRoomsTuning.WorkshopEfficiencyBonus);
                    if (selectable != null)
                    {
                        statusHandle = selectable.AddStatusItem(GetStatusItem(), this);
                    }
                }
                else
                {
                    workable.RemoveEfficiencyBoost(BoostProviderId);
                    if (selectable != null && statusHandle != Guid.Empty)
                    {
                        selectable.RemoveStatusItem(statusHandle);
                    }
                    statusHandle = Guid.Empty;
                }
            }

            private static StatusItem GetStatusItem()
            {
                if (statusItem == null)
                {
                    string tooltip = string.Format(WorkshopStatusTooltip, GameUtil.GetFormattedPercent(MoreRoomsTuning.WorkshopEfficiencyBonus * 100f));
                    statusItem = new StatusItem("GravitasToolkit_WorkshopBonus", WorkshopStatusName, tooltip, "", StatusItem.IconType.Info,
                        NotificationType.Neutral, false, OverlayModes.None.ID, 129022, false);
                }
                return statusItem;
            }
        }
    }
}
