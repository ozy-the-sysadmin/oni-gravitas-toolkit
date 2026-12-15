using System;
using GravitasToolkit.Features.DupeLife.Social;
using HarmonyLib;
using UnityEngine;

namespace GravitasToolkit.Features.DupeLife.Places
{
    /// <summary>
    /// A room with exactly two Comfy Beds owned by two partners counts as a Private Bedroom. The Private Bedroom's
    /// "single Comfy Bed" rule (the public <c>RoomConstraints.LUXURY_BED_SINGLE.room_criteria</c>, shared by every room
    /// type that uses it) becomes "original, or two Comfy Beds whose owners are partners". Room types are worked out
    /// again on every load, so with the option off (nothing wrapped) existing rooms are vanilla again. Rooms are
    /// re-checked when a partnership forms or ends (<see cref="OnPartnersChanged"/>) and when a Comfy Bed changes owner.
    /// </summary>
    internal static class PartnerBedroom
    {
        private const int AssigneeChanged = 684616645;
        private static Func<Room, bool> original;

        public static void Install()
        {
            DupeLifeFeature.Patch(AccessTools.Method(typeof(Bed), "OnSpawn"), "Bed.OnSpawn", typeof(PartnerBedroom),
                postfix: nameof(Bed_OnSpawn_Postfix));
        }

        /// <summary>Wraps the rule once the game's database is built (touching RoomConstraints earlier would fix its texts before translations load).</summary>
        public static void Wrap()
        {
            RoomConstraints.Constraint single = RoomConstraints.LUXURY_BED_SINGLE;
            if (original == null && single?.room_criteria != null)
            {
                original = single.room_criteria;
                single.room_criteria = Criteria;
            }
        }

        private static bool Criteria(Room room)
        {
            if (original(room))
            {
                return true;
            }
            try
            {
                return TwoPartnerBeds(room);
            }
            catch (Exception e)
            {
                Log.WarnOnce("PartnerBedroom.Criteria", e);
                return false;
            }
        }

        /// <summary>Exactly two Comfy Beds in the room, owned by two Duplicants who are partners.</summary>
        public static bool TwoPartnerBeds(Room room)
        {
            SocialLedger ledger = SocialLedger.Instance;
            if (ledger == null || !LifeOptions.PartnerBedroom || room?.buildings == null)
            {
                return false;
            }
            int a = 0, b = 0, beds = 0;
            foreach (KPrefabID building in room.buildings)
            {
                if (building == null || !building.HasTag(RoomConstraints.ConstraintTags.LuxuryBedType))
                {
                    continue;
                }
                if (++beds > 2)
                {
                    return false;
                }
                int owner = OwnerId(building);
                if (owner == 0)
                {
                    return false;
                }
                if (beds == 1) a = owner; else b = owner;
            }
            if (beds != 2 || a == b)
            {
                return false;
            }
            PairData pair = ledger.Find(a, b);
            return pair != null && pair.Tie == Tie.Partner;
        }

        /// <summary>The InstanceID of the Duplicant who owns the bed, or 0.</summary>
        private static int OwnerId(KPrefabID bed)
        {
            if (!bed.TryGetComponent(out Assignable assignable) || !(assignable.assignee is MinionAssignablesProxy proxy))
            {
                return 0;
            }
            GameObject target = proxy.GetTargetGameObject();
            return target != null && target.TryGetComponent(out KPrefabID id) ? id.InstanceID : 0;
        }

        private static void Bed_OnSpawn_Postfix(Bed __instance)
        {
            try
            {
                if (__instance.TryGetComponent(out KPrefabID id) && id.HasTag(RoomConstraints.ConstraintTags.LuxuryBedType)
                    && !__instance.TryGetComponent(out SharedBedSide _))
                {
                    __instance.Subscribe(AssigneeChanged, (bed, data) => Recheck(((Bed)bed).gameObject), __instance);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PartnerBedroom.Bed", e);
            }
        }

        /// <summary>Two Duplicants became partners or stopped being partners: the rooms of their beds are worked out again.</summary>
        public static void OnPartnersChanged(MinionIdentity x, MinionIdentity y)
        {
            if (original == null)
            {
                return;
            }
            try
            {
                RecheckBedOf(x);
                RecheckBedOf(y);
            }
            catch (Exception e)
            {
                Log.WarnOnce("PartnerBedroom.Partners", e);
            }
        }

        private static void RecheckBedOf(MinionIdentity m)
        {
            Ownables owner = m != null ? m.GetSoleOwner() : null;
            Assignable bed = owner != null ? owner.GetAssignable(Db.Get().AssignableSlots.Bed) : null;
            if (bed != null)
            {
                Recheck(bed.gameObject);
            }
        }

        /// <summary>Works out the room of <paramref name="bed"/> again when it holds two Comfy Beds (the only case the rule changes).</summary>
        private static void Recheck(GameObject bed)
        {
            try
            {
                if (bed == null || Game.Instance == null || Game.Instance.roomProber == null)
                {
                    return;
                }
                int cell = Grid.PosToCell(bed);
                CavityInfo cavity = Grid.IsValidCell(cell) ? Game.Instance.roomProber.GetCavityForCell(cell) : null;
                if (cavity?.room == null)
                {
                    return;
                }
                int beds = 0;
                foreach (KPrefabID building in cavity.buildings)
                {
                    if (building != null && building.HasTag(RoomConstraints.ConstraintTags.LuxuryBedType))
                    {
                        beds++;
                    }
                }
                if (beds == 2)
                {
                    Game.Instance.roomProber.UpdateRoom(cavity);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PartnerBedroom.Recheck", e);
            }
        }
    }
}
