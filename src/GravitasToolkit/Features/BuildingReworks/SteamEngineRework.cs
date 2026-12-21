using GravitasToolkit.Core;

namespace GravitasToolkit.Features.BuildingReworks
{
    internal sealed class SteamEngineRework : BuildingRework
    {
        public override string PrefabId => SteamEngineClusterConfig.ID;

        public override bool IsWanted(Options options) => options.BuildingReworksSteamEngine;
    }
}
