using System;
using GravitasToolkit.Core;
using HarmonyLib;
using Klei.AI;
using TUNING;
using UnityEngine;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// "Space traits and colony bonuses" (Spaced Out): six Duplicant traits and four colony bonuses that only space
    /// discoveries give (never the Vacillator, never a new Duplicant). The traits are registered at every start, whatever
    /// the option says, so a Duplicant who has one keeps it; Star Pilot and Lead-Lined are plain attribute traits and work
    /// even while the option is off. The others, and every colony bonus, act through patches that run only while the
    /// option is on (SpaceTraitPatches). Colony bonuses are flags in SpaceDiscoveriesData. Unknown trait ids are skipped
    /// by the game when loading, so a save without the mod loads and the traits are gone. documentation/space.md.
    /// </summary>
    [FeatureInfo(FeatureCategory.Duplicants, "building:GeneShuffler|sprite:ic_rocket", Tags = FeatureTags.SavedWithColony | FeatureTags.ChangesBalance | FeatureTags.AddsContent,
        Dlc = FeatureDlc.SpacedOut, Summary = "Space discoveries give Duplicant traits (Star Pilot, Navigator, Void Lungs...) and colony bonuses (Star charts...).")]
    internal sealed partial class SpaceTraits : Feature
    {
        public const string StarPilot = "GravitasToolkit_StarPilot";
        public const string SteadyHands = "GravitasToolkit_SteadyHands";
        public const string VoidLungs = "GravitasToolkit_VoidLungs";
        public const string LeadLined = "GravitasToolkit_LeadLined";
        public const string SunHardened = "GravitasToolkit_SunHardened";
        public const string Navigator = "GravitasToolkit_Navigator";

        /// <summary>Every space trait, in the order discoveries roll them.</summary>
        public static readonly string[] All = { StarPilot, SteadyHands, VoidLungs, LeadLined, SunHardened, Navigator };

        /// <summary>Runtime tags set on a Duplicant with the trait (when the trait is added, also on load), for cheap checks.</summary>
        public static readonly Tag SteadyHandsTag = TagManager.Create(SteadyHands);
        public static readonly Tag SunHardenedTag = TagManager.Create(SunHardened);
        public static readonly Tag NavigatorTag = TagManager.Create(Navigator);

        public const float StarPilotPiloting = 5f;
        public const float LeadLinedResistance = 0.25f;
        public const float VoidLungsShare = 0.4f;

        private static SpaceTraits instance;

        public SpaceTraits()
        {
            instance = this;
        }

        public override string Id => "SpaceTraits";

        public override bool IsWanted(Options options) => ExpandedStarmap.On(options) && options.SpaceTraits;

        public static bool IsActive => instance != null && instance.Active;

        /// <summary>Discoveries may give traits and bonuses (otherwise they give databanks instead).</summary>
        public static bool Offered => IsActive && DlcManager.IsExpansion1Active();

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(Db), nameof(Db.Initialize)), nameof(Db_Initialize_Postfix), "Db.Initialize");
            InstallTraitPatches();
        }

        protected override void OnActiveChanged()
        {
            SpaceBonuses.ApplySurvey();
        }

        public static string Name(string id) => Db.Get().traits.TryGet(id)?.Name ?? id;

        public static string Description(string id) => Db.Get().traits.TryGet(id)?.description ?? "";

        public static bool Has(GameObject minion, string id) => minion != null && minion.GetComponent<Traits>()?.HasTrait(id) == true;

        /// <summary>Gives a space trait (nothing if the Duplicant has it already).</summary>
        public static bool Grant(GameObject minion, string id)
        {
            Trait trait = Db.Get().traits.TryGet(id);
            Traits traits = minion != null ? minion.GetComponent<Traits>() : null;
            if (trait == null || traits == null || traits.HasTrait(trait))
            {
                return false;
            }
            traits.Add(trait);
            return true;
        }

        private static void Db_Initialize_Postfix()
        {
            try
            {
                Register();
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceTraits.Register", e);
            }
        }

        /// <summary>The traits, never valid at the start and in no pool: only space gives them.</summary>
        private static void Register()
        {
            Db db = Db.Get();
            Trait trait = New(db, StarPilot, SpaceTraitsText.StarPilotName, SpaceTraitsText.StarPilotDesc);
            trait.Add(new AttributeModifier(db.Attributes.SpaceNavigation.Id, StarPilotPiloting, SpaceTraitsText.StarPilotName));

            trait = New(db, SteadyHands, SpaceTraitsText.SteadyHandsName, SpaceTraitsText.SteadyHandsDesc);
            trait.OnAddTrait = go => go.AddTag(SteadyHandsTag);

            trait = New(db, VoidLungs, SpaceTraitsText.VoidLungsName, SpaceTraitsText.VoidLungsDesc);
            trait.OnAddTrait = go => go.AddOrGet<VoidLungsBreather>();

            trait = New(db, LeadLined, SpaceTraitsText.LeadLinedName, SpaceTraitsText.LeadLinedDesc);
            trait.Add(new AttributeModifier(db.Attributes.RadiationResistance.Id, LeadLinedResistance, SpaceTraitsText.LeadLinedName));

            trait = New(db, SunHardened, SpaceTraitsText.SunHardenedName, SpaceTraitsText.SunHardenedDesc);
            trait.OnAddTrait = go => go.AddTag(SunHardenedTag);

            trait = New(db, Navigator, SpaceTraitsText.NavigatorName, SpaceTraitsText.NavigatorDesc);
            trait.OnAddTrait = go => go.AddTag(NavigatorTag);
        }

        private static Trait New(Db db, string id, string name, string desc) =>
            db.CreateTrait(id, name, desc, null, should_save: true, null, positive_trait: true, is_valid_starter_trait: false, DlcManager.EXPANSION1, null);
    }

    /// <summary>
    /// Void Lungs: less oxygen while the Duplicant is in a rocket interior, checked every 4 s. Never saved (the trait
    /// adds it again on load). With Deeper Diver's Lungs (−50 % everywhere) it adds nothing: the larger one wins.
    /// Off while the option is off.
    /// </summary>
    [SkipSaveFileSerialization]
    internal sealed class VoidLungsBreather : KMonoBehaviour, ISim4000ms
    {
        private AttributeModifier modifier;
        private bool applied;

        public void Sim4000ms(float dt)
        {
            try
            {
                WorldContainer world = gameObject.GetMyWorld();
                bool want = SpaceTraits.IsActive && world != null && world.IsModuleInterior
                    && !SpaceTraits.Has(gameObject, "DeeperDiversLungs");
                if (want == applied)
                {
                    return;
                }
                Attributes attributes = this.GetAttributes();
                if (attributes == null)
                {
                    return;
                }
                if (modifier == null)
                {
                    modifier = new AttributeModifier(Db.Get().Attributes.AirConsumptionRate.Id,
                        -DUPLICANTSTATS.STANDARD.BaseStats.OXYGEN_USED_PER_SECOND * SpaceTraits.VoidLungsShare, SpaceTraitsText.VoidLungsName);
                }
                if (want)
                {
                    attributes.Add(modifier);
                }
                else
                {
                    attributes.Remove(modifier);
                }
                applied = want;
            }
            catch (Exception e)
            {
                Log.WarnOnce("SpaceTraits.VoidLungs", e);
            }
        }
    }
}
