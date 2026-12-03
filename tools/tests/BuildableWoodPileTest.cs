// BuildableWoodPile: the game's Wood Pile (Frosty Planet) shown in the Base menu after the Storage Bin, once, researched
// with Refined Renovations, unchanged otherwise (Wood, 400 kg, holds 20 t); one built stores Wood. The option turned off
// live hides it from the build menu and leaves the built one. Needs a colony with Frosty Planet active.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OniTests
{
    public static class BuildableWoodPileTest
    {
        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("BuildableWoodPile", output);
            const string id = WoodStorageConfig.ID;
            r.Check(Kit.Feature("BuildableWoodPile").Active, "feature active");
            if (!r.Require(Game.IsDlcActiveForCurrentSave(DlcManager.DLC2_ID), "Frosty Planet active in this colony")) { r.Summary(); yield break; }
            BuildingDef def = Assets.GetBuildingDef(id);
            if (!r.Require(def != null, "def registered")) { r.Summary(); yield break; }
            r.Check(def.ShowInBuildMenu, "shown in build menu");
            r.Check(def.IsAvailable(), "available");
            r.Equal(400f, def.Mass[0], "mass");
            r.Info("materials: " + string.Join(",", def.MaterialCategory));

            Tech tech = Db.Get().Techs.resources.FirstOrDefault(t => t.unlockedItemIDs.Contains(id));
            r.Equal("RefinedObjects", tech?.Id, "researched with Refined Renovations");
            r.Check(tech != null && tech.unlockedItems.Any(i => i.Id == id), "tech item resolved");

            int entries = 0;
            foreach (PlanScreen.PlanInfo plan in TUNING.BUILDINGS.PLANORDER)
            {
                List<string> ids = plan.buildingAndSubcategoryData.Select(p => p.Key).ToList();
                int at = ids.IndexOf(id);
                if (at < 0) continue;
                entries += ids.Count(x => x == id);
                r.Check(plan.category == new HashedString("Base"), "plan category Base");
                r.Equal(ids.IndexOf(StorageLockerConfig.ID) + 1, at, "right after the Storage Bin");
                r.Equal("storage", plan.buildingAndSubcategoryData[at].Value, "storage subcategory");
            }
            r.Equal(1, entries, "one plan entry");

            int near = Kit.CameraCell();
            Vector2I c0 = Grid.CellToXY(near);
            int cell = Grid.InvalidCell;
            for (int rad = 0; rad < 40 && cell == Grid.InvalidCell; rad++)
                for (int dy = -rad; dy <= rad && cell == Grid.InvalidCell; dy++)
                    for (int dx = -rad; dx <= rad; dx++)
                    {
                        int c = Grid.XYToCell(c0.x + dx, c0.y + dy);
                        if (Grid.IsValidCell(c) && Grid.IsVisible(c) && def.IsValidPlaceLocation(null, c, Orientation.Neutral, out _)) { cell = c; break; }
                    }
            if (!r.Require(cell != Grid.InvalidCell, "found room")) { r.Summary(); yield break; }
            GameObject pile = Kit.SpawnBuilding(id, cell, out string fail);
            r.Check(pile != null, "built", fail);
            yield return Kit.Frames(5);
            Storage storage = pile != null ? pile.GetComponent<Storage>() : null;
            r.Equal(20000f, storage != null ? storage.capacityKg : -1f, "capacity");
            ManualDeliveryKG delivery = pile != null ? pile.GetComponent<ManualDeliveryKG>() : null;
            r.Equal("WoodLog", delivery != null ? delivery.RequestedItemTag.Name : null, "requests Wood");

            TestLab.SetOpt("BuildableWoodPile=False", output);
            yield return Kit.Frames(2);
            r.Check(!def.ShowInBuildMenu, "off: hidden from the build menu");
            r.Check(pile != null, "off: built pile stays");
            TestLab.SetOpt("BuildableWoodPile=True", output);
            yield return Kit.Frames(2);
            r.Check(def.ShowInBuildMenu, "on again: shown");

            if (arg == "shot")
                CameraController.Instance.SetPosition(Grid.CellToPosCCC(cell, Grid.SceneLayer.Front));
            else if (pile != null)
                pile.Trigger((int)GameHashes.QueueDestroyObject);
            r.Summary();
        }
    }
}
