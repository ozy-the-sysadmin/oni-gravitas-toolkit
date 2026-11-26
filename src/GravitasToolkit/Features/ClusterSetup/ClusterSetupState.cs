namespace GravitasToolkit.Features
{
    /// <summary>The set-piece choices of an armed New colony setup, as the scenario story traits read them (see ClusterSetupModel).</summary>
    internal sealed class ClusterSetupState
    {
        /// <summary>Leave out the Geothermal Heat Pump set-piece that an asteroid brings.</summary>
        public bool RemoveGeothermal;

        /// <summary>Leave out the Demolior impactor that an asteroid or the cluster brings.</summary>
        public bool RemoveDemolior;
    }
}
