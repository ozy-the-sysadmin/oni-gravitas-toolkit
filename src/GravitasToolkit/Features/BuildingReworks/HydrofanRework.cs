using GravitasToolkit.Core;

namespace GravitasToolkit.Features.BuildingReworks
{
    internal sealed class HydrofanRework : BuildingRework
    {
        public override string PrefabId => LiquidCooledFanConfig.ID;

        public override bool IsWanted(Options options) => options.BuildingReworksHydrofan;
    }
}
