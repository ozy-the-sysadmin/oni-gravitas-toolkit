// Batch 11a (2026-11-19): GymSchedule, BuildableVacillator, StorageCapacity, scene reload. arg: ';'-separated steps.
// One lab (60x9, Insulite ring) on the big colony, lab-relative cells x,y:
//   Gym G x1..14 y1..4 (MG1 3,1  MG2 7,1  FlowerVase 11,1  Battery BAT 13,1), Door 15,1, main room M x16..58 y1..7
//   (Vacillators V1 19,1 / V2 25,1, Storage Bin SB 30,1, Smart Bin SM 32,1, Refrigerator FR 34,1 + DevGenerator DG 36,1,
//    Automatic Dispenser OD 40,1, Gas Reservoir GR 46,1 + pipe stub, Ration Box RB 51,1, second bin SB2 53,1, Storage Tile ST 57,1).
// Origin in %TEMP%\ToolkitProbe\b11lab.txt, objects in b11obj.txt (InstanceIDs, survive save/load), Duplicants in b11dupes.txt
// (E1 E2 E3 exercisers, H hauler). Schedules "B11 Exercise" (E1..E3) and "B11 Work" (H) are made by gym:sched.
// Every step that touches the lab refuses to run without a found origin (no fallback).
// Steps:
//   find | carve | dupes | where | opt:<Prop>=<v> | run:<s> | save:<name> | statics
//   gym:pre | gym:sched | gym:nogym | gym:build | gym:screen | gym:blocks | gym:close | gym:train | gym:end | gym:red
//   gym:needs | gym:opt | gym:room | gym:dup | gym:savecheck | gym:verify
//   vac:menu | vac:hold | vac:site | vac:build | vac:charge | vac:use | vac:finish | vac:full | vac:decon | vac:ruin | vac:keep
//   sc:build | sc:solid3 | sc:meter | sc:fridge | sc:gas | sc:copy | sc:lower | sc:state | sc:after | sc:off | sc:save3
// Entry points: ToolkitTests.B11Test.Load <name> (LoadScreen.DoLoad of a ToolkitTest save, same session).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Klei.AI;
using GravitasToolkit.Features;
using UnityEngine;

namespace ToolkitTests
{
    public static class B11Test
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static string Dir => Kit.StateDir;
        private static string LabFile => Path.Combine(Dir, "b11lab.txt");
        private static string ObjFile => Path.Combine(Dir, "b11obj.txt");
        private static string DupeFile => Path.Combine(Dir, "b11dupes.txt");
        private static string SchedFile => Path.Combine(Dir, "b11sched.txt");
        private static string ScFile => Path.Combine(Dir, "b11sc.txt");
        private static string SaveDir => Kit.SaveDir;
        private const string ExName = "B11 Exercise", WorkName = "B11 Work";

        private const int LabW = 60, LabH = 9;
        private static readonly int[][] Interiors = { new[] { 1, 1, 14, 4 }, new[] { 15, 1, 15, 2 }, new[] { 16, 1, 58, 7 } };
        private static int labX, labY, labWorld = -1;

        public static string Load(string arg)
        {
            string path = SaveDir + arg + ".sav";
            if (!File.Exists(path)) return "ERR no " + path + "\nRESULT FAIL";
            LoadScreen.DoLoad(path);
            return "loading " + path + "\nRESULT PASS 1/1";
        }

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("B11 " + arg, o);
            LoadLab();
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                o.Append("> ").Append(step).Append('\n');
                string[] p = step.Split(':');
                IEnumerator e = null;
                switch (p[0])
                {
                    case "find": e = FindLab(o, r); break;
                    case "carve": e = Carve(o, r); break;
                    case "dupes": if (!LabOk(r)) break; e = PickDupes(o, r); break;
                    case "where": o.Append("  lab ").Append(labX).Append(',').Append(labY).Append(" world ").Append(labWorld).Append('\n'); break;
                    case "opt": SetOpt(p[1], o); break;
                    case "run": e = RunFor(F(p[1])); break;
                    case "save": o.Append("  saved ").Append(SaveLoader.Instance.Save(SaveDir + p[1] + ".sav", false, false)).Append('\n'); break;
                    case "statics": Statics(o, r); break;
                    case "offmenu":
                    {
                        var info = TUNING.BUILDINGS.PLANORDER.FirstOrDefault(pi => pi.category == new HashedString("Equipment"));
                        bool inMenu = info.buildingAndSubcategoryData != null && info.buildingAndSubcategoryData.Any(kv => kv.Key == BuildableVacillatorConfig.ID);
                        Tech tech = Db.Get().Techs.TryGet("MedicineIV");
                        BuildingDef def = Assets.GetBuildingDef(BuildableVacillatorConfig.ID);
                        o.Append("  def registered=").Append(def != null).Append(" show=").Append(def?.ShowInBuildMenu).Append(" inMenu=").Append(inMenu).Append(" inTech=").Append(tech != null && tech.unlockedItemIDs.Contains(BuildableVacillatorConfig.ID)).Append('\n');
                        r.Check(def != null && !def.ShowInBuildMenu && !inMenu && !(tech != null && tech.unlockedItemIDs.Contains(BuildableVacillatorConfig.ID)), "option off at start: not in menu or tree, def still registered");
                        r.Check(Shuf("V2") != null, "built Vacillator loaded", VacLine("V2"));
                        break;
                    }
                    case "rwdock":
                    {
                        GameObject d = Ensure("RWD", "RemoteWorkerDock", L(16, 1), o);
                        yield return RunFor(3f);
                        var tips = new List<string>();
                        StatusItemGroup g = d.GetComponent<KSelectable>().GetStatusItemGroup();
                        foreach (StatusItemGroup.Entry en in g) tips.Add(en.item.Id + ": " + ToolkitProbe.Ui.StripTags(en.GetName()) + " || " + ToolkitProbe.Ui.StripTags(en.item.GetTooltip(en.data)).Replace("\n", " / "));
                        o.Append("  ").Append(string.Join("\n  ", tips.ToArray())).Append('\n');
                        o.Append("  boxNavState=").Append(RemoteWork.boxNavState).Append(" BoxReach=").Append(RemoteWork.BoxReach).Append(" ClimbingUnavailable=").Append(RemoteWork.ClimbingUnavailable).Append('\n');
                        r.Check(RemoteWork.ClimbingUnavailable && tips.Any(x => x.Contains("not available") || x.Contains("turned on")), "dock reach tooltip says climbing is turned on but not available");
                        break;
                    }
                    case "tool": PlayerController.Instance.ActivateTool(SelectTool.Instance); yield return Kit.Frames(3); break;
                    case "unassign": Shuf(p[1])?.assignable.Unassign(); Dupe("E1")?.GetComponent<ChoreDriver>().StopChore(); yield return Kit.Frames(2); o.Append("  ").Append(VacLine(p[1])).Append('\n'); break;
                    case "assign":
                    {
                        // assign:<V key>:<role> the way the Assign side screen does (MinionIdentity), then report.
                        GeneShuffler s = Shuf(p[1]); MinionIdentity m = Dupe(p[2]);
                        s.assignable.Assign(m);
                        yield return Kit.Frames(2);
                        o.Append("  ").Append(VacLine(p[1])).Append('\n');
                        break;
                    }
                    case "gym": if (!LabOk(r) && p[1] != "pre") break; Refill(); e = Gym(p, o, r); break;
                    case "vac": if (!LabOk(r) && p[1] != "menu" && p[1] != "ruin") break; Refill(); e = Vac(p, o, r); break;
                    case "sc": if (!LabOk(r)) break; e = Sc(p, o, r); break;
                    default: r.Check(false, "known step " + step); break;
                }
                if (e != null) yield return e;
            }
            r.Summary();
        }

        // ================================================================== state

        private static void LoadLab()
        {
            labX = labY = 0; labWorld = -1;
            if (!File.Exists(LabFile)) return;
            string[] t = File.ReadAllText(LabFile).Trim().Split(',');
            if (t.Length < 3) return;
            labX = int.Parse(t[0]); labY = int.Parse(t[1]); labWorld = int.Parse(t[2]);
        }

        private static bool LabOk(Report r)
        {
            bool ok = labX > 5 && labY > 5 && labWorld >= 0 && ClusterManager.Instance.GetWorld(labWorld) != null;
            if (!ok) r.Check(false, "lab origin known (run find first)", "origin " + labX + "," + labY + " world " + labWorld);
            return ok;
        }

        private static Dictionary<string, int> Objs()
        {
            var d = new Dictionary<string, int>();
            if (File.Exists(ObjFile))
                foreach (string line in File.ReadAllLines(ObjFile))
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0) d[line.Substring(0, eq)] = int.Parse(line.Substring(eq + 1));
                }
            return d;
        }

        private static void Put(string key, GameObject go)
        {
            if (go == null) return;
            var d = Objs();
            d[key] = go.GetComponent<KPrefabID>().InstanceID;
            File.WriteAllLines(ObjFile, d.Select(kv => kv.Key + "=" + kv.Value).ToArray());
        }

        private static GameObject Obj(string key)
        {
            if (!Objs().TryGetValue(key, out int id)) return null;
            KPrefabID k = KPrefabIDTracker.Get().GetInstance(id);
            return k == null ? null : k.gameObject;
        }

        private static MinionIdentity Dupe(string role)
        {
            if (!File.Exists(DupeFile)) return null;
            string name = null;
            foreach (string line in File.ReadAllLines(DupeFile)) { int eq = line.IndexOf('='); if (eq > 0 && line.Substring(0, eq) == role) name = line.Substring(eq + 1); }
            return name == null ? null : Kit.Dupes().FirstOrDefault(m => m.GetProperName() == name);
        }

        private static int L(int x, int y) => Grid.XYToCell(labX + x, labY + y);
        private static string XY(int cell) { Grid.CellToXY(cell, out int x, out int y); return (x - labX) + "," + (y - labY); }
        private static string XY(GameObject go) => go == null ? "-" : XY(Grid.PosToCell(go));
        private static float F(string s) => float.Parse(s, Inv);
        private static string K(float v) => v.ToString("0.###", Inv);
        private static float Now => GameClock.Instance.GetTime();

        private static bool InLab(int cell)
        {
            if (!Grid.IsValidCell(cell)) return false;
            Grid.CellToXY(cell, out int x, out int y);
            return Grid.WorldIdx[cell] == labWorld && x >= labX && x < labX + LabW && y >= labY && y < labY + LabH;
        }

        // ================================================================== helpers

        private static void SetOpt(string kv, StringBuilder o)
        {
            int eq = kv.IndexOf('=');
            string name = kv.Substring(0, eq), value = kv.Substring(eq + 1);
            var opts = GravitasToolkit.Core.Options.Instance;
            PropertyInfo pi = opts.GetType().GetProperty(name);
            pi.SetValue(opts, Convert.ChangeType(value, pi.PropertyType, Inv));
            GravitasToolkit.Core.FeatureRegistry.ApplyOptions();
            if (o != null) o.Append("  ").Append(name).Append(" = ").Append(pi.GetValue(opts)).Append('\n');
        }

        private static IEnumerator RunFor(float gameSec, int speed = 2, System.Action each = null)
        {
            SpeedControlScreen.Instance.SetSpeed(speed);
            Kit.Unpause();
            float t0 = Now, deadline = Time.realtimeSinceStartup + 200f;
            while (Now - t0 < gameSec && Time.realtimeSinceStartup < deadline) { each?.Invoke(); yield return null; }
            Kit.Pause();
        }

        private static IEnumerator RunUntil(Func<bool> cond, float maxGame, bool[] ok, System.Action each = null, int speed = 2)
        {
            SpeedControlScreen.Instance.SetSpeed(speed);
            Kit.Unpause();
            float t0 = Now, deadline = Time.realtimeSinceStartup + 200f;
            ok[0] = false;
            while (true)
            {
                each?.Invoke();
                if (cond()) { ok[0] = true; break; }
                if (Now - t0 > maxGame || Time.realtimeSinceStartup > deadline) break;
                yield return null;
            }
            Kit.Pause();
        }

        private static GameObject Build(string id, int cell, StringBuilder o, Orientation orient = Orientation.Neutral)
        {
            BuildingDef def = Assets.GetBuildingDef(id);
            if (!def.IsValidPlaceLocation(null, cell, orient, out string why) && o != null)
                o.Append("  (placement check for ").Append(id).Append(" at ").Append(XY(cell)).Append(": ").Append(why).Append(")\n");
            Tag[] mats = def.DefaultElements().ToArray();
            for (int i = 0; i < mats.Length; i++) if (mats[i] == SimHashes.SolidViscoGel.CreateTag()) mats[i] = SimHashes.Polypropylene.CreateTag();
            GameObject go = def.Build(cell, orient, null, mats, 293.15f, playsound: false, timeBuilt: GameClock.Instance.GetTime());
            if (o != null) o.Append("  built ").Append(id).Append(go == null ? " FAILED" : " at " + XY(cell)).Append('\n');
            return go;
        }

        private static GameObject Ensure(string key, string id, int cell, StringBuilder o)
        {
            GameObject go = Obj(key);
            if (go == null) { go = Build(id, cell, o); Put(key, go); }
            return go;
        }

        private static GameObject Spawn(string id, int cell)
        {
            GameObject go = GameUtil.KInstantiate(Assets.GetPrefab(new Tag(id)), Grid.CellToPosCBC(cell, Grid.SceneLayer.Ore), Grid.SceneLayer.Ore);
            go.SetActive(true);
            return go;
        }

        private static GameObject SpawnKg(SimHashes el, int cell, float kg) =>
            ElementLoader.FindElementByHash(el).substance.SpawnResource(Grid.CellToPosCCC(cell, Grid.SceneLayer.Ore), kg, 293f, byte.MaxValue, 0, prevent_merge: true);

        private static List<int> CellPath(int a, int b)
        {
            Grid.CellToXY(a, out int x, out int y); Grid.CellToXY(b, out int x1, out int y1);
            var list = new List<int> { a };
            while (x != x1) { x += Math.Sign(x1 - x); list.Add(Grid.XYToCell(x, y)); }
            while (y != y1) { y += Math.Sign(y1 - y); list.Add(Grid.XYToCell(x, y)); }
            return list;
        }

        private static IEnumerator DragAt(string defId, List<int> cells)
        {
            Kit.Deselect();
            if (ClusterManager.Instance.activeWorldId != Grid.WorldIdx[cells[0]]) { ClusterManager.Instance.SetActiveWorld(Grid.WorldIdx[cells[0]]); yield return Kit.Frames(5); }
            float minX = cells.Min(c => Grid.CellToXY(c).x), maxX = cells.Max(c => Grid.CellToXY(c).x);
            float minY = cells.Min(c => Grid.CellToXY(c).y), maxY = cells.Max(c => Grid.CellToXY(c).y);
            float zoom = Mathf.Max(8f, (maxX - minX + 4) / 2f / (1.78f * 0.6f), (maxY - minY + 4) / 2f / 0.6f);
            CameraController.Instance.SnapTo(new Vector3((minX + maxX) / 2f + 0.5f, (minY + maxY) / 2f + 0.5f, CameraController.Instance.transform.position.z), zoom);
            yield return Kit.Frames(4);
            yield return Kit.DragUtility(defId, cells);
        }

        private static List<string> StatusAll(GameObject go)
        {
            var list = new List<string>();
            KSelectable sel = go == null ? null : go.GetComponent<KSelectable>();
            StatusItemGroup g = sel == null ? null : sel.GetStatusItemGroup();
            if (g == null) return list;
            foreach (StatusItemGroup.Entry e in g) list.Add(e.item.Id + ": " + ToolkitProbe.Ui.StripTags(e.GetName()));
            return list;
        }

        private static void Fill(AmountInstance a, bool max) { if (a != null) a.SetValue(max ? a.GetMax() : 0f); }

        private static void FillDupe(MinionIdentity m)
        {
            if (m == null) return;
            Fill(Db.Get().Amounts.Calories.Lookup(m), true);
            Fill(Db.Get().Amounts.Stamina.Lookup(m), true);
            Fill(Db.Get().Amounts.Bladder.Lookup(m), false);
            Fill(Db.Get().Amounts.Stress.Lookup(m), false);
        }

        /// <summary>Teleports a Duplicant into the lab; the schedule is left alone (B10's PutDupe rewrote shared schedules).</summary>
        private static IEnumerator PutDupe(MinionIdentity m, int cell, StringBuilder o)
        {
            if (m == null || !InLab(cell)) yield break;
            m.GetComponent<ChoreDriver>().StopChore();
            m.GetComponent<Navigator>().Stop();
            Storage carried = m.GetComponent<Storage>();
            foreach (GameObject it in carried.items.ToList())
                if (it != null && (it.GetComponent<ElementChunk>() != null || it.GetComponent<Edible>() != null)) { carried.Remove(it); Util.KDestroyGameObject(it); }
            int prev = m.GetMyWorldId();
            m.transform.SetPosition(Grid.CellToPos(cell, CellAlignment.Bottom, Grid.SceneLayer.Move));
            if (Grid.WorldIdx[cell] != prev) ClusterManager.Instance.MigrateMinion(m, Grid.WorldIdx[cell], prev);
            m.GetComponent<Navigator>().SetCurrentNavType(NavType.Floor);
            FillDupe(m);
            yield return Kit.Frames(3);
            if (o != null) o.Append("  ").Append(m.GetProperName()).Append(" at ").Append(XY(m.gameObject)).Append('\n');
        }

        /// <summary>Only the listed chore groups (and Recreation, which a player cannot turn off) are permitted.</summary>
        private static void Permit(MinionIdentity m, params string[] groups)
        {
            if (m == null) return;
            ChoreConsumer cc = m.GetComponent<ChoreConsumer>();
            foreach (ChoreGroup g in Db.Get().ChoreGroups.resources) cc.SetPermittedByUser(g, g.Id == "Recreation" || groups.Contains(g.Id));
            foreach (string id in groups) { ChoreGroup g = Db.Get().ChoreGroups.TryGet(id); if (g != null) cc.SetPersonalPriority(g, 5); }
        }

        private static void Refill()
        {
            if (labX > 5)
                foreach (int[] a in Interiors)
                    for (int y = a[1]; y <= a[3]; y++)
                        for (int x = a[0]; x <= a[2]; x++)
                        {
                            int c = L(x, y);
                            if (!Grid.Solid[c] && (Grid.Element[c].id != SimHashes.Oxygen || Grid.Mass[c] < 0.8f)) SimMessages.ReplaceElement(c, SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1.2f, 293f);
                        }
            foreach (string role in new[] { "E1", "E2", "E3", "H" }) FillDupe(Dupe(role));
        }

        private static bool IsStandard(MinionIdentity m) => m != null && Db.Get().Amounts.Calories.Lookup(m) != null && !m.HasTag(GameTags.Minions.Models.Bionic);

        private static string Chore(MinionIdentity m) => m == null ? "-" : (m.GetComponent<ChoreDriver>().GetCurrentChore()?.choreType.Id ?? "none");

        // ================================================================== lab

        private static IEnumerator FindLab(StringBuilder o, Report r)
        {
            labX = labY = 0; labWorld = -1;
            var std = Kit.Dupes().Where(IsStandard).ToList();
            int home = std.GroupBy(m => m.GetMyWorldId()).OrderByDescending(g => g.Count()).First().Key;
            MinionIdentity d = std.Where(m => m.GetMyWorldId() == home).OrderBy(m => m.GetProperName()).First();
            Vector2I c = Grid.PosToXY(d.transform.position);
            WorldContainer wc = ClusterManager.Instance.GetWorld(home);
            int minX = (int)wc.minimumBounds.x + 4, minY = (int)wc.minimumBounds.y + 4, maxX = (int)wc.maximumBounds.x - 4 - LabW, maxY = (int)wc.maximumBounds.y - 4 - LabH;
            var list = new List<Vector2I>();
            for (int y = minY; y <= maxY; y += 3)
                for (int x = minX; x <= maxX; x += 3)
                    list.Add(new Vector2I(x, y));
            list.Sort((a, b) => (Math.Abs(a.x + LabW / 2 - c.x) + Math.Abs(a.y + LabH / 2 - c.y)).CompareTo(Math.Abs(b.x + LabW / 2 - c.x) + Math.Abs(b.y + LabH / 2 - c.y)));
            int tried = 0;
            foreach (Vector2I p in list)
            {
                if (!Fits(p.x, p.y, home)) continue;
                tried++;
                for (int y = p.y - 3; y < p.y + LabH + 3; y++)
                    for (int x = p.x - 3; x < p.x + LabW + 3; x++)
                        if (Grid.IsValidCell(Grid.XYToCell(x, y))) Grid.Reveal(Grid.XYToCell(x, y));
                yield return Kit.Frames(3);
                if (!Fits(p.x, p.y, home)) continue;
                labX = p.x; labY = p.y; labWorld = home;
                File.WriteAllText(LabFile, labX + "," + labY + "," + labWorld);
                if (File.Exists(ObjFile)) File.Delete(ObjFile);
                o.Append("  lab origin ").Append(labX).Append(',').Append(labY).Append(" world ").Append(home).Append(' ').Append(wc.GetProperName()).Append(" (").Append(tried).Append(" revealed)\n");
                r.Check(true, "lab place found");
                yield break;
            }
            // No fallback: nothing is carved or teleported without a found place.
            if (File.Exists(LabFile)) File.Delete(LabFile);
            r.Check(false, "lab place found on the home world (NO FALLBACK: nothing will be carved)");
        }

        private static bool Fits(int x0, int y0, int w)
        {
            if (x0 < 10 || y0 < 10) return false;
            for (int y = y0 - 3; y < y0 + LabH + 3; y++)
                for (int x = x0 - 3; x < x0 + LabW + 3; x++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (!Grid.IsValidCell(cell) || Grid.WorldIdx[cell] != w || Grid.Element[cell].id == SimHashes.Unobtanium) return false;
                    if (Grid.Temperature[cell] > 318f || (Grid.Temperature[cell] < 253f && Grid.Mass[cell] > 0.5f)) return false;
                    if (Grid.Element[cell].IsLiquid && Grid.Mass[cell] > 50f) return false;
                    bool margin = y < y0 - 1 || y > y0 + LabH || x < x0 - 1 || x > x0 + LabW;
                    if (margin) continue;
                    for (int l = 0; l < (int)ObjectLayer.NumLayers; l++)
                        if (l != (int)ObjectLayer.Pickupables && Grid.Objects[cell, l] != null) return false;
                }
            return true;
        }

        private static IEnumerator Carve(StringBuilder o, Report r)
        {
            if (!LabOk(r)) yield break;
            for (int y = 0; y < LabH; y++)
                for (int x = 0; x < LabW; x++)
                    SimMessages.ReplaceAndDisplaceElement(L(x, y), x == 0 || y == 0 || x == LabW - 1 || y == LabH - 1 ? SimHashes.SuperInsulator : SimHashes.Granite, CellEventLogger.Instance.SandBoxTool, 1000f, 293f);
            foreach (int[] a in Interiors)
                for (int y = a[1]; y <= a[3]; y++)
                    for (int x = a[0]; x <= a[2]; x++)
                        SimMessages.ReplaceAndDisplaceElement(L(x, y), SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1.2f, 293f);
            for (int y = -3; y < LabH + 3; y++)
                for (int x = -3; x < LabW + 3; x++)
                    if (Grid.IsValidCell(L(x, y))) Grid.Reveal(L(x, y));
            int deleted = 0;
            foreach (Pickupable pk in Components.Pickupables.Items.ToList())
            {
                if (pk == null || pk.storage != null || pk.GetComponent<MinionIdentity>() != null) continue;
                if (InLab(Grid.PosToCell(pk))) { Util.KDestroyGameObject(pk.gameObject); deleted++; }
            }
            yield return RunFor(1.5f);
            BuildingDef wall = Assets.GetBuildingDef("ExteriorWall");
            Tag[] wallMats = wall.DefaultElements().ToArray();
            foreach (int[] a in Interiors)
                for (int y = a[1]; y <= a[3]; y++)
                    for (int x = a[0]; x <= a[2]; x++)
                    {
                        if (Grid.Objects[L(x, y), (int)ObjectLayer.Backwall] == null)
                            wall.Build(L(x, y), Orientation.Neutral, null, wallMats, 293.15f, playsound: false, timeBuilt: Now);
                        if (!Grid.Solid[L(x, y)]) SimMessages.ReplaceElement(L(x, y), SimHashes.Oxygen, CellEventLogger.Instance.SandBoxTool, 1.2f, 293f);
                    }
            yield return RunFor(1f);
            Put("DOOR", Build("Door", L(15, 1), o));
            yield return RunFor(1f);
            o.Append("  deleted ").Append(deleted).Append(" loose objects; air at 1,1 ").Append(Grid.Element[L(1, 1)].id).Append(' ').Append(K(Grid.Mass[L(1, 1)])).Append(" kg\n");
            r.Check(Grid.Solid[L(0, 0)] && !Grid.Solid[L(1, 1)] && !Grid.Solid[L(40, 5)] && Obj("DOOR") != null, "lab carved, door built");
            CameraController.Instance.SnapTo(new Vector3(labX + LabW / 2, labY + LabH / 2, CameraController.Instance.transform.position.z), 18f);
        }

        private static IEnumerator PickDupes(StringBuilder o, Report r)
        {
            var std = Kit.Dupes().Where(IsStandard).Where(m => m.GetMyWorldId() == labWorld).OrderBy(m => m.GetProperName()).Take(4).ToList();
            if (!r.Require(std.Count == 4, "four standard Duplicants on the lab world", std.Count.ToString())) yield break;
            var lines = new List<string> { "E1=" + std[0].GetProperName(), "E2=" + std[1].GetProperName(), "E3=" + std[2].GetProperName(), "H=" + std[3].GetProperName() };
            File.WriteAllLines(DupeFile, lines.ToArray());
            o.Append("  ").Append(string.Join(" ", lines)).Append('\n');
            yield return PutDupe(Dupe("E1"), L(2, 1), o);
            yield return PutDupe(Dupe("E2"), L(6, 1), o);
            yield return PutDupe(Dupe("E3"), L(10, 1), o);
            yield return PutDupe(Dupe("H"), L(28, 1), o);
            foreach (string k in new[] { "E1", "E2", "E3", "H" }) Permit(Dupe(k));
        }

        // ================================================================== schedules

        private static Schedule Sched(string n) => ScheduleManager.Instance.GetSchedules().FirstOrDefault(s => s.name == n);

        private static Schedule EnsureSched(string n)
        {
            Schedule s = Sched(n);
            if (s == null) s = ScheduleManager.Instance.AddSchedule(Db.Get().ScheduleGroups.allGroups, n, false);
            return s;
        }

        private static void SetAll(Schedule s, ScheduleGroup g) { for (int i = 0; i < s.GetBlocks().Count; i++) s.SetBlockGroup(i, g); }

        private static void AssignTo(Schedule s, MinionIdentity m)
        {
            if (m == null || s == null) return;
            Schedulable sch = m.GetComponent<Schedulable>();
            Schedule old = ScheduleManager.Instance.GetSchedule(sch);
            if (old == s) return;
            old?.Unassign(sch);
            s.Assign(sch);
        }

        private static string Layout(Schedule s)
        {
            if (s == null) return "missing";
            var sb = new StringBuilder();
            foreach (ScheduleBlock b in s.GetBlocks())
                sb.Append(b.GroupId == GymSchedule.ExerciseGroup?.Id ? 'X' : b.GroupId == Db.Get().ScheduleGroups.Worktime.Id ? 'W' : b.GroupId == Db.Get().ScheduleGroups.Sleep.Id ? 'S' : b.GroupId == Db.Get().ScheduleGroups.Recreation.Id ? 'R' : b.GroupId == Db.Get().ScheduleGroups.Hygene.Id ? 'H' : '?');
            return sb.ToString();
        }

        private static int ExerciseCount() => ScheduleManager.Instance.GetSchedules().Sum(s => s.GetBlocks().Count(b => GymSchedule.ExerciseGroup != null && b.GroupId == GymSchedule.ExerciseGroup.Id));

        // ================================================================== GymSchedule

        private static ManualGenerator MG(string k) => Obj(k)?.GetComponent<ManualGenerator>();

        private static string WheelLine()
        {
            var sb = new StringBuilder();
            foreach (string k in new[] { "MG1", "MG2" })
            {
                ManualGenerator g = MG(k);
                if (g == null) { sb.Append(k).Append(" missing; "); continue; }
                ExerciseStation st = g.GetComponent<ExerciseStation>();
                Generator gen = g.GetComponent<Generator>();
                sb.Append(k).Append(" worker=").Append(g.worker == null ? "-" : g.worker.GetProperName()).Append(" active=").Append(g.GetComponent<Operational>().IsActive)
                  .Append(" W=").Append(K(gen.WattageRating)).Append(" inGym=").Append(st != null && ExerciseStation.InGym.ContainsKey(g))
                  .Append(" exChore=").Append(st?.Chore == null ? "none" : st.Chore.driver == null ? "open" : st.Chore.driver.GetProperName())
                  .Append(" vanilla=").Append(g.chore == null ? "none" : g.chore.driver == null ? "open" : g.chore.driver.GetProperName()).Append("; ");
            }
            Battery bat = Obj("BAT")?.GetComponent<Battery>();
            if (bat != null) sb.Append("BAT ").Append(K(bat.JoulesAvailable)).Append('/').Append(K(bat.Capacity)).Append(" J; ");
            foreach (string d in new[] { "E1", "E2", "E3" }) sb.Append(d).Append('=').Append(Chore(Dupe(d))).Append(' ');
            return sb.ToString();
        }

        /// <summary>Number of Duplicants whose current chore works on each generator; a value above 1 is a double booking.</summary>
        private static int MaxOnOneWheel(out string detail)
        {
            var count = new Dictionary<GameObject, int>();
            foreach (MinionIdentity m in Kit.Dupes())
            {
                Chore c = m.GetComponent<ChoreDriver>().GetCurrentChore();
                if (c == null || c.target == null) continue;
                GameObject tgo = c.target.gameObject;
                if (tgo == null || tgo.GetComponent<ManualGenerator>() == null || !InLab(Grid.PosToCell(tgo))) continue;
                count[tgo] = count.TryGetValue(tgo, out int n) ? n + 1 : 1;
            }
            detail = string.Join(",", count.Select(kv => XY(kv.Key) + "x" + kv.Value).ToArray());
            return count.Count == 0 ? 0 : count.Values.Max();
        }

        private static void TopBattery() { Battery b = Obj("BAT")?.GetComponent<Battery>(); if (b != null) b.AddEnergy(b.Capacity); }

        private static IEnumerator Gym(string[] p, StringBuilder o, Report r)
        {
            var groups = Db.Get().ScheduleGroups;
            bool[] ok = new bool[1];
            switch (p[1])
            {
                case "pre":
                {
                    var f = Kit.Feature("GymSchedule");
                    o.Append("  GymSchedule active=").Append(f?.Active).Append(" registered=").Append(GymSchedule.Registered).Append(" offered=").Append(GymSchedule.Offered())
                     .Append(" wantedAtLoad=").Append(GymSchedule.wantedAtLoad).Append(" Gym=").Append(MoreRooms.Gym != null && MoreRooms.Gym.enabled).Append(" stations=").Append(ExerciseStation.All.Count).Append(" inGym=").Append(ExerciseStation.InGym.Count).Append('\n');
                    foreach (var kv in ExerciseStation.InGym) o.Append("    in a Gym: world ").Append(kv.Key.GetMyWorldId()).Append(" cell ").Append(Grid.PosToCell(kv.Key)).Append('\n');
                    o.Append("  exercise blocks in colony: ").Append(ExerciseCount()).Append("; GymScheduleData ").Append(GymScheduleData.Instance == null ? "missing" : GymScheduleData.Instance.Count.ToString()).Append('\n');
                    r.Check(GymSchedule.Registered && GymSchedule.Offered(), "Exercise shift registered and offered");
                    r.Check(GymSchedule.ExerciseChoreType != null && GymSchedule.ExerciseChoreType.groups.Any(g => g.Id == "Recreation"), "Exercise chore type in the Recreation group");
                    break;
                }
                case "sched":
                {
                    Schedule ex = EnsureSched(ExName), wk = EnsureSched(WorkName);
                    SetAll(ex, groups.Worktime); SetAll(wk, groups.Worktime);
                    foreach (string d in new[] { "E1", "E2", "E3" }) AssignTo(ex, Dupe(d));
                    AssignTo(wk, Dupe("H"));
                    o.Append("  ").Append(ExName).Append(": ").Append(string.Join(",", ex.GetAssigned().Select(a => a.Get()?.GetProperName()).ToArray())).Append("; ").Append(WorkName).Append(": ").Append(string.Join(",", wk.GetAssigned().Select(a => a.Get()?.GetProperName()).ToArray())).Append('\n');
                    r.Check(ex.GetAssigned().Count == 3 && wk.GetAssigned().Count == 1, "test schedules made and assigned");
                    break;
                }
                case "nogym":
                {
                    Schedule ex = Sched(ExName);
                    if (!r.Require(ex != null, "schedule exists (gym:sched)")) yield break;
                    string tip = ToolkitProbe.Ui.StripTags(GymSchedule.PaintButtonTooltip());
                    o.Append("  paint tooltip: ").Append(tip.Replace("\n", " / ")).Append('\n');
                    bool noGym = ExerciseStation.InGym.Count == 0;
                    if (noGym) r.Check(tip.Contains("No Manual Generator stands in a Gym yet"), "no Gym: tooltip says no generator is in a Gym yet");
                    else r.Info("colony already has " + ExerciseStation.InGym.Count + " generator(s) in Gyms; tooltip shows the count");
                    SetAll(ex, GymSchedule.ExerciseGroup);
                    MinionIdentity e1 = Dupe("E1");
                    Permit(e1, "Hauling", "Storage");
                    GameObject bin = Ensure("SB", "StorageLocker", L(30, 1), o);
                    bin.GetComponent<TreeFilterable>().UpdateFilters(new HashSet<Tag> { SimHashes.SandStone.CreateTag() });
                    SpawnKg(SimHashes.SandStone, L(22, 1), 30f);
                    yield return PutDupe(e1, L(20, 1), null);
                    var seen = new HashSet<string>();
                    yield return RunUntil(() => Chore(e1) == "FetchAreaChore" || Chore(e1) == "Fetch" || e1.GetComponent<ChoreDriver>().GetCurrentChore() is FetchAreaChore, 60f, ok, () => { seen.Add(Chore(e1)); FillDupe(e1); });
                    o.Append("  E1 chores seen in an Exercise block: ").Append(string.Join(",", seen.ToArray())).Append('\n');
                    r.Check(ok[0] && !seen.Contains(GymSchedule.ExerciseChoreType.Id), "Exercise block without a free Gym wheel: Duplicant works (hauling)");
                    bin.GetComponent<TreeFilterable>().UpdateFilters(new HashSet<Tag>());
                    Permit(e1);
                    e1.GetComponent<ChoreDriver>().StopChore();
                    SetAll(ex, groups.Worktime);
                    break;
                }
                case "build":
                {
                    Ensure("MG1", "ManualGenerator", L(3, 1), o);
                    Ensure("MG2", "ManualGenerator", L(7, 1), o);
                    // An empty Flower Pot carries no Decoration tag in game (seen batch 11): a blank Sculpture neither (Artable removes it): a Crown Moulding is the decor item.
                    if (Obj("VASE") != null && Obj("VASE").PrefabID().Name != "CrownMoulding") { Util.KDestroyGameObject(Obj("VASE")); yield return Kit.Frames(3); }
                    Ensure("VASE", "CrownMoulding", L(11, 4), o);
                    Ensure("BAT", "Battery", L(13, 1), o);
                    yield return Kit.Frames(3);
                    yield return DragAt("Wire", CellPath(Obj("MG1").GetComponent<Building>().GetPowerOutputCell(), Grid.PosToCell(Obj("BAT"))));
                    yield return DragAt("Wire", CellPath(Obj("MG2").GetComponent<Building>().GetPowerOutputCell(), Grid.PosToCell(Obj("BAT"))));
                    TopBattery();
                    yield return RunFor(1f);
                    // Instant-built buildings are not always listed in their room until the prober hears of them (batch 9 "poke").
                    foreach (string k in new[] { "MG1", "MG2", "VASE", "BAT" }) Game.Instance.roomProber.TriggerBuildingChangedEvent(Grid.PosToCell(Obj(k)), Obj(k).GetComponent<KPrefabID>());
                    yield return RunFor(2f);
                    Room room = Game.Instance.roomProber.GetRoomOfGameObject(Obj("MG1"));
                    o.Append("  room at MG1: ").Append(room == null ? "none" : room.roomType.Id + " cells=" + room.cavity.NumCells).Append("; ").Append(WheelLine()).Append('\n');
                    if (room != null && room.roomType != MoreRooms.Gym)
                        foreach (RoomConstraints.Constraint c in new[] { MoreRooms.Gym.primary_constraint }.Concat(MoreRooms.Gym.additional_constraints ?? new RoomConstraints.Constraint[0]))
                            o.Append("    Gym criterion ").Append(c.name).Append(" = ").Append(c.isSatisfied(room)).Append('\n');
                    r.Check(room != null && room.roomType == MoreRooms.Gym, "the lab room is a Gym");
                    r.Check(ExerciseStation.InGym.ContainsKey(MG("MG1")) && ExerciseStation.InGym.ContainsKey(MG("MG2")), "both generators listed in a Gym");
                    r.Check(MG("MG1").GetComponent<ExerciseStation>().Chore != null, "Exercise errand offered on MG1");
                    string tip = ToolkitProbe.Ui.StripTags(GymSchedule.PaintButtonTooltip());
                    o.Append("  paint tooltip now: ...").Append(tip.Substring(Math.Max(0, tip.Length - 60)).Replace("\n", " / ")).Append('\n');
                    // 1.9 (code check): the errand is for Duplicants only.
                    Chore ec = MG("MG1").GetComponent<ExerciseStation>().Chore;
                    r.Check(ec != null && ec.GetPreconditions().Any(pi => pi.condition.id == ChorePreconditions.instance.IsMinion.id), "Exercise errand carries the IsMinion precondition (Remote Workers excluded)");
                    break;
                }
                case "screen":
                {
                    Schedule ex = Sched(ExName);
                    if (!r.Require(ex != null, "schedule exists")) yield break;
                    for (int i = 0; i < 24; i++) ex.SetBlockGroup(i, i >= 3 && i <= 4 ? GymSchedule.ExerciseGroup : groups.Worktime);
                    ManagementMenu.Instance.OpenSchedule();
                    yield return Kit.RealSeconds(1.5f);
                    ScheduleScreenEntry entry = ScheduleScreen.Instance.scheduleEntries.FirstOrDefault(en => en != null && en.schedule == ex);
                    if (!r.Require(entry != null, "schedule screen open with the test schedule")) yield break;
                    // The test schedule is the last entry: scroll the list to the bottom so it is on screen for the real drag.
                    foreach (var sr in ScheduleScreen.Instance.GetComponentsInChildren<UnityEngine.UI.ScrollRect>()) sr.verticalNormalizedPosition = 0f;
                    yield return Kit.RealSeconds(0.5f);
                    GameObject btn = entry.paintButtons.TryGetValue(GymSchedule.ExerciseGroup.Id, out GameObject b0) ? b0 : null;
                    if (!r.Require(btn != null, "Exercise paint button exists")) yield break;
                    Transform parent = btn.transform.parent;
                    var order = new List<string>();
                    for (int i = 0; i < parent.childCount; i++)
                    {
                        Transform ch = parent.GetChild(i);
                        if (!ch.gameObject.activeSelf) continue;
                        HierarchyReferences hr = ch.GetComponent<HierarchyReferences>();
                        LocText lab = hr != null && hr.HasReference("Label") ? hr.GetReference<LocText>("Label") : null;
                        UnityEngine.UI.Image icon = hr != null && hr.HasReference("Icon") ? hr.GetReference<UnityEngine.UI.Image>("Icon") : null;
                        Rect rc = ToolkitProbe.Ui.ScreenRect(ch as RectTransform, ch.GetComponentInParent<Canvas>().rootCanvas);
                        order.Add(ch.name + "[" + (lab == null ? "-" : lab.text) + "|" + (icon == null || icon.sprite == null ? "-" : icon.sprite.name) + "|x" + K(rc.x) + " w" + K(rc.width) + " txtW" + (lab == null ? "-" : K(lab.preferredWidth) + "/" + K(lab.rectTransform.rect.width)) + "]");
                    }
                    o.Append("  paint row: ").Append(string.Join(" ", order.ToArray())).Append('\n');
                    Rect pr = ToolkitProbe.Ui.ScreenRect(parent as RectTransform, parent.GetComponentInParent<Canvas>().rootCanvas);
                    o.Append("  row rect x").Append(K(pr.x)).Append(" w").Append(K(pr.width)).Append('\n');
                    int idx = btn.transform.GetSiblingIndex(), workIdx = entry.PaintButtonWorktime.transform.GetSiblingIndex();
                    r.Check(idx == workIdx + 1, "Exercise button right after Work", idx + " vs " + workIdx);
                    HierarchyReferences br = btn.GetComponent<HierarchyReferences>();
                    string label = br.GetReference<LocText>("Label").text;
                    r.Check(label == "Exercise", "label reads Exercise", label);
                    var icon2 = br.GetReference<UnityEngine.UI.Image>("Icon");
                    r.Check(icon2 != null && icon2.sprite != null && icon2.sprite.name == Db.Get().Attributes.Athletics.uiFullColourSprite, "Athletics icon", icon2?.sprite?.name);
                    Rect brc = ToolkitProbe.Ui.ScreenRect(btn.transform as RectTransform, btn.GetComponentInParent<Canvas>().rootCanvas);
                    o.Append("  EXERCISE_BUTTON screen ").Append(K(brc.center.x)).Append(',').Append(K(brc.center.y)).Append('\n');
                    List<ScheduleBlockButton> blocks = entry.blockButtonsByTimetableRow[entry.timetableRows[0]];
                    for (int i = 0; i < blocks.Count; i++)
                    {
                        Rect bb = ToolkitProbe.Ui.ScreenRect(blocks[i].transform as RectTransform, blocks[i].GetComponentInParent<Canvas>().rootCanvas);
                        if (i == 3 || i == 10 || i == 11 || i == 12 || i == 13) o.Append("  BLOCK ").Append(i).Append(" screen ").Append(K(bb.center.x)).Append(',').Append(K(bb.center.y)).Append('\n');
                    }
                    string btip = blocks[3].toolTip != null && blocks[3].toolTip.multiStringCount > 0 ? ToolkitProbe.Ui.StripTags(blocks[3].toolTip.GetMultiString(0)) : "-";
                    o.Append("  block 3 tooltip: ").Append(btip.Replace("\n", " / ")).Append('\n');
                    r.Check(btip.Contains("train"), "Exercise block tooltip shows the description");
                    string note = entry.noteEntryRight == null ? "-" : entry.noteEntryRight.text;
                    o.Append("  note: '").Append(note).Append("'\n");
                    r.Check(!note.Contains("Exercise"), "no 'No Exercise shifts allotted' warning");
                    break;
                }
                case "blocks":
                {
                    Schedule ex = Sched(ExName);
                    o.Append("  ").Append(ExName).Append(": ").Append(Layout(ex)).Append(" selected paint ").Append(ScheduleScreen.Instance?.SelectedPaint).Append('\n');
                    ScheduleScreenEntry entry = ScheduleScreen.Instance?.scheduleEntries?.FirstOrDefault(en => en != null && en.schedule == ex);
                    if (entry != null) o.Append("  note: '").Append(entry.noteEntryRight?.text).Append("'\n");
                    if (p.Length > 2)
                    {
                        // gym:blocks:<from>-<to> = those hours must be Exercise after the real drag.
                        string[] ft = p[2].Split('-');
                        int a = int.Parse(ft[0]), b = int.Parse(ft[1]);
                        bool all = true;
                        for (int i = a; i <= b; i++) all &= ex.GetBlocks()[i].GroupId == GymSchedule.ExerciseGroup.Id;
                        r.Check(all, "hours " + a + "-" + b + " painted Exercise by the drag", Layout(ex));
                    }
                    break;
                }
                case "close":
                    ManagementMenu.Instance.CloseAll();
                    yield return Kit.Frames(5);
                    break;
                case "train":
                {
                    Schedule ex = Sched(ExName);
                    if (!r.Require(ex != null && MG("MG1") != null && MG("MG2") != null, "schedule and Gym exist")) yield break;
                    MinionIdentity e1 = Dupe("E1"), e2 = Dupe("E2"), e3 = Dupe("E3");
                    if (!r.Require(e1 != null && e2 != null && e3 != null, "three exercisers")) yield break;
                    Permit(e1); Permit(e2);
                    // E3 may also take the game's Generate Power errand (and hauling): it must never join an occupied wheel.
                    Permit(e3, Db.Get().ChoreTypes.GeneratePower.groups.Select(g => g.Id).Concat(new[] { "Hauling" }).ToArray());
                    yield return PutDupe(e1, L(2, 1), null); yield return PutDupe(e2, L(6, 1), null); yield return PutDupe(e3, L(10, 1), null);
                    TopBattery();
                    SetAll(ex, GymSchedule.ExerciseGroup);
                    var lvl = new[] { e1, e2, e3 }.Select(m => m.GetComponent<AttributeLevels>()).ToArray();
                    int maxOn = 0; string dbl = "";
                    System.Action each = () => { foreach (var m in new[] { e1, e2, e3 }) FillDupe(m); TopBattery(); int n = MaxOnOneWheel(out string d); if (n > maxOn) { maxOn = n; dbl = d; } };
                    yield return RunUntil(() => MG("MG1").worker != null && MG("MG2").worker != null && MG("MG1").GetComponent<Operational>().IsActive && MG("MG2").GetComponent<Operational>().IsActive, 60f, ok, each);
                    o.Append("  ").Append(WheelLine()).Append('\n');
                    if (!r.Check(ok[0], "two Duplicants on the two wheels within 60 s")) yield break;
                    var onWheel = new[] { e1, e2, e3 }.Where(m => Chore(m) == GymSchedule.ExerciseChoreType.Id).ToList();
                    r.Check(onWheel.Count == 2, "two exercise, one does not", string.Join(",", new[] { e1, e2, e3 }.Select(m => m.GetProperName() + ":" + Chore(m)).ToArray()));
                    MinionIdentity runner = onWheel.FirstOrDefault();
                    if (runner == null) yield break;
                    o.Append("  runner ").Append(runner.GetProperName()).Append(" status: ").Append(string.Join(" | ", StatusAll(runner.gameObject).ToArray())).Append('\n');
                    GameObject wheel = runner.GetComponent<ChoreDriver>().GetCurrentChore().target.gameObject;
                    o.Append("  wheel status: ").Append(string.Join(" | ", StatusAll(wheel).ToArray())).Append('\n');
                    r.Check(StatusAll(runner.gameObject).Any(s => s.Contains("Exercising")), "runner shows Exercising");
                    r.Check(StatusAll(wheel).Any(s => s.ToLowerInvariant().Contains("generat") || s.StartsWith("Wattage")), "wheel shows power generation");
                    AttributeLevels rl = runner.GetComponent<AttributeLevels>();
                    AttributeLevel al = rl.GetAttributeLevel(Db.Get().Attributes.Athletics.Id);
                    float xp0 = al.experience; int lv0 = al.level; float t0 = Now;
                    // 30 s with full batteries: the runs go on.
                    bool stayed = true;
                    yield return RunFor(30f, 2, () => { each(); if (MG("MG1").worker == null || MG("MG2").worker == null) stayed = false; });
                    float rate = al.level == lv0 ? (al.experience - xp0) / (Now - t0) : float.NaN;
                    float allDay = TUNING.DUPLICANTSTATS.ATTRIBUTE_LEVELING.ALL_DAY_EXPERIENCE;
                    o.Append("  after 30 s at full battery: ").Append(WheelLine()).Append('\n');
                    o.Append("  Athletics xp/s ").Append(K(rate)).Append(" = ").Append(K(rate / allDay)).Append(" x ALL_DAY_EXPERIENCE (").Append(K(allDay)).Append("); generator W ").Append(K(wheel.GetComponent<Generator>().WattageRating)).Append(" athletics ").Append(K(Db.Get().Attributes.Athletics.Lookup(runner).GetTotalValue())).Append('\n');
                    r.Check(stayed, "both keep running 30 s with full batteries");
                    r.Info("Athletics rate ratio vs ALL_DAY_EXPERIENCE: " + K(rate / allDay) + " (Gym x1.25 expected with learning modifiers aside)");
                    r.Check(maxOn <= 1, "never two Duplicants on one wheel (full battery)", dbl);
                    // Batteries drop: still one per wheel. The game offers its Generate Power errand only on a wheel nobody
                    // runs (ManualGenerator.EnergySim200ms returns early while it is active), so none appears here; gym:mix
                    // covers the errand on a free wheel.
                    maxOn = 0; dbl = "";
                    bool vanillaSeen = false;
                    System.Action drain = () => { foreach (var m in new[] { e1, e2, e3 }) FillDupe(m); Battery b = Obj("BAT").GetComponent<Battery>(); b.joulesAvailable = 0f; if (MG("MG1").chore != null || MG("MG2").chore != null) vanillaSeen = true; int n = MaxOnOneWheel(out string d); if (n > maxOn) { maxOn = n; dbl = d; } };
                    yield return RunFor(20f, 2, drain);
                    o.Append("  drained 20 s: ").Append(WheelLine()).Append('\n');
                    r.Check(!vanillaSeen, "no Generate Power errand while both wheels run, as in the game");
                    r.Check(maxOn <= 1, "never two Duplicants on one wheel (empty battery)", dbl);
                    TopBattery();
                    break;
                }
                case "mix":
                {
                    // The game's Generate Power errand only exists for a wheel nobody runs (EnergySim200ms creates it for an
                    // inactive generator). Phase A: E2 alone on Exercise, E1/E3 on Work with Generate Power permitted, battery
                    // empty -> E1/E3 take the vanilla errand on the free wheel. Phase B: E1 back on Exercise while that runs.
                    Schedule ex = Sched(ExName), wk = Sched(WorkName);
                    if (!r.Require(ex != null && wk != null && MG("MG1") != null, "schedules and Gym exist")) yield break;
                    MinionIdentity e1 = Dupe("E1"), e2 = Dupe("E2"), e3 = Dupe("E3");
                    string[] gp = Db.Get().ChoreTypes.GeneratePower.groups.Select(g => g.Id).ToArray();
                    foreach (var m in new[] { e1, e2, e3 }) m.GetComponent<ChoreDriver>().StopChore();
                    SetAll(ex, GymSchedule.ExerciseGroup); SetAll(wk, groups.Worktime);
                    AssignTo(wk, e1); AssignTo(wk, e3); AssignTo(ex, e2);
                    Permit(e1, gp); Permit(e3, gp); Permit(e2);
                    int maxOn = 0; string dbl = ""; bool vanillaSeen = false, vanillaRun = false;
                    var seen = new HashSet<string>();
                    System.Action drain = () =>
                    {
                        foreach (var m in new[] { e1, e2, e3 }) { FillDupe(m); seen.Add(m.GetProperName() + ":" + Chore(m)); }
                        Obj("BAT").GetComponent<Battery>().joulesAvailable = 0f;
                        if (MG("MG1").chore != null || MG("MG2").chore != null) vanillaSeen = true;
                        if (new[] { e1, e3 }.Any(m => Chore(m) == Db.Get().ChoreTypes.GeneratePower.Id)) vanillaRun = true;
                        int n = MaxOnOneWheel(out string d); if (n > maxOn) { maxOn = n; dbl = d; }
                    };
                    AttributeLevel al = e2.GetComponent<AttributeLevels>().GetAttributeLevel(Db.Get().Attributes.Athletics.Id);
                    float xp0 = -1f, t0 = 0f; int lv0 = al.level;
                    yield return RunUntil(() => Chore(e2) == GymSchedule.ExerciseChoreType.Id && vanillaRun, 60f, ok, drain);
                    o.Append("  phase A: ").Append(WheelLine()).Append('\n');
                    r.Check(vanillaSeen && vanillaRun, "free wheel: game's Generate Power errand appears and a worker runs it");
                    r.Check(Chore(e2) == GymSchedule.ExerciseChoreType.Id, "E2 exercises on the other wheel");
                    xp0 = al.experience; t0 = Now; lv0 = al.level;
                    yield return RunFor(20f, 2, drain);
                    float rate = al.level == lv0 ? (al.experience - xp0) / (Now - t0) : float.NaN;
                    o.Append("  E2 Athletics level ").Append(lv0).Append(" xp/s ").Append(K(rate)).Append(" = ").Append(K(rate / TUNING.DUPLICANTSTATS.ATTRIBUTE_LEVELING.ALL_DAY_EXPERIENCE)).Append(" x ALL_DAY_EXPERIENCE\n");
                    // Phase B: E1 back on the Exercise schedule while the vanilla errand runs on the other wheel.
                    AssignTo(ex, e1); Permit(e1);
                    yield return RunFor(25f, 2, drain);
                    o.Append("  phase B: ").Append(WheelLine()).Append("\n  chores seen: ").Append(string.Join(", ", seen.ToArray())).Append('\n');
                    r.Check(maxOn <= 1, "never two Duplicants on one wheel with the vanilla errand around", dbl);
                    TopBattery();
                    AssignTo(ex, e1); AssignTo(ex, e3); Permit(e3);
                    break;
                }
                case "end":
                {
                    Schedule ex = Sched(ExName);
                    if (!r.Require(ex != null && MG("MG1") != null, "schedule and Gym exist")) yield break;
                    SetAll(ex, groups.Worktime);
                    float t0 = Now;
                    yield return RunUntil(() => MG("MG1").worker == null && MG("MG2").worker == null, 40f, ok, () => { TopBattery(); foreach (string d in new[] { "E1", "E2", "E3" }) FillDupe(Dupe(d)); });
                    o.Append("  shift ended -> wheels free after ").Append(K(Now - t0)).Append(" s: ").Append(WheelLine()).Append('\n');
                    r.Check(ok[0], "runs stop when the Exercise shift ends (battery full)");
                    break;
                }
                case "red":
                {
                    Schedule ex = Sched(ExName);
                    if (!r.Require(ex != null && MG("MG1") != null, "schedule and Gym exist")) yield break;
                    SetAll(ex, GymSchedule.ExerciseGroup);
                    yield return RunUntil(() => MG("MG1").worker != null || MG("MG2").worker != null, 60f, ok, () => { TopBattery(); foreach (string d in new[] { "E1", "E2", "E3" }) FillDupe(Dupe(d)); });
                    if (!r.Check(ok[0], "someone exercising before red alert")) yield break;
                    WorldContainer w = ClusterManager.Instance.GetWorld(labWorld);
                    w.AlertManager.ToggleRedAlert(true);
                    float t0 = Now;
                    yield return RunUntil(() => MG("MG1").worker == null && MG("MG2").worker == null, 20f, ok, () => { TopBattery(); foreach (string d in new[] { "E1", "E2", "E3" }) FillDupe(Dupe(d)); });
                    o.Append("  red alert -> wheels free after ").Append(K(Now - t0)).Append(" s: ").Append(WheelLine()).Append('\n');
                    r.Check(ok[0], "red alert ends the runs");
                    yield return RunFor(5f, 2, TopBattery);
                    r.Check(MG("MG1").worker == null && MG("MG2").worker == null, "nobody restarts during red alert", WheelLine());
                    w.AlertManager.ToggleRedAlert(false);
                    break;
                }
                case "needs":
                {
                    Schedule ex = Sched(ExName);
                    if (!r.Require(ex != null && MG("MG1") != null, "schedule and Gym exist")) yield break;
                    SetAll(ex, GymSchedule.ExerciseGroup);
                    yield return RunUntil(() => MG("MG1").worker != null && MG("MG2").worker != null, 60f, ok, () => { TopBattery(); foreach (string d in new[] { "E1", "E2", "E3" }) FillDupe(Dupe(d)); });
                    if (!r.Check(ok[0], "two exercising before the needs test")) yield break;
                    MinionIdentity a = MG("MG1").worker.GetComponent<MinionIdentity>();
                    AmountInstance bl = Db.Get().Amounts.Bladder.Lookup(a);
                    bl.SetValue(bl.GetMax());
                    var seen = new HashSet<string>();
                    yield return RunUntil(() => Chore(a) != GymSchedule.ExerciseChoreType.Id && Chore(a) != "none", 40f, ok, () => { TopBattery(); bl.SetValue(Math.Max(bl.value, bl.GetMax() * 0.99f)); seen.Add(Chore(a)); });
                    o.Append("  full bladder: ").Append(a.GetProperName()).Append(" chores ").Append(string.Join(",", seen.ToArray())).Append(" now ").Append(Chore(a)).Append('\n');
                    r.Info("full bladder during Exercise: next chore " + Chore(a) + " (left the wheel: " + ok[0] + ")");
                    FillDupe(a);
                    yield return RunFor(5f, 2, TopBattery);
                    MinionIdentity b2 = MG("MG2").worker?.GetComponent<MinionIdentity>() ?? MG("MG1").worker?.GetComponent<MinionIdentity>();
                    if (b2 != null)
                    {
                        AmountInstance cal = Db.Get().Amounts.Calories.Lookup(b2);
                        cal.SetValue(cal.GetMax() * 0.05f);
                        seen.Clear();
                        yield return RunFor(25f, 2, () => { TopBattery(); seen.Add(Chore(b2)); });
                        o.Append("  starving: ").Append(b2.GetProperName()).Append(" chores ").Append(string.Join(",", seen.ToArray())).Append(" status ").Append(string.Join(" | ", StatusAll(b2.gameObject).Take(6).ToArray())).Append('\n');
                        r.Info("starving during Exercise: chores seen " + string.Join(",", seen.ToArray()));
                        FillDupe(b2);
                    }
                    break;
                }
                case "breakall":
                case "fixall":
                {
                    // Batch 13: no Gym anywhere (throwaway session): every Manual Generator also counts as "another generator",
                    // which fails the Gym's (and the Substation's) criteria; fixall removes the mark again.
                    bool brk = p[1] == "breakall";
                    int n = 0;
                    foreach (ManualGenerator g in UnityEngine.Object.FindObjectsOfType<ManualGenerator>())
                    {
                        KPrefabID k = g.GetComponent<KPrefabID>();
                        if (k == null) continue;
                        if (brk) k.AddTag(MoreRooms.OtherGeneratorTag); else k.RemoveTag(MoreRooms.OtherGeneratorTag);
                        Game.Instance.roomProber.TriggerBuildingChangedEvent(Grid.PosToCell(g), k);
                        n++;
                    }
                    yield return RunFor(2f, 2, TopBattery);
                    int gyms = Game.Instance.roomProber.rooms.Count(x => x.roomType == MoreRooms.Gym);
                    o.Append("  ").Append(p[1]).Append(": ").Append(n).Append(" generators; Gym rooms ").Append(gyms).Append("; stations in a Gym ").Append(ExerciseStation.InGym.Count).Append('\n');
                    if (brk) r.Check(gyms == 0 && ExerciseStation.InGym.Count == 0, "no Gym left in the colony");
                    else r.Check(ExerciseStation.InGym.Count > 0, "Gyms back");
                    break;
                }
                case "xp":
                {
                    // Batch 13 (b): Athletics experience of a low-Athletics Duplicant, Exercise in the Gym vs the game's errand on a wheel outside.
                    if (!r.Require(MG("MG1") != null && MG("MG2") != null && Sched(ExName) != null, "Gym and schedules (gym:build, gym:sched)")) yield break;
                    var athl = Db.Get().Attributes.Athletics;
                    var taken = new[] { "E1", "E2", "E3", "H" }.Select(Dupe).Where(x => x != null).ToList();
                    MinionIdentity lo = Kit.Dupes().Where(IsStandard).Where(m => !taken.Contains(m)).OrderBy(m => m.GetComponent<AttributeLevels>().GetLevel(athl)).FirstOrDefault();
                    if (!r.Require(lo != null, "a low-Athletics Duplicant")) yield break;
                    File.WriteAllText(Path.Combine(Dir, "b13lo.txt"), lo.GetProperName());
                    AttributeLevel al = lo.GetComponent<AttributeLevels>().GetAttributeLevel(athl.Id);
                    o.Append("  tester ").Append(lo.GetProperName()).Append(" Athletics level ").Append(al.level).Append(" world ").Append(lo.GetMyWorldId()).Append('\n');
                    if (!r.Require(al.level < 20, "tester below the maximum level")) yield break;
                    Schedule ex = Sched(ExName), wk = EnsureSched(WorkName);
                    SetAll(wk, groups.Worktime);
                    foreach (string d in new[] { "E1", "E2", "E3" }) { AssignTo(wk, Dupe(d)); Permit(Dupe(d)); Dupe(d)?.GetComponent<ChoreDriver>().StopChore(); }
                    SetAll(ex, GymSchedule.ExerciseGroup);
                    AssignTo(ex, lo);
                    Permit(lo);
                    yield return PutDupe(lo, L(5, 1), null);
                    System.Action each = () => { FillDupe(lo); TopBattery(); };
                    yield return RunUntil(() => Chore(lo) == GymSchedule.ExerciseChoreType.Id && lo.GetComponent<WorkerBase>().GetWorkable() is ManualGenerator && lo.GetComponent<WorkerBase>().GetWorkable().GetComponent<Operational>().IsActive, 60f, ok, each);
                    if (!r.Check(ok[0], "tester exercising on a Gym wheel", Chore(lo) + " " + WheelLine())) yield break;
                    float[] rate = new float[2];
                    for (int k = 0; k < 2; k++)
                    {
                        if (k == 1 && p.Length > 2) { r.Info("gym only: " + K(rate[0] * 60f) + " per 60 s"); yield break; }
                        if (k == 1)
                        {
                            GameObject mgo = Ensure("MGO", "ManualGenerator", L(40, 1), o), bato = Ensure("BATO", "Battery", L(44, 1), o);
                            yield return Kit.Frames(3);
                            if (Grid.Objects[mgo.GetComponent<Building>().GetPowerOutputCell(), (int)ObjectLayer.Wire] == null)
                                yield return DragAt("Wire", CellPath(mgo.GetComponent<Building>().GetPowerOutputCell(), Grid.PosToCell(bato)));
                            SetAll(ex, groups.Worktime);
                            Permit(lo, Db.Get().ChoreTypes.GeneratePower.groups.Select(g => g.Id).ToArray());
                            yield return PutDupe(lo, L(38, 1), null);
                            Battery bo = bato.GetComponent<Battery>();
                            each = () => { FillDupe(lo); TopBattery(); bo.joulesAvailable = 0f; };
                            yield return RunUntil(() => mgo.GetComponent<ManualGenerator>().worker == lo.GetComponent<WorkerBase>() && mgo.GetComponent<Operational>().IsActive, 90f, ok, each);
                            Room orm = Game.Instance.roomProber.GetRoomOfGameObject(mgo);
                            if (!r.Check(ok[0], "tester on the outside wheel (game's Generate Power errand)", Chore(lo) + " room " + (orm?.roomType?.Id ?? "none"))) yield break;
                            o.Append("  outside wheel room: ").Append(orm?.roomType?.Id ?? "none").Append(" chore ").Append(Chore(lo)).Append('\n');
                        }
                        float sum = 0f, tSum = 0f, prevXp = al.experience, prevT = Now; int prevLvl = al.level;
                        Workable w0 = lo.GetComponent<WorkerBase>().GetWorkable();
                        yield return RunFor(40f, 2, () =>
                        {
                            each();
                            bool working = lo.GetComponent<WorkerBase>().GetWorkable() == w0 && w0 != null;
                            if (al.level == prevLvl && working) { sum += al.experience - prevXp; tSum += Now - prevT; }
                            prevXp = al.experience; prevLvl = al.level; prevT = Now;
                        });
                        rate[k] = tSum > 0 ? sum / tSum : float.NaN;
                        o.Append("  ").Append(k == 0 ? "Exercise in the Gym" : "game's errand outside a Gym").Append(": ").Append(K(sum)).Append(" xp over ").Append(K(tSum)).Append(" s = ").Append(K(rate[k] * 60f)).Append(" per 60 s (level ").Append(al.level).Append(")\n");
                    }
                    o.Append("  ratio ").Append(K(rate[0] / rate[1])).Append('\n');
                    r.Check(Mathf.Abs(rate[0] / rate[1] - 1.25f) < 0.03f, "Exercise in a Gym: Athletics experience x1.25", K(rate[0] / rate[1]));
                    Permit(lo);
                    break;
                }
                case "xpdirect":
                {
                    // Batch 13: the tester's Athletics per 60 s of work driven tick by tick (paused, 0.2 s), Gym wheel MG1 vs outside MGO, twice each.
                    if (!r.Require(MG("MG1") != null && Obj("MGO") != null && File.Exists(Path.Combine(Dir, "b13lo.txt")), "MG1, MGO and tester (gym:xp)")) yield break;
                    string nm = File.ReadAllText(Path.Combine(Dir, "b13lo.txt"));
                    MinionIdentity lo = Kit.Dupes().FirstOrDefault(m => m.GetProperName() == nm);
                    if (!r.Require(lo != null, "tester")) yield break;
                    Kit.Pause();
                    AttributeLevel al = lo.GetComponent<AttributeLevels>().GetAttributeLevel(Db.Get().Attributes.Athletics.Id);
                    var res = new List<string>();
                    float[] sums = new float[2];
                    foreach (string k in new[] { "MG1", "MGO", "MG1", "MGO" })
                    {
                        Workable w = Obj(k).GetComponent<ManualGenerator>();
                        yield return PutDupe(lo, k == "MG1" ? L(5, 1) : L(38, 1), null);
                        lo.GetComponent<ChoreDriver>().StopChore();
                        WorkerBase worker = lo.GetComponent<WorkerBase>();
                        float sum = 0f; int ticks = 0;
                        worker.StartWork(new WorkerBase.StartWorkInfo(w));
                        for (int i = 0; i < 300; i++)
                        {
                            if (worker.GetWorkable() == null) worker.StartWork(new WorkerBase.StartWorkInfo(w));
                            float x0 = al.experience; int l0 = al.level;
                            worker.Work(0.2f);
                            if (worker.GetState() == WorkerBase.State.PendingCompletion || worker.GetState() == WorkerBase.State.Completing) ((StandardWorker)worker).CompleteWork();
                            if (al.level == l0) { sum += al.experience - x0; ticks++; }
                        }
                        if (worker.GetWorkable() != null) worker.StopWork();
                        float per60 = ticks > 0 ? sum / (ticks * 0.2f) * 60f : float.NaN;
                        sums[k == "MG1" ? 0 : 1] += per60 / 2f;
                        res.Add(k + " (" + (Game.Instance.roomProber.GetRoomOfGameObject(w.gameObject)?.roomType?.Id ?? "no room") + ") " + K(per60) + "/60s");
                        yield return Kit.Frames(2);
                    }
                    o.Append("  ").Append(nm).Append(" level ").Append(al.level).Append(": ").Append(string.Join("; ", res.ToArray())).Append("; ratio ").Append(K(sums[0] / sums[1])).Append('\n');
                    r.Check(Mathf.Abs(sums[0] / sums[1] - 1.25f) < 0.02f, "Gym wheel x1.25 Athletics (tick-driven)", K(sums[0] / sums[1]));
                    break;
                }
                case "toilet":
                {
                    // Batch 13 (c): a full bladder during Exercise; a reachable Outhouse in the main room.
                    if (!r.Require(MG("MG1") != null && Sched(ExName) != null && File.Exists(Path.Combine(Dir, "b13lo.txt")), "Gym, schedule and tester (gym:xp)")) yield break;
                    string nm = File.ReadAllText(Path.Combine(Dir, "b13lo.txt"));
                    MinionIdentity lo = Kit.Dupes().FirstOrDefault(m => m.GetProperName() == nm);
                    if (!r.Require(lo != null, "tester")) yield break;
                    GameObject oh = Ensure("OUT", "Outhouse", L(48, 1), o);
                    yield return Kit.Frames(3);
                    Storage ost = oh.GetComponent<Storage>();
                    if (ost.GetMassAvailable(SimHashes.Dirt) < 100f) ost.Store(SpawnKg(SimHashes.Dirt, Grid.PosToCell(oh), 200f), true);
                    ToiletWorkableUse use = oh.GetComponent<ToiletWorkableUse>();
                    int used0 = use.timesUsed;
                    Schedule ex = Sched(ExName);
                    SetAll(ex, GymSchedule.ExerciseGroup);
                    AssignTo(ex, lo);
                    Permit(lo);
                    yield return PutDupe(lo, L(5, 1), null);
                    yield return RunUntil(() => Chore(lo) == GymSchedule.ExerciseChoreType.Id && lo.GetComponent<WorkerBase>().GetWorkable() is ManualGenerator, 60f, ok, () => { FillDupe(lo); TopBattery(); });
                    if (!r.Check(ok[0], "tester exercising before the bladder test")) yield break;
                    AmountInstance bl = Db.Get().Amounts.Bladder.Lookup(lo);
                    bl.SetValue(bl.GetMax());
                    var seen = new List<string>();
                    float t0 = Now;
                    System.Action each = () =>
                    {
                        TopBattery();
                        Db.Get().Amounts.Calories.Lookup(lo).SetValue(Db.Get().Amounts.Calories.Lookup(lo).GetMax());
                        Db.Get().Amounts.Stamina.Lookup(lo).SetValue(Db.Get().Amounts.Stamina.Lookup(lo).GetMax());
                        string c = Chore(lo);
                        if (seen.Count == 0 || seen[seen.Count - 1] != c) seen.Add(c + "@" + K(Now - t0));
                    };
                    yield return RunUntil(() => use.timesUsed > used0, 90f, ok, each);
                    yield return RunFor(10f, 2, each);
                    o.Append("  full bladder at t=0: chores ").Append(string.Join(" -> ", seen.ToArray())).Append("; Outhouse uses ").Append(used0).Append(" -> ").Append(use.timesUsed).Append("; bladder now ").Append(K(bl.value)).Append("; now ").Append(Chore(lo)).Append('\n');
                    r.Check(ok[0], "the exerciser left the wheel and used the toilet");
                    r.Info("back on the wheel after: " + (Chore(lo) == GymSchedule.ExerciseChoreType.Id));
                    break;
                }
                case "opt":
                case "room":
                {
                    // 1.7: option (gym:opt) or the Gym room (gym:room) off in game, mid-run.
                    Schedule ex = Sched(ExName);
                    if (!r.Require(ex != null && MG("MG1") != null, "schedule and Gym exist")) yield break;
                    SetAll(ex, GymSchedule.ExerciseGroup);
                    yield return RunUntil(() => MG("MG1").worker != null || MG("MG2").worker != null, 60f, ok, () => { TopBattery(); foreach (string d in new[] { "E1", "E2", "E3" }) FillDupe(Dupe(d)); });
                    if (!r.Check(ok[0], "someone exercising before the switch")) yield break;
                    string prop = p[1] == "opt" ? "GymSchedule" : "MoreRoomsGym";
                    SetOpt(prop + "=False", o);
                    float t0 = Now;
                    yield return RunUntil(() => MG("MG1").worker == null && MG("MG2").worker == null, 40f, ok, () => { TopBattery(); foreach (string d in new[] { "E1", "E2", "E3" }) FillDupe(Dupe(d)); });
                    o.Append("  ").Append(prop).Append(" off -> wheels free after ").Append(K(Now - t0)).Append(" s: ").Append(WheelLine()).Append(" offered=").Append(GymSchedule.Offered()).Append('\n');
                    r.Check(ok[0], prop + " off: a Duplicant on a wheel stops (full battery)");
                    yield return RunFor(10f, 2, () => { TopBattery(); foreach (string d in new[] { "E1", "E2", "E3" }) FillDupe(Dupe(d)); });
                    r.Check(new[] { "E1", "E2", "E3" }.All(d => Chore(Dupe(d)) != GymSchedule.ExerciseChoreType.Id), prop + " off: nobody takes Exercise", WheelLine());
                    ManagementMenu.Instance.OpenSchedule();
                    yield return Kit.RealSeconds(1f);
                    ScheduleScreenEntry entry = ScheduleScreen.Instance.scheduleEntries.FirstOrDefault(en => en != null && en.schedule == ex);
                    GameObject btn = entry != null && entry.paintButtons.TryGetValue(GymSchedule.ExerciseGroup.Id, out GameObject b0) ? b0 : null;
                    r.Check(btn != null && !btn.activeSelf, prop + " off: Exercise button hidden after reopening the screen");
                    var bb = entry?.blockButtonsByTimetableRow[entry.timetableRows[0]][0];
                    string btip = bb?.toolTip != null && bb.toolTip.multiStringCount > 0 ? ToolkitProbe.Ui.StripTags(bb.toolTip.GetMultiString(0)) : "-";
                    o.Append("  block tooltip while off: ").Append(btip.Replace("\n", " / ")).Append('\n');
                    r.Check(btip.Contains("turned off"), prop + " off: Exercise block tooltip says the shift is off (Work)", btip);
                    ManagementMenu.Instance.CloseAll();
                    yield return Kit.Frames(3);
                    SetOpt(prop + "=True", o);
                    yield return RunUntil(() => MG("MG1").worker != null || MG("MG2").worker != null, 60f, ok, () => { TopBattery(); foreach (string d in new[] { "E1", "E2", "E3" }) FillDupe(Dupe(d)); });
                    r.Check(ok[0], prop + " back on: exercise resumes", WheelLine());
                    break;
                }
                case "dup":
                {
                    // 1.8: a duplicate with an added timetable row and a rotated row; layouts recorded for after the reload.
                    Schedule ex = Sched(ExName);
                    if (!r.Require(ex != null, "schedule exists")) yield break;
                    for (int i = 0; i < 24; i++) ex.SetBlockGroup(i, i == 2 || i == 3 || i == 10 ? GymSchedule.ExerciseGroup : i >= 20 ? groups.Sleep : groups.Worktime);
                    Schedule copy = ScheduleManager.Instance.GetSchedules().FirstOrDefault(s => s.name.EndsWith(ExName) && s != ex) ?? ScheduleManager.Instance.DuplicateSchedule(ex);
                    if (copy.GetBlocks().Count == 24) copy.AddTimetable(ex.GetBlocks().Select(b => new ScheduleBlock(b.name, b.GroupId)).ToList());
                    copy.RotateBlocks(false, 1);
                    copy.SetBlockGroup(30, GymSchedule.ExerciseGroup);
                    var lines = new List<string>();
                    foreach (Schedule s in ScheduleManager.Instance.GetSchedules()) lines.Add(s.name + "=" + Layout(s));
                    File.WriteAllLines(SchedFile, lines.ToArray());
                    o.Append("  ").Append(string.Join("\n  ", lines.Where(l => l.Contains("B11")).ToArray())).Append('\n');
                    r.Check(Layout(copy).Count(ch => ch == 'X') == 7, "copy holds 7 Exercise hours over two rows", Layout(copy));
                    break;
                }
                case "savecheck":
                {
                    // Save to a throwaway file: the in-memory blocks are Exercise again afterwards and the list is filled.
                    int before = ExerciseCount();
                    string path = SaveDir + (p.Length > 2 ? p[2] : "B11_gym") + ".sav";
                    string res = SaveLoader.Instance.Save(path, false, false);
                    int after = ExerciseCount();
                    int listed = GymScheduleData.Instance == null ? -1 : GymScheduleData.Instance.Count;
                    o.Append("  saved ").Append(res).Append(": exercise blocks before ").Append(before).Append(" after ").Append(after).Append(", GymScheduleData ").Append(listed).Append('\n');
                    r.Check(before > 0 && after == before, "Exercise blocks back in memory after the save");
                    r.Check(listed == before, "GymScheduleData lists every Exercise hour", listed + " vs " + before);
                    break;
                }
                case "verify":
                {
                    if (!r.Require(File.Exists(SchedFile), "recorded layouts")) yield break;
                    int bad = 0, n = 0;
                    foreach (string line in File.ReadAllLines(SchedFile))
                    {
                        int eq = line.LastIndexOf('=');
                        string name = line.Substring(0, eq), want = line.Substring(eq + 1);
                        Schedule s = Sched(name);
                        string have = Layout(s);
                        n++;
                        if (have != want) { bad++; o.Append("  MISMATCH ").Append(name).Append("\n    saved  ").Append(want).Append("\n    loaded ").Append(have).Append('\n'); }
                        else if (name.Contains("B11")) o.Append("  ok ").Append(name).Append(' ').Append(have).Append('\n');
                    }
                    r.Check(bad == 0, "every schedule loads with its Exercise hours on the same hours (" + n + " schedules)");
                    int unassigned = Kit.Dupes().Count(m => ScheduleManager.Instance.GetSchedule(m.GetComponent<Schedulable>()) == null);
                    r.Check(unassigned == 0, "every Duplicant has a schedule", unassigned + " without");
                    r.Check(GymScheduleData.Instance != null && GymScheduleData.Instance.Count == 0, "GymScheduleData emptied after the restore", GymScheduleData.Instance?.Count.ToString());
                    break;
                }
                default: r.Check(false, "known gym step " + p[1]); break;
            }
        }

        // ================================================================== BuildableVacillator

        private static GeneShuffler Shuf(string k) => Obj(k)?.GetComponent<GeneShuffler>();

        private static string VacLine(string k)
        {
            GeneShuffler s = Shuf(k);
            if (s == null) return k + " missing";
            var kbac = s.GetComponent<KBatchedAnimController>();
            return k + " consumed=" + s.IsConsumed + " rechargeReq=" + s.RechargeRequested + " state=" + s.geneShufflerSMI.GetCurrentState()?.name + " anim=" + kbac.currentAnim + " canAssign=" + s.assignable.CanBeAssigned
                + " assignee=" + (s.assignable.assignee == null ? "-" : s.assignable.assignee.GetProperName()) + " deliveryPaused=" + s.delivery.IsPaused + " stored=" + s.storage.items.Count;
        }

        private static string RuinLine(GeneShuffler s) => "consumed=" + s.IsConsumed + " state=" + s.geneShufflerSMI?.GetCurrentState()?.name + " working=" + s.IsWorking
            + " assignee=" + (s.assignable.assignee == null ? "-" : s.assignable.assignee.GetProperName()) + " deconstructable=" + (s.GetComponent<Deconstructable>() != null) + " chargeReturn=" + (s.GetComponent<VacillatorChargeReturn>() != null);

        private static int RechargesLoose() => Components.Pickupables.Items.Count(pk => pk != null && pk.storage == null && pk.KPrefabID.PrefabTag == GeneShufflerRechargeConfig.tag && InLab(Grid.PosToCell(pk)));

        private static List<InfoDialogScreen> Dialogs() => UnityEngine.Object.FindObjectsOfType<InfoDialogScreen>().Where(d => d != null && d.isActiveAndEnabled).ToList();

        private static string CloseDialogs()
        {
            var sb = new StringBuilder();
            foreach (InfoDialogScreen d in Dialogs()) { sb.Append(string.Join(" / ", Kit.Texts(d.gameObject).ToArray())).Append(" || "); d.Deactivate(); }
            return sb.ToString();
        }

        private static readonly string[] ShufTraits = { "Regeneration", "DeeperDiversLungs", "SunnyDisposition", "RockCrusher" };

        private static IEnumerator Vac(string[] p, StringBuilder o, Report r)
        {
            bool[] ok = new bool[1];
            string id = BuildableVacillatorConfig.ID;
            switch (p[1])
            {
                case "menu":
                {
                    BuildingDef def = Assets.GetBuildingDef(id);
                    if (!r.Require(def != null, "def registered")) yield break;
                    var info = TUNING.BUILDINGS.PLANORDER.FirstOrDefault(pi => pi.category == new HashedString("Equipment"));
                    var ids = info.buildingAndSubcategoryData.Select(kv => kv.Key).ToList();
                    int a = ids.IndexOf("ResetSkillsStation"), b = ids.IndexOf(id);
                    o.Append("  Equipment menu: ...").Append(string.Join(",", ids.Skip(Math.Max(0, a - 1)).Take(4).ToArray())).Append(" (subcat ").Append(b >= 0 ? info.buildingAndSubcategoryData[b].Value : "-").Append(")\n");
                    r.Check(b == a + 1, "in the Stations menu right after the Skill Scrubber", a + "/" + b);
                    Tech tech = Db.Get().Techs.TryGet("MedicineIV");
                    r.Check(tech != null && tech.unlockedItemIDs.Contains(id), "unlocked by MedicineIV (" + tech?.Name + ")");
                    o.Append("  name '").Append(ToolkitProbe.Ui.StripTags(def.Name)).Append("' desc '").Append(ToolkitProbe.Ui.StripTags(def.Desc)).Append("' effect '").Append(ToolkitProbe.Ui.StripTags(def.Effect).Replace("\n", " / ")).Append("'\n");
                    o.Append("  size ").Append(def.WidthInCells).Append('x').Append(def.HeightInCells).Append(" materials ").Append(string.Join(",", def.MaterialCategory)).Append(" mass ").Append(string.Join(",", def.Mass.Select(K).ToArray())).Append(" show=").Append(def.ShowInBuildMenu).Append(" deprecated=").Append(def.Deprecated).Append('\n');
                    r.Check(!def.Name.Contains("MISSING") && !def.Desc.Contains("MISSING") && !def.Effect.Contains("MISSING") && def.Effect.Contains("charge"), "name/description/effect texts present");
                    r.Check(def.WidthInCells == 4 && def.HeightInCells == 3 && def.Mass.SequenceEqual(new[] { 800f, 400f, 100f }), "4x3, 800/400/100 kg");
                    GameObject pf = Assets.GetPrefab(id);
                    r.Check(pf.GetComponent<GeneShuffler>().IsConsumed, "prefab built empty (IsConsumed)");
                    Sprite ui = Def.GetUISprite(pf).first;
                    o.Append("  ui sprite ").Append(ui == null ? "null" : ui.name).Append('\n');
                    break;
                }
                case "hold":
                {
                    BuildingDef def = Assets.GetBuildingDef(id);
                    int cell = L(25, 1);
                    Kit.Deselect();
                    CameraController.Instance.SnapTo(new Vector3(labX + 25, labY + 3, CameraController.Instance.transform.position.z), 7f);
                    yield return Kit.Frames(5);
                    BuildTool.Instance.Activate(def, def.DefaultElements().ToArray());
                    Vector3 sp = Kit.ScreenOf(Grid.CellToPosCCC(cell, Grid.SceneLayer.Move));
                    yield return ToolkitProbe.VirtualInput.RunSequence(new[] { "move:" + K(sp.x) + ":" + K(sp.y), "wait:10" }, new StringBuilder());
                    o.Append("  holding the build tool at ").Append(K(sp.x)).Append(',').Append(K(sp.y)).Append(" (screenshot now, then vac:site)\n");
                    break;
                }
                case "site":
                {
                    // Through PlayerController: deactivating the tool by itself left PlayerController calling BuildTool.OnMouseMove (NRE, crash screen).
                    PlayerController.Instance.ActivateTool(SelectTool.Instance);
                    yield return ToolkitProbe.VirtualInput.RunSequence(new[] { "release" }, new StringBuilder());
                    BuildingDef def = Assets.GetBuildingDef(id);
                    GameObject site = def.TryPlace(null, Grid.CellToPosCBC(L(25, 1), Grid.SceneLayer.Building), Orientation.Neutral, def.DefaultElements().ToArray());
                    yield return Kit.Frames(10);
                    r.Check(site != null, "construction site placed");
                    if (site != null)
                    {
                        Put("SITE", site);
                        o.Append("  site anim ").Append(site.GetComponent<KBatchedAnimController>()?.currentAnim).Append(" files ").Append(string.Join(",", site.GetComponent<KBatchedAnimController>().AnimFiles.Select(f => f.name).ToArray())).Append('\n');
                    }
                    CameraController.Instance.SnapTo(new Vector3(labX + 25, labY + 3, CameraController.Instance.transform.position.z), 7f);
                    yield return Kit.Frames(5);
                    break;
                }
                case "build":
                {
                    GameObject site = Obj("SITE");
                    if (site != null) { Util.KDestroyGameObject(site); yield return Kit.Frames(3); }
                    GameObject v = Ensure("V1", id, L(19, 1), o);
                    if (!r.Require(v != null, "Vacillator built")) yield break;
                    yield return RunFor(2f);
                    o.Append("  ").Append(VacLine("V1")).Append('\n');
                    GeneShuffler s = Shuf("V1");
                    r.Check(s.IsConsumed, "built empty");
                    r.Check(s.GetComponent<KBatchedAnimController>().currentAnim == "off", "off animation");
                    r.Check(!s.assignable.CanBeAssigned, "cannot be assigned while empty");
                    Kit.Select(v);
                    yield return Kit.Frames(8);
                    var ss = Kit.SideScreen<GeneShufflerSideScreen>();
                    string txt = ss == null ? "no side screen" : string.Join(" / ", Kit.Texts(ss.gameObject).ToArray());
                    o.Append("  side screen: ").Append(txt).Append(" | sidescreens ").Append(string.Join(",", Kit.SideScreens().Select(x => x.GetType().Name).ToArray())).Append('\n');
                    r.Check(ss != null && txt.ToLowerInvariant().Contains("charge"), "side screen talks about charges");
                    r.Check(Kit.SideScreen<AssignableSideScreen>() == null || !Kit.SideScreen<AssignableSideScreen>().gameObject.activeInHierarchy, "no Assign panel while empty");
                    o.Append("  status: ").Append(string.Join(" | ", StatusAll(v).ToArray())).Append('\n');
                    break;
                }
                case "charge":
                {
                    GeneShuffler s = Shuf("V1");
                    if (!r.Require(s != null, "V1 exists")) yield break;
                    MinionIdentity h = Dupe("H");
                    Permit(h, Db.Get().ChoreTypes.MachineFetch.groups.Select(g => g.Id).Concat(new[] { "Hauling" }).ToArray());
                    yield return PutDupe(h, L(28, 1), null);
                    s.RequestRecharge(true);
                    Spawn(GeneShufflerRechargeConfig.ID, L(33, 1));
                    var states = new List<string>();
                    yield return RunUntil(() => !s.IsConsumed && s.geneShufflerSMI.GetCurrentState() == s.geneShufflerSMI.sm.idle, 120f, ok, () =>
                    {
                        string st = s.geneShufflerSMI.GetCurrentState()?.name;
                        if (states.Count == 0 || states[states.Count - 1] != st) states.Add(st);
                        FillDupe(h);
                    });
                    o.Append("  states: ").Append(string.Join(" -> ", states.ToArray())).Append("; ").Append(VacLine("V1")).Append('\n');
                    r.Check(ok[0], "recharge delivered by a Duplicant, building charged and idle");
                    r.Check(states.Any(x => x != null && x.Contains("recharging")), "recharging state seen");
                    r.Check(s.GetComponent<KBatchedAnimController>().currentAnim == "on", "on animation");
                    Permit(h);
                    break;
                }
                case "use":
                {
                    string vk = p.Length > 2 ? p[2] : "V1";
                    GeneShuffler s = Shuf(vk);
                    MinionIdentity e1 = Dupe("E1");
                    if (!r.Require(s != null && !s.IsConsumed && e1 != null, "Vacillator charged, E1 present")) yield break;
                    Schedule ex = Sched(ExName);
                    if (ex != null) SetAll(ex, Db.Get().ScheduleGroups.Worktime);
                    yield return PutDupe(e1, L(23, 1), null);
                    var traits = e1.GetComponent<Traits>();
                    File.WriteAllText(Path.Combine(Dir, "b11traits.txt"), string.Join(",", ShufTraits.Where(t => traits.HasTrait(t)).ToArray()));
                    Permit(e1, Db.Get().ChoreTypes.GeneShuffle.groups.Select(g => g.Id).ToArray());
                    yield return RunUntil(() => s.IsWorking && s.geneShufflerSMI.GetCurrentState() == s.geneShufflerSMI.sm.working.loop, 90f, ok, () => FillDupe(e1));
                    o.Append("  ").Append(VacLine(vk)).Append(" E1 chore ").Append(Chore(e1)).Append('\n');
                    r.Check(ok[0], "assigned Duplicant walks over and starts the neural process");
                    Kit.Deselect();
                    CameraController.Instance.SnapTo(new Vector3(s.transform.position.x + 0.5f, labY + 2.5f, CameraController.Instance.transform.position.z), 5f);
                    yield return Kit.Frames(8);
                    break;
                }
                case "finish":
                {
                    string vk = p.Length > 2 ? p[2] : "V1";
                    GeneShuffler s = Shuf(vk);
                    MinionIdentity e1 = Dupe("E1");
                    if (!r.Require(s != null && e1 != null, "V1 and E1")) yield break;
                    yield return RunUntil(() => s.WorkComplete, 30f, ok, () => FillDupe(e1));
                    r.Check(ok[0], "working loop reaches 'complete'");
                    var traits = e1.GetComponent<Traits>();
                    string before = File.Exists(Path.Combine(Dir, "b11traits.txt")) ? File.ReadAllText(Path.Combine(Dir, "b11traits.txt")) : "";
                    s.SetWorkTime(0f);
                    yield return RunUntil(() => s.IsConsumed && !s.IsWorking, 20f, ok, () => FillDupe(e1));
                    yield return Kit.Frames(5);
                    string after = string.Join(",", ShufTraits.Where(t => traits.HasTrait(t)).ToArray());
                    int added = after.Split(',').Count(x => x.Length > 0) - before.Split(',').Count(x => x.Length > 0);
                    o.Append("  traits before [").Append(before).Append("] after [").Append(after).Append("]; dialog: ").Append(CloseDialogs()).Append('\n');
                    yield return RunFor(3f);
                    o.Append("  ").Append(VacLine(vk)).Append('\n');
                    r.Check(added == 1, "exactly one trait added", added.ToString());
                    r.Check(s.IsConsumed && s.GetComponent<KBatchedAnimController>().currentAnim == "off", "building back to empty ('off')");
                    break;
                }
                case "full":
                {
                    string vk = p.Length > 2 ? p[2] : "V1";
                    GeneShuffler s = Shuf(vk);
                    MinionIdentity e2 = Dupe("E2");
                    if (!r.Require(s != null && e2 != null, "V1 and E2")) yield break;
                    var traits = e2.GetComponent<Traits>();
                    foreach (string t in ShufTraits) if (!traits.HasTrait(t)) traits.Add(Db.Get().traits.Get(t));
                    // Charge it directly (the delivery route was tested in vac:charge).
                    if (s.IsConsumed) { s.storage.Store(Spawn(GeneShufflerRechargeConfig.ID, Grid.PosToCell(s)), true); }
                    yield return RunUntil(() => !s.IsConsumed && s.geneShufflerSMI.GetCurrentState() == s.geneShufflerSMI.sm.idle, 20f, ok);
                    if (!r.Check(ok[0], "V1 charged again", VacLine(vk))) yield break;
                    Schedule ex = Sched(ExName);
                    if (ex != null) SetAll(ex, Db.Get().ScheduleGroups.Worktime);
                    yield return PutDupe(e2, L(23, 1), null);
                    Permit(e2, Db.Get().ChoreTypes.GeneShuffle.groups.Select(g => g.Id).ToArray());
                    yield return RunUntil(() => s.WorkComplete, 90f, ok, () => FillDupe(e2));
                    if (!r.Check(ok[0], "E2 (all four traits) runs the process")) yield break;
                    s.SetWorkTime(0f);
                    yield return RunUntil(() => !s.IsWorking, 20f, ok, () => FillDupe(e2));
                    yield return Kit.Frames(5);
                    string dlg = CloseDialogs();
                    o.Append("  dialog: ").Append(dlg).Append("; ").Append(VacLine(vk)).Append('\n');
                    r.Check(dlg.Length > 0, "a dialog is shown (text above)", dlg);
                    yield return RunFor(3f);
                    r.Check(!s.IsConsumed, "building stays charged after the failure", VacLine(vk));
                    break;
                }
                case "decon":
                {
                    // Charged (V1 after vac:full) -> exactly one recharge; empty -> none; recharge requested, not delivered -> none.
                    GeneShuffler s = Shuf("V1");
                    if (!r.Require(s != null && !s.IsConsumed, "V1 charged (run vac:full first)", VacLine("V1"))) yield break;
                    foreach (Pickupable pk in Components.Pickupables.Items.ToList())
                        if (pk != null && pk.storage == null && pk.KPrefabID.PrefabTag == GeneShufflerRechargeConfig.tag && InLab(Grid.PosToCell(pk))) Util.KDestroyGameObject(pk.gameObject);
                    yield return Kit.Frames(2);
                    var before = new HashSet<int>(Components.Pickupables.Items.Where(pk => pk != null && InLab(Grid.PosToCell(pk))).Select(pk => pk.GetInstanceID()));
                    s.GetComponent<Deconstructable>().OnCompleteWork(null);
                    yield return RunFor(2f);
                    var drops = Components.Pickupables.Items.Where(pk => pk != null && pk.storage == null && InLab(Grid.PosToCell(pk)) && !before.Contains(pk.GetInstanceID()) && pk.GetComponent<MinionIdentity>() == null).ToList();
                    o.Append("  charged decon drops: ").Append(string.Join(", ", drops.Select(pk => pk.KPrefabID.PrefabTag.Name + " " + K(pk.PrimaryElement.Mass)).ToArray())).Append('\n');
                    r.Check(drops.Count(pk => pk.KPrefabID.PrefabTag == GeneShufflerRechargeConfig.tag) == 1, "charged: exactly one Vacillator Recharge dropped");
                    r.Check(drops.Any(pk => pk.PrimaryElement.ElementID == SimHashes.Steel) && drops.Any(pk => pk.PrimaryElement.ElementID == SimHashes.Diamond), "charged: building materials dropped");
                    foreach (Pickupable pk in drops) Util.KDestroyGameObject(pk.gameObject);
                    // Empty one.
                    GameObject v2 = Build(id, L(19, 1), o);
                    yield return RunFor(1f);
                    v2.GetComponent<Deconstructable>().OnCompleteWork(null);
                    yield return RunFor(2f);
                    int n2 = RechargesLoose();
                    o.Append("  empty decon: recharges loose ").Append(n2).Append('\n');
                    r.Check(n2 == 0, "empty: no recharge");
                    // Recharge requested, never delivered.
                    GameObject v3 = Build(id, L(19, 1), o);
                    yield return RunFor(1f);
                    v3.GetComponent<GeneShuffler>().RequestRecharge(true);
                    yield return RunFor(1f);
                    v3.GetComponent<Deconstructable>().OnCompleteWork(null);
                    yield return RunFor(2f);
                    int n3 = RechargesLoose();
                    r.Check(n3 == 0, "recharge requested but not delivered: nothing extra", n3.ToString());
                    foreach (Pickupable pk in Components.Pickupables.Items.ToList())
                        if (pk != null && pk.storage == null && pk.GetComponent<MinionIdentity>() == null && InLab(Grid.PosToCell(pk)) && Grid.CellToXY(Grid.PosToCell(pk)).x - labX >= 16) Util.KDestroyGameObject(pk.gameObject);
                    break;
                }
                case "ruin":
                {
                    var ruins = Components.BuildingCompletes.Items.Count(b => b != null && b.PrefabID().Name == "GeneShuffler");
                    var list = new List<GeneShuffler>();
                    foreach (KPrefabID k in UnityEngine.Object.FindObjectsOfType<KPrefabID>()) if (k != null && k.PrefabTag.Name == "GeneShuffler") list.Add(k.GetComponent<GeneShuffler>());
                    o.Append("  ruins found: ").Append(list.Count).Append('\n');
                    foreach (GeneShuffler g in list.Take(6))
                        o.Append("    world ").Append(g.GetMyWorldId()).Append(" consumed=").Append(g.IsConsumed).Append(" state=").Append(g.geneShufflerSMI?.GetCurrentState()?.name).Append(" deconstructable=").Append(g.GetComponent<Deconstructable>() != null).Append(" demolishable=").Append(g.GetComponent<Demolishable>() != null).Append(" chargeReturn=").Append(g.GetComponent<VacillatorChargeReturn>() != null).Append('\n');
                    r.Check(list.All(g => g.GetComponent<Deconstructable>() == null && g.GetComponent<VacillatorChargeReturn>() == null), "ruins untouched: no Deconstructable, no charge-return component");
                    if (list.Count == 0) r.Info("no ruin on this map: ruin checks not possible");
                    break;
                }
                case "direct":
                {
                    // Batch 13: charge V1 directly (the delivery route was tested in batch 11).
                    GeneShuffler s = Shuf("V1");
                    if (!r.Require(s != null, "V1 exists (vac:build)")) yield break;
                    if (s.IsConsumed) s.storage.Store(Spawn(GeneShufflerRechargeConfig.ID, Grid.PosToCell(s)), true);
                    yield return RunUntil(() => !s.IsConsumed && s.geneShufflerSMI.GetCurrentState() == s.geneShufflerSMI.sm.idle, 20f, ok);
                    o.Append("  ").Append(VacLine("V1")).Append('\n');
                    r.Check(ok[0], "V1 charged and idle");
                    break;
                }
                case "ruinuse":
                {
                    // Batch 13: a map ruin used once: pre-charged, no Deconstruct, gives a trait.
                    GeneShuffler ruin = null;
                    foreach (KPrefabID k in UnityEngine.Object.FindObjectsOfType<KPrefabID>())
                        if (k != null && k.PrefabTag.Name == "GeneShuffler" && !k.GetComponent<GeneShuffler>().IsConsumed) { ruin = k.GetComponent<GeneShuffler>(); break; }
                    if (!r.Require(ruin != null, "a charged map ruin (GeneShuffler)")) yield break;
                    MinionIdentity u = Dupe("E2");
                    if (!r.Require(u != null, "E2 present")) yield break;
                    o.Append("  ruin world ").Append(ruin.GetMyWorldId()).Append(" cell ").Append(Grid.PosToCell(ruin)).Append(" ").Append(RuinLine(ruin)).Append('\n');
                    r.Check(!ruin.IsConsumed, "ruin pre-charged");
                    r.Check(ruin.GetComponent<Deconstructable>() == null, "ruin has no Deconstructable (no Deconstruct button)");
                    int cell = Grid.PosToCell(ruin);
                    int prev = u.GetMyWorldId();
                    u.GetComponent<ChoreDriver>().StopChore();
                    u.GetComponent<Navigator>().Stop();
                    u.transform.SetPosition(Grid.CellToPos(cell, CellAlignment.Bottom, Grid.SceneLayer.Move));
                    if (Grid.WorldIdx[cell] != prev) ClusterManager.Instance.MigrateMinion(u, Grid.WorldIdx[cell], prev);
                    u.GetComponent<Navigator>().SetCurrentNavType(NavType.Floor);
                    FillDupe(u);
                    o.Append("  air at the ruin: ").Append(Grid.Element[cell].id).Append(' ').Append(K(Grid.Mass[cell])).Append(" kg, floor solid ").Append(Grid.Solid[Grid.CellBelow(cell)]).Append('\n');
                    Schedule ex = Sched(ExName);
                    if (ex != null) SetAll(ex, Db.Get().ScheduleGroups.Worktime);
                    Permit(u, Db.Get().ChoreTypes.GeneShuffle.groups.Select(g => g.Id).ToArray());
                    var traits = u.GetComponent<Traits>();
                    string before = string.Join(",", ShufTraits.Where(t => traits.HasTrait(t)).ToArray());
                    yield return Kit.Frames(3);
                    ruin.assignable.Assign(u);
                    yield return Kit.Frames(3);
                    yield return RunUntil(() => ruin.IsWorking && ruin.geneShufflerSMI.GetCurrentState() == ruin.geneShufflerSMI.sm.working.loop, 90f, ok, () => FillDupe(u));
                    o.Append("  after assign: ").Append(RuinLine(ruin)).Append(" E2 chore ").Append(Chore(u)).Append('\n');
                    if (!r.Check(ok[0], "Duplicant starts the neural process at the ruin")) yield break;
                    yield return RunUntil(() => ruin.WorkComplete, 30f, ok, () => FillDupe(u));
                    ruin.SetWorkTime(0f);
                    yield return RunUntil(() => ruin.IsConsumed && !ruin.IsWorking, 20f, ok, () => FillDupe(u));
                    yield return Kit.Frames(5);
                    string after = string.Join(",", ShufTraits.Where(t => traits.HasTrait(t)).ToArray());
                    o.Append("  traits before [").Append(before).Append("] after [").Append(after).Append("]; dialog: ").Append(CloseDialogs()).Append("; ").Append(RuinLine(ruin)).Append('\n');
                    r.Check(after.Split(',').Count(x => x.Length > 0) == before.Split(',').Count(x => x.Length > 0) + 1, "the ruin gave one trait");
                    r.Check(ruin.IsConsumed && ruin.GetComponent<Deconstructable>() == null, "ruin consumed after use, still no Deconstructable");
                    yield return PutDupe(u, L(23, 1), null);
                    Permit(u);
                    break;
                }
                case "keep":
                {
                    // One built, charged Vacillator kept for the no-mod save.
                    GameObject v = Ensure("V2", id, L(25, 1), o);
                    yield return RunFor(1f);
                    GeneShuffler s = v.GetComponent<GeneShuffler>();
                    if (s.IsConsumed) s.storage.Store(Spawn(GeneShufflerRechargeConfig.ID, Grid.PosToCell(v)), true);
                    yield return RunFor(2f);
                    o.Append("  ").Append(VacLine("V2")).Append('\n');
                    r.Check(!s.IsConsumed, "V2 built and charged for the save");
                    break;
                }
                default: r.Check(false, "known vac step " + p[1]); break;
            }
        }

        // ================================================================== StorageCapacity

        private static FilteredStorage FS(GameObject go)
        {
            if (go == null) return null;
            StorageLocker sl = go.GetComponent<StorageLocker>();
            if (sl != null) return sl.filteredStorage;
            Refrigerator fr = go.GetComponent<Refrigerator>();
            if (fr != null) return fr.filteredStorage;
            RationBox rb = go.GetComponent<RationBox>();
            if (rb != null) return rb.filteredStorage;
            ObjectDispenser od = go.GetComponent<ObjectDispenser>();
            if (od != null) return od.filteredStorage;
            return null;
        }

        private static float Requested(FilteredStorage fs)
        {
            if (fs == null || fs.fetchList == null) return 0f;
            return fs.fetchList.FetchOrders.Sum(fo => fo.TotalAmount);
        }

        private static string ScLine(string k)
        {
            GameObject go = Obj(k);
            if (go == null) return k + " missing";
            Storage st = go.GetComponent<Storage>();
            var sb = new StringBuilder(k).Append(" cap=").Append(K(st.capacityKg)).Append(" stored=").Append(K(st.MassStored()));
            IUserControlledCapacity uc = go.GetComponent<IUserControlledCapacity>() ?? (IUserControlledCapacity)go.GetSMI<StorageTile.Instance>();
            if (uc != null) sb.Append(" user=").Append(K(uc.UserMaxCapacity)).Append(" sliderMax=").Append(K(uc.MaxCapacity));
            FilteredStorage fs = FS(go);
            if (fs != null) sb.Append(" full=").Append(fs.IsFull()).Append(" meterPct=").Append(K(Mathf.Clamp01(fs.GetAmountStored() / fs.GetMaxCapacityMinusStorageMargin()))).Append(" requested=").Append(K(Requested(fs)));
            ConduitConsumer cc = go.GetComponent<ConduitConsumer>();
            if (cc != null) sb.Append(" conduitCap=").Append(K(cc.capacityKG));
            LogicPorts lp = go.GetComponent<LogicPorts>();
            if (lp != null && lp.outputPortInfo != null && lp.outputPortInfo.Any(pi => pi.id == FilteredStorage.FULL_PORT_ID)) sb.Append(" FULL=").Append(lp.GetOutputValue(FilteredStorage.FULL_PORT_ID));
            StorageLockerSmart smart = go.GetComponent<StorageLockerSmart>();
            if (smart != null) sb.Append(" pct=").Append(K(smart.PercentFull));
            StorageTile.Instance tile = go.GetSMI<StorageTile.Instance>();
            if (tile != null) sb.Append(" defMax=").Append(K(tile.def.MaxCapacity));
            string capLine = StatusAll(go).FirstOrDefault(s => s.Contains("/"));
            if (capLine != null) sb.Append(" status='").Append(capLine).Append('\'');
            return sb.ToString();
        }

        private static float Cap(string k) => Obj(k)?.GetComponent<Storage>().capacityKg ?? -1f;

        private static void Fill(GameObject go, SimHashes el, float kg)
        {
            Storage st = go.GetComponent<Storage>();
            float have = st.GetMassAvailable(el);
            if (have > kg) st.ConsumeIgnoringDisease(el.CreateTag(), have - kg);
            else if (kg > have) st.AddOre(el, kg - have, 293f, byte.MaxValue, 0);
        }

        private static void FillFood(GameObject go, float kg)
        {
            Storage st = go.GetComponent<Storage>();
            foreach (GameObject it in st.items.ToList()) if (it != null) { st.Remove(it); Util.KDestroyGameObject(it); }
            GameObject food = Spawn("MushBar", Grid.PosToCell(go));
            food.GetComponent<PrimaryElement>().Mass = kg;
            st.Store(food, true);
        }

        private static string DescCap(GameObject go) => string.Join(" / ", Kit.Descriptors(go).Where(d => d.ToLowerInvariant().Contains("capacity")).ToArray());

        private static IEnumerator Sc(string[] p, StringBuilder o, Report r)
        {
            bool[] ok = new bool[1];
            switch (p[1])
            {
                case "build":
                {
                    Ensure("SB", "StorageLocker", L(30, 1), o);
                    Ensure("SM", "StorageLockerSmart", L(32, 1), o);
                    Ensure("FR", "Refrigerator", L(34, 1), o);
                    Ensure("DG", "DevGenerator", L(36, 1), o);
                    Ensure("OD", "ObjectDispenser", L(40, 1), o);
                    Ensure("GR", "GasReservoir", L(46, 1), o);
                    Ensure("RB", "RationBox", L(51, 1), o);
                    Ensure("SB2", "StorageLocker", L(53, 1), o);
                    Ensure("ST", "StorageTile", L(57, 1), o);
                    yield return Kit.Frames(3);
                    yield return DragAt("Wire", CellPath(Obj("DG").GetComponent<Building>().GetPowerOutputCell(), Obj("FR").GetComponent<Building>().GetPowerInputCell()));
                    int inCell = Obj("GR").GetComponent<Building>().GetUtilityInputCell();
                    yield return DragAt("GasConduit", new List<int> { inCell, Grid.CellLeft(inCell) });
                    foreach (string k in new[] { "SB", "SM", "SB2", "OD", "FR", "RB" }) Obj(k).GetComponent<TreeFilterable>()?.UpdateFilters(new HashSet<Tag>());
                    yield return RunFor(2f);
                    foreach (string k in new[] { "SB", "SM", "FR", "OD", "GR", "RB", "SB2", "ST" }) o.Append("  ").Append(ScLine(k)).Append('\n');
                    r.Check(Cap("SB") == 20000f && Cap("FR") == 100f && Cap("GR") == 1000f && Cap("ST") == 1000f && Cap("RB") == 150f, "all at 1: game capacities");
                    r.Check(Obj("FR").GetComponent<Operational>().IsOperational, "fridge powered");
                    break;
                }
                case "solid3":
                {
                    SetOpt("StorageCapacitySolid=3", o);
                    yield return Kit.Frames(3);
                    GameObject nb = Ensure("SB3", "StorageLocker", L(55, 1), o);
                    nb.GetComponent<TreeFilterable>().UpdateFilters(new HashSet<Tag>());
                    yield return RunFor(1f);
                    foreach (string k in new[] { "SB", "SB3", "SM", "OD", "ST" }) o.Append("  ").Append(ScLine(k)).Append('\n');
                    r.Check(Cap("SB") == 60000f && Cap("SB3") == 60000f && Cap("SM") == 60000f && Cap("OD") == 60000f, "existing and new bins 60,000 kg");
                    r.Check(Obj("SB").GetComponent<IUserControlledCapacity>().MaxCapacity == 60000f, "bin slider max 60,000");
                    StorageTile.Instance tile = Obj("ST").GetSMI<StorageTile.Instance>();
                    r.Check(tile.MaxCapacity == 3000f && Cap("ST") == 3000f, "Storage Tile slider max 3,000", K(tile.MaxCapacity));
                    string d1 = DescCap(Obj("SB")), d2 = DescCap(Assets.GetPrefab(StorageLockerConfig.ID));
                    o.Append("  info-panel capacity: ").Append(d1).Append("; build-menu (prefab): ").Append(d2).Append('\n');
                    r.Check(d1.Contains("60") && d2.Contains("60"), "capacity line shows 60,000 kg (info panel and prefab)");
                    string st = string.Join(" | ", StatusAll(Obj("SB")).ToArray());
                    o.Append("  SB status: ").Append(st).Append('\n');
                    Obj("SB").GetComponent<TreeFilterable>().UpdateFilters(new HashSet<Tag> { SimHashes.SandStone.CreateTag() });
                    yield return Kit.Frames(3);
                    float req = Requested(FS(Obj("SB")));
                    o.Append("  SB request with sandstone allowed: ").Append(K(req)).Append(" kg\n");
                    r.Check(req > 20000f, "bin requests deliveries beyond the old 20,000 kg", K(req));
                    Obj("SB").GetComponent<TreeFilterable>().UpdateFilters(new HashSet<Tag>());
                    break;
                }
                case "meter":
                {
                    GameObject sb = Obj("SB"), sm = Obj("SM");
                    Fill(sb, SimHashes.SandStone, 40000f);
                    Fill(sm, SimHashes.SandStone, 30000f);
                    yield return RunFor(1f);
                    o.Append("  ").Append(ScLine("SB")).Append("\n  ").Append(ScLine("SM")).Append('\n');
                    r.Check(!FS(sb).IsFull(), "40 t in a 60 t bin: meter not full");
                    StorageLockerSmart smart = sm.GetComponent<StorageLockerSmart>();
                    r.Check(Math.Abs(smart.PercentFull - 50f) < 0.5f, "Smart Bin percent of the new limit (30 t = 50%)", K(smart.PercentFull));
                    Fill(sb, SimHashes.SandStone, 59990f);
                    yield return RunFor(1f);
                    r.Check(FS(sb).IsFull(), "meter full near 60 t", ScLine("SB"));
                    Fill(sb, SimHashes.SandStone, 0f);
                    Fill(sm, SimHashes.SandStone, 0f);
                    yield return RunFor(0.5f);
                    break;
                }
                case "fridge":
                {
                    SetOpt("StorageCapacityFood=2", o);
                    GameObject fr = Obj("FR");
                    r.Check(Cap("FR") == 200f && Cap("RB") == 300f, "fridge 200 kg, ration box 300 kg at 2x");
                    FillFood(fr, 150f);
                    yield return RunFor(1f);
                    o.Append("  150 kg: ").Append(ScLine("FR")).Append('\n');
                    r.Check(!FS(fr).IsFull() && fr.GetComponent<LogicPorts>().GetOutputValue(FilteredStorage.FULL_PORT_ID) == 0, "150 kg: not full, signal off");
                    FillFood(fr, 200f);
                    yield return RunFor(1f);
                    o.Append("  200 kg: ").Append(ScLine("FR")).Append('\n');
                    r.Check(FS(fr).IsFull() && fr.GetComponent<LogicPorts>().GetOutputValue(FilteredStorage.FULL_PORT_ID) == 1, "200 kg: full, signal on");
                    foreach (GameObject it in fr.GetComponent<Storage>().items.ToList()) if (it != null) { fr.GetComponent<Storage>().Remove(it); Util.KDestroyGameObject(it); }
                    break;
                }
                case "gas":
                {
                    SetOpt("StorageCapacityGas=2", o);
                    GameObject gr = Obj("GR");
                    Storage st = gr.GetComponent<Storage>();
                    r.Check(Cap("GR") == 2000f && gr.GetComponent<ConduitConsumer>().capacityKG == 2000f, "Gas Reservoir 2,000 kg, pipe intake cap 2,000");
                    foreach (GameObject it in st.items.ToList()) if (it != null) { st.Remove(it); Util.KDestroyGameObject(it); }
                    st.AddGasChunk(SimHashes.Oxygen, 1990f, 293f, byte.MaxValue, 0, false);
                    var flow = Game.Instance.gasConduitFlow;
                    int inCell = gr.GetComponent<Building>().GetUtilityInputCell();
                    int feed = Grid.CellLeft(inCell);
                    r.Check(Grid.Objects[feed, (int)ObjectLayer.GasConduit] != null, "pipe stub present");
                    float added = 0f;
                    yield return RunFor(40f, 2, () => { if (flow.GetContents(feed).mass < 0.5f) added += flow.AddElement(feed, SimHashes.Oxygen, 1f, 293f, byte.MaxValue, 0); });
                    float m = st.MassStored();
                    o.Append("  after 40 s of pipe feed: ").Append(ScLine("GR")).Append(" (fed ").Append(K(added)).Append(" kg)\n");
                    r.Check(m > 1999f && m < 2000.5f, "fills from the pipe past 1,000 kg up to 2,000 kg", K(m));
                    break;
                }
                case "copy":
                {
                    GameObject sb = Obj("SB"), od = Obj("OD");
                    sb.GetComponent<IUserControlledCapacity>().UserMaxCapacity = 60000f;
                    od.GetComponent<IUserControlledCapacity>().UserMaxCapacity = 5000f;
                    bool res = CopyBuildingSettings.ApplyCopy(od.GetComponent<KPrefabID>(), sb, sb.GetComponent<KPrefabID>(), sb.GetComponent<CopyBuildingSettings>());
                    yield return Kit.Frames(3);
                    float v = od.GetComponent<IUserControlledCapacity>().UserMaxCapacity;
                    o.Append("  copy result ").Append(res).Append("; OD limit ").Append(K(v)).Append('\n');
                    r.Check(res && v == 60000f, "Copy Settings 3x bin (60,000) -> Automatic Dispenser shows 60,000", K(v));
                    break;
                }
                case "save3":
                {
                    // State kept for the reload and the no-mod load: bin at 50 t, second bin limit 15,000, smart bin 25 t (>100% at 1x).
                    GameObject sb = Obj("SB"), sb2 = Obj("SB2"), sm = Obj("SM");
                    Fill(sb, SimHashes.SandStone, 50000f);
                    Fill(sm, SimHashes.SandStone, 25000f);
                    sb2.GetComponent<IUserControlledCapacity>().UserMaxCapacity = 15000f;
                    yield return RunFor(1f);
                    var lines = new List<string>();
                    foreach (string k in new[] { "SB", "SB2", "SM", "SB3", "OD", "FR", "RB", "GR", "ST" }) lines.Add(ScLine(k));
                    File.WriteAllLines(ScFile, lines.ToArray());
                    o.Append("  ").Append(string.Join("\n  ", lines.ToArray())).Append('\n');
                    r.Check(Cap("SB") == 60000f && sb2.GetComponent<IUserControlledCapacity>().UserMaxCapacity == 15000f, "3x state ready");
                    break;
                }
                case "after":
                {
                    // After the reload with the mod (3x still set in options).
                    if (!r.Require(File.Exists(ScFile), "recorded storage state")) yield break;
                    var want = File.ReadAllLines(ScFile).ToDictionary(l => l.Split(' ')[0], l => l);
                    foreach (string k in new[] { "SB", "SB2", "SM", "GR", "OD" })
                    {
                        string now = ScLine(k);
                        o.Append("  saved  ").Append(want.TryGetValue(k, out string w) ? w : "-").Append("\n  loaded ").Append(now).Append('\n');
                    }
                    r.Check(Cap("SB") == 60000f && Cap("GR") == 2000f, "capacities after reload at 3x/2x", Cap("SB") + " " + Cap("GR"));
                    r.Check(Obj("SB").GetComponent<Storage>().MassStored() > 49999f, "50 t still in the bin");
                    r.Check(Obj("SB2").GetComponent<IUserControlledCapacity>().UserMaxCapacity == 15000f, "slider 15,000 kept");
                    break;
                }
                case "lower":
                {
                    GameObject sb = Obj("SB"), sm = Obj("SM");
                    if (Obj("SB").GetComponent<Storage>().MassStored() < 49000f) Fill(sb, SimHashes.SandStone, 50000f);
                    if (sm.GetComponent<Storage>().MassStored() < 24000f) Fill(sm, SimHashes.SandStone, 25000f);
                    float loose0 = Components.Pickupables.Items.Where(pk => pk != null && pk.storage == null && InLab(Grid.PosToCell(pk)) && pk.PrimaryElement.ElementID == SimHashes.SandStone).Sum(pk => pk.PrimaryElement.Mass);
                    SetOpt("StorageCapacitySolid=1", o);
                    sb.GetComponent<TreeFilterable>().UpdateFilters(new HashSet<Tag> { SimHashes.SandStone.CreateTag() });
                    yield return RunFor(3f);
                    float loose1 = Components.Pickupables.Items.Where(pk => pk != null && pk.storage == null && InLab(Grid.PosToCell(pk)) && pk.PrimaryElement.ElementID == SimHashes.SandStone).Sum(pk => pk.PrimaryElement.Mass);
                    o.Append("  ").Append(ScLine("SB")).Append("\n  ").Append(ScLine("SM")).Append('\n');
                    r.Check(sb.GetComponent<Storage>().MassStored() > 49999f && Math.Abs(loose1 - loose0) < 0.01f, "lowered to 1x: nothing lost or dropped");
                    r.Check(StatusAll(sb).Any(s => s.Contains("/") && s.Replace(",", "").Contains("50") && s.Replace(",", "").Contains("20")), "status shows 50,000/20,000 kg", string.Join(" | ", StatusAll(sb).ToArray()));
                    r.Check(Requested(FS(sb)) <= 0.001f, "no new deliveries requested", K(Requested(FS(sb))));
                    r.Check(FS(sb).IsFull(), "meter full");
                    r.Check(sm.GetComponent<LogicPorts>().GetOutputValue(FilteredStorage.FULL_PORT_ID) == 1, "Smart Bin signal on (125%)", ScLine("SM"));
                    sb.GetComponent<TreeFilterable>().UpdateFilters(new HashSet<Tag>());
                    SetOpt("StorageCapacitySolid=3", o);
                    break;
                }
                case "off":
                {
                    SetOpt("StorageCapacity=False", o);
                    yield return Kit.Frames(3);
                    o.Append("  ").Append(ScLine("SB")).Append("\n  ").Append(ScLine("GR")).Append("\n  ").Append(ScLine("ST")).Append('\n');
                    r.Check(Cap("SB") == 20000f && Cap("GR") == 1000f && Cap("FR") == 100f && Obj("GR").GetComponent<ConduitConsumer>().capacityKG == 1000f && Obj("ST").GetSMI<StorageTile.Instance>().MaxCapacity == 1000f && Assets.GetPrefab(StorageLockerConfig.ID).GetComponent<Storage>().capacityKg == 20000f, "master off: game figures at once");
                    SetOpt("StorageCapacity=True", o);
                    yield return Kit.Frames(3);
                    r.Check(Cap("SB") == 60000f && Cap("GR") == 2000f, "master back on: multipliers again", Cap("SB") + " " + Cap("GR"));
                    break;
                }
                case "req":
                {
                    GameObject b = Obj(p.Length > 2 ? p[2] : "SB3");
                    b.GetComponent<TreeFilterable>().UpdateFilters(new HashSet<Tag> { SimHashes.SandStone.CreateTag() });
                    yield return Kit.Frames(3);
                    o.Append("  ").Append(ScLine(p.Length > 2 ? p[2] : "SB3")).Append('\n');
                    r.Check(Requested(FS(b)) > 20000f, "empty bin requests deliveries beyond the old 20,000 kg", K(Requested(FS(b))));
                    b.GetComponent<TreeFilterable>().UpdateFilters(new HashSet<Tag>());
                    break;
                }
                case "state":
                    foreach (string k in new[] { "SB", "SB2", "SB3", "SM", "OD", "FR", "RB", "GR", "ST" }) o.Append("  ").Append(ScLine(k)).Append('\n');
                    break;
                default: r.Check(false, "known sc step " + p[1]); break;
            }
        }

        // ================================================================== section 6: static lists after a second colony load

        private static void Statics(StringBuilder o, Report r)
        {
            int dead = 0, checkedFields = 0;
            var bad = new List<string>();
            foreach (Type t in typeof(GravitasToolkit.Core.Feature).Assembly.GetTypes())
            {
                if (t.ContainsGenericParameters) continue;
                foreach (FieldInfo fi in t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    if (fi.IsLiteral || fi.FieldType.IsPrimitive || fi.FieldType == typeof(string)) continue;
                    object v;
                    try { v = fi.GetValue(null); } catch { continue; }
                    if (v == null) continue;
                    int n = 0;
                    if (v is UnityEngine.Object uo) { checkedFields++; if (uo == null) n = 1; }
                    else if (v is IDictionary dict)
                    {
                        checkedFields++;
                        foreach (DictionaryEntry de in dict) { if ((de.Key is UnityEngine.Object k && k == null) || (de.Value is UnityEngine.Object vv && vv == null)) n++; }
                    }
                    else if (v is IEnumerable en && !(v is string))
                    {
                        checkedFields++;
                        try { foreach (object x in en) if (x is UnityEngine.Object xo && xo == null) n++; } catch { }
                    }
                    if (n > 0) { dead += n; bad.Add(t.FullName + "." + fi.Name + " (" + n + ")"); }
                }
            }
            o.Append("  static fields checked ").Append(checkedFields).Append(", destroyed objects held: ").Append(dead).Append(bad.Count > 0 ? " in " + string.Join(", ", bad.ToArray()) : "").Append('\n');
            r.Check(dead == 0, "no GravitasToolkit static list holds a destroyed object after the second load", string.Join(", ", bad.ToArray()));
            int gymBad = MoreRooms.GymGenerator.Boosted.Count(g => g == null || !(Game.Instance.roomProber.GetRoomOfGameObject(g.gameObject)?.roomType == MoreRooms.Gym));
            o.Append("  Gym bonus generators ").Append(MoreRooms.GymGenerator.Boosted.Count).Append(", not in a Gym ").Append(gymBad).Append("; ExerciseStation.InGym ").Append(ExerciseStation.InGym.Count).Append(" All ").Append(ExerciseStation.All.Count).Append('\n');
            r.Check(gymBad == 0, "Gym bonus only on generators in a Gym in this colony");
            Exception ex = null;
            try { GravitasToolkit.Core.FeatureRegistry.ApplyOptions(); } catch (Exception e) { ex = e; }
            r.Check(ex == null, "ApplyOptions (options OK) without exception", ex?.Message);
        }
    }
}
