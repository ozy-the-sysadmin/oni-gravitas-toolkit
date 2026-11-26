// Batch 14 part 2b: base game (Spaced Out off), main menu. Checks the Buildable Vacillator's menu entry and research,
// the Asteroid prefab without AsteroidNameHolder, RenameAsteroids offering nothing, and the GravitasToolkit features' state.
using System.Linq;
using System.Text;
using GravitasToolkit.Features;
using UnityEngine;

namespace ToolkitTests
{
    public static class B14Base
    {
        public static string Run(string arg)
        {
            var o = new StringBuilder();
            Report r = new Report("B14 base game", o);
            r.Check(!DlcManager.IsExpansion1Active() && !DlcManager.FeatureClusterSpaceEnabled(), "Spaced Out not active",
                "active DLC: " + string.Join(",", DlcManager.GetActiveDLCIds().ToArray()));
            string id = BuildableVacillatorConfig.ID;
            bool inMenu = false;
            string where = "-";
            foreach (PlanScreen.PlanInfo info in TUNING.BUILDINGS.PLANORDER)
                if (info.buildingAndSubcategoryData != null && info.buildingAndSubcategoryData.Any(kv => kv.Key == id))
                {
                    where = HashCache.Get().Get(info.category);
                    inMenu = info.category == new HashedString("Equipment");
                }
            r.Check(inMenu, "Buildable Vacillator in the Stations (Equipment) menu", where);
            Tech tech = Db.Get().Techs.resources.FirstOrDefault(t => t.unlockedItemIDs.Contains(id));
            r.Check(tech != null && tech.Id == "MedicineIV", "unlocked by Micro-Targeted Medicine", tech == null ? "none" : tech.Id + " " + tech.Name);
            BuildingDef def = Assets.GetBuildingDef(id);
            r.Check(def != null && def.ShowInBuildMenu, "building def present and shown", def == null ? "no def" : "show=" + def.ShowInBuildMenu);
            GameObject asteroid = Assets.TryGetPrefab(AsteroidConfig.ID);
            o.Append("  Asteroid prefab: ").Append(asteroid == null ? "none" : string.Join(",", asteroid.GetComponents<Component>().Select(c => c.GetType().Name).ToArray())).Append('\n');
            r.Check(asteroid == null || asteroid.GetComponent<AsteroidNameHolder>() == null, "Asteroid prefab has no AsteroidNameHolder");
            r.Check(asteroid == null || !RenameAsteroids.CanRename(asteroid, out _), "RenameAsteroids offers nothing for it");
            foreach (GravitasToolkit.Core.Feature f in GravitasToolkit.Core.FeatureRegistry.All)
                if (f.Broken || (f.Wanted && !f.Active)) o.Append("  feature ").Append(f.Id).Append(" wanted=").Append(f.Wanted).Append(" active=").Append(f.Active).Append(" broken=").Append(f.Broken).Append('\n');
            r.Check(!GravitasToolkit.Core.FeatureRegistry.All.Any(f => f.Broken), "no feature broken");
            r.Summary();
            return o.ToString();
        }
    }
}
