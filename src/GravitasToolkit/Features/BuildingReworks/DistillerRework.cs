using GravitasToolkit.Core;

namespace GravitasToolkit.Features.BuildingReworks
{
    internal sealed class DistillerRework : BuildingRework
    {
        public override string PrefabId => AlgaeDistilleryConfig.ID;

        public override bool IsWanted(Options options) => options.BuildingReworksDistiller;
    }
}
