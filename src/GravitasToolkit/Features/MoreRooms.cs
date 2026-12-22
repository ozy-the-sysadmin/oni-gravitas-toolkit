using System;
using System.Collections.Generic;
using Database;
using HarmonyLib;
using Klei.AI;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Every magnitude of the extra rooms, with the vanilla value it is measured against (U60; room
    /// effect values from the game's modifiers table in resources.assets, other values from the code).
    /// Rebalancing is a one-line change here. The player's two strength settings scale the morale (<see cref="Morale"/>) and
    /// the other bonuses (<see cref="WorkScale"/>); a figure below is the one at 100%.
    /// </summary>
    internal static class MoreRoomsTuning
    {
        /// <summary>A room's morale at the player's setting: whole points, halves up (at 50%: 3 gives 2, 5 gives 3, 2 gives 1).</summary>
        internal static float Morale(float usual) => Mathf.Floor(usual * Options.Instance.MoreRoomsMorale / 100f + 0.5f);

        /// <summary>The player's setting for the bonuses other than morale, 1 at 100%.</summary>
        private static float WorkScale => Options.Instance.MoreRoomsWorkBonus / 100f;

        // ---- Workshop: the industrial counterpart of the Laboratory --------------------------------
        /// <summary>Added to the work efficiency of Duplicant-operated fabrication stations. Laboratory: +0.10 for science buildings (Workable.GetEfficiencyMultiplier).</summary>
        public static float WorkshopEfficiencyBonus => 0.10f * WorkScale;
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
        public static float PantryRotReduction => 0.15f * WorkScale;
        public const int PantryMinStorages = 2;
        /// <summary>Kitchen: 12 to 96 tiles; Mess Hall 12 to 64.</summary>
        public const int PantryMinSize = 12;
        public const int PantryMaxSize = 64;

        // ---- Substation: batteries without generators ------------------------------------------------
        /// <summary>
        /// Share of a battery's self-discharge removed. Vanilla leak: Battery 1.67 J/s (1 kJ per cycle), Jumbo Battery 3.33 J/s
        /// (2 kJ per cycle), Smart Battery 0.67 J/s (0.4 kJ per cycle). Halving saves at most ~1 kJ per Jumbo per cycle.
        /// At most 75%, so a battery always leaks.
        /// </summary>
        public static float SubstationLeakReduction => Mathf.Min(0.5f * WorkScale, 0.75f);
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
        public static float LockerRoomDurabilityBonus => 0.2f * WorkScale;
        public const int LockerRoomMinDocks = 2;
        public const int LockerRoomMinSize = 12;
        public const int LockerRoomMaxSize = 64;

        // ---- Mud Room: wash stations in a room at the edge of the base ---------------------------------
        /// <summary>
        /// Added to the work efficiency of hand-wash stations and Ore Scrubbers in the room: Wash Basin and Sink 5 s to 4 s,
        /// Ore Scrubber 10.2 s to 8.2 s. Germs removed and water used per wash are unchanged.
        /// Vanilla: a lit workplace +0.15, Laboratory +0.10.
        /// </summary>
        public static float MudRoomWashSpeedBonus => 0.25f * WorkScale;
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

        // ---- Bonuses in the game's own rooms -----------------------------------------------------------
        /// <summary>
        /// Health per second added for a patient on a Triage Cot in a Hospital. Triage Cot: +0.083 HP/s (50 per cycle),
        /// +0.125 HP/s (75 per cycle) once a doctor has treated the patient; this adds 15 per cycle, 30% or 20% faster.
        /// </summary>
        public static float HospitalHealBonus => 0.025f * WorkScale;
        /// <summary>The share shown to the player for HospitalHealBonus (between the untreated and treated rates).</summary>
        public static float HospitalHealShare => 0.25f * WorkScale;
        /// <summary>Added to the work efficiency of doctors at a Sick Bay or Disease Clinic in a Hospital (Disease Clinic: 60 s to 48 s).</summary>
        public static float HospitalDoctorSpeedBonus => 0.25f * WorkScale;
        /// <summary>Added to the work efficiency of Duplicant-operated cooking stations in a Kitchen. Laboratory: +0.10 for science buildings.</summary>
        public static float KitchenCookingSpeedBonus => 0.10f * WorkScale;
        /// <summary>Share added to the duration of Farm Station fertilizer given to a plant in a Greenhouse.</summary>
        public static float GreenhouseFertilizerBonus => 0.25f * WorkScale;
    }

    /// <summary>
    /// Adds room types to the game's room system. Each is a RoomType in Db.RoomTypes, so the room overlay, its
    /// legend, the room criteria panel and the codex show them like the game's own rooms. The first three
    /// (Workshop, Gallery, Private Washroom) are here; the others are in Features\MoreRooms\. How they fit the
    /// game's room selection, and how they are switched at run time: ModRooms. The Gym belongs to GymSchedule.
    /// The Private Washroom upgrades the Washroom and Latrine, the way the game's Private Bedroom upgrades the
    /// Luxury Barracks.
    ///
    /// Nothing is saved: rooms are recomputed by the game, the components added to buildings are not
    /// serialised, and morale effects stored on Duplicants are skipped by Effects.OnDeserialized when the
    /// mod is gone.
    /// </summary>
    [FeatureInfo(FeatureCategory.Rooms, "sprite:overlay_rooms|sprite:codexIconRooms", Tags = FeatureTags.ChangesBalance | FeatureTags.AddsContent, Summary = "Adds ten new room types, each with its own bonus, and optional bonuses for the Hospital, Kitchen and Greenhouse.", IdeaBy = "pether.pg", IdeaMod = "Rooms Expanded", Stage = FeatureStage.Beta)]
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

        /// <summary>Not saved; set on prefabs at start-up (finished artworks also carry GameTags.Decoration, set by Artable.RefreshDecorTag).</summary>
        internal static readonly Tag ArtworkTag = TagManager.Create("GravitasToolkit_Artwork");
        /// <summary>Not saved; set on each qualifying fabricator as it spawns.</summary>
        internal static readonly Tag WorkshopStationTag = TagManager.Create("GravitasToolkit_WorkshopStation");

        /// <summary>The morale modifier of each room effect, with its morale at 100%.</summary>
        private static readonly Dictionary<AttributeModifier, float> moraleModifiers = new Dictionary<AttributeModifier, float>();

        private static MoreRooms instance;

        internal static ModRoomType Workshop;
        internal static ModRoomType Gallery;
        internal static ModRoomType PrivateWashroom;

        public MoreRooms()
        {
            instance = this;
        }

        public override string Id => "MoreRooms";

        public override bool IsWanted(Options options) => options.MoreRooms;

        protected override void InstallPatches()
        {
            ModRooms.Install(this);
            Postfix(AccessTools.Constructor(typeof(RoomTypes), new[] { typeof(ResourceSet) }),
                nameof(RoomTypes_Ctor_Postfix), "RoomTypes(ResourceSet)");
            Postfix(AccessTools.Method(typeof(BuildingConfigManager), nameof(BuildingConfigManager.RegisterBuilding)),
                nameof(RegisterBuilding_Postfix), "BuildingConfigManager.RegisterBuilding");
            Postfix(AccessTools.Method(typeof(BuildRoomType), nameof(BuildRoomType.Success)),
                nameof(BuildRoomType_Success_Postfix), "BuildRoomType.Success");
            InstallBonusPatches();
            InstallGameRoomPatches();
            ForgetOnSceneLoad(() =>
            {
                PantryFood.Attached.Clear();
                RoomBonusBuilding.ForgetColony();
            });
        }

        protected override void OnActiveChanged()
        {
            ModRooms.RefreshEnabled();
            RoomBonusBuilding.RefreshOptionBonuses();
        }

        public override void OnOptionsChanged()
        {
            ModRooms.RefreshEnabled();
            // Those under an effect hold its modifier object, so they follow at once.
            foreach (KeyValuePair<AttributeModifier, float> morale in moraleModifiers)
            {
                morale.Key.SetValue(MoreRoomsTuning.Morale(morale.Value));
            }
            pantryRotModifier?.SetValue(MoreRoomsTuning.PantryRotReduction);
            hospitalCareModifier?.SetValue(MoreRoomsTuning.HospitalHealBonus);
            RoomBonusBuilding.RefreshOptionBonuses();
        }

        /// <summary>A room's switch: this feature active and the room's own option on.</summary>
        private static Func<bool> On(Func<Options, bool> option)
        {
            return () => instance.Active && Options.Instance != null && option(Options.Instance);
        }

        // ---- Registration -----------------------------------------------------------------------------

        private static void RoomTypes_Ctor_Postfix(RoomTypes __instance)
        {
            try
            {
                Workshop = Gallery = PrivateWashroom = null;
                moraleModifiers.Clear();
                ClearNewRooms();
                Options options = Options.Instance;
                if (!instance.Active || options == null)
                {
                    return;
                }
                RegisterGameRoomEffects();
                RoomTypeCategories categories = Db.Get().RoomTypeCategories;
                if (options.MoreRoomsWorkshop)
                {
                    Workshop = ModRooms.Register(__instance, new ModRoomType(WorkshopId, WorkshopName, WorkshopDescription, WorkshopTooltip, WorkshopEffect,
                        categories.Industrial,
                        new RoomConstraints.Constraint(bc => Workshop.enabled && bc.HasTag(WorkshopStationTag), null,
                            MoreRoomsTuning.WorkshopMinStations, WorkshopStationsName, WorkshopStationsDescription),
                        new[] { ModRooms.MinSize(MoreRoomsTuning.WorkshopMinSize), ModRooms.MaxSize(MoreRoomsTuning.WorkshopMaxSize) },
                        null, 16, null, 1, On(o => o.MoreRoomsWorkshop)));
                }
                if (options.MoreRoomsGallery)
                {
                    Effect effect = MoraleEffect(GalleryEffectId, GalleryEffectName, GalleryEffectTooltip,
                        MoreRoomsTuning.GalleryMorale, MoreRoomsTuning.GalleryDurationCycles, ParkStompGroup, 0);
                    Gallery = ModRooms.Register(__instance, new ModRoomType(GalleryId, GalleryName, GalleryDescription, GalleryTooltip, GalleryEffect,
                        categories.Recreation,
                        new RoomConstraints.Constraint(bc => Gallery.enabled && bc.HasTag(ArtworkTag) && bc.HasTag(GameTags.Decoration), null,
                            MoreRoomsTuning.GalleryMinArtworks, GalleryArtworksName, GalleryArtworksDescription),
                        new[] { RoomConstraints.NO_INDUSTRIAL_MACHINERY, ModRooms.MinSize(MoreRoomsTuning.GalleryMinSize), ModRooms.MaxSize(MoreRoomsTuning.GalleryMaxSize) },
                        new[] { effect.Id }, 21, null, 0, On(o => o.MoreRoomsGallery)));
                }
                if (options.MoreRoomsPrivateWashroom)
                {
                    Effect effect = MoraleEffect(PrivateWashroomEffectId, PrivateWashroomEffectName, PrivateWashroomEffectTooltip,
                        MoreRoomsTuning.PrivateWashroomMorale, MoreRoomsTuning.PrivateWashroomDurationCycles, BathroomStompGroup, 0);
                    PrivateWashroom = ModRooms.Register(__instance, new ModRoomType(PrivateWashroomId, PrivateWashroomName, PrivateWashroomDescription,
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
                            ModRooms.MinSize(MoreRoomsTuning.PrivateWashroomMinSize),
                            ModRooms.MaxSize(MoreRoomsTuning.PrivateWashroomMaxSize),
                        },
                        new[] { effect.Id }, 2, new[] { __instance.Latrine, __instance.PlumbedBathroom }, 1, On(o => o.MoreRoomsPrivateWashroom)));
                    PrivateWashroom.legendAfter = new[] { __instance.PlumbedBathroom };
                }
                RegisterNewRooms(__instance, options, categories);
            }
            catch (Exception e)
            {
                Log.WarnOnce("MoreRooms.Register", e);
            }
        }

        private static Effect MoraleEffect(string id, string name, string tooltip, float morale, float cycles, string stompGroup, int stompPriority)
        {
            // As the game's own room effects (modifiers table): not listed as a status, floating text on gain.
            Effect effect = new Effect(id, name, tooltip, cycles * 600f, false, true, false, (string)null, -1f, stompGroup);
            effect.stompPriority = stompPriority;
            AttributeModifier modifier = new AttributeModifier(Db.Get().Attributes.QualityOfLife.Id, MoreRoomsTuning.Morale(morale), name, is_readonly: false);
            moraleModifiers.Add(modifier, morale);
            effect.Add(modifier);
            Db.Get().effects.Add(effect);
            return effect;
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
                PrepareGameRoomBuilding(go);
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
                Subscribe((int)GameHashes.ChangeRoom, OnChangeRoom, this);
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
        /// efficiency bonus while the station stands in one.
        /// </summary>
        [SkipSaveFileSerialization]
        internal sealed class WorkshopStation : EfficiencyRoomBonus
        {
            private static StatusItem statusItem;

            protected override int BoostProviderId => 0x51C07A01;

            protected override string BoostName => WorkshopName;

            protected override float Bonus => MoreRoomsTuning.WorkshopEfficiencyBonus;

            protected override bool Init()
            {
                // Decided at spawn, not on the prefab: subclasses set their chore type in OnPrefabInit, the Egg Cracker in OnSpawn.
                ComplexFabricator fabricator = GetComponent<ComplexFabricator>();
                workable = GetComponent<ComplexFabricatorWorkable>();
                if (fabricator == null || workable == null || !fabricator.duplicantOperated
                    || fabricator.choreType != Db.Get().ChoreTypes.Fabricate || GetComponent<EggCracker>() != null)
                {
                    return false;
                }
                GetComponent<KPrefabID>().AddTag(WorkshopStationTag);
                return true;
            }

            protected override bool IsBonusRoom(RoomType type) => type == Workshop;

            protected override StatusItem GetStatusItem(RoomType type)
            {
                return statusItem ?? (statusItem = ModRooms.MakeStatusItem("GravitasToolkit_WorkshopBonus", WorkshopStatusName,
                    WorkshopStatusTooltip, () => MoreRoomsTuning.WorkshopEfficiencyBonus));
            }
        }
    }
}
