using GravitasToolkit.Core;

namespace GravitasToolkit.Features.BuildingReworks
{
    internal sealed class IceFanRework : BuildingRework
    {
        public override string PrefabId => IceCooledFanConfig.ID;

        public override bool IsWanted(Options options) => options.BuildingReworksIceFan;
    }
}
