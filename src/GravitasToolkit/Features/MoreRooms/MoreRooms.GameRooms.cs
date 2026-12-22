using System;
using HarmonyLib;
using Klei.AI;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Small bonuses for some of the game's own rooms, each behind its own option and switched at once (no room type
    /// is added, so nothing waits for a restart beyond this feature itself):
    /// - Hospital: a patient on a Triage Cot heals faster (an unsaved effect for as long as they lie there), and doctors
    ///   at a Sick Bay or Disease Clinic work faster.
    /// - Kitchen: Duplicant-operated cooking stations work faster.
    /// - Greenhouse: Farm Station fertilizer lasts longer.
    /// The efficiency boosts and the Hospital effect are not saved. A longer fertilizer effect is saved by the game as a
    /// plain remaining time, which stays valid without the mod.
    /// </summary>
    internal sealed partial class MoreRooms
    {
        private static LocString HospitalCareName = "Hospital care";
        private static LocString HospitalCareTooltip = "This Duplicant is recovering on a cot in a Hospital\n\nHealth is restored faster";
        private static LocString HospitalCotStatusName = "Hospital";
        private static LocString HospitalCotStatusTooltip = "This cot is in a Hospital\n\nPatients on it heal about {0} faster";
        private static LocString HospitalDoctorStatusName = "Hospital";
        private static LocString HospitalDoctorStatusTooltip = "This station is in a Hospital\n\nDoctors treat patients here {0} faster";
        private static LocString KitchenStatusName = "Kitchen";
        private static LocString KitchenStatusTooltip = "This station is in a Kitchen\n\nDuplicants cooking here work {0} faster";

        private const string HospitalCareEffectId = "GravitasToolkit_HospitalCare";
        /// <summary>The game's Farm Station fertilizer effect on a plant (Tinkerable.MakeFarmTinkerable).</summary>
        private const string FarmTinkerEffectId = "FarmTinker";

        private static Effect hospitalCare;
        private static AttributeModifier hospitalCareModifier;
        private static readonly Func<bool> HospitalBonusOn = On(o => o.MoreRoomsHospitalBonus);
        private static readonly Func<bool> KitchenBonusOn = On(o => o.MoreRoomsKitchenBonus);
        private static readonly Func<bool> GreenhouseBonusOn = On(o => o.MoreRoomsGreenhouseBonus);

        private void InstallGameRoomPatches()
        {
            Postfix(AccessTools.Method(typeof(Clinic), nameof(Clinic.OnStartWork)), nameof(Clinic_OnStartWork_Postfix), "Clinic.OnStartWork");
            Postfix(AccessTools.Method(typeof(Clinic), nameof(Clinic.OnStopWork)), nameof(Clinic_OnStopWork_Postfix), "Clinic.OnStopWork");
            Postfix(AccessTools.Method(typeof(Tinkerable), nameof(Tinkerable.OnCompleteWork)), nameof(Tinkerable_OnCompleteWork_Postfix), "Tinkerable.OnCompleteWork");
        }

        /// <summary>Called from the RoomTypes constructor postfix, when the effects of the Db exist.</summary>
        private static void RegisterGameRoomEffects()
        {
            // Shown in the Duplicant's status list, no floating text; lasts while the patient lies there, never saved (added with should_save false).
            hospitalCare = new Effect(HospitalCareEffectId, HospitalCareName, HospitalCareTooltip, 0f, true, false, false);
            hospitalCareModifier = new AttributeModifier(Db.Get().Amounts.HitPoints.deltaAttribute.Id, MoreRoomsTuning.HospitalHealBonus, HospitalCareName, is_readonly: false);
            hospitalCare.Add(hospitalCareModifier);
            Db.Get().effects.Add(hospitalCare);
        }

        /// <summary>Called from the RegisterBuilding postfix.</summary>
        private static void PrepareGameRoomBuilding(GameObject go)
        {
            if (go.GetComponent<Clinic>() != null)
            {
                go.AddOrGet<HospitalCot>();
            }
            if (go.GetComponent<DoctorStationDoctorWorkable>() != null)
            {
                go.AddOrGet<HospitalDoctor>();
            }
            if (go.HasTag(RoomConstraints.ConstraintTags.CookTop) && go.GetComponent<ComplexFabricator>() != null)
            {
                go.AddOrGet<KitchenStation>();
            }
        }

        private static void Clinic_OnStartWork_Postfix(Clinic __instance, WorkerBase worker)
        {
            try
            {
                HospitalCot cot = __instance.GetComponent<HospitalCot>();
                if (cot != null && cot.Boosted)
                {
                    SetHospitalCare(worker, true);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("MoreRooms.HospitalStart", e);
            }
        }

        private static void Clinic_OnStopWork_Postfix(WorkerBase worker)
        {
            try
            {
                SetHospitalCare(worker, false);
            }
            catch (Exception e)
            {
                Log.WarnOnce("MoreRooms.HospitalStop", e);
            }
        }

        private static void SetHospitalCare(WorkerBase patient, bool on)
        {
            Effects effects = patient == null || hospitalCare == null ? null : patient.GetComponent<Effects>();
            if (effects == null || effects.HasEffect(hospitalCare) == on)
            {
                return;
            }
            if (on)
            {
                effects.Add(hospitalCare, false);
            }
            else
            {
                effects.Remove(hospitalCare);
            }
        }

        /// <summary>Fertilizer given to a plant in a Greenhouse lasts longer (the plant's own effect is saved by the game).</summary>
        private static void Tinkerable_OnCompleteWork_Postfix(Tinkerable __instance)
        {
            if (!GreenhouseBonusOn() || __instance.addedEffect != FarmTinkerEffectId)
            {
                return;
            }
            try
            {
                RoomTracker tracker = __instance.GetComponent<RoomTracker>();
                Effects effects = __instance.GetComponent<Effects>();
                if (tracker == null || tracker.room == null || tracker.room.roomType != Db.Get().RoomTypes.Farm || effects == null)
                {
                    return;
                }
                EffectInstance fertilizer = effects.Get(FarmTinkerEffectId);
                if (fertilizer != null)
                {
                    fertilizer.timeRemaining *= 1f + MoreRoomsTuning.GreenhouseFertilizerBonus;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("MoreRooms.Greenhouse", e);
            }
        }

        /// <summary>A Triage Cot in a Hospital: the patient lying on it gets Hospital care.</summary>
        [SkipSaveFileSerialization]
        internal sealed class HospitalCot : RoomBonusBuilding
        {
            private static StatusItem statusItem;
            private Clinic clinic;

            internal bool Boosted { get; private set; }

            protected override bool FollowsOptions => true;

            protected override bool Init()
            {
                clinic = GetComponent<Clinic>();
                return clinic != null;
            }

            protected override bool IsBonusRoom(RoomType type) => type == Db.Get().RoomTypes.Hospital && HospitalBonusOn();

            protected override void Apply(bool on)
            {
                Boosted = on;
                SetHospitalCare(clinic.worker, on);
            }

            protected override StatusItem GetStatusItem(RoomType type)
            {
                return statusItem ?? (statusItem = ModRooms.MakeStatusItem("GravitasToolkit_HospitalCotBonus", HospitalCotStatusName,
                    HospitalCotStatusTooltip, () => MoreRoomsTuning.HospitalHealShare));
            }
        }

        /// <summary>A Sick Bay or Disease Clinic in a Hospital: the doctor works faster.</summary>
        [SkipSaveFileSerialization]
        internal sealed class HospitalDoctor : EfficiencyRoomBonus
        {
            private static StatusItem statusItem;

            protected override int BoostProviderId => 0x51C07A03;

            protected override string BoostName => HospitalDoctorStatusName;

            protected override float Bonus => MoreRoomsTuning.HospitalDoctorSpeedBonus;

            protected override bool FollowsOptions => true;

            protected override bool Init()
            {
                workable = GetComponent<DoctorStationDoctorWorkable>();
                return workable != null;
            }

            protected override bool IsBonusRoom(RoomType type) => type == Db.Get().RoomTypes.Hospital && HospitalBonusOn();

            protected override StatusItem GetStatusItem(RoomType type)
            {
                return statusItem ?? (statusItem = ModRooms.MakeStatusItem("GravitasToolkit_HospitalDoctorBonus", HospitalDoctorStatusName,
                    HospitalDoctorStatusTooltip, () => MoreRoomsTuning.HospitalDoctorSpeedBonus));
            }
        }

        /// <summary>A Duplicant-operated cooking station in a Kitchen works faster.</summary>
        [SkipSaveFileSerialization]
        internal sealed class KitchenStation : EfficiencyRoomBonus
        {
            private static StatusItem statusItem;

            protected override int BoostProviderId => 0x51C07A04;

            protected override string BoostName => KitchenStatusName;

            protected override float Bonus => MoreRoomsTuning.KitchenCookingSpeedBonus;

            protected override bool FollowsOptions => true;

            protected override bool Init()
            {
                // At spawn: cooking stations set duplicantOperated and their chore type in OnPrefabInit.
                ComplexFabricator fabricator = GetComponent<ComplexFabricator>();
                workable = GetComponent<ComplexFabricatorWorkable>();
                return fabricator != null && workable != null && fabricator.duplicantOperated;
            }

            protected override bool IsBonusRoom(RoomType type) => type == Db.Get().RoomTypes.Kitchen && KitchenBonusOn();

            protected override StatusItem GetStatusItem(RoomType type)
            {
                return statusItem ?? (statusItem = ModRooms.MakeStatusItem("GravitasToolkit_KitchenBonus", KitchenStatusName,
                    KitchenStatusTooltip, () => MoreRoomsTuning.KitchenCookingSpeedBonus));
            }
        }
    }
}
