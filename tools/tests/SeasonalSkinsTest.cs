// HolidayDecorations, skins and artworks: the Christmas bed and light skins and the two snowman artworks are registered with the game (facades on
// their buildings, artwork stages of the Ice Sculpture with their decor and quality), their kanims carry the vanilla
// anims' names, and they are filed with their vanilla siblings in the Supply Closet. Available only with the option on
// and in season: off, off season (the season's cached answer forced), or off season with All skins on, they are
// locked; the "all year" option makes them available. A lab shows the four in game.
// The arg is a folder for screenshots, then "|lab" (the default) or "|sleep" (a Duplicant asleep in the lab's
// gingerbread bed: run it after "lab"). The colony is never saved.
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Database;
using UnityEngine;
using static OniTests.TestLab;

namespace OniTests
{
    public static class SeasonalSkinsTest
    {
        private const string Bed = "GravitasToolkit_XmasBed", Light = "GravitasToolkit_XmasLight";
        private const string Snowman = "GravitasToolkit_XmasSnowman", SnowPile = "GravitasToolkit_XmasSnowPile";

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("SeasonalSkins", output);
            string[] parts = arg.Split('|');
            arg = parts[0];
            Directory.CreateDirectory(arg);
            if (parts.Length > 1 && parts[1] == "sleep")
            {
                yield return Sleep(arg, r);
                r.Summary();
                yield break;
            }
            GravitasToolkit.Core.Feature feature = Kit.Feature("HolidayDecorations");
            if (!r.Require(feature != null && !feature.Broken, "feature installed")) { r.Summary(); yield break; }
            r.Check(feature.Active, "feature active");

            // registration
            BuildingFacadeResource bed = Db.GetBuildingFacades().TryGet(Bed), light = Db.GetBuildingFacades().TryGet(Light);
            ArtableStage snowman = Db.GetArtableStages().TryGet(Snowman), pile = Db.GetArtableStages().TryGet(SnowPile);
            if (!r.Require(bed != null && light != null && snowman != null && pile != null, "four permits registered")) { r.Summary(); yield break; }
            r.Check(Assets.GetBuildingDef(LuxuryBedConfig.ID).AvailableFacades.Contains(Bed), "bed skin offered on the Comfy Bed");
            r.Check(Assets.GetBuildingDef(CeilingLightConfig.ID).AvailableFacades.Contains(Light), "light skin offered on the Ceiling Light");
            r.Equal("Gingerbread House", bed.Name, "bed skin name");
            List<ArtableStage> stages = Db.GetArtableStages().GetPrefabStages(new Tag("IceSculpture"));
            r.Check(stages.Contains(snowman) && stages.Contains(pile), "snowmen are Ice Sculpture stages");
            r.Equal(10, snowman.decor, "snowman decor (okay)");
            r.Equal(5, pile.decor, "snow pile decor (ugly)");
            r.Check(snowman.statusItem == Db.Get().ArtableStatuses.LookingOkay, "snowman is okay quality");
            r.Check(pile.statusItem == Db.Get().ArtableStatuses.LookingUgly, "snow pile is ugly quality");
            CheckAnims(r, "elegantbed_kanim", bed.AnimFile);
            CheckAnims(r, "ceilinglight_kanim", light.AnimFile);
            foreach (ArtableStage s in new[] { snowman, pile })
            {
                KAnimFileData d = Assets.GetAnim(s.animFile)?.GetData();
                r.Check(d != null && d.GetAnim(s.anim) != null && d.GetAnim("ui") != null, s.id + " anim has " + s.anim + " and ui");
            }

            // Supply Closet: filed with the vanilla siblings
            InventoryOrganization.Initialize();
            r.Equal(InventoryOrganization.GetPermitSubcategory(Db.Get().Permits.Get("LuxuryBed_purple_brainfat")),
                InventoryOrganization.GetPermitSubcategory(bed), "closet: bed with the bed skins");
            r.Equal(InventoryOrganization.GetPermitSubcategory(Db.Get().Permits.Get("IceSculpture_Average")),
                InventoryOrganization.GetPermitSubcategory(snowman), "closet: snowman with the sculptures");

            // availability
            PermitResource[] ours = { bed, light, snowman, pile };
            bool allYear = GravitasToolkit.Core.Options.Instance.SeasonalChristmasAllYear, allSkins = GravitasToolkit.Core.Options.Instance.AllSkins;
            SetOpt("SeasonalChristmasAllYear=False", output);
            SetOpt("AllSkins=False", output);
            r.Check(ours.All(p => p.IsUnlocked()), "on, in season: available");
            SetOpt("HolidayDecorations=False", output);
            r.Check(ours.All(p => !p.IsUnlocked()), "off: locked");
            PermitResource vanilla = Db.GetBuildingFacades().resources.First(f => f.Rarity == PermitRarity.Universal && !ours.Contains(f));
            r.Check(vanilla.IsUnlocked(), "off: vanilla universal skins untouched", vanilla.Id);
            SetOpt("HolidayDecorations=True", output);
            ForceSeason(false);
            r.Check(ours.All(p => !p.IsUnlocked()), "off season: locked");
            SetOpt("AllSkins=True", output);
            r.Check(ours.All(p => !p.IsUnlocked()), "off season with All skins: locked");
            SetOpt("SeasonalChristmasAllYear=True", output);
            r.Check(ours.All(p => p.IsUnlocked()), "off season, all year: available");
            SetOpt("SeasonalChristmasAllYear=" + allYear, output);
            SetOpt("AllSkins=" + allSkins, output);
            ForceSeason(null);

            // a lab: the skinned bed, a skinned light and both snowmen
            Kit.Pause();
            int x0 = 30, y0 = 330, w = 26, h = 8;
            yield return Carve(x0, y0, w, h, new[] { new[] { 1, 1, w - 2, h - 2 } }, new int[1]);
            GameObject bedGo = Build(LuxuryBedConfig.ID, Grid.XYToCell(x0 + 5, y0 + 1), output, "bed");
            GameObject plainBed = Build(LuxuryBedConfig.ID, Grid.XYToCell(x0 + 10, y0 + 1), output, "plain bed");
            GameObject lightGo = Build(CeilingLightConfig.ID, Grid.XYToCell(x0 + 14, y0 + h - 2), output, "light");
            GameObject lightOff = Build(CeilingLightConfig.ID, Grid.XYToCell(x0 + 16, y0 + h - 2), output, "unlit light");
            GameObject man = Build("IceSculpture", Grid.XYToCell(x0 + 19, y0 + 1), output, "snowman");
            GameObject pileGo = Build("IceSculpture", Grid.XYToCell(x0 + 22, y0 + 1), output, "snow pile");
            if (!r.Require(bedGo && plainBed && lightGo && lightOff && man && pileGo, "lab built")) { r.Summary(); yield break; }
            yield return Kit.Frames(5);
            bedGo.GetComponent<BuildingFacade>().ApplyBuildingFacade(bed);
            lightGo.GetComponent<BuildingFacade>().ApplyBuildingFacade(light);
            lightOff.GetComponent<BuildingFacade>().ApplyBuildingFacade(light);
            man.GetComponent<Artable>().SetStage(Snowman, true);
            pileGo.GetComponent<Artable>().SetStage(SnowPile, true);
            lightGo.GetComponent<Operational>().SetFlag(EnergyConsumer.PoweredFlag, true);
            yield return Kit.Frames(20);
            r.Equal(bed.AnimFile, bedGo.GetComponent<KBatchedAnimController>().AnimFiles[0].name, "bed shows its skin");
            r.Equal("on", lightGo.GetComponent<KBatchedAnimController>().CurrentAnim?.name, "powered light: on anim");
            r.Equal("snowman", man.GetComponent<KBatchedAnimController>().CurrentAnim?.name, "snowman anim");
            Klei.AI.AttributeInstance decor = Db.Get().BuildingAttributes.Decor.Lookup(man);
            var mods = new List<string>();
            for (int i = 0; i < decor.Modifiers.Count; i++) mods.Add(decor.Modifiers[i].GetDescription() + " " + decor.Modifiers[i].Value);
            r.Check(mods.Contains(STRINGS.BUILDINGS.PREFABS.SANDBOXBUILDING.ART_QUALITY + " 10"), "snowman's art decor +10", string.Join("; ", mods));
            r.Equal("Snowman", STRINGS.UI.StripLinkFormatting(man.GetComponent<KSelectable>().GetName()), "snowman name");
            CameraController.Instance.SnapTo(new Vector3(x0 + w / 2f, y0 + 3.5f, CameraController.Instance.transform.position.z), 6.5f);
            yield return Kit.Frames(10);
            yield return Shot(arg, "skins_lab.png", r);
            CameraController.Instance.SnapTo(new Vector3(x0 + 9f, y0 + 2.5f, CameraController.Instance.transform.position.z), 3.5f);
            yield return Kit.Frames(10);
            yield return Shot(arg, "skins_beds.png", r);
            r.Summary();
        }

        private static IEnumerator Sleep(string arg, Report r)
        {
            GameObject bed = Components.BuildingCompletes.Items.Select(b => b.gameObject)
                .FirstOrDefault(g => g.GetComponent<BuildingFacade>()?.CurrentFacade == Bed);
            if (!r.Require(bed != null, "the lab's gingerbread bed is there")) yield break;
            MinionIdentity dupe = Components.LiveMinionIdentities.Items[0];
            foreach (Assignable a in Components.AssignableItems.Items)
                if (a is Ownable && a.assignee == dupe.assignableProxy.Get()) a.Unassign();
            bed.GetComponent<Assignable>().Assign(dupe);
            Db.Get().Amounts.Stamina.Lookup(dupe).SetValue(5f);
            Schedule schedule = ScheduleManager.Instance.GetSchedules()[0];
            for (int b = 0; b < schedule.GetBlocks().Count; b++) schedule.SetBlockGroup(b, Db.Get().ScheduleGroups.Sleep);
            Vector2I xy = Grid.CellToXY(Grid.PosToCell(bed));
            dupe.transform.SetPosition(Grid.CellToPosCBC(Grid.XYToCell(xy.x + 3, xy.y), Grid.SceneLayer.Move));
            CameraController.Instance.SnapTo(new Vector3(xy.x + 0.5f, xy.y + 1.5f, CameraController.Instance.transform.position.z), 3f);
            bool asleep = false;
            bool[] done = new bool[1];
            yield return RunUntil(() => asleep, 200f, done, () =>
                asleep = dupe.GetComponent<KSelectable>().HasStatusItem(Db.Get().DuplicantStatusItems.Sleeping), 2);
            r.Check(asleep, "a Duplicant sleeps in the gingerbread bed");
            Kit.Pause();
            yield return Kit.Frames(10);
            yield return Shot(arg, "skins_sleeping.png", r);
        }

        private static void CheckAnims(Report r, string vanilla, string ours)
        {
            KAnimFileData v = Assets.GetAnim(vanilla).GetData(), o = Assets.GetAnim(ours)?.GetData();
            if (!r.Require(o != null, ours + " loaded")) return;
            var missing = new List<string>();
            for (int i = 0; i < v.animCount; i++)
                if (o.GetAnim(v.GetAnim(i).name) == null) missing.Add(v.GetAnim(i).name);
            r.Check(missing.Count == 0, ours + " has every anim of " + vanilla, string.Join(", ", missing));
        }

        /// <summary>Forces the season's cached answer for a minute (null: forget it).</summary>
        private static void ForceSeason(bool? on)
        {
            System.Type seasons = typeof(GravitasToolkit.Features.Seasonal.HolidayDecorations).Assembly.GetType("GravitasToolkit.Features.Seasonal.Seasons");
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
            seasons.GetField("checkedAt", flags).SetValue(null, on.HasValue ? System.DateTime.Now : System.DateTime.MinValue);
            seasons.GetField("christmasDate", flags).SetValue(null, on ?? false);
        }

        private static IEnumerator Shot(string dir, string file, Report r)
        {
            OniProbe.Req req = new OniProbe.Req();
            req.Q["path"] = Path.Combine(dir, file); req.Q["maxw"] = "2560";
            yield return OniProbe.Shots.Take(req);
            r.Check((req.response ?? "").StartsWith("ok"), "shot " + file, req.response);
        }
    }
}
