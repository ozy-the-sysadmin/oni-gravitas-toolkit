using System;
using System.Collections.Generic;
using Database;
using GravitasToolkit.Core;
using Klei.AI;
using TUNING;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The Gym room, where Exercise shifts are spent: Manual Generators in a room of their own, with an Athletics
    /// bonus for whoever runs them. A ModRoomType (see ModRooms); nothing is saved.
    /// </summary>
    internal sealed partial class GymSchedule
    {
        // ---- Player-facing text ---------------------------------------------------------------------
        private static LocString GymName = "Gym";
        private static LocString GymDescription = "A room where Duplicants keep fit on Manual Generators.\n\nExercise shifts are spent on a Gym's Manual Generators, training Athletics.";
        private static LocString GymTooltip = "Exercise shifts are spent on a Gym's Manual Generators, training Athletics";
        private static LocString GymEffect = "- Athletics training";
        private static LocString GymGeneratorsName = "Two Manual Generators";
        private static LocString GymGeneratorsDescription = "Requires two or more Manual Generators";
        private static LocString NoOtherGeneratorsName = "No other generators";
        private static LocString NoOtherGeneratorsDescription = "Cannot contain generators other than Manual Generators";
        private static LocString GymStatusTooltip = "This generator is in a Gym\n\nDuplicants running it gain {0} more Athletics experience";

        // ---- Ids and tuning ---------------------------------------------------------------------------
        private const string GymId = "GravitasToolkit_Gym";
        /// <summary>
        /// Extra Athletics experience while running a Manual Generator there, as a share of what it gives already
        /// (ATTRIBUTE_LEVELING.ALL_DAY_EXPERIENCE = 1.25). Vanilla experience multipliers range 1.25 (all-day jobs) to 4
        /// (part-day jobs): +25% keeps the generator an all-day job, and the setting's +200% stays under 4. At 0 the Gym
        /// is only where Exercise shifts happen.
        /// </summary>
        private static float GymAthleticsBonus => Options.Instance.GymScheduleAthletics / 100f;
        private const int GymMinGenerators = 2;
        private const int GymMinSize = 12;
        private const int GymMaxSize = 64;

        /// <summary>The Gym room type, or null when it was not registered at start-up.</summary>
        internal static ModRoomType Gym;

        private static void RoomTypes_Ctor_Postfix(RoomTypes __instance)
        {
            try
            {
                Gym = ModRooms.Register(__instance, new ModRoomType(GymId, GymName, GymDescription, GymTooltip, GymEffect,
                    Db.Get().RoomTypeCategories.Recreation,
                    new RoomConstraints.Constraint(bc => Gym.enabled && bc.HasTag(ModRooms.ManualGeneratorTag), null,
                        GymMinGenerators, GymGeneratorsName, GymGeneratorsDescription),
                    new[]
                    {
                        ModRooms.NoneWithTag(ModRooms.OtherGeneratorTag, NoOtherGeneratorsName, NoOtherGeneratorsDescription),
                        RoomConstraints.DECORATIVE_ITEM,
                        ModRooms.MinSize(GymMinSize),
                        ModRooms.MaxSize(GymMaxSize),
                    },
                    null, 28, null, 1, () => instance.Active), countsGenerators: true);
                Gym.legendAfter = new RoomType[] { __instance.RecRoom };
            }
            catch (Exception e)
            {
                Gym = null;
                Log.WarnOnce("GymSchedule.Room", e);
            }
        }

        /// <summary>Extra Athletics experience for running a Manual Generator in a Gym, on top of the generator's own.</summary>
        private static void AddGymExperience(ManualGenerator generator, WorkerBase worker, float dt)
        {
            if (worker == null || GymGenerator.Boosted.Count == 0 || !GymGenerator.Boosted.Contains(generator))
            {
                return;
            }
            AttributeLevels levels = worker.GetComponent<AttributeLevels>();
            if (levels != null)
            {
                levels.AddExperience(Db.Get().Attributes.Athletics.Id, dt, DUPLICANTSTATS.ATTRIBUTE_LEVELING.ALL_DAY_EXPERIENCE * GymAthleticsBonus);
            }
        }

        /// <summary>Lists Manual Generators in a Gym for the experience bonus.</summary>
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

            protected override bool FollowsOptions => true;

            protected override bool IsBonusRoom(RoomType type) => type == Gym && GymAthleticsBonus > 0f;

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

            protected override StatusItem GetStatusItem(RoomType type)
            {
                return statusItem ?? (statusItem = ModRooms.MakeStatusItem("GravitasToolkit_GymBonus", GymName,
                    GymStatusTooltip, () => GymAthleticsBonus));
            }
        }
    }
}
