using System;
using System.Collections.Generic;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features.DupeGeneration
{
    /// <summary>
    /// The colony-start points rule (option DupeGenerationStartPoints): a starting Duplicant keeps the game's personality,
    /// interests, locked traits (personality's own, aquatic Basic Swimming) and reactions, gets 3 to 5 new traits drawn the
    /// game's way (at least one positive and one negative), and spends what is left of the points on its interests'
    /// attributes one level at a time, as GenerateAttributes spreads a negative trait's points. Priced by
    /// <see cref="DupeRules"/>, so the customiser reads the result as worth exactly the points (plus the locked traits'
    /// price, which the rule does not charge) and opens with 0 left. Bionic Duplicants keep the game's roll.
    /// </summary>
    internal static class DupeStartPoints
    {
        private const int MinTraits = 3;
        private const int MaxTraits = 5;

        /// <summary>Trait rolls compared per Duplicant: the first that leaves no point unplaced wins, else the one that wastes fewest.</summary>
        private const int Candidates = 100;

        private static readonly Random random = new Random();
        private static DupeTraitRoller roller;

        /// <summary>The points each starting Duplicant is built from, or 0 when the game's rolls stand.</summary>
        internal static int Points => DupeGenerationFeature.IsActive && Options.Instance.DupeGeneration != DupeEditingMode.Never
            ? Options.Instance.DupeGenerationStartPoints : 0;

        /// <summary>The rule applies to this card: a colony-start card while the option is set.</summary>
        internal static bool AppliesTo(CharacterContainer card)
        {
            return card != null && card.controller != null && card.controller.IsStarterMinion && Points > 0;
        }

        /// <summary>The number of new traits and how many of them are positive, for one roll.</summary>
        internal static void TraitCounts(Random rng, out int good, out int bad)
        {
            int count = rng.Next(MinTraits, MaxTraits + 1);
            good = rng.Next(1, count);
            bad = count - good;
        }

        /// <summary>
        /// Rebuilds a freshly generated starter's traits and levels by the rule. On an aquatic start Basic Swimming is
        /// added first (as the start screen would after the roll) so it is kept as a locked trait. Returns false and leaves
        /// the game's roll when no trait roll fits the points.
        /// </summary>
        internal static bool Apply(MinionStartingStats stats, bool aquatic, string archetype)
        {
            int points = Points;
            if (points <= 0 || stats?.personality == null)
            {
                return false;
            }
            if (aquatic)
            {
                DupeGame.EnsureSwimming(stats);
            }
            if (stats.personality.model == GameTags.Minions.Models.Bionic)
            {
                return false;
            }
            DupeCatalog catalog = DupeCatalog.Current;
            DupeState s = DupeGame.Read(stats, catalog, aquatic);
            if (s.Interests.Count == 0)
            {
                return false;
            }
            if (roller == null || roller.Catalog != catalog)
            {
                roller = new DupeTraitRoller(catalog, random);
            }

            s.Traits.Clear();
            s.Traits.AddRange(s.Locked);
            int lockedCost = DupeRules.TraitNet(s);
            Array.Clear(s.Extra, 0, s.Extra.Length);
            Array.Clear(s.Raised, 0, s.Raised.Length);
            int room = Room(s);

            var trial = s.Clone();
            List<DupeTraitInfo> best = null;
            int bestLeft = 0, bestWaste = int.MaxValue;
            for (int k = 0; k < Candidates && bestWaste > 0; k++)
            {
                TraitCounts(random, out int good, out int bad);
                List<DupeTraitInfo> rolled = roller.RollCount(starter: true, s.Interests, s.Locked, good, bad, archetype);
                if (rolled.Count != good + bad)
                {
                    continue;
                }
                trial.Traits.Clear();
                trial.Traits.AddRange(s.Locked);
                trial.Traits.AddRange(rolled);
                int left = points - (DupeRules.TraitNet(trial) - lockedCost) - DupeRules.Surcharge(trial);
                int waste = Math.Max(0, left - room);
                if (left >= 0 && waste < bestWaste)
                {
                    best = rolled;
                    bestLeft = left;
                    bestWaste = waste;
                }
            }
            if (best == null)
            {
                return false;
            }
            s.Traits.AddRange(best);
            DupeRules.Spread(s, bestLeft, random);
            DupeGame.WriteTraits(s, stats);
            DupeGame.WriteLevels(s, stats);
            return true;
        }

        /// <summary>Levels the interests' attributes can still take below the cap.</summary>
        private static int Room(DupeState s)
        {
            int cap = DupeRules.Cap(s);
            int room = 0;
            for (int a = 0; a < s.Extra.Length; a++)
            {
                if (DupeRules.HasAttribute(s, a))
                {
                    room += Math.Max(0, cap - DupeRules.Level(s, a));
                }
            }
            return room;
        }
    }
}
