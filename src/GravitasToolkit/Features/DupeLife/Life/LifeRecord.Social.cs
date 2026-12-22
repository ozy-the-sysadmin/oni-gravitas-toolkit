using KSerialization;
using UnityEngine;

namespace GravitasToolkit.Features.DupeLife.Life
{
    /// <summary>
    /// The Social need, 0 to 100: chats, greetings, meals and breaks with others fill it (each kind once a day,
    /// <see cref="LifeEvents.SocialFill"/>); each cycle drains it
    /// (<see cref="LifeOptions.SocialDrainPerDay"/>). It never touches morale: a day ending well socialised
    /// (at <see cref="WellSocialisedOn"/> or more) is a good Company event, and a day ending lonely (below
    /// <see cref="LonelyBelow"/> after <see cref="LonelyAfterDays"/> low day ends in a row) a bad one.
    /// </summary>
    public sealed partial class LifeRecord
    {
        public const float SocialMax = 100f;
        public const float SocialStart = 50f;
        public const float WellSocialisedOn = 70f;
        public const float LonelyBelow = 30f;
        public const int LonelyAfterDays = 3;

        [Serialize] private float social = SocialStart;
        /// <summary>Day ends in a row with the need below <see cref="LonelyBelow"/>.</summary>
        [Serialize] private int lowDays;

        public float Social => social;

        public int LowDays => lowDays;

        /// <summary>Low for <see cref="LonelyAfterDays"/> day ends in a row and still low.</summary>
        public bool IsLonely => social < LonelyBelow && lowDays >= LonelyAfterDays;

        private void Fill(float amount)
        {
            if (amount <= 0f)
            {
                return;
            }
            if (gameObject.HasTag(LifePerks.GoodListenerTag))
            {
                amount *= 1f + LifePerks.GoodListenerFill;
            }
            social = Mathf.Min(SocialMax, social + amount);
            if (social >= LonelyBelow)
            {
                lowDays = 0;
            }
        }

        private void Drain()
        {
            social = Mathf.Max(0f, social - LifeOptions.SocialDrainPerDay);
            lowDays = social < LonelyBelow ? lowDays + 1 : 0;
        }

        /// <summary>Tests: puts the need at <paramref name="value"/> after <paramref name="low"/> low day ends.</summary>
        public void SetSocialForTest(float value, int low)
        {
            social = value;
            lowDays = low;
        }
    }
}
