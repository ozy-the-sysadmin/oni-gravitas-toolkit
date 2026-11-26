using System;
using System.Collections.Generic;
using Database;
using Klei.AI;
using GravitasToolkit.Core;
using GravitasToolkit.Features.NewColony.Ui;
using STRINGS;
using UnityEngine;

namespace GravitasToolkit.Features.Dupes.Ui
{
    /// <summary>
    /// The game's own sprites for interests, attributes, traits, reactions, boosters, outfits and care packages, looked up
    /// by name at run time and cached (the mock-up's art map: findings\DupeCustomise.md 8b-8c, art-map.md). Nothing ships.
    /// </summary>
    internal static class DupeArt
    {
        private const string TraitFallback = "mod_stamina";
        private const string SkillFallback = "skill_granted_trait";
        private const string BugIcon = "status_item_broken";
        private const string BoosterPrefix = "StartWith";

        /// <summary>Traits whose sprite is not their attribute's (mock-up's TRAIT_ICON; stand-ins chosen by subject).</summary>
        private static readonly Dictionary<string, string> TraitSprites = new Dictionary<string, string>
        {
            { "CantResearch", "icon_errand_research" }, { "CantDig", "icon_errand_dig" }, { "CantCook", "icon_errand_cook" },
            { "CantBuild", "icon_errand_toggle" }, { "Hemophobia", "icon_errand_care" }, { "ScaredyCat", "icon_errand_combat" },
            { "Joshua", "icon_errand_combat" }, { "Uncultured", "icon_errand_art" }, { "DiversLung", "mod_breath" },
            { "MouthBreather", "mod_breath" }, { "Ellie", "mod_breath" }, { "Minnow", "mod_breath" }, { "IronGut", "mod_germresistance" },
            { "StrongImmuneSystem", "mod_germresistance" }, { "WeakImmuneSystem", "mod_germresistance" }, { "SimpleTastes", "mod_morale" },
            { "DecorUp", "mod_decor" }, { "DecorDown", "mod_decor" }, { "CalorieBurner", "mod_calories" }, { "SmallBladder", "mod_bladder" },
            { "IrritableBowel", "mod_bladder" }, { "Flatulence", "crew_state_smelled_putrid_odour" }, { "Stinky", "crew_state_smelled_putrid_odour" },
            { "Liam", "crew_state_smelled_putrid_odour" }, { "Snorer", "crew_state_noisey" }, { "Narcolepsy", "crew_state_sleepy" },
            { "NightLight", "crew_state_sleepy" }, { "Allergies", "crew_state_sick" }, { "StarryEyed", "icon_category_rocketry" },
            { "GlowStick", "mod_radiation" }, { "RadiationEater", "mod_radiation" }, { "FrostProof", "crew_state_temp_down" },
            { "EarlyBird", "schedule_early" }, { "NightOwl", "schedule_night" }, { "Meteorphile", "meteors" }, { "Thriver", "crew_state_stress" },
            { "Loner", "LonelyMinion_icon" },
        };

        private static readonly Dictionary<string, string> ReactionSprites = new Dictionary<string, string>
        {
            { "Aggressive", "crew_state_destructive" }, { "StressVomiter", "crew_state_vomit" }, { "UglyCrier", "crew_state_cry" },
            { "BingeEater", "crew_state_binge_eat" }, { "Banshee", "crew_state_noisey" }, { "BalloonArtist", "icon_inventory_balloonartist" },
            { "HappySinger", "crew_state_music" }, { "StressShocker", "status_electrobank" }, { "StickerBomber", "dreamIcon_sticker_01" },
            { "SparkleStreaker", "dreamIcon_shootingstar" }, { "SuperProductive", "crew_state_role" }, { "RoboDancer", "Dreamicon_robopilot" },
        };

        /// <summary>Amount attributes a trait changes, with the sprite the mock-up shows beside its arrow.</summary>
        private static readonly Dictionary<string, string> AmountSprites = new Dictionary<string, string>
        {
            { "CaloriesDelta", "mod_calories" }, { "BladderDelta", "mod_bladder" }, { "ToiletEfficiency", "mod_bladder" }, { "Decor", "mod_decor" },
            { "DecorExpectation", "mod_morale" }, { "FoodExpectation", "mod_morale" }, { "GermResistance", "mod_germresistance" },
            { "AirConsumptionRate", "mod_breath" },
        };

        private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        public static Sprite Named(string name) => NcArt.Named(name);

        public static Sprite Gear => Named("icon_gear") ?? NcGlyphs.Box;

        public static Sprite Interest(DupeInterestInfo interest) => interest == null ? null : Named(interest.Group.archetypeIcon) ?? Named(SkillFallback);

        public static Sprite Attribute(DupeCatalog catalog, int index)
        {
            if (catalog == null || index < 0 || index >= catalog.Attributes.Count)
            {
                return null;
            }
            Klei.AI.Attribute a = catalog.Attributes[index].Attribute;
            return AttributeSprite(a);
        }

        public static Sprite AttributeSprite(Klei.AI.Attribute a)
        {
            // The skill attributes pass their sprite as the constructor's uiFullColourSprite (Database/Attributes.cs 101-121);
            // uiSprite is null for them.
            string name = string.IsNullOrEmpty(a?.uiSprite) ? a?.uiFullColourSprite : a.uiSprite;
            // The game's Cuisine attribute names its sprite "mod_cusine"; the sprite is "mod_cuisine".
            if (name == "mod_cusine")
            {
                name = "mod_cuisine";
            }
            return Named(name) ?? Named("icon_category_rocketry") ?? Named(TraitFallback);
        }

        public static Sprite Trait(DupeTraitInfo t)
        {
            if (t == null)
            {
                return null;
            }
            string key = "t:" + t.Id;
            if (cache.TryGetValue(key, out Sprite s))
            {
                return s;
            }
            try
            {
                s = TraitUncached(t);
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeArt.Trait", e);
            }
            s = s ?? Named(TraitFallback);
            cache[key] = s;
            return s;
        }

        private static Sprite TraitUncached(DupeTraitInfo t)
        {
            if (t.Kind == DupeTraitKind.Booster)
            {
                string prefab = t.Id.StartsWith(BoosterPrefix, StringComparison.Ordinal) ? t.Id.Substring(BoosterPrefix.Length) : t.Id;
                GameObject go = Assets.TryGetPrefab(prefab);
                return go != null ? Def.GetUISprite(go).first : null;
            }
            if (t.Kind == DupeTraitKind.Bug)
            {
                return Named(BugIcon);
            }
            if (TraitSprites.TryGetValue(t.Id, out string named))
            {
                return Named(named);
            }
            if (t.Group == DupeTraitGroup.Skill)
            {
                Skill skill = Db.Get().Skills.TryGet(t.Id.Substring("GrantSkill_".Length));
                SkillGroup group = skill != null ? Db.Get().SkillGroups.TryGet(skill.skillGroup) : null;
                Sprite s = group != null && group.relevantAttributes != null && group.relevantAttributes.Count > 0 ? AttributeSprite(group.relevantAttributes[0]) : null;
                return s ?? Named(SkillFallback);
            }
            if (t.AttributeEffects.Count > 0)
            {
                return Attribute(DupeCatalog.Current, t.AttributeEffects[0].Attribute);
            }
            return null;
        }

        public static Sprite Reaction(DupeTraitInfo t, bool joy)
        {
            if (t == null)
            {
                return null;
            }
            if (ReactionSprites.TryGetValue(t.Id, out string name))
            {
                Sprite s = Named(name);
                if (s != null)
                {
                    return s;
                }
            }
            if (t.Id == "DataRainer")
            {
                Sprite chip = NcArt.Anim("kit_electrician_kanim");
                if (chip != null)
                {
                    return chip;
                }
            }
            return Named(joy ? "crew_state_happy" : "mod_stress");
        }

        public static Sprite Amount(string attributeId) => attributeId != null && AmountSprites.TryGetValue(attributeId, out string n) ? Named(n) : null;

        /// <summary>The outfit's top (what the game's own outfit button shows, CharacterContainer.GetClothingIcon).</summary>
        public static Sprite Outfit(DupeOutfitInfo outfit, Personality personality)
        {
            try
            {
                if (outfit == null || outfit.Id == null || !outfit.Outfit.IsSome())
                {
                    return KleiItemsUI.GetNoneClothingItemIcon(PermitCategory.DupeTops, personality);
                }
                string key = "o:" + outfit.Id;
                if (cache.TryGetValue(key, out Sprite s))
                {
                    return s;
                }
                string[] items = outfit.Outfit.Unwrap().ReadItems();
                string top = null;
                foreach (string id in items)
                {
                    ClothingItemResource item = Db.Get().Permits.ClothingItems.TryGet(id);
                    if (item != null && item.Category == PermitCategory.DupeTops)
                    {
                        top = id;
                        break;
                    }
                }
                top = top ?? (items != null && items.Length > 0 ? items[0] : null);
                ClothingItemResource res = top != null ? Db.Get().Permits.ClothingItems.TryGet(top) : null;
                s = res != null ? res.GetPermitPresentationInfo().sprite : KleiItemsUI.GetNoneClothingItemIcon(PermitCategory.DupeTops, personality);
                cache[key] = s;
                return s;
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeArt.Outfit", e);
                return Named(TraitFallback);
            }
        }

        /// <summary>A care package's picture, as its card draws it (CarePackageContainer.SetAnimator).</summary>
        public static Sprite CarePackage(CarePackageInfo info, out Color tint)
        {
            tint = Color.white;
            if (info == null)
            {
                return null;
            }
            try
            {
                GameObject prefab = Assets.TryGetPrefab(info.id);
                if (prefab != null)
                {
                    Tuple<Sprite, Color> ui = string.IsNullOrEmpty(info.facadeID) || info.facadeID == "SELECTRANDOM"
                        ? Def.GetUISprite(prefab) : Def.GetUISprite(prefab.PrefabID(), info.facadeID);
                    tint = ui.second;
                    return ui.first;
                }
                Element element = ElementLoader.GetElement(info.id.ToTag());
                if (element != null)
                {
                    tint = element.substance.uiColour;
                    return Def.GetUISpriteFromMultiObjectAnim(element.substance.anim);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeArt.CarePackage", e);
            }
            return null;
        }
    }

    /// <summary>One thing a trait does, at a glance: "+3 [icon]", "▲ [icon] Bladder", "−1 [icon]" or a short phrase.</summary>
    internal sealed class DupeFx
    {
        public const int PairKind = 0;
        public const int ArrowKind = 1;
        public const int TextKind = 2;

        public int Kind;
        public int Amount;
        public bool Up;
        public Sprite Icon;
        public string Text;

        /// <summary>The full line ("+3 Excavation", "Decreased Calories") for hovers and the filter.</summary>
        public string Line;
    }

    /// <summary>A trait's effects, computed once per trait: the chips of the editor and the game card's own lines.</summary>
    internal static class DupeEffects
    {
        private static readonly Dictionary<DupeTraitInfo, List<DupeFx>> fx = new Dictionary<DupeTraitInfo, List<DupeFx>>();
        private static readonly Dictionary<DupeTraitInfo, List<string>> lines = new Dictionary<DupeTraitInfo, List<string>>();
        private static readonly Dictionary<DupeTraitInfo, string> summaries = new Dictionary<DupeTraitInfo, string>();
        private static readonly Dictionary<DupeTraitInfo, string> searches = new Dictionary<DupeTraitInfo, string>();

        private static DupeCatalog catalog;

        /// <summary>A new colony has a new catalog (new trait objects): the caches start again.</summary>
        private static void Check()
        {
            DupeCatalog now = DupeCatalog.Current;
            if (!ReferenceEquals(now, catalog))
            {
                Clear();
                catalog = now;
            }
        }

        public static void Clear()
        {
            fx.Clear();
            lines.Clear();
            summaries.Clear();
            searches.Clear();
        }

        public static List<DupeFx> Of(DupeTraitInfo t)
        {
            Check();
            if (fx.TryGetValue(t, out List<DupeFx> list))
            {
                return list;
            }
            list = new List<DupeFx>();
            try
            {
                Build(t, list);
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeEffects.Build", e);
            }
            fx[t] = list;
            return list;
        }

        private static void Build(DupeTraitInfo t, List<DupeFx> list)
        {
            DupeCatalog catalog = DupeCatalog.Current;
            foreach (DupeAttributeEffect e in t.AttributeEffects)
            {
                string name = catalog.Attributes[e.Attribute].Name;
                list.Add(new DupeFx
                {
                    Kind = DupeFx.PairKind,
                    Amount = e.Amount,
                    Icon = DupeArt.Attribute(catalog, e.Attribute),
                    Line = string.Format(DupeText.Signed, DupeText.SignedNumber(e.Amount), name),
                });
            }
            Trait trait = t.Trait;
            if (trait.SelfModifiers != null)
            {
                foreach (AttributeModifier m in trait.SelfModifiers)
                {
                    if (catalog.AttributeIndex(m.AttributeId) >= 0)
                    {
                        continue;
                    }
                    string attributeName = Strings.Get("STRINGS.DUPLICANTS.ATTRIBUTES." + m.AttributeId.ToUpperInvariant() + ".NAME");
                    string line = NcUi.Plain(string.Format(m.Value > 0f ? UI.CHARACTERCONTAINER_ATTRIBUTEMODIFIER_INCREASED : UI.CHARACTERCONTAINER_ATTRIBUTEMODIFIER_DECREASED,
                        attributeName));
                    Sprite icon = DupeArt.Amount(m.AttributeId);
                    bool morale = m.AttributeId == "FoodExpectation" || m.AttributeId == "DecorExpectation";
                    if (icon != null && morale && Mathf.Approximately(m.Value, Mathf.Round(m.Value)))
                    {
                        int v = Mathf.RoundToInt(m.Value);
                        list.Add(new DupeFx { Kind = DupeFx.PairKind, Amount = v, Icon = icon, Line = string.Format(DupeText.Signed, DupeText.SignedNumber(v), NcUi.Plain(attributeName)) });
                    }
                    else if (icon != null && DupeText.AmountWord(m.AttributeId) is string word)
                    {
                        list.Add(new DupeFx { Kind = DupeFx.ArrowKind, Up = m.Value > 0f, Icon = icon, Text = word, Line = line });
                    }
                    else
                    {
                        list.Add(new DupeFx { Kind = DupeFx.TextKind, Text = line, Line = line });
                    }
                }
            }
            if (trait.disabledChoreGroups != null && trait.disabledChoreGroups.Length > 0)
            {
                var names = new List<string>();
                foreach (ChoreGroup g in trait.disabledChoreGroups)
                {
                    names.Add(g.Name);
                }
                string line = NcUi.Plain(trait.GetDisabledChoresString(false)).Trim();
                list.Add(new DupeFx { Kind = DupeFx.TextKind, Text = string.Format(DupeText.NoErrand, string.Join(", ", names.ToArray())), Line = line });
            }
            if (t.Group == DupeTraitGroup.Skill)
            {
                string tier = string.Format(DupeText.TierSkill, t.SkillTier);
                list.Add(new DupeFx { Kind = DupeFx.TextKind, Text = tier, Line = tier });
            }
            string phrase = null;
            if (trait.ignoredEffects != null && trait.ignoredEffects.Length > 0)
            {
                phrase = NcUi.Plain(trait.GetIgnoredEffectsString(false)).Trim();
            }
            if (Strings.TryGet("STRINGS.DUPLICANTS.TRAITS." + t.Id.ToUpperInvariant() + ".SHORT_DESC", out StringEntry shortDesc) || trait.ShortDescCB != null)
            {
                phrase = NcUi.Plain(trait.ShortDescCB != null ? trait.ShortDescCB() : shortDesc.String).Trim();
            }
            // Skill traits already read "Tier n skill"; their short description says the same ("Starts with a Tier n Skill").
            if (!string.IsNullOrEmpty(phrase) && t.Kind != DupeTraitKind.Booster && t.Group != DupeTraitGroup.Skill)
            {
                string shortText = DupeText.ShortEffect(t.Id) ?? phrase.TrimEnd('.');
                list.Add(new DupeFx { Kind = DupeFx.TextKind, Text = shortText, Line = phrase.TrimEnd('.') });
            }
        }

        /// <summary>All effect lines in one string (hovers of cut rows, the filter, card tooltips).</summary>
        public static string Summary(DupeTraitInfo t)
        {
            Check();
            if (summaries.TryGetValue(t, out string s))
            {
                return s;
            }
            var parts = new List<string>();
            foreach (DupeFx f in Of(t))
            {
                parts.Add(f.Line);
            }
            s = string.Join(", ", parts.ToArray());
            summaries[t] = s;
            return s;
        }

        /// <summary>Lower-case name and effect text: what the chooser's filter searches.</summary>
        public static string Search(DupeTraitInfo t)
        {
            Check();
            if (searches.TryGetValue(t, out string s))
            {
                return s;
            }
            s = (t.Name + " " + Summary(t)).ToLowerInvariant();
            foreach (DupeFx f in Of(t))
            {
                if (f.Text != null)
                {
                    s += " " + f.Text.ToLowerInvariant();
                }
            }
            searches[t] = s;
            return s;
        }

        /// <summary>The game card's sub-lines under a trait name, as CharacterContainer.SetInfoText writes them (rich text, key term bold).</summary>
        public static List<string> CardLines(DupeTraitInfo t)
        {
            Check();
            if (lines.TryGetValue(t, out List<string> list))
            {
                return list;
            }
            list = new List<string>();
            try
            {
                Trait trait = t.Trait;
                if (trait.SelfModifiers != null)
                {
                    foreach (AttributeModifier m in trait.SelfModifiers)
                    {
                        string format = m.Value > 0f ? UI.CHARACTERCONTAINER_ATTRIBUTEMODIFIER_INCREASED : UI.CHARACTERCONTAINER_ATTRIBUTEMODIFIER_DECREASED;
                        list.Add(string.Format(format, Strings.Get("STRINGS.DUPLICANTS.ATTRIBUTES." + m.AttributeId.ToUpperInvariant() + ".NAME")));
                    }
                }
                if (trait.disabledChoreGroups != null)
                {
                    list.Add(trait.GetDisabledChoresString(false));
                }
                if (trait.ignoredEffects != null && trait.ignoredEffects.Length != 0)
                {
                    list.Add(trait.GetIgnoredEffectsString(false));
                }
                if (trait.ShortDescCB != null)
                {
                    list.Add(trait.ShortDescCB());
                }
                else if (Strings.TryGet("STRINGS.DUPLICANTS.TRAITS." + t.Id.ToUpperInvariant() + ".SHORT_DESC", out StringEntry entry))
                {
                    list.Add(entry.String);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeEffects.CardLines", e);
            }
            for (int i = list.Count - 1; i >= 0; i--)
            {
                list[i] = list[i]?.Trim();
                if (string.IsNullOrEmpty(list[i]))
                {
                    list.RemoveAt(i);
                }
            }
            lines[t] = list;
            return list;
        }

        /// <summary>A trait's name without the game's "Bionic Bug: " style prefix (the row already says what it is).</summary>
        public static string ShortName(DupeTraitInfo t)
        {
            string name = t.Name;
            int colon = name.IndexOf(": ", StringComparison.Ordinal);
            return t.Kind == DupeTraitKind.Bug && colon > 0 ? name.Substring(colon + 2) : name;
        }

        /// <summary>One plain line for a reaction or booster option (the game's description, first sentence, no final stop).</summary>
        public static string OneLine(DupeTraitInfo t)
        {
            string d = NcUi.Plain(t.Trait.description ?? string.Empty).Replace('\n', ' ').Trim();
            d = NcUi.FirstSentence(d).TrimEnd('.');
            return d;
        }
    }
}
