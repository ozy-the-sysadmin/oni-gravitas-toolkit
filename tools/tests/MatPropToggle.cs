using UnityEngine;

namespace ToolkitTests
{
    public static class MatPropToggle
    {
        public static string Run(string arg)
        {
            var o = GravitasToolkit.Core.Options.Instance;
            Tag g = SimHashes.Granite.CreateTag();
            string on = GameUtil.GetMaterialTooltips(g);
            o.MaterialProperties = false; GravitasToolkit.Core.FeatureRegistry.ApplyOptions();
            string off = GameUtil.GetMaterialTooltips(g);
            o.MaterialProperties = true; GravitasToolkit.Core.FeatureRegistry.ApplyOptions();
            string again = GameUtil.GetMaterialTooltips(g);
            bool ok = on.Contains("Thermal Conductivity") && !off.Contains("Thermal Conductivity") && again.Contains("Thermal Conductivity");
            return "on:\n" + on + "\noff:\n" + off + "\n" + (ok ? "RESULT PASS 1/1" : "RESULT FAIL 1/1 failed");
        }
    }
}
