// WrangleAndCarry. args:
//  "setup:<nearCell>"            builds a Critter Drop-Off accepting Hatch near the cell (prints its cell)
//  "wrangle:<dropCell>:<prefab>:<seconds>"  spawns a wild critter of that prefab 3 cells from the drop-off, marks it
//                                 for wrangling, runs at speed 3, reports who wrangled, who carried, where it ended
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class WrangleTest
    {
        static readonly List<string> probeLog = new List<string>();
        static GameObject lastWrangled; static string lastWrangler;

        public static void ProbeSetWrangled(Baggable __instance)
        {
            try
            {
                var rancher = GravitasToolkit.Features.WrangleAndCarry.FindFixedCaptureRancher(__instance.gameObject);
                var cw = GravitasToolkit.Features.WrangleAndCarry.currentWrangler;
                bool any = rancher != null && GravitasToolkit.Features.WrangleAndCarry.AnyOpenRequestFor(__instance.GetComponent<KPrefabID>(), rancher);
                if (!GravitasToolkit.Features.WrangleAndCarry.baggableSpawning && lastWrangled == null) { lastWrangled = __instance.gameObject; lastWrangler = cw != null ? cw.GetProperName() : (rancher != null ? rancher.GetProperName() : null); }
                probeLog.Add("frame " + Time.frameCount + " SetWrangled " + __instance.name + " currentWrangler=" + (cw != null ? cw.GetProperName() : "null") +
                    " fixedRancher=" + (rancher != null ? rancher.GetProperName() : "null") + " anyRequest=" + any +
                    " pending=" + GravitasToolkit.Features.WrangleAndCarry.pending.Count + " spawning=" + GravitasToolkit.Features.WrangleAndCarry.baggableSpawning);
            }
            catch (System.Exception e) { probeLog.Add("probe threw " + e.Message); }
        }

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("Wrangle " + arg, output);
            string[] a = arg.Split(':');
            if (a[0] == "setup")
            {
                int c = Kit.FindPlaceableCell("CritterDropOff", int.Parse(a[1]), 25);
                var go = Kit.SpawnBuilding("CritterDropOff", c, out string fail);
                if (r.Require(go != null, "drop-off built at " + c, fail))
                {
                    yield return Kit.Frames(5);
                    go.GetComponent<TreeFilterable>().UpdateFilters(new HashSet<Tag> { new Tag("Hatch") });
                    go.GetComponent<Prioritizable>().SetMasterPriority(new PrioritySetting(PriorityScreen.PriorityClass.basic, 9));
                    r.Info("filters: " + string.Join(",", go.GetComponent<TreeFilterable>().AcceptedTags.Select(t => t.Name).ToArray()));
                }
                r.Summary();
                yield break;
            }
            if (a[0] == "pickup")
            {
                // pickup:<pickupCell>:<dropCell>:<seconds>: lower the Pick-Up's limit so it wrangles a critter, the
                // drop-off also accepts that kind; who carries the critter the Pick-Up's rancher bagged?
                GameObject pu = Grid.Objects[int.Parse(a[1]), (int)ObjectLayer.Building];
                GameObject dof = Grid.Objects[int.Parse(a[2]), (int)ObjectLayer.Building];
                var ucc = pu.GetComponent<IUserControlledCapacity>();
                var tracker = pu.GetComponent<BaggableCritterCapacityTracker>();
                var kinds = pu.GetComponent<TreeFilterable>().AcceptedTags.ToList();
                r.Info("pick-up accepts " + string.Join(",", kinds.Select(t => t.Name).ToArray()) + " stored " + ucc.AmountStored + " max " + ucc.UserMaxCapacity);
                var f = new HashSet<Tag>(dof.GetComponent<TreeFilterable>().AcceptedTags);
                foreach (var t in kinds) f.Add(t);
                dof.GetComponent<TreeFilterable>().UpdateFilters(f);
                float oldMax = ucc.UserMaxCapacity;
                ucc.UserMaxCapacity = Mathf.Max(0f, ucc.AmountStored - 1f);
                pu.GetComponent<Prioritizable>().SetMasterPriority(new PrioritySetting(PriorityScreen.PriorityClass.basic, 9));
                var h = new HarmonyLib.Harmony("ToolkitTests.WrangleProbe");
                probeLog.Clear(); lastWrangled = null; lastWrangler = null;
                h.Patch(HarmonyLib.AccessTools.Method(typeof(Baggable), nameof(Baggable.SetWrangled)),
                    postfix: new HarmonyLib.HarmonyMethod(typeof(WrangleTest), nameof(ProbeSetWrangled)));
                Kit.Unpause();
                SpeedControlScreen.Instance.SetSpeed(2);
                var critters = Components.Brains.Items.OfType<CreatureBrain>().Where(b => b.GetMyWorldId() == pu.GetMyWorldId() && kinds.Contains(b.GetComponent<KPrefabID>().PrefabTag)).Select(b => b.GetComponent<KPrefabID>()).ToList();
                KPrefabID bagged = null, watched = null; string lastState = null; var evlog = new List<string>();
                string wr = null, carrier2 = null;
                float bt = -1f, pt = -1f, end2 = Time.realtimeSinceStartup + float.Parse(a[3]);
                while (Time.realtimeSinceStartup < end2)
                {
                    var fcp = pu.GetSMI<FixedCapturePoint.Instance>();
                    if (bagged == null && fcp != null && fcp.targetCapturable != null && watched == null) { watched = fcp.targetCapturable.GetComponent<KPrefabID>(); evlog.Add("target " + watched.name + "#" + watched.GetInstanceID() + " at " + Grid.PosToCell(watched)); }
                    if (watched != null)
                    {
                        var wp = watched.GetComponent<Pickupable>();
                        string s = (watched.HasTag(GameTags.Creatures.Bagged) ? "bagged" : "free") + (watched.HasTag(GameTags.Creatures.Deliverable) ? "+deliverable" : "") + " in=" + (wp.storage != null ? wp.storage.GetProperName() : "-") + " cell=" + Grid.PosToCell(watched);
                        if (s != lastState) { evlog.Add("t=" + GameClock.Instance.GetTime().ToString("F1") + " " + s); lastState = s; }
                    }
                    if (bagged == null)
                    {
                        if (lastWrangled != null && kinds.Contains(lastWrangled.GetComponent<KPrefabID>().PrefabTag)) { watched = lastWrangled.GetComponent<KPrefabID>(); }
                        else if (lastWrangled != null) { lastWrangled = null; }
                        bagged = watched != null && watched.HasTag(GameTags.Creatures.Bagged) ? watched : null;
                        if (bagged != null)
                        {
                            bt = GameClock.Instance.GetTime();
                            wr = lastWrangler;
                        }
                    }
                    else
                    {
                        var p = bagged.GetComponent<Pickupable>();
                        if (carrier2 == null && p.storage != null) { carrier2 = p.storage.GetProperName(); pt = GameClock.Instance.GetTime(); }
                        if (!bagged.HasTag(GameTags.Creatures.Bagged) && Time.frameCount % 1 == 0 && GameClock.Instance.GetTime() - bt > 1f) { r.Info("released at " + Grid.PosToCell(bagged) + " drop-off " + Grid.PosToCell(dof)); break; }
                    }
                    yield return null;
                }
                Kit.Pause();
                h.UnpatchAll("ToolkitTests.WrangleProbe");
                foreach (string l in probeLog) r.Info("probe: " + l);
                foreach (string l in evlog) r.Info("ev: " + l);
                ucc.UserMaxCapacity = oldMax;
                r.Info("bagged=" + (bagged != null) + " nearest dupe at bagging=" + wr + " carrier=" + carrier2 + " after " + (pt - bt).ToString("F1") + " s");
                r.Check(bagged != null, "Pick-Up wrangled a critter");
                r.Check(carrier2 != null && wr != null && wr.StartsWith(carrier2), "the wrangler carried it");
                r.Summary();
                yield break;
            }
            int dropCell = int.Parse(a[1]);
            GameObject drop = Grid.Objects[dropCell, (int)ObjectLayer.Building];
            int spawnCell = dropCell;
            for (int dx = 4; dx >= 1; dx--) { int c2 = Grid.OffsetCell(dropCell, dx, 0); if (Grid.IsValidCell(c2) && !Grid.Solid[c2] && Grid.Solid[Grid.CellBelow(c2)]) { spawnCell = c2; break; } }
            GameObject critter = Util.KInstantiate(Assets.GetPrefab(a[2]), Grid.CellToPosCBC(spawnCell, Grid.SceneLayer.Creatures));
            critter.SetActive(true);
            yield return Kit.Frames(5);
            var cap = critter.GetComponent<Capturable>();
            cap.MarkForCapture(true);
            cap.GetComponent<Prioritizable>().SetMasterPriority(new PrioritySetting(PriorityScreen.PriorityClass.basic, 9));
            r.Info("critter " + critter.name + " at " + spawnCell + " drop-off " + dropCell);
            Kit.Unpause();
            SpeedControlScreen.Instance.SetSpeed(2);
            string wrangler = null, carrier = null;
            float bagT = -1f, pickT = -1f, end = Time.realtimeSinceStartup + float.Parse(a[3]);
            var pk = critter.GetComponent<KPrefabID>();
            var pick = critter.GetComponent<Pickupable>();
            var log = new List<string>();
            while (Time.realtimeSinceStartup < end && critter != null)
            {
                if (wrangler == null && cap.worker != null) wrangler = cap.worker.GetProperName();
                if (bagT < 0 && pk.HasTag(GameTags.Creatures.Bagged)) { bagT = GameClock.Instance.GetTime(); log.Add("bagged at " + Grid.PosToCell(critter)); }
                if (carrier == null && pick.storage != null)
                {
                    pickT = GameClock.Instance.GetTime();
                    carrier = pick.storage.GetProperName();
                    log.Add("picked up by " + carrier + " " + (pickT - bagT).ToString("F1") + " s after bagging");
                }
                if (pk.HasTag(GameTags.Creatures.Bagged) == false && bagT >= 0) { log.Add("released at " + Grid.PosToCell(critter) + " (drop-off cell " + dropCell + ")"); break; }
                yield return null;
            }
            Kit.Pause();
            r.Info("wrangler=" + wrangler + " carrier=" + carrier);
            foreach (string l in log) r.Info(l);
            r.Check(bagT >= 0, "critter wrangled");
            if (a.Length > 4 && a[4] == "expectcarry")
            {
                r.Check(carrier != null && carrier == wrangler, "the wrangler carried it");
                r.Check(pickT >= 0 && pickT - bagT < 3f, "picked up straight after", (pickT - bagT).ToString("F1"));
            }
            r.Summary();
        }
    }
}




