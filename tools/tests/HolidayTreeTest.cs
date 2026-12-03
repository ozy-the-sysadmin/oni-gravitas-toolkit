// HolidayDecorations, the Holiday Tree: is registered with its kanim (off, on looping, place, ui), in Furniture after the
// Floor Lamp and researched with it, offered only in the Christmas season; Festive Spirit copies Socialized. Built in a
// lab and powered, it lights like a Floor Lamp (1000 lux, 4 tiles) and plays its twinkle; three Duplicants on a
// Recreation schedule gather and chat beside it and get Festive Spirit. Unpowered: dark, no light.
// The arg is a folder for screenshots, then "|lab" (checks, lab, light; the default) or "|chat" (the tree the lab step
// built, powered, two Duplicants on a Recreation schedule: run it after "lab", the game time does not fit in one step).
// The colony is never saved.
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using GravitasToolkit.Features.Seasonal;
using Klei.AI;
using UnityEngine;

namespace OniTests
{
    public static class HolidayTreeTest
    {
        public static IEnumerator Run(string arg, StringBuilder output)
        {
            Report r = new Report("HolidayTree", output);
            string[] parts = arg.Split('|');
            arg = parts[0];
            if (parts.Length > 1 && parts[1] == "chat")
            {
                yield return Chat(arg, r);
                r.Summary();
                yield break;
            }
            const string id = HolidayTreeConfig.ID;
            BuildingDef def = Assets.GetBuildingDef(id);
            if (!r.Require(def != null, "def registered")) { r.Summary(); yield break; }
            r.Check(Kit.Feature("HolidayDecorations").Active, "feature active");
            r.Equal("Holiday Tree", STRINGS.UI.StripLinkFormatting(def.Name), "name");
            r.Equal(2, def.WidthInCells, "width");
            r.Equal(3, def.HeightInCells, "height");
            r.Check(def.RequiresPowerInput, "needs power");
            r.Equal(10f, def.EnergyConsumptionWhenActive, "watts");

            // the season: dates, and today's answer (the test runs in December)
            MethodInfo isChristmas = typeof(HolidayTreeConfig).Assembly.GetType("GravitasToolkit.Features.Seasonal.Seasons")
                .GetMethod("IsChristmas", BindingFlags.NonPublic | BindingFlags.Static);
            bool On(int m, int d) => (bool)isChristmas.Invoke(null, new object[] { new System.DateTime(2026, m, d) });
            r.Check(On(12, 1) && On(12, 25) && On(1, 1) && On(1, 6), "in season 1 Dec - 6 Jan");
            r.Check(!On(11, 30) && !On(1, 7) && !On(7, 4), "off season otherwise");
            r.Check(def.ShouldShowInBuildMenu() == On(System.DateTime.Now.Month, System.DateTime.Now.Day), "menu follows today's season");

            Tech tech = Db.Get().Techs.resources.FirstOrDefault(t => t.unlockedItemIDs.Contains(FloorLampConfig.ID));
            r.Check(tech != null && tech.unlockedItemIDs.Contains(id), "researched with the Floor Lamp", tech?.Id);
            bool inMenu = false;
            foreach (PlanScreen.PlanInfo plan in TUNING.BUILDINGS.PLANORDER)
            {
                List<string> ids = plan.buildingAndSubcategoryData.Select(p => p.Key).ToList();
                int at = ids.IndexOf(id);
                if (at < 0) continue;
                inMenu = true;
                r.Check(plan.category == new HashedString("Furniture"), "plan category Furniture");
                r.Equal(ids.IndexOf(FloorLampConfig.ID) + 1, at, "right after the Floor Lamp");
            }
            r.Check(inMenu, "in the plan order");

            KAnimFileData data = def.AnimFiles[0].GetData();
            var anims = new Dictionary<string, int>();
            for (int i = 0; i < data.animCount; i++) anims[data.GetAnim(i).name] = data.GetAnim(i).numFrames;
            r.Info("anims: " + string.Join(", ", anims.Select(kv => kv.Key + " " + kv.Value)));
            foreach (string need in new[] { "off", "on", "place", "ui" }) r.Check(anims.ContainsKey(need), "anim has " + need);
            r.Check(anims.TryGetValue("on", out int onFrames) && onFrames > 100, "twinkle has its frames", onFrames.ToString());

            Effect spirit = Db.Get().effects.TryGet(HolidayDecorations.FestiveSpirit), social = Db.Get().effects.TryGet("Socialized");
            if (r.Require(spirit != null && social != null, "Festive Spirit and Socialized exist"))
            {
                r.Equal(social.duration, spirit.duration, "same duration");
                r.Equal(string.Join(";", social.SelfModifiers.Select(m => m.AttributeId + "=" + m.Value)),
                    string.Join(";", spirit.SelfModifiers.Select(m => m.AttributeId + "=" + m.Value)), "same modifiers");
                r.Info("Socialized: " + string.Join("; ", social.SelfModifiers.Select(m => m.AttributeId + " " + m.Value)) + ", " + social.duration / 600f + " cycles");
            }

            // a lab: the tree in the middle of a 20x8 room
            Directory.CreateDirectory(arg);
            Kit.Pause();
            int x0 = 30, y0 = 330, w = 20, h = 8;
            yield return TestLab.Carve(x0, y0, w, h, new[] { new[] { 1, 1, w - 2, h - 2 } }, new int[1]);
            int cell = Grid.XYToCell(x0 + w / 2 - 1, y0 + 1);
            GameObject tree = TestLab.Build(id, cell, output, "lab floor");
            if (!r.Require(tree != null, "built")) { r.Summary(); yield break; }
            yield return Kit.Frames(5);
            CameraController.Instance.SnapTo(new Vector3(x0 + w / 2f, y0 + 3.5f, CameraController.Instance.transform.position.z), 5.5f);
            Operational op = tree.GetComponent<Operational>();
            Light2D light = tree.GetComponent<Light2D>();
            KBatchedAnimController kbac = tree.GetComponent<KBatchedAnimController>();
            yield return Kit.Frames(10);
            r.Check(!op.IsOperational, "unpowered: not operational");
            r.Check(light == null || !light.enabled, "unpowered: no light");
            r.Equal("off", kbac.CurrentAnim?.name, "unpowered: off anim");
            yield return Shot(arg, "tree_off.png", r);

            op.SetFlag(EnergyConsumer.PoweredFlag, true);
            yield return Kit.Frames(30);
            r.Check(op.IsOperational, "powered: operational");
            r.Check(light != null && light.enabled, "powered: light on");
            r.Equal("on", kbac.CurrentAnim?.name, "powered: on anim");
            r.Equal(KAnim.PlayMode.Loop, kbac.mode, "twinkle loops");
            var lux = new List<int>();
            for (int dx = -6; dx <= 7; dx++) lux.Add(Grid.LightIntensity[Grid.XYToCell(x0 + w / 2 - 1 + dx, y0 + 2)]);
            r.Info("lux one cell above the floor, dx -6..7 from the tree's left cell: " + string.Join(",", lux));
            r.Check(lux.Max() == 1000, "1000 lux at the tree", lux.Max().ToString());
            int left = lux.FindIndex(v => v > 0), right = lux.FindLastIndex(v => v > 0);
            r.Info($"lit from dx {left - 6} to dx {right - 6}");
            yield return Shot(arg, "tree_on.png", r);
            OverlayScreen.Instance.ToggleOverlay(OverlayModes.Light.ID);
            yield return Kit.Frames(20);
            yield return Shot(arg, "tree_overlay.png", r);
            OverlayScreen.Instance.ToggleOverlay(OverlayModes.None.ID);

            op.SetFlag(EnergyConsumer.PoweredFlag, false);
            yield return Kit.Frames(10);
            r.Check(!light.enabled, "power cut: light off");
            r.Equal("off", kbac.CurrentAnim?.name, "power cut: off anim");
            r.Summary();
        }

        private static IEnumerator Chat(string arg, Report r)
        {
            GameObject tree = Object.FindObjectsOfType<KPrefabID>().FirstOrDefault(k => k.PrefabTag == new Tag(HolidayTreeConfig.ID))?.gameObject;
            if (!r.Require(tree != null, "the lab's tree is there")) yield break;
            int treeCell = Grid.PosToCell(tree);
            Vector2I xy = Grid.CellToXY(treeCell);
            int x0 = xy.x - 9, y0 = xy.y - 1;
            CameraController.Instance.SnapTo(new Vector3(xy.x + 1, xy.y + 2.5f, CameraController.Instance.transform.position.z), 5.5f);
            yield return Kit.Frames(5);
            // real power: a dev generator four cells left of the tree, wired along the floor row to its input cell
            int genCell = Grid.XYToCell(xy.x - 4, xy.y);
            if (Grid.Objects[genCell, (int)ObjectLayer.Building] == null) TestLab.Build(DevGeneratorConfig.ID, genCell, null, "generator");
            var wire = new List<int>();
            for (int x = xy.x - 4; x <= xy.x; x++) wire.Add(Grid.XYToCell(x, xy.y));
            yield return Kit.DragUtility("Wire", wire);
            // the lab's air only: no liquid where Duplicants stand
            for (int x = x0 + 1; x < x0 + 19; x++)
                for (int y = y0 + 1; y < y0 + 7; y++)
                {
                    int c = Grid.XYToCell(x, y);
                    if (Grid.IsLiquid(c)) SimMessages.ReplaceAndDisplaceElement(c, SimHashes.Oxygen, CellEventLogger.Instance.DebugTool, 1.2f, 293f);
                }
            yield return TestLab.RunFor(3f);
            r.Check(tree.GetComponent<Operational>().IsOperational, "wired to a generator: powered");
            // three rested Duplicants with only Recreation in their schedule, in the lab
            List<MinionIdentity> dupes = Components.LiveMinionIdentities.Items.Take(3).ToList();
            foreach (MinionIdentity d in dupes)
            {
                Db.Get().Amounts.Stamina.Lookup(d).SetValue(100f);
                d.GetComponent<Effects>().Remove(HolidayDecorations.FestiveSpirit);
            }
            Schedule schedule = ScheduleManager.Instance.GetSchedules()[0];
            for (int b = 0; b < schedule.GetBlocks().Count; b++) schedule.SetBlockGroup(b, Db.Get().ScheduleGroups.Recreation);
            for (int i = 0; i < dupes.Count; i++)
                dupes[i].transform.SetPosition(Grid.CellToPosCBC(Grid.XYToCell(x0 + 3 + 6 * i, y0 + 1), Grid.SceneLayer.Move));
            bool chatted = false, gotSpirit = false;
            bool[] done = new bool[1];
            float t0 = GameClock.Instance.GetTime();
            yield return TestLab.RunUntil(() => gotSpirit, 240f, done, () =>
            {
                foreach (MinionIdentity d in dupes)
                {
                    chatted |= d.GetComponent<KSelectable>().HasStatusItem(Db.Get().DuplicantStatusItems.Socializing);
                    gotSpirit |= d.GetComponent<Effects>().HasEffect(HolidayDecorations.FestiveSpirit);
                }
            }, 2);
            r.Info($"ran {GameClock.Instance.GetTime() - t0:0} game s");
            yield return Shot(arg, "tree_after_chat.png", r);
            r.Check(chatted, "Duplicants gathered and chatted at the tree");
            r.Check(gotSpirit, "a conversation gave Festive Spirit");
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
