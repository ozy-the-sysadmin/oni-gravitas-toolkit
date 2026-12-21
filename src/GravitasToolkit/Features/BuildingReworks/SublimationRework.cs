using GravitasToolkit.Core;

namespace GravitasToolkit.Features.BuildingReworks
{
    internal sealed class SublimationRework : BuildingRework
    {
        public override string PrefabId => SublimationStationConfig.ID;

        public override bool IsWanted(Options options) => options.BuildingReworksSublimation;
    }
}
