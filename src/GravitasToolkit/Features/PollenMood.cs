using System;
using HarmonyLib;
using GravitasToolkit.Core;
using Klei.AI;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Floral Scent lifts morale a little: +1 morale (a setting) on the game's own "Smelled Flowers" effect, which a Duplicant
    /// without Allergies gets on each breath carrying more than two pollen germs (TUNING.GERM_EXPOSURE). Its duration
    /// (0.3 cycles, refreshed on every such breath) and the Allergies gate are the game's. The smallest morale effects
    /// of the base game are +2 (Sauna); this is meant as a garden worth walking past, not a morale source to plan around.
    ///
    /// The modifier is added to the effect in the database. Effects add and remove their database modifiers when they
    /// start and end, so turning the option on or off also adds or removes it on Duplicants under the effect now.
    /// </summary>
    [FeatureInfo(FeatureCategory.Duplicants, "building:PrickleFlower|sprite:overlay_disease", Tags = FeatureTags.ChangesBalance)]
    internal sealed class PollenMood : Feature
    {
        private const string EffectId = "SmelledFlowers";

        private static PollenMood instance;

        private AttributeModifier modifier;

        public PollenMood()
        {
            instance = this;
        }

        public override string Id => "PollenMood";

        public override bool IsWanted(Options options) => options.PollenMood;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(Db), nameof(Db.Initialize)), nameof(Db_Initialize_Postfix), "Db.Initialize");
        }

        protected override void OnActiveChanged()
        {
            Apply();
        }

        public override void OnOptionsChanged() => modifier?.SetValue(Options.Instance.PollenMoodMorale);

        private static void Db_Initialize_Postfix()
        {
            try
            {
                instance.Apply();
            }
            catch (Exception e)
            {
                Log.WarnOnce("PollenMood.Db", e);
            }
        }

        /// <summary>Puts the modifier on the effect while active and takes it off otherwise, on Duplicants under it too.</summary>
        private void Apply()
        {
            Effect effect = Db.Get().effects.TryGet(EffectId);
            if (effect == null)
            {
                return;
            }
            if (modifier == null)
            {
                modifier = new AttributeModifier(Db.Get().Attributes.QualityOfLife.Id, Options.Instance.PollenMoodMorale, effect.Name, is_readonly: false);
            }
            bool on = Active;
            if (on == effect.SelfModifiers.Contains(modifier))
            {
                return;
            }
            if (on)
            {
                effect.SelfModifiers.Add(modifier);
            }
            else
            {
                effect.SelfModifiers.Remove(modifier);
            }
            foreach (MinionIdentity dupe in Components.LiveMinionIdentities.Items)
            {
                Effects effects = dupe != null ? dupe.GetComponent<Effects>() : null;
                if (effects == null || !effects.HasEffect(effect))
                {
                    continue;
                }
                Attributes attributes = dupe.GetAttributes();
                if (on)
                {
                    attributes.Add(modifier);
                }
                else
                {
                    attributes.Remove(modifier);
                }
            }
        }
    }
}
