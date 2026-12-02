// SteelLadder: registered, in the Base menu after the Plastic Ladder, researched with it, built from Steel; a column of
// three built ladders makes ladder cells with ×1.5 speed and +5 decor, and its animation has the states a building needs.
// The option turned off live hides it from the build menu and leaves built ladders working.
// Step "shot" leaves the column on screen for a screenshot; "save" also saves the colony as SteelLadder.sav (for loading
// it with the option off or without the mod: the game skips the unknown prefab).
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GravitasToolkit.Features;
using UnityEngine;

namespace OniTests
{
    public static class SteelLadderTest
    {
        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("SteelLadder", output);
            const string id = SteelLadderConfig.ID;
            BuildingDef def = Assets.GetBuildingDef(id);
            if (!r.Require(def != null, "def registered")) { r.Summary(); yield break; }
            r.Check(Kit.Feature("SteelLadder").Active, "feature active");
            r.Check(def.ShowInBuildMenu, "shown in build menu");
            r.Equal("Steel", string.Join(",", def.MaterialCategory), "material");
            r.Equal(50f, def.Mass[0], "mass");
            r.Equal(5, (int)def.BaseDecor, "decor");
            r.Equal(1, (int)def.BaseDecorRadius, "decor radius");
            r.Equal(ObjectLayer.LadderTile, def.TileLayer, "tile layer");
            r.Check(def.ReplacementTags != null && def.ReplacementTags.Contains(GameTags.Ladders), "replaces ladders");
            r.Equal("Steel Ladder", STRINGS.UI.StripLinkFormatting(def.Name), "name");

            Tech fast = Db.Get().Techs.resources.FirstOrDefault(t => t.unlockedItemIDs.Contains(LadderFastConfig.ID));
            r.Check(fast != null && fast.unlockedItemIDs.Contains(id), "researched with the Plastic Ladder", fast?.Id);

            bool inMenu = false;
            foreach (PlanScreen.PlanInfo plan in TUNING.BUILDINGS.PLANORDER)
            {
                List<string> ids = plan.buildingAndSubcategoryData.Select(p => p.Key).ToList();
                int at = ids.IndexOf(id);
                if (at >= 0)
                {
                    inMenu = true;
                    r.Check(plan.category == new HashedString("Base"), "plan category Base");
                    r.Equal(ids.IndexOf(LadderFastConfig.ID) + 1, at, "right after the Plastic Ladder");
                }
            }
            r.Check(inMenu, "in the plan order");

            KAnimFile anim = def.AnimFiles[0];
            HashSet<string> names = new HashSet<string>();
            KAnimFileData data = anim.GetData();
            for (int i = 0; i < data.animCount; i++) names.Add(data.GetAnim(i).name);
            r.Info("anims: " + string.Join(",", names));
            foreach (string need in new[] { "off", "ui", "place" })
                r.Check(names.Contains(need), "anim has " + need);

            // A three-high column.
            int near = Kit.CameraCell();
            int baseCell = Grid.InvalidCell;
            Vector2I c0 = Grid.CellToXY(near);
            for (int rad = 0; rad < 30 && baseCell == Grid.InvalidCell; rad++)
                for (int dy = -rad; dy <= rad && baseCell == Grid.InvalidCell; dy++)
                    for (int dx = -rad; dx <= rad; dx++)
                    {
                        int c = Grid.XYToCell(c0.x + dx, c0.y + dy);
                        bool ok = true;
                        for (int k = 0; k < 3 && ok; k++)
                        {
                            int ck = Grid.OffsetCell(c, 0, k);
                            ok = Grid.IsValidCell(ck) && Grid.IsVisible(ck) && !Grid.Solid[ck] && !Grid.HasLadder[ck]
                                && def.IsValidPlaceLocation(null, ck, Orientation.Neutral, out _);
                        }
                        if (ok) { baseCell = c; break; }
                    }
            if (!r.Require(baseCell != Grid.InvalidCell, "found room for a column")) { r.Summary(); yield break; }
            List<GameObject> built = new List<GameObject>();
            for (int k = 0; k < 3; k++)
            {
                GameObject go = Kit.SpawnBuilding(id, Grid.OffsetCell(baseCell, 0, k), out string fail);
                r.Check(go != null, "built " + k, fail);
                if (go != null) built.Add(go);
            }
            yield return Kit.Frames(10);
            for (int k = 0; k < 3; k++)
                r.Check(Grid.HasLadder[Grid.OffsetCell(baseCell, 0, k)], "ladder cell " + k);
            Ladder ladder = built.Count > 0 ? built[0].GetComponent<Ladder>() : null;
            r.Check(ladder != null && ladder.upwardsMovementSpeedMultiplier == 1.5f && ladder.downwardsMovementSpeedMultiplier == 1.5f, "speed ×1.5");
            r.Check(built.Count > 0 && built[0].GetComponent<AnimTileable>() != null, "tileable");
            r.Info("descriptors: " + (built.Count > 0 ? string.Join(" | ", Kit.Descriptors(built[0])) : "-"));

            TestLab.SetOpt("SteelLadder=False", output);
            yield return Kit.Frames(2);
            r.Check(!def.ShowInBuildMenu, "off: hidden from the build menu");
            r.Check(built.All(g => g != null) && Grid.HasLadder[baseCell], "off: built ladders stay");
            TestLab.SetOpt("SteelLadder=True", output);
            yield return Kit.Frames(2);
            r.Check(def.ShowInBuildMenu, "on again: shown");

            CameraController.Instance.SetPosition(Grid.CellToPosCCC(Grid.OffsetCell(baseCell, 0, 1), Grid.SceneLayer.Front));
            if (arg == "save")
            {
                string saved = SaveLoader.Instance.Save(Kit.SaveDir + "SteelLadder.sav", false, false);
                r.Check(System.IO.File.Exists(saved), "saved", saved);
            }
            else if (arg != "shot")
                foreach (GameObject g in built) g.Trigger((int)GameHashes.QueueDestroyObject);
            r.Summary();
        }
    }
}
