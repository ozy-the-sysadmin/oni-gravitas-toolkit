using System;
using System.Collections.Generic;

namespace GravitasToolkit.Features.DupeLife.Life
{
    /// <summary>What a Duplicant's two tracks are picked from: interests, vanilla traits, recent activity and the colony's.</summary>
    public sealed class TrackProfile
    {
        /// <summary>Interests (skill-group aptitudes) pointing to each track.</summary>
        public readonly float[] Interests = new float[LifeTracks.Count];
        /// <summary>The Duplicant's trait ids (joy and stress reactions included).</summary>
        public readonly HashSet<string> Traits = new HashSet<string>();
        /// <summary>The Duplicant's recent daily good points per track (0 to 3).</summary>
        public readonly float[] Activity = new float[LifeTracks.Count];
        /// <summary>The colony's average of the same, so only what sets this Duplicant apart counts for a lifestyle.</summary>
        public readonly float[] ColonyActivity = new float[LifeTracks.Count];
        /// <summary>A stable number for the Duplicant (its instance id): a tie between tracks always breaks the same way.</summary>
        public int Id;

        /// <summary>A trait of the Duplicant. A Bionic's starting booster counts as an interest in its skill group (the game pairs them in ARCHETYPE_BIONIC_TRAIT_COMPATIBILITY).</summary>
        public void AddTrait(string id)
        {
            if (string.IsNullOrEmpty(id) || !Traits.Add(id) || !id.StartsWith(BionicUpgradeComponentConfig.STARTING_TRAIT_PREFIX, StringComparison.Ordinal))
            {
                return;
            }
            string booster = id.Substring(BionicUpgradeComponentConfig.STARTING_TRAIT_PREFIX.Length);
            foreach (KeyValuePair<string, List<string>> group in TUNING.DUPLICANTSTATS.ARCHETYPE_BIONIC_TRAIT_COMPATIBILITY)
            {
                if (group.Value.Contains(booster))
                {
                    AddInterest(group.Key);
                    return;
                }
            }
        }

        public void AddInterest(string skillGroup)
        {
            LifeTrack t = LifeTracks.OfSkillGroup(skillGroup);
            if (t != LifeTrack.None)
            {
                Interests[(int)t] += 1f;
            }
        }
    }

    /// <summary>
    /// A Duplicant follows one track led by work and one led by lifestyle, never the same one twice.
    /// Work: the best of Craft, Care, Discovery and Expression by interests (a Bionic's starting booster counts as one;
    /// weighted by how few skill groups point to the track, so Craft's six groups do not swamp Expression's one) plus
    /// recent activity. Lifestyle: the best of Comfort,
    /// Company, Discovery and Expression by the Duplicant's vanilla traits (every Duplicant has a joy and a stress
    /// reaction, which spreads a colony) plus recent activity above the colony's average. Ties break by a fixed
    /// per-Duplicant shuffle.
    /// </summary>
    public static class TrackPicker
    {
        public static readonly LifeTrack[] WorkTracks = { LifeTrack.Craft, LifeTrack.Care, LifeTrack.Discovery, LifeTrack.Expression };
        public static readonly LifeTrack[] LifestyleTracks = { LifeTrack.Comfort, LifeTrack.Company, LifeTrack.Discovery, LifeTrack.Expression };

        /// <summary>Work score of one interest, by track (Craft, Comfort, Company, Discovery, Care, Expression); with the leans below,
        /// tuned on 600 generated Duplicants (20 colonies of 30) to about a third of a colony on each track.</summary>
        private static readonly float[] InterestWeights = { 3f, 0f, 0f, 8f, 6f, 12f };
        /// <summary>Score per point of daily activity (0 to 3).</summary>
        public const float ActivityWeight = 4f;
        public const float JoyLean = 5f;
        public const float StressLean = 4f;
        public const float TraitLean = 3f;

        /// <summary>How each vanilla trait leans a lifestyle track (negative: away from it).</summary>
        private static readonly Dictionary<string, KeyValuePair<LifeTrack, float>> Leans = new Dictionary<string, KeyValuePair<LifeTrack, float>>
        {
            // Joy reactions: what an overjoyed Duplicant does.
            { "BalloonArtist", Lean(LifeTrack.Company, JoyLean) },
            { "StickerBomber", Lean(LifeTrack.Company, JoyLean) },
            { "RoboDancer", Lean(LifeTrack.Company, JoyLean) },
            { "SuperProductive", Lean(LifeTrack.Comfort, JoyLean) },
            { "DataRainer", Lean(LifeTrack.Discovery, JoyLean) },
            { "SparkleStreaker", Lean(LifeTrack.Expression, JoyLean) },
            { "HappySinger", Lean(LifeTrack.Expression, JoyLean) },
            // Stress reactions: what a stressed Duplicant falls back on.
            { "UglyCrier", Lean(LifeTrack.Company, StressLean) },
            { "BingeEater", Lean(LifeTrack.Comfort, StressLean) },
            { "StressVomiter", Lean(LifeTrack.Comfort, StressLean) },
            { "Aggressive", Lean(LifeTrack.Comfort, StressLean) },
            { "StressShocker", Lean(LifeTrack.Discovery, StressLean) },
            { "Banshee", Lean(LifeTrack.Expression, StressLean) },
            // Other traits.
            { "Chatty", Lean(LifeTrack.Company, TraitLean) },
            { "Loner", Lean(LifeTrack.Company, -TraitLean) },
            { "Snorer", Lean(LifeTrack.Comfort, TraitLean) },
            { "NightOwl", Lean(LifeTrack.Comfort, TraitLean) },
            { "EarlyBird", Lean(LifeTrack.Comfort, TraitLean) },
            { "Narcolepsy", Lean(LifeTrack.Comfort, TraitLean) },
            { "SimpleTastes", Lean(LifeTrack.Comfort, TraitLean) },
            { "Foodie", Lean(LifeTrack.Comfort, TraitLean) },
            { "StarryEyed", Lean(LifeTrack.Discovery, TraitLean) },
            { "Archaeologist", Lean(LifeTrack.Discovery, TraitLean) },
            { "Meteorphile", Lean(LifeTrack.Discovery, TraitLean) },
            { "FastLearner", Lean(LifeTrack.Discovery, TraitLean) },
            { "RadiationEater", Lean(LifeTrack.Discovery, TraitLean) },
            { "DiversLung", Lean(LifeTrack.Discovery, TraitLean) },
            { "FrostProof", Lean(LifeTrack.Discovery, TraitLean) },
            { "GlowStick", Lean(LifeTrack.Discovery, TraitLean) },
            { "CantResearch", Lean(LifeTrack.Discovery, -TraitLean) },
            { "InteriorDecorator", Lean(LifeTrack.Expression, TraitLean) },
            { "DecorUp", Lean(LifeTrack.Expression, TraitLean) },
            { "Twinkletoes", Lean(LifeTrack.Expression, TraitLean) },
            { "SunnyDisposition", Lean(LifeTrack.Expression, TraitLean) },
            { "Uncultured", Lean(LifeTrack.Expression, -TraitLean) },
        };

        private static KeyValuePair<LifeTrack, float> Lean(LifeTrack t, float v) => new KeyValuePair<LifeTrack, float>(t, v);

        public static float WorkScore(TrackProfile p, LifeTrack t) =>
            InterestWeights[(int)t] * p.Interests[(int)t] + ActivityWeight * p.Activity[(int)t];

        public static float LifestyleScore(TrackProfile p, LifeTrack t)
        {
            float score = ActivityWeight * (p.Activity[(int)t] - p.ColonyActivity[(int)t]);
            foreach (string id in p.Traits)
            {
                if (id != null && Leans.TryGetValue(id, out KeyValuePair<LifeTrack, float> lean) && lean.Key == t)
                {
                    score += lean.Value;
                }
            }
            return score;
        }

        public static LifeTrack BestWork(TrackProfile p, LifeTrack except) => Best(p, WorkTracks, except, true);

        public static LifeTrack BestLifestyle(TrackProfile p, LifeTrack except) => Best(p, LifestyleTracks, except, false);

        /// <summary>The work track first, then the lifestyle track that is not the same.</summary>
        public static void Pick(TrackProfile p, out LifeTrack work, out LifeTrack lifestyle)
        {
            work = BestWork(p, LifeTrack.None);
            lifestyle = BestLifestyle(p, work);
        }

        private static LifeTrack Best(TrackProfile p, LifeTrack[] among, LifeTrack except, bool work)
        {
            LifeTrack best = LifeTrack.None;
            float bestScore = 0f;
            foreach (LifeTrack t in among)
            {
                if (t == except)
                {
                    continue;
                }
                float s = work ? WorkScore(p, t) : LifestyleScore(p, t);
                if (best == LifeTrack.None || s > bestScore + 0.0001f || (s > bestScore - 0.0001f && TieBreak(p.Id, t) > TieBreak(p.Id, best)))
                {
                    best = t;
                    bestScore = s;
                }
            }
            return best;
        }

        private static uint TieBreak(int id, LifeTrack t)
        {
            uint h = (uint)id * 2654435761u;
            h ^= (uint)((int)t + 1) * 40503u;
            h ^= h >> 13;
            return h * 2246822519u;
        }
    }
}
