// Sets a GravitasToolkit option at run time through the mod's own path (Options.Instance + FeatureRegistry.ApplyOptions).
// arg: "<Property>=<value>" e.g. "FilterableCompost=false", "PipPlantNoticeSound=false"
using System;
using System.Reflection;

namespace ToolkitTests
{
    public static class ToggleHelper
    {
        public static string Run(string arg)
        {
            int eq = arg.IndexOf('=');
            string name = arg.Substring(0, eq), value = arg.Substring(eq + 1);
            var o = GravitasToolkit.Core.Options.Instance;
            PropertyInfo p = o.GetType().GetProperty(name);
            object v = p.PropertyType.IsEnum ? Enum.Parse(p.PropertyType, value) : Convert.ChangeType(value, p.PropertyType, System.Globalization.CultureInfo.InvariantCulture);
            p.SetValue(o, v);
            GravitasToolkit.Core.FeatureRegistry.ApplyOptions();
            return name + " = " + p.GetValue(o) + "\nRESULT PASS 1/1";
        }
    }
}
