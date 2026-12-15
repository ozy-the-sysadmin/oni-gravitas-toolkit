using System.Collections.Generic;
using UnityEngine;

namespace GravitasToolkit.Features.DupeLife.Social
{
    /// <summary>
    /// How well two Duplicants are matched, from -1 to 1, fixed per pair: shared interests raise it, and a stable
    /// per-pair spread (from the two ids) keeps it from being the same for everyone. Most pairs share no interest (each
    /// Duplicant has one to three of about a dozen) and land within ±0.5 of 0; a shared interest adds a quarter.
    /// </summary>
    internal static class Compatibility
    {
        private const float PerSharedInterest = 0.25f;
        private const float Spread = 0.5f;

        public static float Of(MinionIdentity x, MinionIdentity y)
        {
            if (x == null || y == null)
            {
                return 0f;
            }
            int shared = 0;
            if (x.TryGetComponent(out MinionResume rx) && y.TryGetComponent(out MinionResume ry))
            {
                foreach (KeyValuePair<HashedString, float> aptitude in rx.AptitudeBySkillGroup)
                {
                    if (aptitude.Value > 0f && ry.AptitudeBySkillGroup.TryGetValue(aptitude.Key, out float other) && other > 0f)
                    {
                        shared++;
                    }
                }
            }
            float value = shared * PerSharedInterest + Spread * Noise(SocialLedger.IdOf(x), SocialLedger.IdOf(y));
            return Mathf.Clamp(value, -1f, 1f);
        }

        /// <summary>A stable value from -1 to 1 for the pair, centred (sum of two uniforms).</summary>
        private static float Noise(int x, int y)
        {
            uint h = (uint)PairData.Key(x, y).GetHashCode();
            h ^= h >> 16; h *= 0x7feb352d; h ^= h >> 15; h *= 0x846ca68b; h ^= h >> 16;
            float u1 = (h & 0xffff) / 65535f;
            float u2 = (h >> 16) / 65535f;
            return u1 + u2 - 1f;
        }
    }
}
