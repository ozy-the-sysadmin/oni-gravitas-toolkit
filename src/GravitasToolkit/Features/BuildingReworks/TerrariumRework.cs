using GravitasToolkit.Core;

namespace GravitasToolkit.Features.BuildingReworks
{
    internal sealed class TerrariumRework : BuildingRework
    {
        public override string PrefabId => AlgaeHabitatConfig.ID;

        public override bool IsWanted(Options options) => options.BuildingReworksTerrarium;
    }
}
