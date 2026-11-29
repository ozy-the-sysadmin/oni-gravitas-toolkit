// Gravitas Toolkit's additions to the toolbox's Kit and TestLab (listed under testKit in oniprobe.json, so it is
// compiled into every test). The global usings give every test the kit's namespaces, as the mod itself has them.
global using OniKit;
global using OniKit.Ui;
using System;
using System.Linq;
using System.Reflection;
using System.Text;

namespace OniTests
{
    public static partial class Kit
    {
        /// <summary>The GravitasToolkit feature object with this id (e.g. "InstantSwitchToggle"), or null.</summary>
        public static GravitasToolkit.Core.Feature Feature(string id) =>
            GravitasToolkit.Core.FeatureRegistry.All.FirstOrDefault(f => f.Id == id);

        /// <summary>GravitasToolkit's config.json as PLib resolves it for the running profile.</summary>
        public static string GravitasToolkitConfig => PeterHan.PLib.Options.POptions.GetConfigFilePath(typeof(GravitasToolkit.Core.Options));
    }

    public static partial class TestLab
    {
        /// <summary>Sets a GravitasToolkit option ("Prop=value") through Options.Instance and ApplyOptions; nothing is written to disk.</summary>
        public static void SetOpt(string kv, StringBuilder o)
        {
            int eq = kv.IndexOf('=');
            string name = kv.Substring(0, eq), value = kv.Substring(eq + 1);
            var opts = GravitasToolkit.Core.Options.Instance;
            PropertyInfo pi = opts.GetType().GetProperty(name);
            pi.SetValue(opts, pi.PropertyType.IsEnum ? Enum.Parse(pi.PropertyType, value) : Convert.ChangeType(value, pi.PropertyType, Inv));
            GravitasToolkit.Core.FeatureRegistry.ApplyOptions();
            if (o != null) o.Append("  ").Append(name).Append(" = ").Append(pi.GetValue(opts)).Append('\n');
        }
    }
}
