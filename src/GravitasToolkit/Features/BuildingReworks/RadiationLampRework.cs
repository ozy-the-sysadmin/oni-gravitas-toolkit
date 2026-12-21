using GravitasToolkit.Core;

namespace GravitasToolkit.Features.BuildingReworks
{
    internal sealed class RadiationLampRework : BuildingRework
    {
        public override string PrefabId => RadiationLightConfig.ID;

        public override bool IsWanted(Options options) => options.BuildingReworksRadiationLamp;
    }
}
