using GravitasToolkit.Core;

namespace GravitasToolkit.Features.BuildingReworks
{
    internal sealed class IncubatorRework : BuildingRework
    {
        public override string PrefabId => EggIncubatorConfig.ID;

        public override bool IsWanted(Options options) => options.BuildingReworksIncubator;
    }
}
