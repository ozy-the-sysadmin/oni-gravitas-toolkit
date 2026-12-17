using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using TUNING;

namespace GravitasToolkit.Features.DupeGeneration
{
    /// <summary>
    /// One editor session: the state being edited, its undo / redo history, the chooser visit, rerolls and the write to
    /// the card on OK. All rules come from <see cref="DupeRules"/>; this class only checks what is offered on this
    /// screen and keeps the history.
    /// Nothing reaches the card before <see cref="Commit"/>; Cancel just drops the session. Attributes are indices into
    /// <c>Catalog.Attributes</c>. Each action is one undo step and returns false when refused or nothing changed; the
    /// previews give the true change of an action, cheap enough for every tile. A chooser visit
    /// (<see cref="BeginChooser"/> … <see cref="EndChooser"/>) keeps or reverts everything since it began.
    /// Main thread only.
    /// </summary>
    public sealed class DupeSession
    {
        // Player-facing undo / redo labels ("Undo add Mole Hands").
        private static LocString AddLabel = "add {0}";
        private static LocString RemoveLabel = "remove {0}";
        private static LocString UpLabel = "{0} +";
        private static LocString DownLabel = "{0} −";
        private static LocString TypedLabel = "{0} {1}";
        private static LocString PointsUpLabel = "points +";
        private static LocString PointsDownLabel = "points −";
        private static LocString PointsTypedLabel = "points {0}";
        private static LocString StressLabel = "stress reaction";
        private static LocString JoyLabel = "overjoyed response";
        private static LocString OutfitLabel = "outfit {0}";
        private static LocString RandomOutfitLabel = "random outfit";
        private static LocString BoosterLabel = "booster";
        private static LocString BugLabel = "bug";
        private static LocString RenameLabel = "rename";
        private static LocString ResetLabel = "reset";
        private static LocString RerollDupeLabel = "reroll Duplicant";
        private static LocString RerollInterestsLabel = "reroll interests";
        private static LocString RerollTraitsLabel = "reroll traits";
        private static LocString NewLookLabel = "new look";

        /// <summary>Section rerolls: candidate trait rolls compared, and tries for one non-empty roll.</summary>
        private const int TraitRollCandidates = 80;
        private const int TraitRollTries = 30;

        private readonly struct HistoryStep
        {
            public readonly DupeState State;
            public readonly string Label;

            public HistoryStep(DupeState state, string label)
            {
                State = state;
                Label = label;
            }
        }

        private readonly CharacterContainer card;
        private readonly bool aquatic;
        private readonly bool pointsOption;
        private readonly bool startPoints;
        private readonly Random random;
        private readonly List<HistoryStep> history = new List<HistoryStep>();
        private readonly List<HistoryStep> future = new List<HistoryStep>();
        private readonly int[] scratchExtra = new int[DupeCatalog.AttributeCount];
        private readonly int[] scratchRaised = new int[DupeCatalog.AttributeCount];
        private readonly DupeTraitRoller roller;
        private DupeState state;
        private DupeState chooserSnapshot;
        private int chooserMark;
        private List<DupeOutfitInfo> outfits;
        private List<Personality> looks;
        private Personality looksFor;

        /// <summary>After any change of State.</summary>
        public event System.Action Changed;

        internal DupeSession(CharacterContainer card, MinionStartingStats stats, bool starter, bool canReroll, bool pointsOption, bool aquatic, int seed)
        {
            this.card = card;
            this.aquatic = aquatic;
            this.pointsOption = pointsOption;
            Starter = starter;
            CanReroll = canReroll;
            startPoints = starter && DupeStartPoints.AppliesTo(card);
            Catalog = DupeCatalog.Current;
            random = new Random(seed);
            roller = new DupeTraitRoller(Catalog, random);
            DupeGame.Origin origin = DupeGame.OriginOf(stats, Catalog, aquatic);
            state = (origin.Committed ?? origin.Roll).Clone();
            // The card's own controls (outfit cycler, the game's rename) act outside the editor: they win.
            state.Name = stats.Name;
            state.Outfit = stats.overrideOutfitID;
        }

        internal static DupeSession ForCard(CharacterContainer card)
        {
            bool starter = card.controller.IsStarterMinion;
            bool reroll = starter || DupeGenerationFeature.PodRerollWanted;
            return new DupeSession(card, card.stats, starter, reroll, Options.Instance.DupeGenerationPoints, DupeGame.AquaticStart(card),
                UnityEngine.Random.Range(int.MinValue, int.MaxValue));
        }

        /// <summary>The selection card's click-to-rename: the name only (the game's own pencil also renames the personality resource).</summary>
        internal static bool RenameOnCard(CharacterContainer card, string name)
        {
            name = name?.Trim();
            if (card == null || card.stats == null || string.IsNullOrEmpty(name) || !DupeGenerationFeature.EditingAllowed(card))
            {
                return false;
            }
            card.stats.Name = name;
            if (DupeGame.TryGetOrigin(card.stats, out DupeGame.Origin origin) && origin.Committed != null)
            {
                origin.Committed.Name = name;
            }
            card.SetInfoText();
            return true;
        }

        public CharacterContainer Card => card;
        public DupeCatalog Catalog { get; }
        /// <summary>The state being edited (read-only for the UI: change it only through the actions below).</summary>
        public DupeState State => state;
        public Personality Personality => state.Personality;
        public string Name => state.Name;
        public bool Bionic => state.Bionic;
        /// <summary>Colony-start card (traits valid at start only; 1 positive + 1 negative rolls).</summary>
        public bool Starter { get; }
        /// <summary>Section and whole rerolls exist exactly where the card's own Reroll does (colony start; pod with the pod-reroll option).</summary>
        public bool CanReroll { get; }
        /// <summary>The "change points" option: the budget − / + and typing exist.</summary>
        public bool PointsAdjustable => pointsOption && !state.Bionic;

        public int Budget => state.Budget;
        public int RolledBudget => state.RolledBudget;
        public int Left => DupeRules.Left(state);
        public int Cap => DupeRules.Cap(state);
        /// <summary>The Traits header chip: points charged for traits past the game's 4.</summary>
        public int TraitSurcharge => DupeRules.Surcharge(state);
        public DupeBreakdown Breakdown => DupeRules.Breakdown(state);

        /// <summary>The starting level the card shows (base + points above it).</summary>
        public int Level(int attribute) => DupeRules.Level(state, attribute);
        public int BaseLevel(int attribute) => DupeRules.BaseOf(state, attribute);
        /// <summary>The traits' own effect on the attribute ("Excavation 4 +3": 4 = Level, +3 = TraitBonus).</summary>
        public int TraitBonus(int attribute) => DupeRules.TraitBonus(state, attribute);

        public bool IsLocked(DupeTraitInfo trait) => state.Locked.Contains(trait);
        public DupeTraitInfo Booster => Find(DupeTraitKind.Booster);
        public DupeTraitInfo Bug => Find(DupeTraitKind.Bug);

        private DupeTraitInfo Find(DupeTraitKind kind)
        {
            foreach (DupeTraitInfo t in state.Traits)
            {
                if (t.Kind == kind)
                {
                    return t;
                }
            }
            return null;
        }

        // ---------------------------------------------------------------- choosers

        /// <summary>A new list per call (cheap: called when a chooser is drawn).</summary>
        public IReadOnlyList<DupeInterestInfo> InterestChoices()
        {
            var interestChoices = new List<DupeInterestInfo>();
            if (!state.Bionic)
            {
                foreach (DupeInterestInfo interest in Catalog.Interests)
                {
                    if (!state.Interests.Contains(interest))
                    {
                        interestChoices.Add(interest);
                    }
                }
            }
            return interestChoices;
        }

        /// <summary>Positive or negative traits offered here and not yet chosen; group them by DupeTraitInfo.Group / SkillTier.</summary>
        public IReadOnlyList<DupeTraitInfo> TraitChoices(bool positive)
        {
            var traitChoices = new List<DupeTraitInfo>();
            if (!state.Bionic)
            {
                DupeTraitKind kind = positive ? DupeTraitKind.Positive : DupeTraitKind.Negative;
                foreach (DupeTraitInfo t in Catalog.RollableTraits)
                {
                    if (t.Kind == kind && Offered(t) && !state.Traits.Contains(t))
                    {
                        traitChoices.Add(t);
                    }
                }
            }
            return traitChoices;
        }

        /// <summary>The game's pool for this screen: rollable in this colony, and valid at colony start on a starting card.</summary>
        private bool Offered(DupeTraitInfo t)
        {
            return (t.Kind == DupeTraitKind.Positive || t.Kind == DupeTraitKind.Negative) && Catalog.RollableTraits.Contains(t) && (!Starter || t.ValidStarter);
        }

        public IReadOnlyList<DupeTraitInfo> StressChoices() => DupeGame.Reactions(Catalog, state.Personality.model, joy: false, state.Stress);

        public IReadOnlyList<DupeTraitInfo> JoyChoices() => DupeGame.Reactions(Catalog, state.Personality.model, joy: true, state.Joy);

        /// <summary>Whole outfits the account owns (the card's cycler list), "no outfit" first.</summary>
        public IReadOnlyList<DupeOutfitInfo> OutfitChoices() => outfits ?? (outfits = DupeGame.Outfits(card));

        public IReadOnlyList<DupeTraitInfo> BoosterChoices() => state.Bionic ? Catalog.Boosters : (IReadOnlyList<DupeTraitInfo>)Array.Empty<DupeTraitInfo>();

        public IReadOnlyList<DupeTraitInfo> BugChoices() => state.Bionic ? Catalog.Bugs : (IReadOnlyList<DupeTraitInfo>)Array.Empty<DupeTraitInfo>();

        // ---------------------------------------------------------------- previews

        private static readonly DupeReason NotOffered = new DupeReason(DupeReasonCode.NotOffered);

        public DupePreview PreviewAddTrait(DupeTraitInfo trait)
        {
            if (trait == null || state.Bionic || !Offered(trait))
            {
                return new DupePreview(NotOffered, 0);
            }
            return DupeRules.AddTrait(state, trait);
        }

        /// <summary>The chosen row's pill and ✕: what removing gives back now.</summary>
        public DupePreview PreviewRemoveTrait(DupeTraitInfo trait)
        {
            return trait == null ? new DupePreview(NotOffered, 0) : DupeRules.RemoveTrait(state, trait, PersonalityName);
        }

        /// <summary>
        /// "Comes with X" names the personality, not the current name: read from the string table by
        /// its key, because the game's own rename writes Personality.Name.
        /// </summary>
        private string PersonalityName => DupeGame.PersonalityName(state.Personality) ?? state.Name;

        public DupePreview PreviewAddInterest(DupeInterestInfo interest)
        {
            if (interest == null || state.Bionic || !Catalog.Interests.Contains(interest))
            {
                return new DupePreview(NotOffered, 0);
            }
            return DupeRules.AddInterest(state, interest, scratchExtra);
        }

        public DupePreview PreviewRemoveInterest(DupeInterestInfo interest)
        {
            return interest == null ? new DupePreview(NotOffered, 0) : DupeRules.RemoveInterest(state, interest, scratchExtra, scratchRaised);
        }

        /// <summary>The level an attribute would have after adding <paramref name="interest"/> ("Ranching · Husbandry +1").</summary>
        public int LevelAfterAdding(DupeInterestInfo interest, int attribute)
        {
            DupeRules.WithInterest(state, interest, scratchExtra);
            int on = DupeRules.InterestsOn(state, attribute) + (interest.Raises(attribute) ? 1 : 0);
            return on * DupeRules.Base(state.Interests.Count + 1) + scratchExtra[attribute];
        }

        /// <summary>The level an attribute would have after removing <paramref name="interest"/> (the ✕ hover names those that rise).</summary>
        public int LevelAfterRemoving(DupeInterestInfo interest, int attribute)
        {
            DupeRules.WithoutInterest(state, interest, scratchExtra, scratchRaised);
            int on = DupeRules.InterestsOn(state, attribute) - (interest.Raises(attribute) ? 1 : 0);
            return on <= 0 ? 0 : on * DupeRules.Base(state.Interests.Count - 1) + scratchExtra[attribute];
        }

        /// <summary>"+ Add trait": refused only at 8 traits.</summary>
        public DupeReason AddTraitReason => state.Traits.Count >= DupeRules.MaxTraits ? new DupeReason(DupeReasonCode.MaxTraits, DupeRules.MaxTraits) : default;

        /// <summary>"+ Add interest": refused at 6, or when not even the cheapest option is affordable.</summary>
        public DupeReason AddInterestReason
        {
            get
            {
                if (state.Interests.Count >= DupeRules.MaxInterests)
                {
                    return new DupeReason(DupeReasonCode.MaxInterests, DupeRules.MaxInterests);
                }
                int cheapest = int.MaxValue;
                foreach (DupeInterestInfo interest in AddableInterests())
                {
                    cheapest = Math.Min(cheapest, -DupeRules.AddInterest(state, interest, scratchExtra).LeftChange);
                }
                int left = Left;
                return cheapest != int.MaxValue && cheapest > left ? new DupeReason(DupeReasonCode.NeedsPoints, cheapest - left) : default;
            }
        }

        /// <summary>The "+ Add interest" pill when every option costs the same (LeftChange), else false.</summary>
        public bool CommonInterestChange(out int leftChange)
        {
            leftChange = 0;
            if (state.Interests.Count >= DupeRules.MaxInterests)
            {
                return false;
            }
            bool any = false;
            foreach (DupeInterestInfo interest in Catalog.Interests)
            {
                if (state.Interests.Contains(interest))
                {
                    continue;
                }
                int change = DupeRules.AddInterest(state, interest, scratchExtra).LeftChange;
                if (any && change != leftChange)
                {
                    return false;
                }
                leftChange = change;
                any = true;
            }
            return any;
        }

        /// <summary>Options not excluded by a chosen trait (the "+ Add interest" rule).</summary>
        private IEnumerable<DupeInterestInfo> AddableInterests()
        {
            foreach (DupeInterestInfo interest in Catalog.Interests)
            {
                if (state.Interests.Contains(interest))
                {
                    continue;
                }
                bool excluded = false;
                foreach (DupeTraitInfo t in state.Traits)
                {
                    excluded |= DupeCatalog.Conflict(t, interest);
                }
                if (!excluded)
                {
                    yield return interest;
                }
            }
        }

        public DupePreview PreviewStep(int attribute, int delta)
        {
            if (attribute < 0 || attribute >= state.Extra.Length || delta == 0)
            {
                return new DupePreview(NotOffered, 0);
            }
            return delta > 0 ? DupeRules.StepUp(state, attribute) : DupeRules.StepDown(state, attribute);
        }

        public DupeReason PreviewBudgetStep(int delta) => DupeRules.StepBudget(state, Math.Sign(delta), pointsOption);

        // ---------------------------------------------------------------- actions

        private bool Do(string label, Action<DupeState> edit)
        {
            DupeState before = state.Clone();
            edit(state);
            if (state.SameAs(before))
            {
                return false;
            }
            history.Add(new HistoryStep(before, label));
            future.Clear();
            Changed?.Invoke();
            return true;
        }

        public bool AddTrait(DupeTraitInfo trait)
        {
            return PreviewAddTrait(trait).Allowed && Do(string.Format(AddLabel, trait.Name), s => s.Traits.Add(trait));
        }

        public bool RemoveTrait(DupeTraitInfo trait)
        {
            return PreviewRemoveTrait(trait).Allowed && Do(string.Format(RemoveLabel, trait.Name), s => s.Traits.Remove(trait));
        }

        public bool AddInterest(DupeInterestInfo interest)
        {
            return PreviewAddInterest(interest).Allowed
                && Do(string.Format(AddLabel, interest.Name), s => DupeRules.ApplyAddInterest(s, interest, scratchExtra));
        }

        public bool RemoveInterest(DupeInterestInfo interest)
        {
            return PreviewRemoveInterest(interest).Allowed
                && Do(string.Format(RemoveLabel, interest.Name), s => DupeRules.ApplyRemoveInterest(s, interest, scratchExtra, scratchRaised));
        }

        public bool Step(int attribute, int delta)
        {
            if (!PreviewStep(attribute, delta).Allowed)
            {
                return false;
            }
            string name = Catalog.Attributes[attribute].Name;
            return Do(string.Format(delta > 0 ? UpLabel : DownLabel, name), s =>
            {
                s.Raised[attribute] = 0;
                s.Extra[attribute] += delta > 0 ? 1 : -1;
            });
        }

        /// <summary>Typing a level: clamped to base … what the cap and points left allow.</summary>
        public bool SetLevel(int attribute, int value)
        {
            if (attribute < 0 || attribute >= state.Extra.Length || !DupeRules.HasAttribute(state, attribute))
            {
                return false;
            }
            string name = Catalog.Attributes[attribute].Name;
            return Do(string.Format(TypedLabel, name, value), s =>
            {
                s.Raised[attribute] = 0;
                s.Extra[attribute] = DupeRules.ClampLevel(s, attribute, value) - DupeRules.BaseOf(s, attribute);
            });
        }

        public bool StepBudget(int delta)
        {
            int d = Math.Sign(delta);
            return d != 0 && PreviewBudgetStep(d).IsNone && Do(d > 0 ? PointsUpLabel : PointsDownLabel, s => s.Budget += d);
        }

        /// <summary>Typing the budget: clamped to what is spent … 40.</summary>
        public bool SetBudget(int value)
        {
            return PointsAdjustable && Do(string.Format(PointsTypedLabel, value), s => s.Budget = DupeRules.ClampBudget(s, value));
        }

        public bool SetStress(DupeTraitInfo reaction)
        {
            return reaction != null && Contains(StressChoices(), reaction) && Do(StressLabel, s => s.Stress = reaction);
        }

        public bool SetJoy(DupeTraitInfo response)
        {
            return response != null && Contains(JoyChoices(), response) && Do(JoyLabel, s => s.Joy = response);
        }

        public bool SetOutfit(string outfitId)
        {
            DupeOutfitInfo outfit = null;
            foreach (DupeOutfitInfo o in OutfitChoices())
            {
                if (o.Id == outfitId)
                {
                    outfit = o;
                }
            }
            return outfit != null && Do(string.Format(OutfitLabel, outfit.Name), s => s.Outfit = outfitId);
        }

        public bool SetBooster(DupeTraitInfo booster) => Swap(DupeTraitKind.Booster, booster, BoosterChoices(), BoosterLabel);

        public bool SetBug(DupeTraitInfo bug) => Swap(DupeTraitKind.Bug, bug, BugChoices(), BugLabel);

        /// <summary>A Bionic has exactly one booster and one bug: the new one takes the old one's place.</summary>
        private bool Swap(DupeTraitKind kind, DupeTraitInfo with, IReadOnlyList<DupeTraitInfo> pool, string label)
        {
            DupeTraitInfo current = Find(kind);
            if (with == null || current == null || !Contains(pool, with))
            {
                return false;
            }
            return Do(label, s => s.Traits[s.Traits.IndexOf(current)] = with);
        }

        /// <summary>Empty (after trimming) is refused.</summary>
        public bool Rename(string name)
        {
            name = name?.Trim();
            return !string.IsNullOrEmpty(name) && Do(RenameLabel, s => s.Name = name);
        }

        public bool IsRolled => state.SameAs(state.Roll);

        /// <summary>Back to the roll of the current Duplicant (one undo step). <see cref="IsRolled"/> = nothing to reset.</summary>
        public bool Reset() => Do(ResetLabel, s => s.CopyFrom(s.Roll));

        private static bool Contains<T>(IReadOnlyList<T> list, T item) where T : class
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == item)
                {
                    return true;
                }
            }
            return false;
        }

        // ---------------------------------------------------------------- new look (everywhere: it changes no stats)

        /// <summary>
        /// The personalities "New look" may give, each as likely: the same model; enabled and offered on this screen
        /// (starting personalities at colony start, all at the Printing Pod, as Personalities.GetRandom for the card's roll,
        /// which also drops a disabled DLC's); not on another card nor, unless Bionic, a living Duplicant
        /// (CharacterContainer.IsCharacterInvalid); not the current one; and with the same congenital trait as the current
        /// one (usually none). A congenital trait is one of the Duplicant's traits (locked, "Comes with X"): a different one
        /// would add or drop a trait and change the points, so those personalities are skipped. Cached per personality: the
        /// other cards do not change while the editor is open.
        /// </summary>
        public IReadOnlyList<Personality> LookChoices()
        {
            Personality current = state.Personality;
            if (looks != null && looksFor == current)
            {
                return looks;
            }
            looks = new List<Personality>();
            looksFor = current;
            if (current == null)
            {
                return looks;
            }
            string congenital = DupeGame.CongenitalId(current);
            foreach (Personality p in Db.Get().Personalities.GetAll(onlyEnabledMinions: true, onlyStartingMinions: Starter))
            {
                if (p != current && p.model == current.model && DupeGame.CongenitalId(p) == congenital && !DupeGame.Unavailable(card, p))
                {
                    looks.Add(p);
                }
            }
            return looks;
        }

        /// <summary>
        /// Another personality, everything else kept: attributes, interests, traits, points, reactions, booster and bug. The
        /// name follows the personality unless the player renamed the Duplicant; the outfit follows it unless the player chose
        /// one (anything but the old personality's default).
        /// </summary>
        public bool NewLook()
        {
            IReadOnlyList<Personality> choices = LookChoices();
            if (choices.Count == 0)
            {
                return false;
            }
            Personality old = state.Personality;
            Personality next = choices[random.Next(choices.Count)];
            string name = state.Name == DupeGame.PersonalityName(old) ? DupeGame.PersonalityName(next) : state.Name;
            string outfit = state.Outfit == DupeGame.DefaultOutfit(card, old) ? DupeGame.DefaultOutfit(card, next) : state.Outfit;
            return Do(NewLookLabel, s =>
            {
                s.Personality = next;
                s.Name = name;
                s.Outfit = outfit;
            });
        }

        // ---------------------------------------------------------------- rerolls (only where the card's own Reroll exists)

        /// <summary>A new Duplicant, as the card's Reroll makes one; OK puts it on the card, Undo brings the previous one back.</summary>
        public bool RerollDuplicant()
        {
            if (!CanReroll || InChooser)
            {
                return false;
            }
            MinionStartingStats stats = DupeGame.RollFor(card, Starter, aquatic);
            stats.overrideOutfitID = DupeGame.DefaultOutfit(card, stats.personality);
            DupeState rolled = DupeGame.OriginOf(stats, Catalog, aquatic).Roll;
            outfits = null;
            return Do(RerollDupeLabel, s => s.CopyFrom(rolled));
        }

        /// <summary>
        /// Like the game: 1-3 random interests with the 7 / 3+3 / 1+1+1 base, and the same points above base spread one at
        /// a time on random interests (up to the cap), so the points left stay put.
        /// </summary>
        public bool RerollInterests()
        {
            if (!CanReroll || state.Bionic)
            {
                return false;
            }
            var allowed = new List<DupeInterestInfo>();
            foreach (DupeInterestInfo interest in Catalog.Interests)
            {
                bool excluded = false;
                foreach (DupeTraitInfo t in state.Traits)
                {
                    excluded |= DupeCatalog.Conflict(t, interest);
                }
                if (!excluded)
                {
                    allowed.Add(interest);
                }
            }
            if (allowed.Count == 0)
            {
                return false;
            }
            int points = DupeRules.ExtraSum(state);
            int count = Math.Min(allowed.Count, random.Next(1, 4));
            Shuffle(allowed);
            return Do(RerollInterestsLabel, s =>
            {
                s.Interests.Clear();
                s.Interests.AddRange(allowed.GetRange(0, count));
                Array.Clear(s.Extra, 0, s.Extra.Length);
                Array.Clear(s.Raised, 0, s.Raised.Length);
                DupeRules.Spread(s, points, random);
            });
        }

        /// <summary>
        /// A fresh game-like trait roll for this card (colony start: 1 positive + 1 negative, or 3 to 5 traits under the
        /// start points rule; pod: the pod's deck). Of up to 80 rolls, the one whose points are closest to the old traits'
        /// without exceeding them plus what is left.
        /// </summary>
        public bool RerollTraits()
        {
            if (!CanReroll || state.Bionic)
            {
                return false;
            }
            var trial = new DupeState();
            trial.CopyFrom(state);
            int old = DupeRules.TraitNet(state) + DupeRules.Surcharge(state);
            int cap = old + Left;
            List<DupeTraitInfo> best = null;
            int bestDistance = int.MaxValue;
            for (int k = 0; k < TraitRollCandidates && bestDistance > 0; k++)
            {
                List<DupeTraitInfo> rolled = null;
                for (int t = 0; t < TraitRollTries && (rolled == null || rolled.Count == 0); t++)
                {
                    rolled = RollTraits();
                }
                if (rolled == null || rolled.Count == 0)
                {
                    break;
                }
                trial.Traits.Clear();
                trial.Traits.AddRange(state.Locked);
                trial.Traits.AddRange(rolled);
                int cost = DupeRules.TraitNet(trial) + DupeRules.Surcharge(trial);
                if (cost <= cap && !trial.SameTraits(state) && Math.Abs(old - cost) < bestDistance)
                {
                    best = new List<DupeTraitInfo>(trial.Traits);
                    bestDistance = Math.Abs(old - cost);
                }
            }
            return best != null && Do(RerollTraitsLabel, s =>
            {
                s.Traits.Clear();
                s.Traits.AddRange(best);
            });
        }

        private List<DupeTraitInfo> RollTraits()
        {
            string archetype = card != null ? card.guaranteedAptitudeID : null;
            if (!startPoints)
            {
                return roller.Roll(Starter, state.Interests, state.Locked, archetype);
            }
            DupeStartPoints.TraitCounts(random, state.Locked.Count, out int good, out int bad);
            return roller.RollCount(Starter, state.Interests, state.Locked, good, bad, archetype);
        }

        public bool RerollStress() => CanReroll && RerollFrom(StressChoices(), state.Stress, StressLabel, (s, t) => s.Stress = t);

        public bool RerollJoy() => CanReroll && RerollFrom(JoyChoices(), state.Joy, JoyLabel, (s, t) => s.Joy = t);

        public bool RerollBooster() => CanReroll && RerollFrom(BoosterChoices(), Booster, BoosterLabel, (s, t) => s.Traits[s.Traits.IndexOf(Booster)] = t);

        public bool RerollBug() => CanReroll && RerollFrom(BugChoices(), Bug, BugLabel, (s, t) => s.Traits[s.Traits.IndexOf(Bug)] = t);

        /// <summary>The outfit reroll exists everywhere: the game's own cycler always does.</summary>
        public bool RerollOutfit()
        {
            IReadOnlyList<DupeOutfitInfo> list = OutfitChoices();
            int count = 0;
            foreach (DupeOutfitInfo o in list)
            {
                count += o.Id != state.Outfit ? 1 : 0;
            }
            if (count == 0)
            {
                return false;
            }
            int pick = random.Next(count);
            foreach (DupeOutfitInfo o in list)
            {
                if (o.Id != state.Outfit && pick-- == 0)
                {
                    return Do(RandomOutfitLabel, s => s.Outfit = o.Id);
                }
            }
            return false;
        }

        private bool RerollFrom(IReadOnlyList<DupeTraitInfo> pool, DupeTraitInfo current, string label, Action<DupeState, DupeTraitInfo> set)
        {
            if (current == null)
            {
                return false;
            }
            int count = 0;
            foreach (DupeTraitInfo t in pool)
            {
                count += t != current ? 1 : 0;
            }
            if (count == 0)
            {
                return false;
            }
            int pick = random.Next(count);
            foreach (DupeTraitInfo t in pool)
            {
                if (t != current && pick-- == 0)
                {
                    return Do(label, s => set(s, t));
                }
            }
            return false;
        }

        private void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }

        // ---------------------------------------------------------------- history and chooser visit

        public bool CanUndo => history.Count > (InChooser ? chooserMark : 0);
        public bool CanRedo => future.Count > 0;
        /// <summary>Short label of the step Undo / Redo would revert ("add Mole Hands"), or null.</summary>
        public string UndoLabel => CanUndo ? history[history.Count - 1].Label : null;
        public string RedoLabel => CanRedo ? future[future.Count - 1].Label : null;

        public bool Undo()
        {
            if (!CanUndo)
            {
                return false;
            }
            HistoryStep step = history[history.Count - 1];
            history.RemoveAt(history.Count - 1);
            future.Add(new HistoryStep(state, step.Label));
            state = step.State;
            outfits = null;
            Changed?.Invoke();
            return true;
        }

        public bool Redo()
        {
            if (!CanRedo)
            {
                return false;
            }
            HistoryStep step = future[future.Count - 1];
            future.RemoveAt(future.Count - 1);
            history.Add(new HistoryStep(state, step.Label));
            state = step.State;
            outfits = null;
            Changed?.Invoke();
            return true;
        }

        public bool InChooser => chooserSnapshot != null;

        public void BeginChooser()
        {
            chooserSnapshot = state.Clone();
            chooserMark = history.Count;
        }

        public void EndChooser(bool keep)
        {
            if (chooserSnapshot == null)
            {
                return;
            }
            DupeState snapshot = chooserSnapshot;
            chooserSnapshot = null;
            if (!keep && !state.SameAs(snapshot))
            {
                state = snapshot;
                if (history.Count > chooserMark)
                {
                    history.RemoveRange(chooserMark, history.Count - chooserMark);
                }
                future.Clear();
                Changed?.Invoke();
            }
        }

        // ---------------------------------------------------------------- OK

        /// <summary>OK: writes the Duplicant to the card (and the card's stats), redraws it.</summary>
        public void Commit()
        {
            if (InChooser)
            {
                EndChooser(keep: true);
            }
            MinionStartingStats stats = state.Source;
            if (card != null && card.stats != stats)
            {
                // A whole-Duplicant reroll: the card takes the new roll as its own Reroll would.
                card.SetMinion(stats);
                DupeGenerationFeature.RestoreLimitHandler(card);
            }
            DupeGame.Write(state, stats, DupeGame.OriginOf(stats, Catalog, aquatic));
            DupeGame.RefreshCard(card, state.Outfit);
        }
    }

    /// <summary>
    /// MinionStartingStats.GenerateTraits' trait roll, ported for the section reroll and the colony-start points rule:
    /// own copies of the rarity and pod decks (the game's shared decks are not drawn), the same rarity balance, skips and
    /// exclusions (a starter with an interest filter also skips the game's ARCHETYPE_TRAIT_EXCLUSIONS).
    /// </summary>
    internal sealed class DupeTraitRoller
    {
        private readonly DupeCatalog catalog;
        private readonly Random random;
        private readonly List<int> rarityDeck = new List<int>();
        private readonly List<global::Tuple<int, int>> podDeck = new List<global::Tuple<int, int>>();
        private static readonly int[] StarterOffsets = { -1, 0, 0, 1 };
        private readonly List<DupeTraitInfo> candidates = new List<DupeTraitInfo>();

        internal DupeTraitRoller(DupeCatalog catalog, Random random)
        {
            this.catalog = catalog;
            this.random = random;
        }

        internal DupeCatalog Catalog => catalog;

        /// <summary>The game's roll (starter: 1 positive + 1 negative; pod: the pod's deck). New traits (locked ones not included), or an empty list.</summary>
        internal List<DupeTraitInfo> Roll(bool starter, List<DupeInterestInfo> interests, List<DupeTraitInfo> locked, string archetype = null)
        {
            int goodWanted = 1, badWanted = 1;
            if (!starter)
            {
                global::Tuple<int, int> config = Draw(podDeck, DUPLICANTSTATS.POD_TRAIT_CONFIGURATIONS_DECK);
                goodWanted = config.first;
                badWanted = config.second;
            }
            return Roll(starter, interests, locked, goodWanted, badWanted, lockedCount: true, DUPLICANTSTATS.MAX_TRAITS, archetype);
        }

        /// <summary>
        /// Exactly this many new positive and negative traits drawn the game's way, beside the locked ones (which neither
        /// count toward them nor toward the game's 4-trait limit). Fewer when the pools run dry.
        /// </summary>
        internal List<DupeTraitInfo> RollCount(bool starter, List<DupeInterestInfo> interests, List<DupeTraitInfo> locked, int goodWanted, int badWanted, string archetype)
        {
            return Roll(starter, interests, locked, goodWanted, badWanted, lockedCount: false, locked.Count + goodWanted + badWanted, archetype);
        }

        private List<DupeTraitInfo> Roll(bool starter, List<DupeInterestInfo> interests, List<DupeTraitInfo> locked, int goodWanted, int badWanted,
            bool lockedCount, int maxTraits, string archetype)
        {
            var selected = new List<DupeTraitInfo>(locked);
            int balance = 0, good = 0, bad = 0;
            foreach (DupeTraitInfo t in locked)
            {
                balance += t.Positive ? -t.Rarity : t.Rarity;
                if (!lockedCount)
                {
                    continue;
                }
                if (t.Positive)
                {
                    good++;
                }
                else
                {
                    bad++;
                }
            }
            List<string> archetypeExclusions = null;
            if (starter && archetype != null)
            {
                DUPLICANTSTATS.ARCHETYPE_TRAIT_EXCLUSIONS.TryGetValue(archetype, out archetypeExclusions);
            }
            for (int tries = (goodWanted + badWanted) * 4; tries > 0 && (bad < badWanted || good < goodWanted); tries--)
            {
                if (bad < badWanted && Pick(false, starter, interests, selected, maxTraits, archetypeExclusions, ref balance))
                {
                    bad++;
                }
                if (good < goodWanted && Pick(true, starter, interests, selected, maxTraits, archetypeExclusions, ref balance))
                {
                    good++;
                }
            }
            selected.RemoveRange(0, locked.Count);
            return selected;
        }

        private bool Pick(bool positive, bool starter, List<DupeInterestInfo> interests, List<DupeTraitInfo> selected, int maxTraits,
            List<string> archetypeExclusions, ref int balance)
        {
            if (selected.Count >= maxTraits)
            {
                return false;
            }
            int rarity;
            if (positive)
            {
                int spread = starter ? 1 : 2;
                // Starters: balance −1, balance, balance, balance +1; pod: balance −2 … +2 (GenerateTraits).
                int offset = starter ? StarterOffsets[random.Next(StarterOffsets.Length)] : random.Next(-spread, spread + 1);
                rarity = Math.Max(DUPLICANTSTATS.RARITY_COMMON, Math.Min(DUPLICANTSTATS.RARITY_LEGENDARY, balance + offset));
            }
            else
            {
                rarity = Draw(rarityDeck, DUPLICANTSTATS.RARITY_DECK);
            }
            DupeTraitKind kind = positive ? DupeTraitKind.Positive : DupeTraitKind.Negative;
            candidates.Clear();
            foreach (DupeTraitInfo t in catalog.RollableTraits)
            {
                if (t.Kind == kind && t.Rarity == rarity)
                {
                    candidates.Add(t);
                }
            }
            for (int i = candidates.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                DupeTraitInfo tmp = candidates[i];
                candidates[i] = candidates[j];
                candidates[j] = tmp;
            }
            foreach (DupeTraitInfo t in candidates)
            {
                if (selected.Contains(t) || (starter && !t.ValidStarter) || Excluded(t, interests, selected)
                    || (archetypeExclusions != null && archetypeExclusions.Contains(t.Id)))
                {
                    continue;
                }
                selected.Add(t);
                balance += positive ? -t.Rarity : t.Rarity;
                return true;
            }
            return false;
        }

        private static bool Excluded(DupeTraitInfo t, List<DupeInterestInfo> interests, List<DupeTraitInfo> selected)
        {
            foreach (DupeInterestInfo interest in interests)
            {
                if (DupeCatalog.Conflict(t, interest))
                {
                    return true;
                }
            }
            foreach (DupeTraitInfo other in selected)
            {
                if (DupeCatalog.Conflict(t, other))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>The game's deck: refilled when empty, shuffled when full, drawn from the end.</summary>
        private T Draw<T>(List<T> deck, List<T> source)
        {
            if (deck.Count == 0)
            {
                deck.AddRange(source);
            }
            if (deck.Count == source.Count)
            {
                for (int i = deck.Count - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    T tmp = deck[i];
                    deck[i] = deck[j];
                    deck[j] = tmp;
                }
            }
            T card = deck[deck.Count - 1];
            deck.RemoveAt(deck.Count - 1);
            return card;
        }
    }
}
