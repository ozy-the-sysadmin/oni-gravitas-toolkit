namespace GravitasToolkit.Features.DupeGeneration.Ui
{
    /// <summary>
    /// Every player-facing string of the customiser's interface (STRINGS.GRAVITASTOOLKIT.DUPLICANT_CUSTOMISER). One line each;
    /// tooltips name the action or the reason, nothing more (no helper sentences).
    /// </summary>
    internal static class DupeText
    {
        // ---- the game's cards
        public static LocString Customize = "Customize";
        public static LocString ClickToRename = "Click to rename";
        public static LocString PointsChip = "{0} pts";
        public static LocString PointsChanged = "Points changed from {0}";
        public static LocString ChooseCarePackage = "Choose a care package";

        // ---- the editor window
        public static LocString Title = "Customize {0}";
        public static LocString TitleTraits = "Customize {0} › Traits";
        public static LocString TitleInterests = "Customize {0} › Interests";
        public static LocString Undo = "Undo {0} (Ctrl+Z)";
        public static LocString Redo = "Redo {0} (Ctrl+Y)";
        public static LocString NothingToUndo = "Nothing to undo";
        public static LocString NothingToRedo = "Nothing to redo";

        /// <summary>The toolbar read-out; {0} = points left, {1} = the total (the clickable part).</summary>
        public static LocString PointsLeft = "{0} of {1} points left";

        public static LocString TotalTip = "Click to change";
        public static LocString TotalChangedTip = "Rolled {0}; click to change";
        public static LocString PointLess = "1 point less";
        public static LocString PointMore = "1 point more";
        public static LocString Reroll = "Reroll";
        public static LocString RerollTip = "New Duplicant (Undo restores)";
        public static LocString RerollInChooser = "After OK or Back";
        public static LocString NewLookTip = "New look: another personality, same stats.";
        public static LocString NoOtherLook = "No other personality fits these traits";
        public static LocString Reset = "Reset";
        public static LocString ResetTip = "Back to the roll";
        public static LocString Cancel = "Cancel";
        public static LocString Ok = "OK";
        public static LocString Back = "Back";
        public static LocString BackTip = "Back without these picks";
        public static LocString KeepTip = "Keep these picks";
        public static LocString Unspent = "{0} unspent";
        public static LocString Close = "Close";

        // ---- the points ledger ("?")
        public static LocString LedgerTitle = "Points";
        public static LocString Rolled = "Rolled";
        public static LocString Changed = "Changed";
        public static LocString PositiveTraits = "Positive traits";
        public static LocString NegativeTraits = "Negative traits";
        public static LocString TraitsPast = "Traits past {0}";
        public static LocString InterestPoints = "Interest points";
        public static LocString InterestsPast = "Interests past {0}";
        public static LocString Left = "Left";

        // ---- sections
        public static LocString Interests = "Interests";
        public static LocString Traits = "Traits";
        public static LocString BionicSystems = "Bionic systems";
        public static LocString Count = "{0}/{1}";
        public static LocString AddInterest = "+ Add interest";
        public static LocString AddTrait = "+ Add trait";
        public static LocString RerollInterests = "Reroll interests";
        public static LocString RerollTraits = "Reroll traits";
        public static LocString RerollOne = "Reroll";
        public static LocString OneLess = "One less, 1 point back";
        public static LocString OneMore = "One more, costs 1 point";
        public static LocString ClickToType = "Click to type";
        public static LocString Shared = "shared";
        public static LocString SharesWith = "Shares {0} with {1}";
        public static LocString Remove = "Remove";
        public static LocString RemoveBack = "Remove, {0} back";
        public static LocString RemoveCosts = "Remove, costs {0}";
        public static LocString RemoveRaises = ", {0} +{1}";
        public static LocString OnePoint = "1 point";
        public static LocString NPoints = "{0} points";
        public static LocString Pill = "{0} pt";
        public static LocString Surcharge = "1 point per trait past {0}";
        public static LocString Signed = "{0} {1}";
        public static LocString AttributeLevel = "{0} +{1}";
        public static LocString ChosenDetail = "· {0} +{1}";
        public static LocString CardLevel = "+{0} {1}";
        public static LocString CardLevelShort = "+{0}";

        // ---- the single choices under the card
        public static LocString Outfit = "Outfit";
        public static LocString StressReaction = "Stress Reaction";
        public static LocString OverjoyedResponse = "Overjoyed Response";
        public static LocString RandomOutfit = "Random owned outfit";
        public static LocString OnlyOne = "The only one for this model";
        public static LocString StartingBooster = "Starting booster";
        public static LocString BionicBug = "Bionic bug";
        public static LocString RerollBooster = "Reroll booster";
        public static LocString RerollBug = "Reroll bug";

        // ---- choosers
        public static LocString AddInterestTitle = "Add interest";
        public static LocString Positive = "Positive";
        public static LocString Negative = "Negative";
        public static LocString TabCount = "{0}  {1}";
        public static LocString Filter = "Filter";
        public static LocString Clear = "Clear";
        public static LocString NoMatch = "No match";
        public static LocString SortType = "Type";
        public static LocString SortAz = "A–Z";
        public static LocString SortPoints = "pt";
        public static LocString SortTypeTip = "Group by attribute";
        public static LocString SortAzTip = "Sort by name";
        public static LocString SortPointsTip = "Sort by points";
        public static LocString GroupAttributes = "Attributes";
        public static LocString GroupSkills = "Skills · Tier {0}";
        public static LocString GroupCannotDo = "Cannot do";
        public static LocString GroupOther = "Other";
        public static LocString TierSkill = "Tier {0} skill";
        public static LocString TileSurcharge = "{0} trait, {1} past {2}";
        public static LocString NoErrand = "No {0}";

        // ---- care packages
        public static LocString CarePackage = "Care package";

        // Short effect words for the game's own lines (trait id -> words); a trait not listed shows the game's line.
        public static LocString EffectFrostProof = "Cold immunity";
        public static LocString EffectIronGut = "No food poisoning";
        public static LocString EffectEarlyBird = "Morning bonus";
        public static LocString EffectNightOwl = "Night bonus";
        public static LocString EffectMeteorphile = "Meteor bonus";
        public static LocString EffectStarryEyed = "Space morale";
        public static LocString EffectGlowStick = "Glows";
        public static LocString EffectLoner = "Bonus when alone";
        public static LocString EffectThriver = "Stress bonus";
        public static LocString EffectRadiationEater = "Eats radiation";
        public static LocString EffectAllergies = "Floral allergy";
        public static LocString EffectNarcolepsy = "Random naps";
        public static LocString EffectNightLight = "Sleeps with light";
        public static LocString EffectSnorer = "Snores";
        public static LocString EffectFlatulence = "Farts";

        // One word for an amount a trait raises or lowers (attribute id -> word), beside its icon.
        public static LocString AmountCaloriesDelta = "Calories";
        public static LocString AmountBladderDelta = "Bladder";
        public static LocString AmountToiletEfficiency = "Toilet";
        public static LocString AmountDecor = "Decor";
        public static LocString AmountGermResistance = "Germs";
        public static LocString AmountAirConsumptionRate = "Air use";

        /// <summary>Short effect words for a trait id, or null when the game's own line is shown.</summary>
        public static string ShortEffect(string traitId)
        {
            switch (traitId)
            {
                case "FrostProof": return EffectFrostProof;
                case "IronGut": return EffectIronGut;
                case "EarlyBird": return EffectEarlyBird;
                case "NightOwl": return EffectNightOwl;
                case "Meteorphile": return EffectMeteorphile;
                case "StarryEyed": return EffectStarryEyed;
                case "GlowStick": return EffectGlowStick;
                case "Loner": return EffectLoner;
                case "Thriver": return EffectThriver;
                case "RadiationEater": return EffectRadiationEater;
                case "Allergies": return EffectAllergies;
                case "Narcolepsy": return EffectNarcolepsy;
                case "NightLight": return EffectNightLight;
                case "Snorer": return EffectSnorer;
                case "Flatulence": return EffectFlatulence;
                default: return null;
            }
        }

        /// <summary>One word for an amount (attribute id), or null.</summary>
        public static string AmountWord(string attributeId)
        {
            switch (attributeId)
            {
                case "CaloriesDelta": return AmountCaloriesDelta;
                case "BladderDelta": return AmountBladderDelta;
                case "ToiletEfficiency": return AmountToiletEfficiency;
                case "Decor": return AmountDecor;
                case "GermResistance": return AmountGermResistance;
                case "AirConsumptionRate": return AmountAirConsumptionRate;
                default: return null;
            }
        }

        public static string Points(int n) => n == 1 ? OnePoint : string.Format(NPoints, n);

        /// <summary>A pill's text from a change of points left: "−3 pt" takes, "+3 pt" gives, "0 pt".</summary>
        public static string PillText(int leftChange)
        {
            string n = leftChange < 0 ? "−" + (-leftChange) : leftChange > 0 ? "+" + leftChange : "0";
            return string.Format(Pill, n);
        }

        /// <summary>"+3", "−3" (a typographic minus), "0".</summary>
        public static string SignedNumber(int v) => v > 0 ? "+" + v : v < 0 ? "−" + (-v) : "0";
    }
}
