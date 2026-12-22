// Gravitas Toolkit's hooks and steps for the toolbox's acceptance runs (the toolbox's harness/ACCEPTANCE.md).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GravitasToolkit.Core;
using OniTests.Acceptance;
using PeterHan.PLib.Options;

namespace OniTests
{
    /// <summary>An on/off option is the property named after its feature's Id.</summary>
    public sealed class GravitasAcceptance : AcceptanceMod
    {
        /// <summary>A Discord pipe name nothing serves: the harness game never shows its colony in the player's own Discord.</summary>
        internal const string NoDiscord = "gravitas-acceptance-no-discord-";

        /// <summary>
        /// Points the DiscordStatus feature's connection away from the real Discord app before any option is set, unless a
        /// scenario's Discord stand-in holds it (DiscordSteps).
        /// </summary>
        private static void KeepOffRealDiscord()
        {
            if (!GravitasToolkit.Features.Discord.DiscordIpc.BaseName.StartsWith(FakeDiscord.Prefix, StringComparison.Ordinal))
                GravitasToolkit.Features.Discord.DiscordIpc.BaseName = NoDiscord;
        }

        private static PropertyInfo Property(string id) =>
            typeof(Options).GetProperty(id, BindingFlags.Public | BindingFlags.Instance) is PropertyInfo p && p.PropertyType == typeof(bool)
                ? p : throw new Exception("no on/off option " + id);

        public override IEnumerable<string> OptionIds()
        {
            KeepOffRealDiscord();
            return FeatureRegistry.All.Select(f => f.Id).Where(id => typeof(Options).GetProperty(id)?.PropertyType == typeof(bool)).ToList();
        }

        public override bool GetOption(string id) => (bool)Property(id).GetValue(Options.Instance);

        public override void SetOption(string id, bool on)
        {
            KeepOffRealDiscord();
            Property(id).SetValue(Options.Instance, on);
            FeatureRegistry.ApplyOptions();
        }

        public override bool NeedsRestartToTurnOn(string id) => Property(id).IsDefined(typeof(RestartRequiredAttribute), true);

        // Options whose effect is built into a building definition at start-up: turned off in game, nothing changes until
        // a restart, so a control run cannot test them. IncubatorSignal's output keeps sending while the option is off.
        private static readonly HashSet<string> OffOnlyAtRestart = new HashSet<string> { "PipedSuperComputer", "PipedSodaFountain", "IncubatorSignal", "BuildingReworks" };

        public override bool NeedsRestart(string id) => OffOnlyAtRestart.Contains(id);

        // The starmap, which the runner's own comparison does not cover: the rocket and space specs build a rocket,
        // discover an asteroid or reveal a hex for their scenario, and a leftover has the launch's save loaded again.
        public override IDictionary<string, string> State()
        {
            var s = new Dictionary<string, string>();
            if (Game.Instance == null || !DlcManager.FeatureClusterSpaceEnabled() || ClusterGrid.Instance == null) return s;
            s["rockets"] = Components.Clustercrafts.Items.Count(c => c != null).ToString();
            s["discovered worlds"] = ClusterManager.Instance.WorldContainers.Count(w => w != null && w.IsDiscovered).ToString();
            s["revealed hexes"] = ClusterGrid.Instance.cellContents.Keys.Count(ClusterGrid.Instance.IsCellVisible).ToString();
            return s;
        }

        // Written as the options screen writes them; applied by the next start, so nothing is applied now. DiscordStatus is
        // never written on: at start-up it would connect to the player's own Discord before any test code could redirect it
        // (it needs no restart, so the scenarios that use it turn it on in game, after KeepOffRealDiscord).
        public override void SetOptionsAtLoad(IDictionary<string, bool> values)
        {
            foreach (KeyValuePair<string, bool> kv in values)
                Property(kv.Key).SetValue(Options.Instance, kv.Value && kv.Key != nameof(Options.DiscordStatus));
            POptions.WriteSettings(Options.Instance);
        }
    }

    public static class GravitasSteps
    {
        // A Neural Vacillator built with BuildableVacillator starts empty: a Vacillator Recharge delivered to its storage
        // charges it, as a Duplicant's delivery does.
        [Given("the Neural Vacillator is charged")]
        public static IEnumerator VacillatorCharged()
        {
            ScenarioContext.SetupOnly("charging the vacillator");
            GeneShuffler vac = ScenarioContext.Get("the Neural Vacillator").GetComponent<GeneShuffler>();
            if (vac.IsConsumed)
            {
                vac.storage.Store(TestLab.Spawn("GeneShufflerRecharge", Grid.PosToCell(vac)), true);
            }
            yield return Wait.GameTime(30f, () => !vac.IsConsumed && vac.geneShufflerSMI.IsInsideState(vac.geneShufflerSMI.sm.idle), "the vacillator charged and ready");
        }

        // AutoEject: the Neural Vacillator. Assigning is what the building's assignment side screen does.
        [When("the Duplicant is assigned to the Neural Vacillator")]
        public static IEnumerator AssignToVacillator()
        {
            GeneShuffler vac = ScenarioContext.Get("the Neural Vacillator").GetComponent<GeneShuffler>();
            MinionIdentity dupe = ScenarioContext.Get("the Duplicant").GetComponent<MinionIdentity>();
            Klei.AI.Traits traits = dupe.GetComponent<Klei.AI.Traits>();
            Expect.That(TUNING.DUPLICANTSTATS.GENESHUFFLERTRAITS.Any(t => !traits.HasTrait(t.id)),
                dupe.GetProperName() + " already has every trait the vacillator gives");
            vac.assignable.Assign(dupe.assignableProxy.Get());
            yield return Kit.Frames(5);
        }

        [Then("the Neural Vacillator is used up within {int} minute(s)")]
        public static IEnumerator VacillatorUsedUp(int minutes)
        {
            GeneShuffler vac = ScenarioContext.Get("the Neural Vacillator").GetComponent<GeneShuffler>();
            yield return Wait.GameTime(minutes * 60f, () => vac.IsConsumed, () => "the vacillator used up (it is in state " + vac.geneShufflerSMI.GetCurrentState().name + ")");
        }
    }
}
