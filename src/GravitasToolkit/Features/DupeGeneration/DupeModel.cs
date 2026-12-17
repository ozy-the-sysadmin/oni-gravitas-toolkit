using System;
using System.Collections.Generic;
using TUNING;

namespace GravitasToolkit.Features.DupeGeneration
{
    /// <summary>
    /// One editable Duplicant as plain data: what the card will print. Levels are kept as the points above the game's
    /// interest base (<see cref="Extra"/>), so the base can follow the interest count (7 / 3+3 / 1+1+1) as the game's does.
    /// </summary>
    public sealed class DupeState
    {
        /// <summary>The game roll this state edits (another one after a whole-Duplicant reroll). Opaque to the UI.</summary>
        internal MinionStartingStats Source;

        /// <summary>The state of <see cref="Source"/> as rolled: the Reset target and what "untouched" means.</summary>
        internal DupeState Roll;

        /// <summary>The look (face, hair, body, name and gender keys); "New look" changes it alone.</summary>
        public Personality Personality;
        public bool Bionic;
        public string Name;
        public readonly List<DupeInterestInfo> Interests = new List<DupeInterestInfo>();

        /// <summary>Traits in card order, without the model's base trait. Bionic: booster and bug.</summary>
        public readonly List<DupeTraitInfo> Traits = new List<DupeTraitInfo>();

        /// <summary>Traits that cannot be removed (the personality's own, the aquatic start's swimming, other mods'). Always also in <see cref="Traits"/>.</summary>
        public readonly List<DupeTraitInfo> Locked = new List<DupeTraitInfo>();

        /// <summary>Per attribute index: levels above the interests' base. Always 0 for an attribute no interest raises.</summary>
        public readonly int[] Extra = new int[DupeCatalog.AttributeCount];

        /// <summary>Per attribute: levels a removed interest had to raise to the new (higher) base; the next add takes them back first.</summary>
        public readonly int[] Raised = new int[DupeCatalog.AttributeCount];

        public DupeTraitInfo Stress;
        public DupeTraitInfo Joy;

        /// <summary>Outfit template id; null = the card's "no outfit" entry.</summary>
        public string Outfit;

        /// <summary>Points this Duplicant may spend: the roll's worth, plus what the player added.</summary>
        public int Budget;

        /// <summary>What the roll is worth (<see cref="DupeRules.Spent"/> of the untouched roll).</summary>
        public int RolledBudget;

        internal DupeState Clone()
        {
            var copy = new DupeState();
            copy.CopyFrom(this);
            return copy;
        }

        internal void CopyFrom(DupeState other)
        {
            Source = other.Source;
            Roll = other.Roll;
            Personality = other.Personality;
            Bionic = other.Bionic;
            Name = other.Name;
            Interests.Clear();
            Interests.AddRange(other.Interests);
            Traits.Clear();
            Traits.AddRange(other.Traits);
            Locked.Clear();
            Locked.AddRange(other.Locked);
            Array.Copy(other.Extra, Extra, Extra.Length);
            Array.Copy(other.Raised, Raised, Raised.Length);
            Stress = other.Stress;
            Joy = other.Joy;
            Outfit = other.Outfit;
            Budget = other.Budget;
            RolledBudget = other.RolledBudget;
        }

        /// <summary>Same Duplicant in every respect the card or the points show (the remembered raise included).</summary>
        internal bool SameAs(DupeState other)
        {
            return other != null && Source == other.Source && Personality == other.Personality && Name == other.Name && SameTraits(other)
                && SameInterestsAndLevels(other) && SameRaised(other) && Stress == other.Stress && Joy == other.Joy && Outfit == other.Outfit
                && Budget == other.Budget;
        }

        internal bool SameTraits(DupeState other) => SameList(Traits, other.Traits);

        internal bool SameInterestsAndLevels(DupeState other)
        {
            if (!SameList(Interests, other.Interests))
            {
                return false;
            }
            for (int a = 0; a < Extra.Length; a++)
            {
                if (Extra[a] != other.Extra[a])
                {
                    return false;
                }
            }
            return true;
        }

        private bool SameRaised(DupeState other)
        {
            for (int a = 0; a < Raised.Length; a++)
            {
                if (Raised[a] != other.Raised[a])
                {
                    return false;
                }
            }
            return true;
        }

        private static bool SameList<T>(List<T> a, List<T> b) where T : class
        {
            if (a.Count != b.Count)
            {
                return false;
            }
            for (int i = 0; i < a.Count; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }
            return true;
        }
    }

    public enum DupeReasonCode
    {
        None,
        MaxTraits,
        NotWith,
        NeedsPoints,
        ComesWith,
        MaxInterests,
        MaxLevel,
        NoPointsLeft,
        BaseFloor,
        OptionOff,
        MaxPoints,
        MinPoints,
        AllSpent,
        NeedsOneInterest,
        NotOffered,
    }

    /// <summary>Why an action is refused, as a code plus arguments; the one-line text is built only when asked (<see cref="ToString"/>).</summary>
    public readonly struct DupeReason
    {
        // Player-facing text, one line each.
        private static LocString MaxTraitsText = "Max {0} traits";
        private static LocString NotWithText = "Not with {0}";
        private static LocString NeedsPointText = "Needs 1 more point";
        private static LocString NeedsPointsText = "Needs {0} more points";
        private static LocString ComesWithText = "Comes with {0}";
        private static LocString MaxInterestsText = "Max {0} interests";
        private static LocString MaxLevelText = "Max {0}";
        private static LocString NoPointsLeftText = "No points left";
        private static LocString BaseFloorOneText = "+{0} is the base for 1 interest";
        private static LocString BaseFloorText = "+{0} is the base for {1} interests";
        private static LocString OptionOffText = "Option off";
        private static LocString MaxPointsText = "Max {0} points";
        private static LocString MinPointsText = "Min 0 points";
        private static LocString AllSpentText = "Every point is spent";
        private static LocString NeedsOneInterestText = "Needs one interest";
        private static LocString NotOfferedText = "Not available here";

        public readonly DupeReasonCode Code;
        public readonly int Number;
        public readonly int Number2;

        /// <summary>The trait, interest or personality named by NotWith / ComesWith.</summary>
        public readonly string Subject;

        public DupeReason(DupeReasonCode code, int number = 0, int number2 = 0, string subject = null)
        {
            Code = code;
            Number = number;
            Number2 = number2;
            Subject = subject;
        }

        public bool IsNone => Code == DupeReasonCode.None;

        public override string ToString()
        {
            switch (Code)
            {
                case DupeReasonCode.None:
                    return string.Empty;
                case DupeReasonCode.MaxTraits:
                    return string.Format(MaxTraitsText, Number);
                case DupeReasonCode.NotWith:
                    return string.Format(NotWithText, Subject);
                case DupeReasonCode.NeedsPoints:
                    return Number == 1 ? NeedsPointText : string.Format(NeedsPointsText, Number);
                case DupeReasonCode.ComesWith:
                    return string.Format(ComesWithText, Subject);
                case DupeReasonCode.MaxInterests:
                    return string.Format(MaxInterestsText, Number);
                case DupeReasonCode.MaxLevel:
                    return string.Format(MaxLevelText, Number);
                case DupeReasonCode.NoPointsLeft:
                    return NoPointsLeftText;
                case DupeReasonCode.BaseFloor:
                    return Number2 == 1 ? string.Format(BaseFloorOneText, Number) : string.Format(BaseFloorText, Number, Number2);
                case DupeReasonCode.OptionOff:
                    return OptionOffText;
                case DupeReasonCode.MaxPoints:
                    return string.Format(MaxPointsText, Number);
                case DupeReasonCode.MinPoints:
                    return MinPointsText;
                case DupeReasonCode.AllSpent:
                    return AllSpentText;
                case DupeReasonCode.NeedsOneInterest:
                    return NeedsOneInterestText;
                default:
                    return NotOfferedText;
            }
        }
    }

    /// <summary>What an action would do now: refused (with the reason) or allowed, and the change of points left.</summary>
    public readonly struct DupePreview
    {
        public readonly DupeReason Reason;

        /// <summary>Change of <see cref="DupeRules.Left"/> (negative = takes points). The pill shows −LeftChange as "n pt".</summary>
        public readonly int LeftChange;

        public DupePreview(DupeReason reason, int leftChange)
        {
            Reason = reason;
            LeftChange = leftChange;
        }

        public bool Allowed => Reason.IsNone;
    }

    /// <summary>
    /// The points engine. Pure functions over a state; the only inputs besides the
    /// state are the game's tables in the catalog. Allocation-free except where a list is passed in.
    ///
    /// Spent = Σ trait price + 1 per trait past the game's 4 + Σ levels above the interests' base + interests past 3
    /// (the 4th costs 2, the 5th 3, the 6th 4). Left = Budget − Spent. An untouched roll is worth exactly its Spent,
    /// so it opens with 0 left; every edit is a trade, and points added by the player (up to 40) lift the attribute
    /// cap from 12 (vanilla's best starting level) to 20 (the game's MAX_GAINED_ATTRIBUTE_LEVEL).
    /// </summary>
    public static class DupeRules
    {
        public const int MaxTraits = 8;
        public const int MaxInterests = 6;
        public const int MaxPoints = 40;

        /// <summary>Points per trait past the game's 4.</summary>
        public const int TraitSurcharge = 1;

        /// <summary>The most traits the game rolls (DUPLICANTSTATS.MAX_TRAITS); each one past it costs <see cref="TraitSurcharge"/>.</summary>
        public static int GameMaxTraits => DUPLICANTSTATS.MAX_TRAITS;

        /// <summary>The most interests the game rolls (its bonus table has three steps).</summary>
        public static int GameMaxInterests => DUPLICANTSTATS.APTITUDE_ATTRIBUTE_BONUSES.Length;

        /// <summary>The game's maximum trained level: an attribute at it never gains experience.</summary>
        public static int AttributeCap => DUPLICANTSTATS.ATTRIBUTE_LEVELING.MAX_GAINED_ATTRIBUTE_LEVEL;

        /// <summary>Vanilla's best starting level for an interest: +7 for a single interest + the largest statBonus.</summary>
        public static int VanillaCap => DUPLICANTSTATS.APTITUDE_ATTRIBUTE_BONUSES[0] + DUPLICANTSTATS.HUGE_STATPOINT_BONUS;

        /// <summary>The game's base for each interest when a Duplicant has n of them (7 / 3 / 1; the 4th+ start at +1 like the 3rd).</summary>
        public static int Base(int n)
        {
            int[] bonuses = DUPLICANTSTATS.APTITUDE_ATTRIBUTE_BONUSES;
            return n <= 0 ? 0 : bonuses[Math.Min(n, bonuses.Length) - 1];
        }

        /// <summary>How many of the interests raise this attribute.</summary>
        public static int InterestsOn(DupeState s, int attribute)
        {
            int count = 0;
            for (int i = 0; i < s.Interests.Count; i++)
            {
                if (s.Interests[i].Raises(attribute))
                {
                    count++;
                }
            }
            return count;
        }

        public static bool HasAttribute(DupeState s, int attribute) => InterestsOn(s, attribute) > 0;

        public static int BaseOf(DupeState s, int attribute) => InterestsOn(s, attribute) * Base(s.Interests.Count);

        /// <summary>The starting level the card shows for this attribute (without trait effects).</summary>
        public static int Level(DupeState s, int attribute) => BaseOf(s, attribute) + s.Extra[attribute];

        /// <summary>The level plus the traits' own effects on the attribute (the game's attribute total at print).</summary>
        public static int Total(DupeState s, int attribute) => Level(s, attribute) + TraitBonus(s, attribute);

        public static int TraitBonus(DupeState s, int attribute)
        {
            int sum = 0;
            for (int i = 0; i < s.Traits.Count; i++)
            {
                sum += s.Traits[i].EffectOn(attribute);
            }
            return sum;
        }

        public static int ExtraSum(DupeState s)
        {
            int sum = 0;
            for (int a = 0; a < s.Extra.Length; a++)
            {
                sum += s.Extra[a];
            }
            return sum;
        }

        public static int TraitNet(DupeState s)
        {
            int sum = 0;
            for (int i = 0; i < s.Traits.Count; i++)
            {
                sum += s.Traits[i].Price;
            }
            return sum;
        }

        public static int Surcharge(DupeState s) => Surcharge(s.Traits.Count);

        private static int Surcharge(int traitCount) => Math.Max(0, traitCount - GameMaxTraits) * TraitSurcharge;

        /// <summary>Interests past the game's 3: the 4th costs 2, the 5th 3, the 6th 4 (cumulative 2 / 5 / 9).</summary>
        public static int InterestSurcharge(int interestCount)
        {
            int sum = 0;
            for (int k = GameMaxInterests + 1; k <= interestCount; k++)
            {
                sum += k - 2;
            }
            return sum;
        }

        public static int Spent(DupeState s) => TraitNet(s) + Surcharge(s) + ExtraSum(s) + InterestSurcharge(s.Interests.Count);

        public static int Left(DupeState s) => s.Budget - Spent(s);

        public static bool PointsAdded(DupeState s) => s.Budget > s.RolledBudget;

        /// <summary>The highest level − / + and typing reach: 12 without added points, 20 with.</summary>
        public static int Cap(DupeState s) => PointsAdded(s) ? AttributeCap : VanillaCap;

        // ---------------------------------------------------------------- the ledger behind "?"

        public static DupeBreakdown Breakdown(DupeState s)
        {
            int positive = 0, negative = 0;
            foreach (DupeTraitInfo t in s.Traits)
            {
                if (t.Price > 0)
                {
                    positive += t.Price;
                }
                else
                {
                    negative -= t.Price;
                }
            }
            return new DupeBreakdown(s.RolledBudget, s.Budget - s.RolledBudget, -positive, negative, -Surcharge(s), -ExtraSum(s),
                -InterestSurcharge(s.Interests.Count), Left(s));
        }

        // ---------------------------------------------------------------- traits

        /// <summary>
        /// Adding <paramref name="t"/>: the pill is the true change (own price and, from the 5th trait, the point past 4).
        /// Refused for the count limit, a conflict with an interest or trait, or too few points.
        /// </summary>
        public static DupePreview AddTrait(DupeState s, DupeTraitInfo t)
        {
            int change = -(t.Price + (s.Traits.Count >= GameMaxTraits ? TraitSurcharge : 0));
            if (s.Traits.Contains(t))
            {
                return new DupePreview(new DupeReason(DupeReasonCode.NotOffered), change);
            }
            if (s.Traits.Count >= MaxTraits)
            {
                return new DupePreview(new DupeReason(DupeReasonCode.MaxTraits, MaxTraits), change);
            }
            foreach (DupeInterestInfo interest in s.Interests)
            {
                if (DupeCatalog.Conflict(t, interest))
                {
                    return new DupePreview(new DupeReason(DupeReasonCode.NotWith, subject: interest.Name), change);
                }
            }
            foreach (DupeTraitInfo other in s.Traits)
            {
                if (DupeCatalog.Conflict(t, other))
                {
                    return new DupePreview(new DupeReason(DupeReasonCode.NotWith, subject: other.Name), change);
                }
            }
            int left = Left(s);
            return -change > left
                ? new DupePreview(new DupeReason(DupeReasonCode.NeedsPoints, -change - left), change)
                : new DupePreview(default, change);
        }

        /// <summary>Removing a chosen trait gives back its price and, past 4 traits, the point past 4 (the chosen row's pill).</summary>
        public static DupePreview RemoveTrait(DupeState s, DupeTraitInfo t, string personalityName)
        {
            int change = t.Price + (s.Traits.Count > GameMaxTraits ? TraitSurcharge : 0);
            if (!s.Traits.Contains(t) || t.Kind == DupeTraitKind.Booster || t.Kind == DupeTraitKind.Bug)
            {
                return new DupePreview(new DupeReason(DupeReasonCode.NotOffered), change);
            }
            if (s.Locked.Contains(t))
            {
                return new DupePreview(new DupeReason(DupeReasonCode.ComesWith, subject: personalityName), change);
            }
            int left = Left(s);
            return left + change < 0
                ? new DupePreview(new DupeReason(DupeReasonCode.NeedsPoints, -(left + change)), change)
                : new DupePreview(default, change);
        }

        // ---------------------------------------------------------------- interests

        /// <summary>
        /// The levels after adding <paramref name="interest"/>: every level stays (a remembered raise is taken back
        /// first); the new interest starts at the base for the new count and what kept the others' levels is now paid
        /// in points. On an attribute another interest already raises (Strength: Supplying and Tidying) the new one adds
        /// its own base share on top, which <see cref="WithoutInterest"/> takes away again, so add and remove stay exact
        /// inverses there too. Fills <paramref name="extraOut"/>; returns the points left afterwards.
        /// </summary>
        public static int WithInterest(DupeState s, DupeInterestInfo interest, int[] extraOut)
        {
            int n = s.Interests.Count + 1;
            int sum = 0;
            for (int a = 0; a < extraOut.Length; a++)
            {
                int on = InterestsOn(s, a);
                bool raises = interest.Raises(a);
                int onAfter = on + (raises ? 1 : 0);
                if (onAfter == 0)
                {
                    extraOut[a] = 0;
                    continue;
                }
                int level = (on > 0 ? Level(s, a) - s.Raised[a] : 0) + (raises ? Base(n) : 0);
                extraOut[a] = Math.Max(0, level - onAfter * Base(n));
                sum += extraOut[a];
            }
            return s.Budget - (TraitNet(s) + Surcharge(s) + sum + InterestSurcharge(n));
        }

        /// <summary>
        /// The levels after removing <paramref name="interest"/>: the others keep their levels (raised to the new base
        /// when lower, which is remembered in <paramref name="raisedOut"/>); on a shared attribute the removed interest
        /// takes its own base share with it. Returns the points left afterwards.
        /// </summary>
        public static int WithoutInterest(DupeState s, DupeInterestInfo interest, int[] extraOut, int[] raisedOut)
        {
            int n = s.Interests.Count - 1;
            int sum = 0;
            for (int a = 0; a < extraOut.Length; a++)
            {
                int on = InterestsOn(s, a);
                bool raises = interest.Raises(a);
                int onAfter = on - (raises ? 1 : 0);
                if (onAfter <= 0)
                {
                    extraOut[a] = 0;
                    raisedOut[a] = 0;
                    continue;
                }
                int e = Level(s, a) - (raises ? Base(n + 1) : 0) - onAfter * Base(n);
                extraOut[a] = Math.Max(0, e);
                raisedOut[a] = s.Raised[a] + (e < 0 ? -e : 0);
                sum += extraOut[a];
            }
            return s.Budget - (TraitNet(s) + Surcharge(s) + sum + InterestSurcharge(n));
        }

        public static DupePreview AddInterest(DupeState s, DupeInterestInfo interest, int[] scratch)
        {
            int left = Left(s);
            int change = WithInterest(s, interest, scratch) - left;
            if (s.Interests.Contains(interest))
            {
                return new DupePreview(new DupeReason(DupeReasonCode.NotOffered), change);
            }
            if (s.Interests.Count >= MaxInterests)
            {
                return new DupePreview(new DupeReason(DupeReasonCode.MaxInterests, MaxInterests), change);
            }
            foreach (DupeTraitInfo t in s.Traits)
            {
                if (DupeCatalog.Conflict(t, interest))
                {
                    return new DupePreview(new DupeReason(DupeReasonCode.NotWith, subject: t.Name), change);
                }
            }
            return -change > left
                ? new DupePreview(new DupeReason(DupeReasonCode.NeedsPoints, -change - left), change)
                : new DupePreview(default, change);
        }

        /// <summary>Removing never costs points (levels are kept or raised); only the last interest cannot go.</summary>
        public static DupePreview RemoveInterest(DupeState s, DupeInterestInfo interest, int[] scratchExtra, int[] scratchRaised)
        {
            int change = WithoutInterest(s, interest, scratchExtra, scratchRaised) - Left(s);
            if (!s.Interests.Contains(interest))
            {
                return new DupePreview(new DupeReason(DupeReasonCode.NotOffered), change);
            }
            return s.Interests.Count <= 1
                ? new DupePreview(new DupeReason(DupeReasonCode.NeedsOneInterest), change)
                : new DupePreview(default, change);
        }

        internal static void ApplyAddInterest(DupeState s, DupeInterestInfo interest, int[] scratch)
        {
            WithInterest(s, interest, scratch);
            s.Interests.Add(interest);
            Array.Copy(scratch, s.Extra, scratch.Length);
            Array.Clear(s.Raised, 0, s.Raised.Length);
        }

        internal static void ApplyRemoveInterest(DupeState s, DupeInterestInfo interest, int[] scratchExtra, int[] scratchRaised)
        {
            WithoutInterest(s, interest, scratchExtra, scratchRaised);
            s.Interests.Remove(interest);
            Array.Copy(scratchExtra, s.Extra, scratchExtra.Length);
            Array.Copy(scratchRaised, s.Raised, scratchRaised.Length);
        }

        // ---------------------------------------------------------------- attribute levels

        public static DupePreview StepUp(DupeState s, int attribute)
        {
            if (!HasAttribute(s, attribute))
            {
                return new DupePreview(new DupeReason(DupeReasonCode.NotOffered), -1);
            }
            int cap = Cap(s);
            if (Level(s, attribute) >= cap)
            {
                return new DupePreview(new DupeReason(DupeReasonCode.MaxLevel, cap), -1);
            }
            return Left(s) < 1 ? new DupePreview(new DupeReason(DupeReasonCode.NoPointsLeft), -1) : new DupePreview(default, -1);
        }

        public static DupePreview StepDown(DupeState s, int attribute)
        {
            if (!HasAttribute(s, attribute))
            {
                return new DupePreview(new DupeReason(DupeReasonCode.NotOffered), 1);
            }
            int n = s.Interests.Count;
            return s.Extra[attribute] <= 0
                ? new DupePreview(new DupeReason(DupeReasonCode.BaseFloor, Base(n), n), 1)
                : new DupePreview(default, 1);
        }

        /// <summary>The level typing <paramref name="value"/> gives: clamped to the base … what the cap and the points left allow.</summary>
        public static int ClampLevel(DupeState s, int attribute, int value)
        {
            int b = BaseOf(s, attribute);
            int max = Math.Min(Cap(s), Level(s, attribute) + Left(s));
            return Math.Max(b, Math.Min(value, Math.Max(b, max)));
        }

        /// <summary>
        /// Puts <paramref name="points"/> levels on the interests one at a time, each on a random interest's attribute below
        /// the cap (GenerateAttributes' spread). Returns the points that found no room.
        /// </summary>
        internal static int Spread(DupeState s, int points, Random random)
        {
            int cap = Cap(s);
            for (int guard = 0; points > 0 && guard < 400 && s.Interests.Count > 0; guard++)
            {
                int a = s.Interests[random.Next(s.Interests.Count)].MainAttribute;
                if (Level(s, a) < cap)
                {
                    s.Extra[a]++;
                    points--;
                }
                else if (AllAtCap(s, cap))
                {
                    break;
                }
            }
            return points;
        }

        private static bool AllAtCap(DupeState s, int cap)
        {
            foreach (DupeInterestInfo interest in s.Interests)
            {
                if (Level(s, interest.MainAttribute) < cap)
                {
                    return false;
                }
            }
            return true;
        }

        // ---------------------------------------------------------------- budget

        /// <summary>One point more (+1) or less (−1) to spend.</summary>
        public static DupeReason StepBudget(DupeState s, int delta, bool optionOn)
        {
            if (!optionOn || s.Bionic)
            {
                return new DupeReason(DupeReasonCode.OptionOff);
            }
            if (delta > 0 && s.Budget + delta > MaxPoints)
            {
                return new DupeReason(DupeReasonCode.MaxPoints, MaxPoints);
            }
            if (delta < 0 && s.Budget + delta < 0)
            {
                return new DupeReason(DupeReasonCode.MinPoints);
            }
            if (delta < 0 && Left(s) < -delta)
            {
                return new DupeReason(DupeReasonCode.AllSpent);
            }
            return default;
        }

        /// <summary>The budget typing <paramref name="value"/> gives: never below what is spent (nor 0), never above 40.</summary>
        public static int ClampBudget(DupeState s, int value)
        {
            int lo = Math.Max(0, Spent(s));
            int hi = Math.Max(lo, MaxPoints);
            return Math.Max(lo, Math.Min(hi, value));
        }
    }

    /// <summary>The "?" ledger: every line adds up to <see cref="Left"/>.</summary>
    public readonly struct DupeBreakdown
    {
        public readonly int Rolled;
        public readonly int Changed;
        public readonly int PositiveTraits;
        public readonly int NegativeTraits;
        public readonly int TraitsPast4;
        public readonly int InterestPoints;
        public readonly int InterestsPast3;
        public readonly int Left;

        public DupeBreakdown(int rolled, int changed, int positive, int negative, int traitsPast4, int interestPoints, int interestsPast3, int left)
        {
            Rolled = rolled;
            Changed = changed;
            PositiveTraits = positive;
            NegativeTraits = negative;
            TraitsPast4 = traitsPast4;
            InterestPoints = interestPoints;
            InterestsPast3 = interestsPast3;
            Left = left;
        }
    }
}
