// Gravitas Toolkit's hooks and steps for the toolbox's acceptance runs (the toolbox's harness\ACCEPTANCE.md).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GravitasToolkit.Core;
using OniTests.Acceptance;

namespace OniTests
{
    /// <summary>An on/off option is the property named after its feature's Id.</summary>
    public sealed class GravitasAcceptance : AcceptanceMod
    {
        private static PropertyInfo Property(string id) =>
            typeof(Options).GetProperty(id, BindingFlags.Public | BindingFlags.Instance) is PropertyInfo p && p.PropertyType == typeof(bool)
                ? p : throw new Exception("no on/off option " + id);

        public override IEnumerable<string> OptionIds() =>
            FeatureRegistry.All.Select(f => f.Id).Where(id => typeof(Options).GetProperty(id)?.PropertyType == typeof(bool)).ToList();

        public override bool GetOption(string id) => (bool)Property(id).GetValue(Options.Instance);

        public override void SetOption(string id, bool on)
        {
            Property(id).SetValue(Options.Instance, on);
            FeatureRegistry.ApplyOptions();
        }
    }

    public static class GravitasSteps
    {
        // AutoEject: the Neural Vacillator. Assigning is what the building's assignment side screen does.
        [When("the Duplicant is assigned to the Neural Vacillator")]
        public static IEnumerator AssignToVacillator()
        {
            GeneShuffler vac = ScenarioContext.Get("the Neural Vacillator").GetComponent<GeneShuffler>();
            MinionIdentity dupe = ScenarioContext.Get("the Duplicant").GetComponent<MinionIdentity>();
            Klei.AI.Traits traits = dupe.GetComponent<Klei.AI.Traits>();
            Expect.That(TUNING.DUPLICANTSTATS.GENESHUFFLERTRAITS.Any(t => !traits.HasTrait(t.id)),
                dupe.GetProperName() + " can still gain a vacillator trait");
            vac.assignable.Assign(dupe.assignableProxy.Get());
            yield return Kit.Frames(5);
        }

        [Then("the Neural Vacillator is used up within {int} minute(s)")]
        public static IEnumerator VacillatorUsedUp(int minutes)
        {
            GeneShuffler vac = ScenarioContext.Get("the Neural Vacillator").GetComponent<GeneShuffler>();
            yield return Wait.GameTime(minutes * 60f, () => vac.IsConsumed, "the vacillator used up (state " + vac.geneShufflerSMI.GetCurrentState().name + ")");
        }
    }
}
