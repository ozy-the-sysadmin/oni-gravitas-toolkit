using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Minnow starts with both swimming skills, Divemaster on top of the game's Basic Swimming, and breathes in water: breath
    /// refills there and no water is taken. In an airtight suit the water does not touch Minnow, who then breathes like
    /// everyone. The game adds the <see cref="MinnowSwimmer"/> component with the "Minnow" trait each time a colony loads or
    /// Minnow arrives, so both parts hang on that component. The skills are granted like the game's own (no skill point,
    /// saved by the game) and stay when the option is turned off.
    /// </summary>
    [FeatureInfo(FeatureCategory.Duplicants, "sprite:finding_minnow|sprite:hat_role_swimming2", Tags = FeatureTags.ChangesBalance, Dlc = FeatureDlc.AquaticPlanet)]
    internal sealed class MinnowDiver : Feature
    {
        private const string BasicSwimming = "Swimming";

        private const string Divemaster = "Swimming2";

        private static MinnowDiver instance;

        public MinnowDiver()
        {
            instance = this;
        }

        public override string Id => "MinnowDiver";

        public override bool IsWanted(Options options) => options.MinnowDiver;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(MinnowSwimmer), nameof(MinnowSwimmer.OnSpawn)), nameof(MinnowSwimmer_OnSpawn_Postfix), "MinnowSwimmer.OnSpawn");
            Postfix(AccessTools.Method(typeof(OxygenBreather), nameof(OxygenBreather.AddGasProvider)), nameof(OxygenBreather_AddGasProvider_Postfix), "OxygenBreather.AddGasProvider");
        }

        protected override void OnActiveChanged()
        {
            foreach (MinionIdentity dupe in Components.LiveMinionIdentities.Items)
            {
                if (dupe != null && dupe.TryGetComponent(out MinnowSwimmer minnow))
                {
                    Apply(minnow, Active);
                }
            }
        }

        private static void MinnowSwimmer_OnSpawn_Postfix(MinnowSwimmer __instance)
        {
            if (!instance.Active)
            {
                return;
            }
            try
            {
                Apply(__instance, true);
            }
            catch (Exception e)
            {
                Log.WarnOnce("MinnowDiver.OnSpawn", e);
            }
        }

        private static void Apply(MinnowSwimmer minnow, bool on)
        {
            if (on && minnow.TryGetComponent(out MinionResume resume))
            {
                resume.GrantSkill(BasicSwimming);
                resume.GrantSkill(Divemaster);
            }
            if (!minnow.TryGetComponent(out OxygenBreather breather))
            {
                return;
            }
            OxygenBreather.IGasProvider water = breather.gasProviders.Find(provider => provider is WaterBreathing);
            if (on && water == null)
            {
                breather.AddGasProvider(new WaterBreathing());
            }
            else if (!on && water != null)
            {
                breather.RemoveGasProvider(water);
            }
        }

        /// <summary>The game takes the last source that has air: an oxygen mask put on later must not come before the water.</summary>
        private static void OxygenBreather_AddGasProvider_Postfix(OxygenBreather __instance)
        {
            if (!instance.Active)
            {
                return;
            }
            List<OxygenBreather.IGasProvider> sources = __instance.gasProviders;
            for (int i = sources.Count - 2; i >= 0; i--)
            {
                if (sources[i] is WaterBreathing water)
                {
                    sources.RemoveAt(i);
                    sources.Add(water);
                    return;
                }
            }
        }

        /// <summary>Air from the water around: nothing is used up and no carbon dioxide comes out. Out of water, or in
        /// an airtight suit, it steps aside for the game's own sources.</summary>
        private sealed class WaterBreathing : OxygenBreather.IGasProvider
        {
            private Navigator navigator;

            private SuitEquipper suits;

            public void OnSetOxygenBreather(OxygenBreather oxygen_breather)
            {
                navigator = oxygen_breather.GetComponent<Navigator>();
                suits = oxygen_breather.GetComponent<SuitEquipper>();
            }

            public void OnClearOxygenBreather(OxygenBreather oxygen_breather)
            {
            }

            public bool IsBlocked()
            {
                int cell = navigator.cachedCell;
                return !Grid.IsValidCell(cell) || !Grid.IsSubstantialLiquid(cell) || !Grid.Element[cell].HasTag(GameTags.AnyWater) || suits.IsWearingAirtightSuit() != null;
            }

            public bool HasOxygen() => true;

            public bool IsLowOxygen() => false;

            public bool ConsumeGas(OxygenBreather oxygen_breather, float amount) => true;

            public bool ShouldEmitCO2() => false;

            public bool ShouldStoreCO2() => false;
        }
    }
}
