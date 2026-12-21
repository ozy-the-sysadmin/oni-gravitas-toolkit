using GravitasToolkit.Core;

namespace GravitasToolkit.Features.BuildingReworks
{
    internal sealed class OreScrubberRework : BuildingRework
    {
        public override string PrefabId => OreScrubberConfig.ID;

        public override bool IsWanted(Options options) => options.BuildingReworksOreScrubber;
    }
}
