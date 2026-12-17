using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Database;
using Klei.AI;
using Klei.CustomSettings;
using ProcGen;
using GravitasToolkit.Core;
using TUNING;

namespace GravitasToolkit.Features.DupeGeneration
{
    /// <summary>
    /// The bridge to the game's MinionStartingStats: reading a roll into a <see cref="DupeState"/>, writing an edited
    /// state back (only the parts that differ from the roll; an untouched part is restored exactly as rolled), redrawing
    /// the card, and rolling new Duplicants the way the card's own Reroll does.
    ///
    /// Both ways a Duplicant enters the world consume these fields through MinionStartingStats.Apply: the colony start
    /// (NewBaseScreen.SpawnMinions) and the Printing Pod (Telepad.OnAcceptDelivery -> Deliver). Apply clears the new
    /// Duplicant's traits and adds Traits (base trait first; skill traits grant their skill in OnAddTrait, a starting
    /// booster is found by BionicUpgradesMonitor among them) plus stressTrait and joyTrait, sets every skillAptitudes
    /// entry, sets every StartingLevels level and wears overrideOutfitID. Nothing of the mod is stored.
    /// </summary>
    internal static class DupeGame
    {
        internal const string AquaticSkillTrait = "GrantSkill_Swimming";

        /// <summary>How a card's Duplicant was rolled: the Reset target, and the game's own values to restore exactly.</summary>
        internal sealed class Origin
        {
            internal DupeState Roll;

            /// <summary>The last state written with OK, or null while the Duplicant is as rolled.</summary>
            internal DupeState Committed;

            internal List<Trait> Traits;
            internal List<KeyValuePair<SkillGroup, float>> Aptitudes;
            internal List<KeyValuePair<string, int>> Levels;

            /// <summary>The roll's own name and gender keys and sticker, restored when its personality comes back.</summary>
            internal string NameStringKey;
            internal string GenderStringKey;
            internal string StickerType;
        }

        private static readonly ConditionalWeakTable<MinionStartingStats, Origin> origins = new ConditionalWeakTable<MinionStartingStats, Origin>();

        internal static Origin OriginOf(MinionStartingStats stats, DupeCatalog catalog, bool aquaticStart)
        {
            if (origins.TryGetValue(stats, out Origin origin))
            {
                return origin;
            }
            origin = new Origin
            {
                Roll = Read(stats, catalog, aquaticStart),
                Traits = new List<Trait>(stats.Traits),
                Aptitudes = new List<KeyValuePair<SkillGroup, float>>(stats.skillAptitudes),
                Levels = new List<KeyValuePair<string, int>>(stats.StartingLevels),
                NameStringKey = stats.NameStringKey,
                GenderStringKey = stats.GenderStringKey,
                StickerType = stats.stickerType,
            };
            origins.Add(stats, origin);
            return origin;
        }

        internal static bool TryGetOrigin(MinionStartingStats stats, out Origin origin) => origins.TryGetValue(stats, out origin);

        /// <summary>A roll as a state. Its Budget is what it is worth, so it opens with 0 left.</summary>
        internal static DupeState Read(MinionStartingStats stats, DupeCatalog catalog, bool aquaticStart)
        {
            var s = new DupeState
            {
                Source = stats,
                Personality = stats.personality,
                Bionic = stats.personality.model == GameTags.Minions.Models.Bionic,
                Name = stats.Name,
                Stress = catalog.TraitOf(stats.stressTrait),
                Joy = catalog.TraitOf(stats.joyTrait),
                Outfit = stats.overrideOutfitID,
            };
            string baseTrait = BaseMinionConfig.GetMinionBaseTraitIDForModel(stats.personality.model);
            foreach (Trait trait in stats.Traits)
            {
                if (trait == null || trait.Id == baseTrait)
                {
                    continue;
                }
                DupeTraitInfo info = catalog.TraitOf(trait);
                if (s.Traits.Contains(info))
                {
                    continue;
                }
                s.Traits.Add(info);
                bool own = stats.congenitaltrait != null && stats.congenitaltrait.Id == trait.Id;
                bool aquatic = aquaticStart && !s.Bionic && trait.Id == AquaticSkillTrait;
                if (own || aquatic || info.Kind == DupeTraitKind.Other)
                {
                    s.Locked.Add(info);
                }
            }
            foreach (KeyValuePair<SkillGroup, float> pair in stats.skillAptitudes)
            {
                DupeInterestInfo interest = pair.Value > 0f ? catalog.InterestOf(pair.Key) : null;
                if (interest != null && !s.Interests.Contains(interest))
                {
                    s.Interests.Add(interest);
                }
            }
            ReadLevels(s, stats);
            if (!s.Bionic)
            {
                s.Budget = s.RolledBudget = DupeRules.Spent(s);
            }
            DupeState roll = s.Clone();
            roll.Roll = roll;
            s.Roll = roll;
            return s;
        }

        /// <summary>
        /// Levels as points above the base. A vanilla roll fits exactly, except after GenerateAttributes' swap away from a
        /// disabled chore's attribute (e.g. Scaredy-Cat with Digging highest moves those levels to Strength): the total is
        /// kept and put back on the interests, so the points add up; the card keeps the game's values until the
        /// attributes are edited.
        /// </summary>
        private static void ReadLevels(DupeState s, MinionStartingStats stats)
        {
            string[] ids = DUPLICANTSTATS.ALL_ATTRIBUTES;
            int surplus = 0;
            for (int a = 0; a < ids.Length; a++)
            {
                stats.StartingLevels.TryGetValue(ids[a], out int level);
                if (DupeRules.HasAttribute(s, a))
                {
                    int b = DupeRules.BaseOf(s, a);
                    s.Extra[a] = Math.Max(0, level - b);
                    surplus += level - b - s.Extra[a];
                }
                else
                {
                    surplus += level;
                }
            }
            if (s.Interests.Count == 0)
            {
                return;
            }
            for (; surplus > 0; surplus--)
            {
                int lowest = -1;
                for (int a = 0; a < ids.Length; a++)
                {
                    if (DupeRules.HasAttribute(s, a) && (lowest < 0 || DupeRules.Level(s, a) < DupeRules.Level(s, lowest)))
                    {
                        lowest = a;
                    }
                }
                s.Extra[lowest]++;
            }
            for (; surplus < 0; surplus++)
            {
                int largest = -1;
                for (int a = 0; a < ids.Length; a++)
                {
                    if (s.Extra[a] > 0 && (largest < 0 || s.Extra[a] > s.Extra[largest]))
                    {
                        largest = a;
                    }
                }
                if (largest < 0)
                {
                    break;
                }
                s.Extra[largest]--;
            }
        }

        /// <summary>
        /// Writes the state into its stats. A part equal to the roll's (traits; interests and levels) is restored from
        /// the game's own values, so an untouched Duplicant is byte-for-byte the game's roll.
        /// </summary>
        internal static void Write(DupeState s, MinionStartingStats stats, Origin origin)
        {
            WriteLook(s.Personality, stats, origin);
            stats.Name = s.Name;
            if (s.SameTraits(origin.Roll))
            {
                stats.Traits.Clear();
                stats.Traits.AddRange(origin.Traits);
            }
            else
            {
                WriteTraits(s, stats);
            }
            if (s.SameInterestsAndLevels(origin.Roll))
            {
                stats.skillAptitudes.Clear();
                stats.StartingLevels.Clear();
                foreach (KeyValuePair<SkillGroup, float> pair in origin.Aptitudes)
                {
                    stats.skillAptitudes.Add(pair.Key, pair.Value);
                }
                foreach (KeyValuePair<string, int> pair in origin.Levels)
                {
                    stats.StartingLevels.Add(pair.Key, pair.Value);
                }
            }
            else
            {
                stats.skillAptitudes.Clear();
                foreach (DupeInterestInfo interest in s.Interests)
                {
                    stats.skillAptitudes.Add(interest.Group, DUPLICANTSTATS.APTITUDE_BONUS);
                }
                WriteLevels(s, stats);
            }
            if (s.Stress != null)
            {
                stats.stressTrait = s.Stress.Trait;
            }
            if (s.Joy != null)
            {
                stats.joyTrait = s.Joy.Trait;
            }
            stats.overrideOutfitID = s.Outfit;
            origin.Committed = s.SameAs(origin.Roll) ? null : s.Clone();
        }

        /// <summary>
        /// The personality and what GenerateStats copies from it (name and gender keys, sticker). The look itself is read from
        /// the personality by Apply (ApplyAccessories, ApplyJoyResponseOutfit); <c>accessories</c> is read by nothing and
        /// keeps the roll's list. The roll's own personality gets its exact values back.
        /// </summary>
        private static void WriteLook(Personality personality, MinionStartingStats stats, Origin origin)
        {
            if (personality == null)
            {
                return;
            }
            stats.personality = personality;
            bool rolled = personality == origin.Roll.Personality;
            stats.NameStringKey = rolled ? origin.NameStringKey : personality.nameStringKey;
            stats.GenderStringKey = rolled ? origin.GenderStringKey : personality.genderStringKey;
            stats.stickerType = rolled ? origin.StickerType : personality.stickerType;
        }

        /// <summary>
        /// The personality's own name from the string table by its key: the game's rename on a card writes Personality.Name
        /// (CharacterContainer.OnNameChanged).
        /// </summary>
        internal static string PersonalityName(Personality p)
        {
            if (p == null || string.IsNullOrEmpty(p.nameStringKey))
            {
                return p?.Name;
            }
            return Strings.TryGet("STRINGS.DUPLICANTS.PERSONALITIES." + p.nameStringKey.ToUpperInvariant() + ".NAME", out StringEntry entry)
                ? entry.String : p.Name;
        }

        /// <summary>The personality's congenital trait id, or null when it has none (MinionStartingStats.GenerateTraits' test).</summary>
        internal static string CongenitalId(Personality p)
        {
            Trait trait = Db.Get().traits.TryGet(p.congenitaltrait);
            return trait == null || trait.Name == "None" ? null : trait.Id;
        }

        /// <summary>The model's base trait, then the state's traits in order.</summary>
        internal static void WriteTraits(DupeState s, MinionStartingStats stats)
        {
            stats.Traits.Clear();
            stats.Traits.Add(Db.Get().traits.Get(BaseMinionConfig.GetMinionBaseTraitIDForModel(stats.personality.model)));
            foreach (DupeTraitInfo t in s.Traits)
            {
                stats.Traits.Add(t.Trait);
            }
        }

        /// <summary>Every attribute's starting level: base + points above it on the interests' attributes, 0 elsewhere.</summary>
        internal static void WriteLevels(DupeState s, MinionStartingStats stats)
        {
            stats.StartingLevels.Clear();
            string[] ids = DUPLICANTSTATS.ALL_ATTRIBUTES;
            for (int a = 0; a < ids.Length; a++)
            {
                stats.StartingLevels[ids[a]] = DupeRules.HasAttribute(s, a) ? DupeRules.Level(s, a) : 0;
            }
        }

        /// <summary>Redraws the card as CharacterContainer.SetMinion does, keeping its selection; the outfit cycler follows the state.</summary>
        internal static void RefreshCard(CharacterContainer card, string outfit)
        {
            if (card == null)
            {
                return;
            }
            if (card.allAvailableClothingOutfits != null && card.outfitSelectorReferences != null)
            {
                card.outfitSelectorIndex = outfit == null ? -1 : card.allAvailableClothingOutfits.FindIndex(o => o.Unwrap().OutfitId == outfit);
                // Writes stats.overrideOutfitID from the index, as the card's own arrows do.
                card.RefreshOutfitSelector();
                if (card.stats != null)
                {
                    card.stats.overrideOutfitID = outfit;
                }
            }
            card.SetInfoText();
            if (!card.isActiveAndEnabled)
            {
                return;
            }
            if (card.animController != null)
            {
                UnityEngine.Object.Destroy(card.animController.gameObject);
                card.animController = null;
            }
            card.SetAnimator();
            card.StartCoroutine(card.SetAttributes());
            if (card.controller != null && card.controller.IsSelected(card.stats) && card.animController != null)
            {
                card.animController.Play("cheer_loop", KAnim.PlayMode.Loop);
            }
        }

        /// <summary>A new Duplicant for this card, as its Reroll makes one (same model and interest filters, CharacterContainer.IsCharacterInvalid's retries).</summary>
        internal static MinionStartingStats RollFor(CharacterContainer card, bool starter, bool aquaticStart)
        {
            MinionStartingStats stats;
            int tries = 0;
            do
            {
                stats = card != null ? new MinionStartingStats(card.permittedModels, starter, card.guaranteedAptitudeID) : new MinionStartingStats(starter);
                tries++;
            }
            while (Invalid(card, stats) && tries < 20);
            if (starter && DupeStartPoints.AppliesTo(card))
            {
                DupeStartPoints.Apply(stats, aquaticStart, card.guaranteedAptitudeID);
            }
            else if (aquaticStart)
            {
                EnsureSwimming(stats);
            }
            return stats;
        }

        private static bool Invalid(CharacterContainer card, MinionStartingStats stats) => Unavailable(card, stats.personality);

        /// <summary>
        /// CharacterContainer.IsCharacterInvalid for a personality on this card: another card shows it, its DLC is off in
        /// this save, or (not Bionic) a living Duplicant has it.
        /// </summary>
        internal static bool Unavailable(CharacterContainer card, Personality personality)
        {
            if (CharacterContainer.containers != null)
            {
                foreach (CharacterContainer other in CharacterContainer.containers)
                {
                    if (other != null && other != card && other.stats != null && other.stats.personality.Id == personality.Id && other.stats.IsValid)
                    {
                        return true;
                    }
                }
            }
            if (!Game.IsDlcActiveForCurrentSave(personality.requiredDlcId))
            {
                return true;
            }
            if (personality.model != GameTags.Minions.Models.Bionic)
            {
                foreach (MinionIdentity identity in Components.LiveMinionIdentities.Items)
                {
                    if (identity != null && identity.personalityResourceId == personality.Id)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>MinionSelectScreen.EnsureSwimmingSkill on stats not yet on a card.</summary>
        internal static void EnsureSwimming(MinionStartingStats stats)
        {
            if (stats.personality.model == GameTags.Minions.Models.Bionic)
            {
                return;
            }
            foreach (Trait trait in stats.Traits)
            {
                if (trait != null && trait.Id == AquaticSkillTrait)
                {
                    return;
                }
            }
            Trait swimming = Db.Get().traits.TryGet(AquaticSkillTrait);
            if (swimming != null)
            {
                stats.Traits.Insert(stats.Traits.Count > 0 ? 1 : 0, swimming);
            }
        }

        /// <summary>The colony-start screen's rule: the cluster's start asteroid is aquatic (MinionSelectScreen.SetDefaultMinionsRoutine).</summary>
        internal static bool AquaticStart(CharacterContainer card)
        {
            if (card == null || !(card.controller is MinionSelectScreen))
            {
                return false;
            }
            try
            {
                SettingLevel layout = CustomGameSettings.Instance.GetCurrentQualitySetting(CustomGameSettingConfigs.ClusterLayout);
                return MinionSelectScreen.IsAquaticStartWorld(SettingsCache.clusterLayouts.GetClusterData(layout.id));
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeGeneration.Aquatic", e);
                return false;
            }
        }

        // ---------------------------------------------------------------- outfits

        /// <summary>The outfits the card's cycler offers (whole outfits the account owns), "no outfit" first.</summary>
        internal static List<DupeOutfitInfo> Outfits(CharacterContainer card)
        {
            var list = new List<DupeOutfitInfo> { new DupeOutfitInfo(null, Strings.Get("STRINGS.UI.CHARACTERCONTAINER_NO_OUTFIT"), default) };
            foreach (Option<ClothingOutfitTarget> outfit in OwnedOutfits(card))
            {
                ClothingOutfitTarget target = outfit.Unwrap();
                list.Add(new DupeOutfitInfo(target.OutfitId, target.ReadName(), outfit));
            }
            return list;
        }

        private static List<Option<ClothingOutfitTarget>> OwnedOutfits(CharacterContainer card)
        {
            if (card != null && card.allAvailableClothingOutfits != null)
            {
                return card.allAvailableClothingOutfits;
            }
            // CharacterContainer.OnSpawn's list, for a session without a card (tests).
            var list = new List<Option<ClothingOutfitTarget>>();
            foreach (ClothingOutfitTarget outfit in ClothingOutfitTarget.GetAllTemplates())
            {
                if (outfit.OutfitType != ClothingOutfitUtility.OutfitType.Clothing)
                {
                    continue;
                }
                bool locked = false;
                foreach (string id in outfit.ReadItems())
                {
                    ClothingItemResource item = Db.Get().Permits.ClothingItems.TryGet(id);
                    if (item != null && !item.IsUnlocked())
                    {
                        locked = true;
                        break;
                    }
                }
                if (!locked)
                {
                    list.Add(outfit);
                }
            }
            return list;
        }

        /// <summary>CharacterContainer.UpdateDefaultOutfitSelector: the outfit a card starts a new Duplicant in.</summary>
        internal static string DefaultOutfit(CharacterContainer card, Personality personality)
        {
            List<Option<ClothingOutfitTarget>> owned = OwnedOutfits(card);
            string selected = personality.GetSelectedTemplateOutfitId(ClothingOutfitUtility.OutfitType.Clothing);
            Option<ClothingOutfitTarget> template = ClothingOutfitTarget.TryFromTemplateId(selected);
            string wanted = template.IsSome() ? template.Unwrap().OutfitId : selected;
            int index = wanted == null ? -1 : owned.FindIndex(o => o.Unwrap().OutfitId == wanted);
            if (index == -1 && CharacterContainer.defaultShirtIdxToDefaultOutfitID.TryGetValue(personality.body, out string standard))
            {
                index = owned.FindIndex(o => o.Unwrap().OutfitId == standard);
            }
            return index == -1 ? null : owned[index].Unwrap().OutfitId;
        }

        // ---------------------------------------------------------------- reactions

        /// <summary>
        /// The stress reactions (or Overjoyed responses) a Duplicant of this model may have: the Bionic option's list when it
        /// is on, else those of the model's personalities this colony has; the current one always included. Sorted by name.
        /// </summary>
        internal static List<DupeTraitInfo> Reactions(DupeCatalog catalog, Tag model, bool joy, DupeTraitInfo current)
        {
            var list = new List<DupeTraitInfo>();
            IReadOnlyList<Trait> option = joy ? BionicStressReactions.JoyResponsesFor(model) : BionicStressReactions.StressReactionsFor(model);
            if (option != null)
            {
                foreach (Trait trait in option)
                {
                    AddUnique(list, catalog.TraitOf(trait));
                }
            }
            else
            {
                foreach (Personality personality in Db.Get().Personalities.GetAll(onlyEnabledMinions: true, onlyStartingMinions: false))
                {
                    if (personality.model != model)
                    {
                        continue;
                    }
                    Trait trait = Db.Get().traits.TryGet(joy ? personality.joyTrait : personality.stresstrait);
                    if (trait != null && Game.IsCorrectDlcActiveForCurrentSave(trait))
                    {
                        AddUnique(list, catalog.TraitOf(trait));
                    }
                }
            }
            AddUnique(list, current);
            list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCulture));
            return list;
        }

        private static void AddUnique(List<DupeTraitInfo> list, DupeTraitInfo info)
        {
            if (info != null && !list.Contains(info))
            {
                list.Add(info);
            }
        }
    }
}
