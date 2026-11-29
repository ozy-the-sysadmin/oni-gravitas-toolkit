// Illness stages, in a launch without GravitasToolkit (-WithoutGravitasToolkit -Save <the save written by GermStagesTest
// save:<n>>): a colony saved with a stage-3 Slimelung, a stage-2 Food Poisoning and Scarred Lungs loads as the base game.
// Uses no GravitasToolkit type. arg: "check".
using System.IO;
using System.Linq;
using System.Text;
using Klei.AI;
using UnityEngine;

namespace ToolkitTests
{
    public static class GermStagesNoMod
    {
        public static string Run(string arg)
        {
            StringBuilder output = new StringBuilder();
            Report r = new Report("GermStagesNoMod " + arg, output);
            r.Check(Game.Instance != null && Kit.Dupes().Count > 0, "colony loaded");
            string[] names = File.ReadAllText(Path.Combine(Kit.StateDir, "germstages_dupes.txt")).Split(',');
            MinionIdentity[] d = names.Select(n => Kit.Dupes().FirstOrDefault(x => x.name == n)).ToArray();
            if (r.Require(d.All(x => x != null), "the three Duplicants alive"))
            {
                foreach (MinionIdentity m in d)
                {
                    r.Check(m.GetComponents<Component>().All(c => c.GetType().Namespace == null || !c.GetType().Namespace.StartsWith("GravitasToolkit")), m.name + ": no component of the mod");
                    Effects fx = m.GetComponent<Effects>();
                    string ours = string.Join(", ", fx.GetTimeLimitedEffects().Select(e => e.effect.Id).Where(id => id.StartsWith("GravitasToolkit")).ToArray());
                    r.Equal("", ours, m.name + ": no effect of the mod (after-effects dropped)");
                }
                r.Check(d[0].GetSicknesses().Has(Db.Get().Sicknesses.Get("SlimeSickness")), "Slimelung kept as the game's illness");
                r.Check(d[1].GetSicknesses().Has(Db.Get().Sicknesses.Get("FoodSickness")), "Food Poisoning kept as the game's illness");
                SicknessInstance si = d[0].GetSicknesses().Get("SlimeSickness");
                r.Check(si.GetStatusItem().resolveStringCallback == null, "the game's status line");
                r.Check(!d[0].HasTag(GameTags.Dead), "alive");
            }
            r.Summary();
            return output.ToString();
        }
    }
}
