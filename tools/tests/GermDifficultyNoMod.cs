// GermDifficulty, in a launch without GravitasToolkit (-WithoutGravitasToolkit -Save GD_Virulent.sav): the colony made at
// Virulent loads as the base game; the saved Germs entry stays in the game's settings, inert, and is saved again.
// Uses no GravitasToolkit type. arg: the level the save was made with; "save:<name>" also saves to ToolkitTest\<name>.sav.
using System.IO;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class GermDifficultyNoMod
    {
        public static string Run(string arg)
        {
            StringBuilder output = new StringBuilder();
            Report r = new Report("GermDifficultyNoMod " + arg, output);
            string[] p = arg.Split(';');
            r.Check(Game.Instance != null && Kit.Dupes().Count > 0, "colony loaded");
            r.Check(!CustomGameSettings.Instance.QualitySettings.ContainsKey("GravitasToolkitGerms"), "no Germs setting without the mod");
            CustomGameSettings.Instance.CurrentQualityLevelsBySetting.TryGetValue("GravitasToolkitGerms", out string entry);
            r.Equal(p[0], entry ?? "(none)", "saved entry kept, inert");
            Klei.AI.Disease slime = Db.Get().Diseases.Get("SlimeLung");
            r.Equal(1200f, slime.elemGrowthInfo[ElementLoader.GetElementIndex(SimHashes.Oxygen)].populationHalfLife, "Slimelung in Oxygen: the game's half-life");
            r.Equal(1020f, Db.Get().Sicknesses.Get("FoodSickness").SicknessDuration, "Food Poisoning: the game's length");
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
