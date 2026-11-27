using System;
using System.Collections.Generic;
using Database;
using Klei.AI;
using TUNING;

namespace GravitasToolkit.Features.DupeGeneration
{
    /// <summary>
    /// The game's tables the customiser prices and checks against, read once per colony: traits (DUPLICANTSTATS'
    /// GOOD / BAD / BIONIC lists with rarity, statBonus and exclusions), interests (skill groups) and the twelve
    /// attributes of DUPLICANTSTATS.ALL_ATTRIBUTES. Everything else (prices, conflicts, limits) derives from it.
    /// </summary>
    public sealed class DupeCatalog
    {
        private const string SkillTraitPrefix = "GrantSkill_";

        private static DupeCatalog current;
        private static object currentGame;

        /// <summary>Number of attributes, the length of every per-attribute array (DUPLICANTSTATS.ALL_ATTRIBUTES).</summary>
        public static int AttributeCount => DUPLICANTSTATS.ALL_ATTRIBUTES.Length;

        public readonly List<DupeAttributeInfo> Attributes = new List<DupeAttributeInfo>();

        /// <summary>Every interest the game can roll, sorted by name.</summary>
        public readonly List<DupeInterestInfo> Interests = new List<DupeInterestInfo>();

        /// <summary>Positive and negative traits the game rolls in this colony (DLC, doNotGenerate), sorted by name; starter validity is checked per screen.</summary>
        public readonly List<DupeTraitInfo> RollableTraits = new List<DupeTraitInfo>();

        /// <summary>Starting boosters (BIONICUPGRADETRAITS) of this colony, sorted by name.</summary>
        public readonly List<DupeTraitInfo> Boosters = new List<DupeTraitInfo>();

        /// <summary>Bionic bugs (BIONICBUGTRAITS) of this colony, in the game's order.</summary>
        public readonly List<DupeTraitInfo> Bugs = new List<DupeTraitInfo>();

        private readonly Dictionary<string, DupeTraitInfo> traits = new Dictionary<string, DupeTraitInfo>();
        private readonly Dictionary<string, DupeInterestInfo> interestsById = new Dictionary<string, DupeInterestInfo>();
        private readonly Dictionary<string, int> attributeIndex = new Dictionary<string, int>();
        private readonly Dictionary<string, HashSet<string>> exclusions = new Dictionary<string, HashSet<string>>();

        /// <summary>The catalog of the colony being played (rebuilt when the colony changes). Main thread, game scene only.</summary>
        public static DupeCatalog Current
        {
            get
            {
                if (current == null || !ReferenceEquals(currentGame, Game.Instance))
                {
                    current = new DupeCatalog();
                    currentGame = Game.Instance;
                }
                return current;
            }
        }

        private DupeCatalog()
        {
            string[] ids = DUPLICANTSTATS.ALL_ATTRIBUTES;
            for (int i = 0; i < ids.Length; i++)
            {
                Klei.AI.Attribute attribute = Db.Get().Attributes.TryGet(ids[i]);
                Attributes.Add(new DupeAttributeInfo(i, ids[i], attribute != null ? attribute.Name : ids[i], attribute));
                attributeIndex[ids[i]] = i;
            }
            foreach (SkillGroup group in Db.Get().SkillGroups.resources)
            {
                DupeInterestInfo info = MakeInterest(group);
                if (info != null && group.allowAsAptitude)
                {
                    Interests.Add(info);
                }
            }
            Interests.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCulture));

            // Exclusions the way MinionStartingStats.AreTraitsMutuallyExclusive reads them: from the selected trait's
            // entry in any of the four lists, or from the candidate's own entry; so either side, symmetric.
            foreach (List<DUPLICANTSTATS.TraitVal> list in new[]
            {
                DUPLICANTSTATS.GOODTRAITS, DUPLICANTSTATS.BADTRAITS, DUPLICANTSTATS.CONGENITALTRAITS, DUPLICANTSTATS.SPECIALTRAITS,
            })
            {
                foreach (DUPLICANTSTATS.TraitVal val in list)
                {
                    if (val.id == null || val.mutuallyExclusiveTraits == null)
                    {
                        continue;
                    }
                    foreach (string other in val.mutuallyExclusiveTraits)
                    {
                        AddExclusion(val.id, other);
                        AddExclusion(other, val.id);
                    }
                }
            }

            AddList(DUPLICANTSTATS.GOODTRAITS, DupeTraitKind.Positive, RollableTraits);
            AddList(DUPLICANTSTATS.BADTRAITS, DupeTraitKind.Negative, RollableTraits);
            AddList(DUPLICANTSTATS.BIONICUPGRADETRAITS, DupeTraitKind.Booster, Boosters);
            AddList(DUPLICANTSTATS.BIONICBUGTRAITS, DupeTraitKind.Bug, Bugs);
            RollableTraits.Sort(ByName);
            Boosters.Sort(ByName);
        }

        private static int ByName(DupeTraitInfo a, DupeTraitInfo b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCulture);

        private void AddExclusion(string a, string b)
        {
            if (!exclusions.TryGetValue(a, out HashSet<string> set))
            {
                set = new HashSet<string>();
                exclusions.Add(a, set);
            }
            set.Add(b);
        }

        /// <summary>Adds a list's traits; a trait the game would never roll in this colony is kept known (for reading) but not offered.</summary>
        private void AddList(List<DUPLICANTSTATS.TraitVal> list, DupeTraitKind kind, List<DupeTraitInfo> offered)
        {
            foreach (DUPLICANTSTATS.TraitVal val in list)
            {
                if (val.id == null || traits.ContainsKey(val.id))
                {
                    continue;
                }
                Trait trait = Db.Get().traits.TryGet(val.id);
                if (trait == null)
                {
                    continue;
                }
                DupeTraitInfo info = Make(trait, kind, val);
                traits.Add(val.id, info);
                if (info.DlcActive && !val.doNotGenerateTrait)
                {
                    offered.Add(info);
                }
            }
        }

        private DupeTraitInfo Make(Trait trait, DupeTraitKind kind, DUPLICANTSTATS.TraitVal val)
        {
            var effects = new List<DupeAttributeEffect>();
            if (trait.SelfModifiers != null)
            {
                foreach (AttributeModifier modifier in trait.SelfModifiers)
                {
                    if (attributeIndex.TryGetValue(modifier.AttributeId, out int index))
                    {
                        effects.Add(new DupeAttributeEffect(index, (int)Math.Round(modifier.Value)));
                    }
                }
            }
            var excludedInterests = new HashSet<string>();
            if (val.mutuallyExclusiveAptitudes != null)
            {
                foreach (SkillGroup group in Db.Get().SkillGroups.resources)
                {
                    if (val.mutuallyExclusiveAptitudes.Contains(group.IdHash))
                    {
                        excludedInterests.Add(group.Id);
                    }
                }
            }
            int price = kind == DupeTraitKind.Positive ? val.rarity - val.statBonus
                : kind == DupeTraitKind.Negative ? -val.statBonus : 0;
            bool cannotDo = trait.disabledChoreGroups != null && trait.disabledChoreGroups.Length > 0;
            int tier = 0;
            DupeTraitGroup group2;
            if (kind == DupeTraitKind.Positive && trait.Id.StartsWith(SkillTraitPrefix, StringComparison.Ordinal))
            {
                group2 = DupeTraitGroup.Skill;
                Skill skill = Db.Get().Skills.TryGet(trait.Id.Substring(SkillTraitPrefix.Length));
                tier = skill != null ? skill.tier + 1 : 1;
            }
            else if (effects.Count > 0)
            {
                group2 = DupeTraitGroup.Attributes;
            }
            else if (cannotDo && kind != DupeTraitKind.Positive)
            {
                group2 = DupeTraitGroup.CannotDo;
            }
            else
            {
                group2 = DupeTraitGroup.Other;
            }
            exclusions.TryGetValue(trait.Id, out HashSet<string> excludedTraits);
            return new DupeTraitInfo(trait, kind, val.rarity, val.statBonus, price, Game.IsCorrectDlcActiveForCurrentSave(trait) && Game.IsCorrectDlcActiveForCurrentSave(val),
                group2, tier, effects, excludedInterests, excludedTraits ?? new HashSet<string>());
        }

        private static DupeInterestInfo MakeInterest(SkillGroup group)
        {
            if (group.relevantAttributes == null || group.relevantAttributes.Count == 0)
            {
                return null;
            }
            var indices = new List<int>();
            foreach (Klei.AI.Attribute attribute in group.relevantAttributes)
            {
                int i = Array.IndexOf(DUPLICANTSTATS.ALL_ATTRIBUTES, attribute.Id);
                if (i >= 0 && !indices.Contains(i))
                {
                    indices.Add(i);
                }
            }
            return indices.Count == 0 ? null : new DupeInterestInfo(group, indices.ToArray());
        }

        /// <summary>The trait's entry; traits outside the game's lists (a personality's own, another mod's) are added as kind Other.</summary>
        public DupeTraitInfo TraitOf(Trait trait)
        {
            if (trait == null)
            {
                return null;
            }
            if (!traits.TryGetValue(trait.Id, out DupeTraitInfo info))
            {
                DUPLICANTSTATS.TraitVal val = default;
                val.id = trait.Id;
                info = Make(trait, DupeTraitKind.Other, val);
                traits.Add(trait.Id, info);
            }
            return info;
        }

        public DupeTraitInfo TraitOf(string id)
        {
            if (id == null)
            {
                return null;
            }
            return traits.TryGetValue(id, out DupeTraitInfo info) ? info : TraitOf(Db.Get().traits.TryGet(id));
        }

        /// <summary>The interest for a skill group (added when a roll has one this catalog does not offer).</summary>
        public DupeInterestInfo InterestOf(SkillGroup group)
        {
            if (group == null)
            {
                return null;
            }
            if (interestsById.TryGetValue(group.Id, out DupeInterestInfo known))
            {
                return known;
            }
            foreach (DupeInterestInfo info in Interests)
            {
                if (info.Group == group)
                {
                    interestsById[group.Id] = info;
                    return info;
                }
            }
            DupeInterestInfo made = MakeInterest(group);
            if (made != null)
            {
                interestsById[group.Id] = made;
            }
            return made;
        }

        public DupeInterestInfo InterestOf(string id)
        {
            SkillGroup group = id == null ? null : Db.Get().SkillGroups.TryGet(id);
            return InterestOf(group);
        }

        public int AttributeIndex(string id) => id != null && attributeIndex.TryGetValue(id, out int i) ? i : -1;

        /// <summary>MinionStartingStats.AreTraitsMutuallyExclusive for one pair, either way round.</summary>
        public static bool Conflict(DupeTraitInfo a, DupeTraitInfo b) => a != b && a.ExcludedTraits.Contains(b.Id);

        /// <summary>MinionStartingStats.AreTraitAndAptitudesExclusive for one trait and one interest.</summary>
        public static bool Conflict(DupeTraitInfo trait, DupeInterestInfo interest) => trait.ExcludedInterests.Contains(interest.Id);
    }

    public enum DupeTraitKind
    {
        /// <summary>DUPLICANTSTATS.GOODTRAITS: costs its rarity minus its statBonus (skill traits: rarity + 4).</summary>
        Positive,

        /// <summary>DUPLICANTSTATS.BADTRAITS: gives its statBonus (the attribute points the game adds for it).</summary>
        Negative,

        /// <summary>A Bionic starting booster: free, exactly one.</summary>
        Booster,

        /// <summary>A Bionic bug: free, exactly one.</summary>
        Bug,

        /// <summary>A trait outside those lists (a personality's own, another mod's): free and kept.</summary>
        Other,
    }

    /// <summary>The trait chooser's grouping: positive Attributes / Skills · Tier n / Other; negative Attributes / Cannot do / Other.</summary>
    public enum DupeTraitGroup
    {
        Attributes,
        Skill,
        CannotDo,
        Other,
    }

    public sealed class DupeAttributeInfo
    {
        public readonly int Index;
        public readonly string Id;
        public readonly string Name;
        public readonly Klei.AI.Attribute Attribute;

        internal DupeAttributeInfo(int index, string id, string name, Klei.AI.Attribute attribute)
        {
            Index = index;
            Id = id;
            Name = name;
            Attribute = attribute;
        }
    }

    public sealed class DupeInterestInfo
    {
        public readonly SkillGroup Group;

        /// <summary>Attribute indices the interest raises (the game's relevantAttributes; one for every interest in U60).</summary>
        public readonly int[] AttributeIndices;

        public string Id => Group.Id;
        public string Name => Group.Name;

        /// <summary>The attribute the card shows for this interest (relevantAttributes[0]).</summary>
        public int MainAttribute => AttributeIndices[0];

        internal DupeInterestInfo(SkillGroup group, int[] attributes)
        {
            Group = group;
            AttributeIndices = attributes;
        }

        public bool Raises(int attribute) => Array.IndexOf(AttributeIndices, attribute) >= 0;
    }

    public readonly struct DupeAttributeEffect
    {
        public readonly int Attribute;
        public readonly int Amount;

        public DupeAttributeEffect(int attribute, int amount)
        {
            Attribute = attribute;
            Amount = amount;
        }
    }

    public sealed class DupeTraitInfo
    {
        public readonly Trait Trait;
        public readonly DupeTraitKind Kind;
        public readonly int Rarity;
        public readonly int StatBonus;

        /// <summary>The trait's own price in points (positive = takes, negative = gives), without the surcharge past 4 traits.</summary>
        public readonly int Price;

        /// <summary>The trait's DLC is active for this colony.</summary>
        public readonly bool DlcActive;

        public readonly DupeTraitGroup Group;

        /// <summary>1-3 for skill-granting traits (the granted skill's tier + 1), else 0.</summary>
        public readonly int SkillTier;

        /// <summary>The trait's own effects on the twelve skill attributes (e.g. Mole Hands +3 Excavation).</summary>
        public readonly IReadOnlyList<DupeAttributeEffect> AttributeEffects;

        internal readonly HashSet<string> ExcludedInterests;
        internal readonly HashSet<string> ExcludedTraits;

        public string Id => Trait.Id;
        /// <summary>The trait's name without the game's link markup (skill traits read "Skilled: &lt;link=...&gt;X&lt;/link&gt;").</summary>
        public string Name => name ?? (name = STRINGS.UI.StripLinkFormatting(Trait.GetName()));

        private string name;

        /// <summary>Shown green (the game's colour rule: PositiveTrait).</summary>
        public bool Positive => Trait.PositiveTrait;

        /// <summary>The game offers it on a colony-start card.</summary>
        public bool ValidStarter => Trait.ValidStarterTrait;

        internal DupeTraitInfo(Trait trait, DupeTraitKind kind, int rarity, int statBonus, int price, bool dlcActive, DupeTraitGroup group,
            int tier, List<DupeAttributeEffect> effects, HashSet<string> excludedInterests, HashSet<string> excludedTraits)
        {
            Trait = trait;
            Kind = kind;
            Rarity = rarity;
            StatBonus = statBonus;
            Price = price;
            DlcActive = dlcActive;
            Group = group;
            SkillTier = tier;
            AttributeEffects = effects;
            ExcludedInterests = excludedInterests;
            ExcludedTraits = excludedTraits;
        }

        /// <summary>This trait's effect on one attribute (0 when none).</summary>
        public int EffectOn(int attribute)
        {
            int sum = 0;
            for (int i = 0; i < AttributeEffects.Count; i++)
            {
                if (AttributeEffects[i].Attribute == attribute)
                {
                    sum += AttributeEffects[i].Amount;
                }
            }
            return sum;
        }

        public override string ToString() => Id;
    }
}
