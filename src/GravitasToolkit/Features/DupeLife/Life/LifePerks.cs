using System;
using HarmonyLib;
using Klei.AI;
using TUNING;
using UnityEngine;

namespace GravitasToolkit.Features.DupeLife.Life
{
    /// <summary>
    /// Fulfilment's rewards as real game modifiers, never morale: the "Thriving" effect (+10 % skill experience through
    /// the <see cref="SkillExperience"/> attribute; the overjoyed threshold at +4 instead of +8) and the perks, five per
    /// track, registered as <see cref="Trait"/>s that are not saved by the game (the Life record holds which perks a
    /// Duplicant chose and adds or removes them as its tracks rise and fall). All are registered only while Fulfilment is
    /// on: a save loaded with it off, or without the mod, has none of them.
    /// Strength follows minor vanilla traits: +2 to one attribute (vanilla good traits give +3; a Duplicant holds at most
    /// six perks, three per track), one bad effect ignored (vanilla Frost Proof), one cause of waking stopped, or a small
    /// rate (10 % less oxygen, as a weaker Diver's Lungs).
    /// </summary>
    internal static class LifePerks
    {
        public const string ThrivingEffect = "DupeLife_Thriving";
        public const string SkillExperienceId = "DupeLife_SkillExperience";
        /// <summary>Thriving's bonus to skill experience, in percent.</summary>
        public const float ThrivingSkillExperience = 10f;
        /// <summary>Morale above expectation from which a Thriving Duplicant can be overjoyed (vanilla: 8).</summary>
        public const float ThrivingJoyExcess = 4f;

        public const int AttributeBonus = 2;
        public const float QuickStudyExperience = 10f;
        /// <summary>Deep Rest: this share of the stamina a Duplicant uses awake comes back (stamina lasts longer, sleep restores faster).</summary>
        public const float DeepRestShare = 0.1f;
        /// <summary>Free Spirit: stress per second (-5 % a cycle).</summary>
        public const float FreeSpiritStress = -1f / 120f;
        public const float SteadyLungsShare = 0.1f;
        /// <summary>Good Listener: the Social need fills this share faster.</summary>
        public const float GoodListenerFill = 0.25f;
        /// <summary>Comforter: stress taken off a stressed Duplicant they show concern for.</summary>
        public const float ComforterStress = 5f;
        /// <summary>Fast Friends: chats move the mood towards each other this share faster.</summary>
        public const float FastFriendsShare = 0.25f;
        /// <summary>Easygoing: a disagreement weighs this share less.</summary>
        public const float EasygoingShare = 0.25f;

        public static readonly Tag SoundSleeperTag = TagManager.Create("DupeLife_SoundSleeper");
        public static readonly Tag WarmSleeperTag = TagManager.Create("DupeLife_WarmSleeper");
        public static readonly Tag GoodListenerTag = TagManager.Create("DupeLife_GoodListener");
        public static readonly Tag ComforterTag = TagManager.Create("DupeLife_Comforter");
        public static readonly Tag FastFriendsTag = TagManager.Create("DupeLife_FastFriends");
        public static readonly Tag EasygoingTag = TagManager.Create("DupeLife_Easygoing");

        public static Klei.AI.Attribute SkillExperience { get; private set; }

        /// <summary>One perk: its track, what it does, and what in a Duplicant's record makes it a likely card.</summary>
        public sealed class Perk
        {
            public string Id;
            public LifeTrack Track;
            public Func<string> Name;
            public Func<string> Effect;
            /// <summary>Skill groups whose work days count towards the card's reason.</summary>
            public string[] Groups = Array.Empty<string>();
            /// <summary>Events whose days count towards the card's reason.</summary>
            public LifeEvent[] Events = Array.Empty<LifeEvent>();
            public Action<Trait> Build;
            /// <summary>A tag our own patches read while the perk is held (or default).</summary>
            public Tag Tag;
            /// <summary>An amount the Duplicant must have for the perk to do anything (a Bionic has no stamina), or null.</summary>
            public string NeedsAmount;
        }

        public static readonly Perk[] All =
        {
            // Craft
            AttributePerk("DupeLife_DeepDigger", LifeTrack.Craft, () => LifeText.PerkDeepDigger, "Digging", AttributeBonus, new[] { "Mining" }),
            AttributePerk("DupeLife_SureBuilder", LifeTrack.Craft, () => LifeText.PerkSureBuilder, "Construction", AttributeBonus, new[] { "Building" }),
            AttributePerk("DupeLife_Tinkerer", LifeTrack.Craft, () => LifeText.PerkTinkerer, "Machinery", AttributeBonus, new[] { "Technicals" }, LifeEvent.Tinkered),
            new Perk { Id = "DupeLife_QuickStudy", Track = LifeTrack.Craft, Name = () => LifeText.PerkQuickStudy, Effect = () => LifeText.PerkQuickStudyEffect,
                Events = new[] { LifeEvent.LevelUp, LifeEvent.LearnedSkill, LifeEvent.SkillPoint },
                Build = t => t.Add(new AttributeModifier(SkillExperienceId, QuickStudyExperience, t.Name)) },
            AttributePerk("DupeLife_StrongBack", LifeTrack.Craft, () => LifeText.PerkStrongBack, "Strength", AttributeBonus, new[] { "Hauling", "Basekeeping" }),
            // Comfort
            new Perk { Id = "DupeLife_SoundSleeper", Track = LifeTrack.Comfort, Name = () => LifeText.PerkSoundSleeper, Effect = () => LifeText.PerkSoundSleeperEffect,
                Events = new[] { LifeEvent.WokenByLight }, Tag = SoundSleeperTag, NeedsAmount = "Stamina" },
            new Perk { Id = "DupeLife_WarmSleeper", Track = LifeTrack.Comfort, Name = () => LifeText.PerkWarmSleeper, Effect = () => LifeText.PerkWarmSleeperEffect,
                Events = new[] { LifeEvent.WokenByCold }, Tag = WarmSleeperTag, NeedsAmount = "Stamina" },
            IgnorePerk("DupeLife_DryFeet", LifeTrack.Comfort, () => LifeText.PerkDryFeet, () => LifeText.PerkDryFeetEffect, LifeEvent.WetFeet, "WetFeet", "SoakingWet"),
            IgnorePerk("DupeLife_SteadyEars", LifeTrack.Comfort, () => LifeText.PerkSteadyEars, () => LifeText.PerkSteadyEarsEffect, LifeEvent.PoppedEardrums, "PoppedEarDrums"),
            new Perk { Id = "DupeLife_DeepRest", Track = LifeTrack.Comfort, Name = () => LifeText.PerkDeepRest, Effect = () => LifeText.PerkDeepRestEffect,
                Events = new[] { LifeEvent.SleptWell }, NeedsAmount = "Stamina",
                Build = t => t.Add(new AttributeModifier("StaminaDelta", -DUPLICANTSTATS.STANDARD.BaseStats.STAMINA_USED_PER_SECOND * DeepRestShare, t.Name)) },
            // Company
            new Perk { Id = "DupeLife_GoodListener", Track = LifeTrack.Company, Name = () => LifeText.PerkGoodListener, Effect = () => LifeText.PerkGoodListenerEffect,
                Events = new[] { LifeEvent.GoodChat, LifeEvent.Greeted }, Tag = GoodListenerTag },
            new Perk { Id = "DupeLife_Comforter", Track = LifeTrack.Company, Name = () => LifeText.PerkComforter, Effect = () => LifeText.PerkComforterEffect,
                Events = new[] { LifeEvent.ComfortedSomeone, LifeEvent.Comforted }, Tag = ComforterTag },
            new Perk { Id = "DupeLife_FastFriends", Track = LifeTrack.Company, Name = () => LifeText.PerkFastFriends, Effect = () => LifeText.PerkFastFriendsEffect,
                Events = new[] { LifeEvent.BreakTogether, LifeEvent.AteTogether }, Tag = FastFriendsTag },
            new Perk { Id = "DupeLife_Easygoing", Track = LifeTrack.Company, Name = () => LifeText.PerkEasygoing, Effect = () => LifeText.PerkEasygoingEffect,
                Events = new[] { LifeEvent.Disagreement, LifeEvent.RanIntoRival, LifeEvent.Argued, LifeEvent.LostMatch }, Tag = EasygoingTag },
            IgnorePerk("DupeLife_ThickSkinned", LifeTrack.Company, () => LifeText.PerkThickSkinned, () => LifeText.PerkThickSkinnedEffect, LifeEvent.SmelledStinky, "SmelledStinky"),
            // Discovery
            AttributePerk("DupeLife_LabRegular", LifeTrack.Discovery, () => LifeText.PerkLabRegular, "Learning", AttributeBonus, new[] { "Research" }, LifeEvent.Researched),
            AttributePerk("DupeLife_Navigator", LifeTrack.Discovery, () => LifeText.PerkNavigator, "SpaceNavigation", AttributeBonus, new[] { "Rocketry" },
                LifeEvent.FlewTogether, LifeEvent.StarryEyed),
            new Perk { Id = "DupeLife_SteadyLungs", Track = LifeTrack.Discovery, Name = () => LifeText.PerkSteadyLungs, Effect = () => LifeText.PerkSteadyLungsEffect,
                Events = new[] { LifeEvent.PollutedAir },
                Build = t => t.Add(new AttributeModifier("AirConsumptionRate", -DUPLICANTSTATS.STANDARD.BaseStats.OXYGEN_USED_PER_SECOND * SteadyLungsShare, t.Name)) },
            IgnorePerk("DupeLife_FrostHardy", LifeTrack.Discovery, () => LifeText.PerkFrostHardy, () => LifeText.PerkFrostHardyEffect, LifeEvent.TooCold, "ColdAir"),
            AttributePerk("DupeLife_Explorer", LifeTrack.Discovery, () => LifeText.PerkExplorer, "Athletics", AttributeBonus, Array.Empty<string>(),
                LifeEvent.TriedNewFood, LifeEvent.TriedNewPastime, LifeEvent.AnalysedArtifact),
            // Care
            AttributePerk("DupeLife_PlantFriend", LifeTrack.Care, () => LifeText.PerkPlantFriend, "Botanist", AttributeBonus, new[] { "Farming" },
                LifeEvent.Harvested, LifeEvent.TendedPlants),
            AttributePerk("DupeLife_CritterFriend", LifeTrack.Care, () => LifeText.PerkCritterFriend, "Ranching", AttributeBonus, new[] { "Ranching" }, LifeEvent.GroomedCritter),
            AttributePerk("DupeLife_KitchenRegular", LifeTrack.Care, () => LifeText.PerkKitchenRegular, "Cooking", AttributeBonus, new[] { "Cooking" }, LifeEvent.Cooked),
            AttributePerk("DupeLife_GentleHands", LifeTrack.Care, () => LifeText.PerkGentleHands, "Caring", AttributeBonus, new[] { "MedicalAid" }, LifeEvent.Doctored),
            AttributePerk("DupeLife_CleanHands", LifeTrack.Care, () => LifeText.PerkCleanHands, "GermResistance", 1f, Array.Empty<string>(), LifeEvent.WashedHands),
            // Expression
            AttributePerk("DupeLife_ArtistsEye", LifeTrack.Expression, () => LifeText.PerkArtistsEye, "Art", AttributeBonus, new[] { "Art" }, LifeEvent.FineArt),
            AttributePerk("DupeLife_Snazzy", LifeTrack.Expression, () => LifeText.PerkSnazzy, "Decor", BUILDINGS.DECOR.BONUS.TIER1.amount, Array.Empty<string>(), LifeEvent.PleasantDecor),
            new Perk { Id = "DupeLife_FreeSpirit", Track = LifeTrack.Expression, Name = () => LifeText.PerkFreeSpirit, Effect = () => LifeText.PerkFreeSpiritEffect,
                Events = new[] { LifeEvent.Stressed, LifeEvent.Danced },
                Build = t => t.Add(new AttributeModifier("StressDelta", FreeSpiritStress, t.Name)) },
            IgnorePerk("DupeLife_CleanLook", LifeTrack.Expression, () => LifeText.PerkCleanLook, () => LifeText.PerkCleanLookEffect, LifeEvent.SoiledSuit, "SoiledSuit"),
            new Perk { Id = "DupeLife_Graceful", Track = LifeTrack.Expression, Name = () => LifeText.PerkGraceful, Effect = () => LifeText.PerkGracefulEffect,
                Events = new[] { LifeEvent.Danced, LifeEvent.VisitedPark },
                Build = t =>
                {
                    t.Add(new AttributeModifier("Athletics", 1f, t.Name));
                    t.Add(new AttributeModifier("Art", 1f, t.Name));
                } },
        };

        private static Perk AttributePerk(string id, LifeTrack track, Func<string> name, string attribute, float value, string[] groups, params LifeEvent[] events) =>
            new Perk
            {
                Id = id, Track = track, Name = name, Groups = groups, Events = events,
                Effect = () => string.Format(LifeText.PerkAttributeEffect, value.ToString("+0;-0"), AttributeName(attribute)),
                Build = t => t.Add(new AttributeModifier(attribute, value, t.Name)),
            };

        private static Perk IgnorePerk(string id, LifeTrack track, Func<string> name, Func<string> effect, LifeEvent sting, params string[] effects) =>
            new Perk { Id = id, Track = track, Name = name, Effect = effect, Events = new[] { sting }, Build = t => t.AddIgnoredEffects(effects) };

        private static string AttributeName(string id)
        {
            Klei.AI.Attribute a = Db.Get().Attributes.TryGet(id);
            return a != null ? a.Name : id;
        }

        public static Perk Find(string id)
        {
            foreach (Perk p in All)
            {
                if (p.Id == id)
                {
                    return p;
                }
            }
            return null;
        }

        /// <summary>A perk that would do nothing for this Duplicant is never offered (a Bionic has no stamina).</summary>
        public static bool Suits(Perk p, GameObject go)
        {
            if (p.NeedsAmount != null && Db.Get().Amounts.Get(p.NeedsAmount).Lookup(go) == null)
            {
                return false;
            }
            Trait trait = Db.Get().traits.TryGet(p.Id);
            if (trait == null)
            {
                return false;
            }
            foreach (AttributeModifier m in trait.SelfModifiers)
            {
                Klei.AI.Attribute a = Db.Get().Attributes.TryGet(m.AttributeId);
                if (a == null || a.Lookup(go) == null)
                {
                    return false;
                }
            }
            return true;
        }

        // ---- Registration (Db.Initialize, Fulfilment on) ----

        public static void Register()
        {
            Db db = Db.Get();
            SkillExperience = new Klei.AI.Attribute(SkillExperienceId, LifeText.AttributeSkillExperience, "", LifeText.AttributeSkillExperienceDesc, 0f,
                Klei.AI.Attribute.Display.Never, false);
            SkillExperience.SetFormatter(new StandardAttributeFormatter(GameUtil.UnitClass.Percent, GameUtil.TimeSlice.None));
            db.Attributes.Add(SkillExperience);

            Effect thriving = new Effect(ThrivingEffect, LifeText.EffectThrivingName, LifeText.EffectThrivingTooltip, 0f, true, false, false);
            thriving.Add(new AttributeModifier(SkillExperienceId, ThrivingSkillExperience, LifeText.EffectThrivingName));
            db.effects.Add(thriving);

            foreach (Perk p in All)
            {
                // Not saved by the game: the Life record adds the perks it holds when the Duplicant spawns.
                Trait t = db.CreateTrait(p.Id, p.Name(), string.Format(LifeText.PerkDesc, LifeTracks.Name(p.Track), p.Effect()), null, false, null, true, false);
                p.Build?.Invoke(t);
            }
        }

        // ---- Patches (Fulfilment on) ----

        public static void Install()
        {
            DupeLifeFeature.Patch(AccessTools.Method(typeof(MinionResume), nameof(MinionResume.AddExperience)), "MinionResume.AddExperience",
                typeof(LifePerks), prefix: nameof(AddExperience_Prefix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(JoyBehaviourMonitor.Instance), nameof(JoyBehaviourMonitor.Instance.ShouldBeOverjoyed)),
                "JoyBehaviourMonitor.ShouldBeOverjoyed", typeof(LifePerks), prefix: nameof(ShouldBeOverjoyed_Prefix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(SleepChore.StatesInstance), nameof(SleepChore.StatesInstance.CheckLightLevel)),
                "SleepChore.CheckLightLevel", typeof(LifePerks), prefix: nameof(CheckLightLevel_Prefix));
            DupeLifeFeature.Patch(AccessTools.Method(typeof(SleepChore.StatesInstance), nameof(SleepChore.StatesInstance.CheckTemperature)),
                "SleepChore.CheckTemperature", typeof(LifePerks), prefix: nameof(CheckTemperature_Prefix));
        }

        /// <summary>All skill experience (work and passive) is scaled by the Duplicant's skill-experience bonus.</summary>
        private static void AddExperience_Prefix(MinionResume __instance, ref float amount)
        {
            try
            {
                if (!LifeOptions.Fulfilment)
                {
                    return;
                }
                AttributeInstance bonus = SkillExperience?.Lookup(__instance);
                if (bonus != null && amount > 0f)
                {
                    float percent = bonus.GetTotalValue();
                    if (percent != 0f)
                    {
                        amount *= 1f + percent / 100f;
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("LifePerks.Experience", e);
            }
        }

        /// <summary>A Thriving Duplicant can be overjoyed from <see cref="ThrivingJoyExcess"/> above expectation, on the game's chance curve.</summary>
        private static bool ShouldBeOverjoyed_Prefix(JoyBehaviourMonitor.Instance __instance, ref bool __result)
        {
            try
            {
                if (!LifeOptions.Fulfilment)
                {
                    return true;
                }
                LifeRecord r = LifeRecord.Of(__instance.gameObject);
                if (r == null || !r.Thriving || __instance.qolAttribute == null || __instance.expectationAttribute == null)
                {
                    return true;
                }
                float excess = __instance.qolAttribute.GetTotalValue() - __instance.expectationAttribute.GetTotalValue();
                __result = excess >= ThrivingJoyExcess && UnityEngine.Random.Range(0f, 100f) <= JoyChance(excess);
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("LifePerks.Joy", e);
                return true;
            }
        }

        /// <summary>The game's chance of an overjoyed reaction, with the threshold moved down to <see cref="ThrivingJoyExcess"/>.</summary>
        public static float JoyChance(float excess) => MathUtil.ReRange(Mathf.Min(excess, TRAITS.JOY_REACTIONS.MAX_MORALE_EXCESS), ThrivingJoyExcess,
            TRAITS.JOY_REACTIONS.MAX_MORALE_EXCESS, TRAITS.JOY_REACTIONS.MIN_REACTION_CHANCE, TRAITS.JOY_REACTIONS.MAX_REACTION_CHANCE);

        /// <summary>Sound Sleeper: light does not wake them (as for the game's Loud Sleepers); fear of the dark still does.</summary>
        private static bool CheckLightLevel_Prefix(SleepChore.StatesInstance __instance)
        {
            try
            {
                if (!LifeOptions.Fulfilment)
                {
                    return true;
                }
                GameObject sleeper = __instance.sm.sleeper.Get(__instance);
                return sleeper == null || !sleeper.HasTag(SoundSleeperTag) || __instance.sm.needsNightLight.Get(__instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("LifePerks.Light", e);
                return true;
            }
        }

        /// <summary>Warm Sleeper: cold does not wake them.</summary>
        private static bool CheckTemperature_Prefix(SleepChore.StatesInstance __instance)
        {
            try
            {
                if (!LifeOptions.Fulfilment)
                {
                    return true;
                }
                GameObject sleeper = __instance.sm.sleeper.Get(__instance);
                return sleeper == null || !sleeper.HasTag(WarmSleeperTag);
            }
            catch (Exception e)
            {
                Log.WarnOnce("LifePerks.Cold", e);
                return true;
            }
        }
    }
}
