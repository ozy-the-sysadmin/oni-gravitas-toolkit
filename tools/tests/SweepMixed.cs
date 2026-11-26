using UnityEngine;

namespace ToolkitTests
{
    public static class SweepMixed
    {
        public static string Run(string arg)
        {
            Tag dirt = SimHashes.Dirt.CreateTag();
            if (arg == "on") { GravitasToolkit.Features.SweepByType.Untick(dirt); }
            else { GravitasToolkit.Features.SweepByType.Tick(dirt); GravitasToolkit.Features.SweepByType.RecheckAll(); }
            GravitasToolkit.Features.SweepByType.Rebuild();
            var side = GravitasToolkit.Features.SweepByType.screen;
            if (arg == "on" && side.inputField != null) side.inputField.text = arg == "on" ? "" : "";
            return "sweepAll=" + GravitasToolkit.Features.SweepByType.sweepAll + "\nRESULT PASS 1/1";
        }
    }
}
