// Internal Contamination, in a launch without GravitasToolkit (start -WithoutMod -Save <the save written by
// InternalContaminationTest save:<n>>): a colony saved with a contaminated Duplicant whose radiation episode reached
// Extreme loads as the base game. Uses no GravitasToolkit type. arg: "check".
using System.IO;
using System.Linq;
using System.Text;
using Klei.AI;
using UnityEngine;

namespace OniTests
{
    public static class InternalContaminationNoMod
    {
        public static string Run(string arg)
        {
            StringBuilder output = new StringBuilder();
            Report r = new Report("InternalContaminationNoMod " + arg, output);
            r.Check(Game.Instance != null && Kit.Dupes().Count > 0, "colony loaded");
            string name = File.ReadAllText(Path.Combine(Kit.StateDir, "contamination_dupe.txt"));
            MinionIdentity m = Kit.Dupes().FirstOrDefault(x => x.name == name);
            if (r.Require(m != null, "the Duplicant alive"))
            {
                r.Check(m.GetComponents<Component>().All(c => c.GetType().Namespace == null || !c.GetType().Namespace.StartsWith("GravitasToolkit")), "no component of the mod");
                string ours = string.Join(", ", m.GetComponent<Effects>().GetTimeLimitedEffects().Select(e => e.effect.Id).Where(id => id.StartsWith("GravitasToolkit")).ToArray());
                r.Equal("", ours, "no effect of the mod");
                r.Check(!Kit.StatusItems(m.gameObject).Any(s => s.StartsWith("GravitasToolkit")), "no status line of the mod", string.Join(" | ", Kit.StatusItems(m.gameObject).ToArray()));
                AmountInstance rads = Db.Get().Amounts.RadiationBalance.Lookup(m.gameObject);
                r.Check(rads != null && rads.value > 200f, "the game's own rads kept", rads != null ? rads.value.ToString() : "none");
                r.Check(!m.HasTag(GameTags.Dead), "alive");
            }
            r.Summary();
            return output.ToString();
        }
    }
}
