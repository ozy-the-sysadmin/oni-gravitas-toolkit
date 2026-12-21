using GravitasToolkit.Core;

namespace GravitasToolkit.Features.Space
{
    /// <summary>
    /// "Expanded starmap": the one switch over every space feature (the sun, sky events, discoveries, traits, fields,
    /// comets, forecasts, rocket solar panels, wormholes, Probe the Tear, the ark, schematics), off by default and only
    /// with Spaced Out active. Each of those features is wanted only through <see cref="On"/>; their own switches are
    /// settings of this card. It patches nothing itself.
    /// </summary>
    [FeatureInfo(FeatureCategory.WorldGeneration, "sprite:sun|sprite:ic_rocket", Tags = FeatureTags.AddsBuildings | FeatureTags.AddsContent | FeatureTags.ChangesBalance | FeatureTags.SavedWithColony,
        Dlc = FeatureDlc.SpacedOut, Summary = "Adds a sun to the starmap, with eclipses, Gravitas derelicts, anomalies, comets, wormholes and recovered schematics.", Stage = FeatureStage.Alpha)]
    internal sealed class ExpandedStarmap : Feature
    {
        private static ExpandedStarmap instance;

        public ExpandedStarmap()
        {
            instance = this;
        }

        public override string Id => "ExpandedStarmap";

        public override bool IsWanted(Options options) => options.ExpandedStarmap && DlcManager.IsExpansion1Active();

        /// <summary>
        /// Whether the space features may run: this switch is wanted and was installed, which happens only when it was
        /// on at load (it is registered before them), so turning it on takes effect for all of them at the restart.
        /// </summary>
        public static bool On(Options options) => instance != null && instance.Installed && instance.IsWanted(options);

        protected override void InstallPatches()
        {
        }
    }
}
