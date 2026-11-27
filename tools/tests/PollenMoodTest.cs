// PollenMood: the game's "Smelled Flowers" effect gives +1 morale while the option is on and nothing while it is off,
// with its duration unchanged; a Duplicant under the effect gains or loses the +1 when the option is toggled, and loses it
// when the effect ends. Run "" (option restored to its value at the start).
using System.Collections;
using System.Linq;
using System.Text;
using Klei.AI;
using UnityEngine;
using static ToolkitTests.TestLab;

namespace ToolkitTests
{
    public static class PollenMoodTest
    {
        private const string EffectId = "SmelledFlowers";

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("PollenMood", output);
            var feature = Kit.Feature("PollenMood");
            if (!r.Require(feature != null && feature.Installed && !feature.Broken, "feature patched"))
            {
                r.Summary();
                yield break;
            }
            bool was = GravitasToolkit.Core.Options.Instance.PollenMood;
            Effect effect = Db.Get().effects.Get(EffectId);
            string qol = Db.Get().Attributes.QualityOfLife.Id;
            MinionIdentity dupe = Kit.Dupes().FirstOrDefault(d => !d.GetComponent<Traits>().HasTrait("Allergies"));
            if (!r.Require(effect != null && dupe != null, "the effect and a Duplicant without Allergies"))
            {
                r.Summary();
                yield break;
            }
            Effects effects = dupe.GetComponent<Effects>();
            AttributeInstance morale = Db.Get().Attributes.QualityOfLife.Lookup(dupe);
            Kit.Pause();
            try
            {
                effects.Remove(effect);
                SetOpt("PollenMood=false", output);
                float bonusOff = effect.SelfModifiers.Where(m => m.AttributeId == qol).Sum(m => m.Value);
                r.Equal(0f, bonusOff, "off: no morale on Smelled Flowers");
                float baseline = morale.GetTotalValue();
                effects.Add(effect, true);
                r.Near(baseline, morale.GetTotalValue(), 0.001f, "off: effect gives no morale");
                effects.Remove(effect);

                SetOpt("PollenMood=true", output);
                float bonusOn = effect.SelfModifiers.Where(m => m.AttributeId == qol).Sum(m => m.Value);
                r.Equal(1f, bonusOn, "on: +1 morale on Smelled Flowers");
                r.Near(180f, effect.duration, 0.5f, "duration unchanged (0.3 cycles)");
                effects.Add(effect, true);
                r.Near(baseline + 1f, morale.GetTotalValue(), 0.001f, "on: effect gives +1 morale");
                r.Info("tooltip: " + string.Join(" | ", effect.SelfModifiers.Select(m => m.AttributeId + " " + m.Value).ToArray()));

                SetOpt("PollenMood=false", output);
                r.Near(baseline, morale.GetTotalValue(), 0.001f, "turned off under the effect: +1 gone at once");
                SetOpt("PollenMood=true", output);
                r.Near(baseline + 1f, morale.GetTotalValue(), 0.001f, "turned on under the effect: +1 at once");
                effects.Remove(effect);
                r.Near(baseline, morale.GetTotalValue(), 0.001f, "effect ended: nothing left behind");

                // Turned off while under the effect, then the effect ends: nothing left behind either.
                effects.Add(effect, true);
                SetOpt("PollenMood=false", output);
                effects.Remove(effect);
                r.Near(baseline, morale.GetTotalValue(), 0.001f, "off under the effect, effect ended: baseline");
            }
            finally
            {
                effects.Remove(effect);
                SetOpt("PollenMood=" + was, output);
            }
            yield return null;
            r.Summary();
        }
    }
}
