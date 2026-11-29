// GermsAbsorbed, in a launch without GravitasToolkit (-WithoutGravitasToolkit -Save GA_Seed.sav): the colony saved with
// absorbed germs and the Sickness diagnostic loads as the base game. Uses no GravitasToolkit type.
// arg: "check" or "check;save:<name>" (also saves to ToolkitTest\<name>.sav).
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class GermsAbsorbedNoMod
    {
        public static string Run(string arg)
        {
            StringBuilder output = new StringBuilder();
            Report r = new Report("GermsAbsorbedNoMod " + arg, output);
            string[] p = arg.Split(';');
            r.Check(Game.Instance != null && Kit.Dupes().Count > 0, "colony loaded");
            string name = File.ReadAllText(Path.Combine(Kit.StateDir, "germsabsorbed_dupe.txt"));
            MinionIdentity m = Kit.Dupes().FirstOrDefault(d => d.name == name);
            if (r.Require(m != null, "Duplicant " + name))
            {
                r.Check(m.GetComponents<Component>().All(c => c.GetType().Namespace == null || !c.GetType().Namespace.StartsWith("GravitasToolkit")), "no component of the mod on the Duplicant");
                GermExposureMonitor.Instance monitor = m.GetSMI<GermExposureMonitor.Instance>();
                monitor.OnAirConsumed(SimHashes.ContaminatedOxygen, 0.02f, 300f, Db.Get().Diseases.GetIndex("SlimeLung"), 200);
                r.Equal(GermExposureMonitor.ExposureState.Contact, monitor.GetExposureState("SlimeLung"), "the game's contraction path (Contact)");
                monitor.SetExposureState("SlimeLung", GermExposureMonitor.ExposureState.None);
            }
            int world = ClusterManager.Instance.activeWorldId;
            ColonyDiagnosticUtility u = ColonyDiagnosticUtility.Instance;
            r.Check(u.GetDiagnostic("GravitasToolkit.Sickness", world) == null, "no Sickness diagnostic");
            u.diagnosticDisplaySettings[world].TryGetValue("GravitasToolkit.Sickness", out ColonyDiagnosticUtility.DisplaySetting shown);
            r.Info("saved display setting kept: " + u.diagnosticDisplaySettings[world].ContainsKey("GravitasToolkit.Sickness") + " (" + shown + ")");
            AllDiagnosticsScreen.Instance.Show(true);
            AllDiagnosticsScreen.Instance.RefreshRows();
            r.Check(!AllDiagnosticsScreen.Instance.diagnosticRows.ContainsKey("GravitasToolkit.Sickness"), "See All has no Sickness row");
            AllDiagnosticsScreen.Instance.Show(false);
            ColonyDiagnosticScreen.Instance.RefreshAll();
            r.Check(true, "sidebar refreshed without error");
            if (p.Length > 1 && p[1].StartsWith("save:"))
            {
                string path = Kit.SaveDir + p[1].Substring(5) + ".sav";
                SaveLoader.Instance.Save(path, false, false);
                r.Check(File.Exists(path), "saved " + path);
            }
            r.Summary();
            return output.ToString();
        }
    }
}
